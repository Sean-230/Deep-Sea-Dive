using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DeepSeaDive.Game;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using M = WorldBuildMap;

// Checks the world prefabs. Batch: -executeMethod WorldBuildVerify.Run (without -nographics).
// env WORLD_OUT = folder for world_report.txt and screenshots; env WORLD_EXPECT = optional bounds computed by Blender.
public static class WorldBuildVerify
{
    static readonly List<string> report = new List<string>();
    static int failed;
    static void Log(string s) { report.Add(s); Debug.Log("WORLD " + s); }
    static void Check(bool ok, string s) { if (!ok) failed++; Log((ok ? "PASS " : "FAIL ") + s); }
    static string Out => Environment.GetEnvironmentVariable("WORLD_OUT");

    [MenuItem("Deep Sea Dive/World Verify")]
    public static void Run()
    {
        report.Clear(); failed = 0;
        ShaderUtil.allowAsyncCompilation = false;
        try
        {
            Items(); Animators();
            Island(); Dive();
            if (!string.IsNullOrEmpty(Out)) WorldBuildShots.Run(Out);
        }
        catch (Exception e) { Check(false, "verification crashed: " + e); }
        Log(failed == 0 ? "ALL PASS" : failed + " CHECKS FAILED");
        if (!string.IsNullOrEmpty(Out)) File.WriteAllLines(Path.Combine(Out, "world_report.txt"), report);
        if (failed > 0 && Application.isBatchMode) EditorApplication.Exit(1);
    }

    public static GameObject Load(string path)
    {
        var p = AssetDatabase.LoadAssetAtPath<GameObject>(WorldBuild.Prefabs + path);
        if (p == null) throw new Exception("missing prefab " + path);
        return p;
    }

    public static GameObject Instance(string path) => (GameObject)PrefabUtility.InstantiatePrefab(Load(path));

    // Textured URP materials, the project's own shaders, and the flat colours of the mood props (mat_mood_*).
    static bool Materials(GameObject go) => go.GetComponentsInChildren<Renderer>().All(r =>
        (r is ParticleSystemRenderer ? new[] { r.sharedMaterial } : r.sharedMaterials) is var used && used.Length > 0 && used.All(m =>
            m != null && (m.shader.name.StartsWith("DeepSeaDive/") || m.shader.name.StartsWith("Universal Render Pipeline")
                && (m.name.StartsWith("mat_mood_") || m.GetTexture("_BaseMap") != null))));

    static void Items()
    {
        var bad = new List<string>();
        foreach (var id in WorldBuild.ItemIds)
        {
            var p = Load("Items/" + id + ".prefab");
            var tag = p.GetComponent<PickupTag>(); var c = p.GetComponent<Collider>();
            if (tag == null || tag.id != id || c == null || c.bounds.size == Vector3.zero && p.GetComponent<BoxCollider>().size == Vector3.zero
                || !Materials(p) || p.GetComponentsInChildren<Transform>().Any(t => t.gameObject.layer != 0)) bad.Add(id);
        }
        Check(bad.Count == 0, $"{WorldBuild.ItemIds.Count()} item prefabs: PickupTag id, collider, URP material, layer Default {string.Join(",", bad)}");
        var frag = Load("Items/map_ocean_fragment.prefab");
        Check(frag.GetComponentInChildren<Light>() != null && frag.GetComponentsInChildren<Renderer>().SelectMany(r => r.sharedMaterials)
            .Any(m => m.name.EndsWith("_nyala") && m.IsKeywordEnabled("_EMISSION")), "fragment glows (emission material and light)");
    }

    // ---------------------------------------------------------------- animators
    static Vector3[] Pose(GameObject go) => go.GetComponentsInChildren<SkinnedMeshRenderer>().SelectMany(s =>
    {
        var m = new Mesh(); s.BakeMesh(m, true);
        return m.vertices.Select(v => s.transform.TransformPoint(v));
    }).ToArray();

    static void Animators()
    {
        foreach (var a in new[] {
            (path: "Creatures/enemy_ikan_buntal.prefab", asset: "enemy_ikan_buntal", def: "renang", names: "mengembang,pingsan,renang,serang"),
            (path: "Creatures/enemy_ikan_mutan.prefab", asset: "enemy_ikan_mutan", def: "renang", names: "gigit,renang"),
            (path: "Creatures/enemy_ubur_kresek.prefab", asset: "enemy_ubur_kresek", def: "melayang", names: "melayang,pingsan,sengat"),
            (path: "Creatures/enemy_kepiting_kaleng.prefab", asset: "enemy_kepiting_kaleng", def: "diam", names: "capit,diam,jalan,pingsan"),
            (path: "Creatures/enemy_belut_jaring.prefab", asset: "enemy_belut_jaring", def: "intai", names: "intai,kembali,pingsan,sergap"),
            (path: "Creatures/enemy_lionfish.prefab", asset: "enemy_lionfish", def: "renang", names: "pingsan,renang,tusuk"),
            (path: "Creatures/enemy_bulu_babi.prefab", asset: "enemy_bulu_babi", def: "diam", names: "diam"),
            (path: "Creatures/enemy_anglerfish.prefab", asset: "enemy_anglerfish", def: "renang", names: "gigit,kejar,pingsan,renang"),
            (path: "Creatures/enemy_hiu.prefab", asset: "enemy_hiu", def: "patroli", names: "ancang,patroli,pingsan,terjang"),
            (path: "Creatures/enemy_kepiting_jangkar.prefab", asset: "enemy_kepiting_jangkar", def: "diam", names: "capit,diam,jalan,pingsan"),
            (path: "Creatures/enemy_gurita.prefab", asset: "enemy_gurita", def: "renang", names: "kejar,pingsan,renang,sabet"),
            (path: "Creatures/enemy_cacing_drum.prefab", asset: "enemy_cacing_drum", def: "getar", names: "getar,gigit,masuk,pingsan,sembul"),
            (path: "Creatures/enemy_pari_oli.prefab", asset: "enemy_pari_oli", def: "renang", names: "pingsan,renang,sembur"),
            (path: "PlayerHands.prefab", asset: "player_tangan", def: "idle",
             names: "ambil,bawa_2tangan,ganti_tabung,grappling,idle,isi_ulang,lempar_flare,lihat_radar,pukul,radar_tahan,renang,scooter,serang_pisau,tembak"),
            (path: "PlayerDiver.prefab", asset: "player_penyelam", def: "idle", names: "idle,menang,renang") })
        {
            var go = Instance(a.path);
            var an = go.GetComponent<Animator>();
            var ctrl = an != null ? an.runtimeAnimatorController as AnimatorController : null;
            if (ctrl == null) { Check(false, a.path + " has no animator controller"); continue; }
            var states = ctrl.layers[0].stateMachine.states.Select(s => s.state).ToList();
            var names = string.Join(",", states.Select(s => s.name).OrderBy(n => n, StringComparer.Ordinal));
            Check(names == a.names && states.All(s => s.motion != null && s.motion.name == s.name), $"{a.asset} states: {names}");
            Check(ctrl.layers[0].stateMachine.defaultState.name == a.def && !an.applyRootMotion, $"{a.asset} default {ctrl.layers[0].stateMachine.defaultState.name}, no root motion");
            Check(go.GetComponentsInChildren<Collider>().Length == 0 && Materials(go), a.asset + " no collider, URP materials");
            var still = new List<string>();
            foreach (var c in WorldBuild.Clips(a.asset))
            {
                c.SampleAnimation(go, 0f); var p0 = Pose(go); float move = 0f;
                for (int k = 1; k <= 6; k++) { c.SampleAnimation(go, c.length * k / 7f); var p1 = Pose(go); for (int i = 0; i < p0.Length; i++) move = Mathf.Max(move, (p1[i] - p0[i]).magnitude); }
                if (move < 0.003f || move > 3f || go.transform.position != Vector3.zero) still.Add(c.name + " " + move.ToString("F3"));
            }
            Check(still.Count == 0, $"{a.asset} every clip moves the mesh and not the root {string.Join(", ", still)}");
            var bones = go.GetComponentsInChildren<Transform>().GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
            WorldBuild.Clips(a.asset).First(c => c.name == a.def).SampleAnimation(go, 0f);
            if (a.asset == "player_tangan")
            {
                var r = bones["RightHand"].position; var l = bones["LeftHand"].position;
                Check(bones["RightMiddle2"].position.z > r.z && r.x > l.x, "hands point to +Z, right hand on +X");
                var radar = go.GetComponentsInChildren<SkinnedMeshRenderer>().FirstOrDefault(s => s.name == "player_radar");
                Vector3 Centre() { var m = new Mesh(); radar.BakeMesh(m, true); var v = m.vertices.Select(x => radar.transform.TransformPoint(x)).ToArray(); return v.Aggregate(Vector3.zero, (s, x) => s + x) / v.Length; }
                if (radar == null) Check(false, "radar mesh present");
                else
                {
                    var c0 = Centre(); var d0 = c0 - bones["LeftHand"].position;
                    WorldBuild.Clips(a.asset).First(c => c.name == "radar_tahan").SampleAnimation(go, 0f);
                    var c1 = Centre();
                    Check(c0.x < 0f && d0.magnitude < 0.25f && (c1 - c0).magnitude > 0.03f, $"radar on the left arm ({c0:F2}) and follows it in radar_tahan ({c1:F2})");
                }
            }
            else if (bones.ContainsKey("Jaw") && bones.Keys.Any(k => k.StartsWith("Tail"))) Check(bones["Jaw"].position.z > bones.First(b => b.Key.StartsWith("Tail")).Value.position.z, a.asset + " faces +Z (jaw in front of tail)");
            UnityEngine.Object.DestroyImmediate(go);
        }
    }

    // ---------------------------------------------------------------- shared map checks
    static GameObject Open(string prefab)
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var go = Instance(prefab);
        Physics.SyncTransforms();
        return go;
    }

    static void Contract(GameObject go, PointId[] ids)
    {
        var w = go.GetComponent<WorldRoot>();
        Check(w != null && w.sun != null && w.sun.type == LightType.Directional && w.ferry != null && w.halfExtent.x > 0 && w.waterY == 0f
            && go.transform.position == Vector3.zero, go.name + " WorldRoot: sun, ferry, extent, water at 0, origin");
        Check(go.GetComponentsInChildren<Light>().Count(l => l.type == LightType.Directional) == 1
            && go.GetComponentsInChildren<Light>().All(l => l.type == LightType.Directional || l.shadows == LightShadows.None), go.name + " one directional light, only it casts shadows");
        var missing = ids.Where(i => WorldPoint.All(go, i).Length == 0).ToList();
        Check(missing.Count == 0, $"{go.name} points present: {string.Join(", ", ids.Select(i => i + " x" + WorldPoint.All(go, i).Length))} {string.Join(",", missing)}");
        Check(go.GetComponentsInChildren<Transform>().All(t => t.gameObject.layer == 0) && Materials(go), go.name + " everything on layer Default with URP materials");
        var mf = go.GetComponentsInChildren<MeshFilter>();
        Log($"{go.name}: {go.GetComponentsInChildren<Renderer>().Length} renderers, {mf.Select(f => f.sharedMesh).Distinct().Count()} distinct meshes, "
            + $"{mf.Sum(f => (long)f.sharedMesh.GetIndexCount(0) + (f.sharedMesh.subMeshCount > 1 ? f.sharedMesh.GetIndexCount(1) : 0)) / 3} triangles, {go.GetComponentsInChildren<Collider>().Length} colliders");
    }

    static void Placement(GameObject go, string map)
    {
        var data = M.Load(map);
        var all = go.GetComponentsInChildren<Transform>(true).Where(t => t.parent != null && (t.parent.name == "Environment" || t.parent.parent && t.parent.parent.name == "UpgradeProps" || t.parent.name == "Ferry" || t.parent == go.transform))
            .GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
        var bad = new List<string>();
        foreach (var p in data.objects)
        {
            var name = p.asset == "struct_feri" && map == "Base_Pulau" ? "Ferry" : p.name;
            if (!all.TryGetValue(name, out var t)) { bad.Add(p.name + " missing"); continue; }
            var scale = new Vector3(p.scale[0], p.scale[2], p.scale[1]);
            if (p.name.StartsWith("batas")) scale.y = Mathf.Min(scale.y, t.lossyScale.y);     // flattened to stay under water
            if ((t.position - M.U(p.pos)).magnitude > 0.005f || Quaternion.Angle(t.rotation, M.Rot(p.rot_deg)) > 0.1f
                || (t.lossyScale - scale).magnitude > 0.005f) bad.Add(p.name);
        }
        Check(bad.Count == 0, $"{go.name}: {data.objects.Length} JSON objects at their position, rotation, scale {string.Join(",", bad.Take(8))}");
        var high = go.GetComponentsInChildren<Renderer>().Where(r => r.transform.parent && r.name != "WaterSurface"
            && r.transform.GetComponentsInParent<Transform>().Any(a => a.name.StartsWith("batas"))).ToArray();
        if (high.Length > 0)
        {
            float top = high.Max(r => r.bounds.max.y);
            Check(top <= WorldBuildDive.RockTop + 0.01f, $"{go.name}: no boundary rock above the water ({high.Length} rocks, highest {top:F2})");
        }

        var file = Environment.GetEnvironmentVariable("WORLD_EXPECT");
        if (string.IsNullOrEmpty(file) || !File.Exists(file)) { Log("SKIP Blender bounds comparison (WORLD_EXPECT not set)"); return; }
        var exp = JsonUtility.FromJson<Expect>(File.ReadAllText(file)).maps.First(m => m.map == map);
        float worst = 0f; string worstName = ""; int n = 0;
        foreach (var e in exp.items)
        {
            var name = map == "Base_Pulau" && e.name == "struct_feri" ? "Ferry" : e.name;
            if (!all.TryGetValue(name, out var t)) continue;
            var pts = t.GetComponentsInChildren<MeshFilter>(true).SelectMany(f => f.sharedMesh.vertices.Select(v => f.transform.TransformPoint(v))).ToArray();
            var b = new Bounds(pts[0], Vector3.zero); foreach (var q in pts) b.Encapsulate(q);
            var u = new Bounds(M.U(e.min), Vector3.zero); u.Encapsulate(M.U(e.max));
            if (e.name.StartsWith("batas")) { n++; continue; }     // checked against WorldBuildDive.RockTop instead
            float d = Mathf.Max((b.min - u.min).magnitude, (b.max - u.max).magnitude); n++;
            if (d > worst) { worst = d; worstName = e.name; }
        }
        Check(n == data.objects.Length && worst < 0.02f, $"{go.name}: vertex bounds of {n} objects match Blender's own computation, worst {worst:F4} m ({worstName})");
    }

    [Serializable] class Expect { public ExpectMap[] maps; }
    [Serializable] class ExpectMap { public string map; public ExpectItem[] items; }
    [Serializable] class ExpectItem { public string name; public float[] min, max; }

    // A real CharacterController with the contract's capsule, driven like the player would be.
    sealed class Walker : IDisposable
    {
        public readonly CharacterController cc;
        public Walker()
        {
            cc = new GameObject("walker").AddComponent<CharacterController>();
            cc.radius = 0.4f; cc.height = 1.7f; cc.center = new Vector3(0f, 0.85f, 0f); cc.stepOffset = 0.35f; cc.slopeLimit = 45f; cc.skinWidth = 0.04f;
        }
        public void Put(Vector3 feet) { cc.enabled = false; cc.transform.position = feet; Physics.SyncTransforms(); cc.enabled = true; }
        // walk a horizontal offset in small steps with gravity, then settle; returns the feet position
        public Vector3 Move(Vector3 from, Vector3 delta, float floorY = -0.5f)
        {
            Put(from);
            int n = Mathf.CeilToInt(delta.magnitude / 0.05f);
            for (int i = 0; i < n; i++) cc.Move(delta / n + Vector3.down * 0.06f);
            for (int i = 0; i < 60 && !cc.isGrounded && cc.transform.position.y > floorY; i++) cc.Move(Vector3.down * 0.15f);
            return cc.transform.position;
        }
        public void Dispose() => UnityEngine.Object.DestroyImmediate(cc.gameObject);
    }

    // Flood fill of every place the capsule can walk to. Moves ending below minY are recorded as falls and not expanded.
    static List<Vector3> Flood(Walker w, Vector3 start, float minY, List<(Vector3 from, Vector3 to)> falls, int limit = 400000)
    {
        const float Cell = 0.25f;
        (int, int, int) Key(Vector3 p) => (Mathf.RoundToInt(p.x / Cell), Mathf.RoundToInt(p.y / 0.5f), Mathf.RoundToInt(p.z / Cell));
        var dirs = Enumerable.Range(0, 8).Select(i => Quaternion.Euler(0, i * 45, 0) * Vector3.forward * 0.3f).ToArray();
        start = w.Move(start + Vector3.up * 0.1f, Vector3.zero);
        var seen = new HashSet<(int, int, int)> { Key(start) };
        var list = new List<Vector3> { start };
        for (int head = 0; head < list.Count && list.Count < limit; head++)
            foreach (var d in dirs)
            {
                var r = w.Move(list[head], d);
                if (r.y < minY) { falls.Add((list[head], r)); continue; }
                if (seen.Add(Key(r))) list.Add(r);
            }
        return list;
    }

    static bool Reaches(List<Vector3> area, Vector3 p, float radius = 0.4f) =>
        area.Any(a => new Vector2(a.x - p.x, a.z - p.z).magnitude < radius && Mathf.Abs(a.y - p.y) < 0.45f);

    static bool CapsuleFree(Vector3 feet) => !Physics.CheckCapsule(feet + Vector3.up * 0.45f, feet + Vector3.up * 1.3f, 0.39f);

    // ---------------------------------------------------------------- island
    static void Island()
    {
        var go = Open("BaseIsland.prefab");
        Contract(go, new[] { PointId.PlayerSpawn, PointId.VossSpot, PointId.TerminalShop, PointId.TerminalUpgrade, PointId.TerminalMap, PointId.TerminalSell,
            PointId.BoardFerry, PointId.FerrySpawn, PointId.IslandView, PointId.FerryDepartTarget });
        Placement(go, "Base_Pulau");
        var ferry = go.GetComponent<WorldRoot>().ferry;
        Vector3 P(PointId id) => WorldPoint.Find(go, id).transform.position;
        Check(WorldPoint.Find(go, PointId.FerrySpawn).transform.IsChildOf(ferry) && !GameObjectUtility.AreStaticEditorFlagsSet(ferry.gameObject, StaticEditorFlags.BatchingStatic),
            "island ferry holds FerrySpawn and is movable (not static)");
        var data = M.Load("Base_Pulau");
        float Off(PointId id, float[] p) { var d = P(id) - M.U(p); d.y = 0; return d.magnitude; }
        foreach (var t in new[] { (PointId.TerminalShop, "terminal_Shop"), (PointId.TerminalUpgrade, "terminal_Upgrade"), (PointId.TerminalMap, "terminal_Peta"), (PointId.TerminalSell, "terminal_Jual") })
        {
            var spot = data.terminals.First(s => s.id == t.Item2);
            var tf = WorldPoint.Find(go, t.Item1).transform; var to = M.U(spot.pos) - tf.position; to.y = 0;
            Check(Mathf.Abs(Off(t.Item1, spot.pos) - 1.05f) < 0.02f && Vector3.Angle(tf.forward, to) < 1f, $"{t.Item1} 1.05 m in front of {t.Item2}, looking at it");
        }
        Check(Off(PointId.PlayerSpawn, data.spawns.First(s => s.id == "spawn_player").pos) < 0.01f && Off(PointId.VossSpot, data.spawns.First(s => s.id == "spawn_voss").pos) < 0.01f,
            "PlayerSpawn and VossSpot match the JSON");
        Check(Off(PointId.BoardFerry, data.spawns.First(s => s.id == "trigger_naik_feri").pos) < 1.4f, "BoardFerry within 1.35 m (pier end of the gangplank) of trigger_naik_feri");
        foreach (var id in new[] { PointId.PlayerSpawn, PointId.VossSpot, PointId.TerminalShop, PointId.TerminalUpgrade, PointId.TerminalMap, PointId.TerminalSell, PointId.BoardFerry, PointId.FerrySpawn })
            Check(CapsuleFree(P(id) + Vector3.up * 0.04f), $"player capsule fits at {id} {P(id):F2}");

        using (var w = new Walker())
        {
            var falls = new List<(Vector3, Vector3)>();
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var area = Flood(w, P(PointId.PlayerSpawn), 0.45f, falls);
            Log($"island walk: {area.Count} positions in {watch.Elapsed.TotalSeconds:F0} s, x {area.Min(a => a.x):F1}..{area.Max(a => a.x):F1}, y {area.Min(a => a.y):F2}..{area.Max(a => a.y):F2}, z {area.Min(a => a.z):F1}..{area.Max(a => a.z):F1}");
            foreach (var id in new[] { PointId.TerminalShop, PointId.TerminalUpgrade, PointId.TerminalMap, PointId.TerminalSell, PointId.BoardFerry, PointId.FerrySpawn, PointId.VossSpot })
                Check(Reaches(area, P(id)), $"walk PlayerSpawn -> {id}");
            Check(area.Count < 400000, "island flood fill finished");
            Check(falls.Count == 0, $"cannot walk into the sea or below walk level: {falls.Count} escapes " + string.Join(" ", falls.Take(6).Select(f => f.Item1.ToString("F2") + ">" + f.Item2.ToString("F2"))));
            // largest sudden drop between neighbouring walk positions = walking off a cliff
            var deck = area.Count(a => { var l = ferry.InverseTransformPoint(a); return Mathf.Abs(l.x) < 3f && Mathf.Abs(l.z) < 7.5f; });
            Check(deck > 200, $"ferry deck walkable from the pier: {deck} positions on deck");
            // straight walk over the gangplank
            var from = P(PointId.BoardFerry); var end = w.Move(from, new Vector3(0f, 0f, -2.2f));
            Check(Mathf.Abs(ferry.InverseTransformPoint(end).x) < 2.9f && end.y > 0.7f, $"straight walk BoardFerry -> deck ends {end:F2}");
            w.cc.skinWidth = 0.08f;
            var f2 = new List<(Vector3, Vector3)>();
            var a2 = Flood(w, P(PointId.PlayerSpawn), 0.45f, f2);
            Check(f2.Count == 0 && new[] { PointId.TerminalShop, PointId.TerminalUpgrade, PointId.TerminalMap, PointId.TerminalSell, PointId.BoardFerry, PointId.FerrySpawn }
                .All(i => Reaches(a2, P(i), 0.5f)), $"same result with skin width 0.08 ({a2.Count} positions, {f2.Count} escapes)");
        }
        var target = P(PointId.FerryDepartTarget);
        var dir = target - ferry.position; dir.y = 0;
        var hits = Physics.BoxCastAll(ferry.position + dir.normalized * 8f + Vector3.up * 0.3f, new Vector3(3.2f, 1.2f, 0.5f), dir.normalized,
            Quaternion.LookRotation(dir), dir.magnitude - 8f).Where(h => !h.transform.IsChildOf(ferry) && h.collider.name != "InvisibleWalls").ToArray();
        Check(hits.Length == 0 && Vector3.Angle(ferry.forward, dir) < 2f, $"ferry can sail straight (bow first) to FerryDepartTarget over {dir.magnitude:F0} m {string.Join(",", hits.Select(h => h.collider.name).Distinct().Take(5))}");
        var view = WorldPoint.Find(go, PointId.IslandView).transform;
        bool Solid(Collider c) => c.name != "InvisibleWalls";    // the fence is invisible to the opening shot
        Check(!Physics.OverlapSphere(view.position, 0.3f).Any(Solid) && !Physics.RaycastAll(view.position, view.forward, 4f).Any(h => Solid(h.collider)),
            $"IslandView camera pose is clear ({view.position:F1})");
    }

    // ---------------------------------------------------------------- dive site
    static void Dive()
    {
        var go = Open("DiveSite.prefab");
        var world = go.GetComponent<WorldRoot>();
        Contract(go, new[] { PointId.FerrySpawn, PointId.CargoArea, PointId.GearRack, PointId.RefillRack, PointId.Helm, PointId.DivePoint, PointId.LadderBottom,
            PointId.LadderTop, PointId.JunkSpawn, PointId.PipeSpawn, PointId.EnemySpawn, PointId.FragmentSpawn, PointId.TankSpawn });
        Placement(go, "Map1_TelukPlastik");
        Vector3 P(PointId id) => WorldPoint.Find(go, id).transform.position;
        var deckIds = new[] { PointId.FerrySpawn, PointId.CargoArea, PointId.GearRack, PointId.RefillRack, PointId.Helm, PointId.DivePoint, PointId.LadderTop };
        Check(deckIds.Concat(new[] { PointId.LadderBottom }).All(i => WorldPoint.Find(go, i).transform.IsChildOf(world.ferry)), "ferry points are children of WorldRoot.ferry");
        foreach (var id in deckIds.Concat(new[] { PointId.LadderBottom })) Check(CapsuleFree(P(id) + Vector3.up * 0.04f), $"player capsule fits at {id} {P(id):F2}");
        Check(P(PointId.LadderBottom).y < -1f && world.waterY == 0f, "LadderBottom is in the water");

        var air = Physics.RaycastAll(new Vector3(20f, 5f, 20f), Vector3.down, 6f);
        Check(air.Length == 0, "no collider on the water surface");

        using (var w = new Walker())
        {
            var falls = new List<(Vector3 from, Vector3 to)>();
            var area = Flood(w, P(PointId.FerrySpawn), 0.45f, falls, 40000);
            Log($"ferry deck walk: {area.Count} positions, x {area.Min(a => a.x):F2}..{area.Max(a => a.x):F2}, z {area.Min(a => a.z):F2}..{area.Max(a => a.z):F2}, y {area.Min(a => a.y):F2}..{area.Max(a => a.y):F2}");
            foreach (var id in deckIds.Skip(1)) Check(Reaches(area, P(id), 0.45f), $"walk FerrySpawn -> {id}");
            bool InGap(Vector3 p) => p.x > 2f && p.z > -2.3f && p.z < -0.5f;
            var outside = falls.Where(f => !InGap(f.from)).ToList();
            Check(falls.Count > 0 && outside.Count == 0, $"the deck is closed except the dive gap: {falls.Count} ways off, {outside.Count} elsewhere " + string.Join(" ", outside.Take(5).Select(f => f.from.ToString("F2") + ">" + f.to.ToString("F2"))));
            Check(area.All(a => a.y < 1.35f && (Mathf.Abs(a.x) < 3f || InGap(a)) && Mathf.Abs(a.z) < 7.5f), "walking never leaves the deck outside the gap or climbs the rails");
            // the hull narrows to 0.6 m at the front corners of the cabin, so the bow itself is closed by the model
            Check(area.Any(a => a.x > 2f && a.z > 4f) && area.Any(a => a.x < -2f && a.z > 4f), "both side passages next to the cabin are walkable (GDD 18.1)");
            using (var wide = new Walker())     // same walk with Unity's default skin width
            {
                wide.cc.skinWidth = 0.08f;
                var f2 = new List<(Vector3 from, Vector3 to)>();
                var a2 = Flood(wide, P(PointId.FerrySpawn), 0.45f, f2, 40000);
                var lost = deckIds.Skip(1).Where(i => !Reaches(a2, P(i), 0.5f)).ToList(); var off = f2.Where(f => !InGap(f.from)).ToList();
                Check(lost.Count == 0 && f2.Count > 0 && off.Count == 0 && a2.All(a => a.y < 1.45f),
                    $"same result with skin width 0.08: {a2.Count} positions, highest {a2.Max(a => a.y):F2}, unreached [{string.Join(",", lost)}], {off.Count} ways off outside the gap "
                    + string.Join(" ", off.Take(4).Select(f => f.from.ToString("F2") + ">" + f.to.ToString("F2"))));
            }
            var end = w.Move(P(PointId.DivePoint), WorldPoint.Find(go, PointId.DivePoint).transform.forward * 1.5f, -2f);
            Check(end.y < -0.5f, $"step off at DivePoint falls into the water (ends {end:F2})");
        }

        var floor = go.GetComponentsInChildren<MeshCollider>().Where(c => c.name.StartsWith("dasar_")).ToArray();
        Check(floor.Length == 16, "16 seabed tiles with colliders");
        float Sand(Vector3 p)
        {
            float y = float.MinValue;
            foreach (var c in floor) if (c.Raycast(new Ray(new Vector3(p.x, 1f, p.z), Vector3.down), out var h, 30f)) y = Mathf.Max(y, h.point.y);
            return y;
        }
        // inside = most rays from the point first meet the back of a face
        bool Inside(Vector3 p)
        {
            Physics.queriesHitBackfaces = true;
            int back = 0, total = 0;
            for (int i = 0; i < 26; i++)
            {
                var d = Quaternion.Euler((i % 5) * 36f - 72f, i * 137.5f, 0f) * Vector3.forward; total++;
                if (Physics.Raycast(p, d, out var h, 100f) && h.collider is MeshCollider m && h.triangleIndex >= 0)
                {
                    var v = m.sharedMesh.vertices; var t = m.sharedMesh.triangles; int k = h.triangleIndex * 3;
                    var n = Vector3.Cross(m.transform.TransformPoint(v[t[k + 1]]) - m.transform.TransformPoint(v[t[k]]), m.transform.TransformPoint(v[t[k + 2]]) - m.transform.TransformPoint(v[t[k]]));
                    if (Vector3.Dot(n, d) > 0f) back++;
                }
            }
            Physics.queriesHitBackfaces = false;
            return back > total * 0.6f;
        }

        // swimmable space reachable from the ladder: 3D flood on a 0.8 m grid
        const float G = 0.8f; const float R = 0.35f;
        Vector3Int Cell(Vector3 p) => Vector3Int.RoundToInt(p / G);
        var start = Cell(P(PointId.LadderBottom) + Vector3.down * 0.6f);
        var swim = new HashSet<Vector3Int> { start };
        var q = new Queue<Vector3Int>(); q.Enqueue(start);
        var six = new[] { Vector3Int.right, Vector3Int.left, Vector3Int.up, Vector3Int.down, new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1) };
        bool leaked = false;
        while (q.Count > 0)
        {
            var c = q.Dequeue();
            foreach (var d in six)
            {
                var n = c + d; var p = (Vector3)n * G;
                if (p.y > 0.1f || p.y < world.seabedY - 1f || swim.Contains(n)) continue;
                if (Mathf.Abs(p.x) > 41f || Mathf.Abs(p.z) > 41f) { leaked = true; continue; }
                if (Physics.SphereCast((Vector3)c * G, R, d, out _, G) || Physics.CheckSphere(p, R) || p.y < Sand(p)) continue;
                swim.Add(n); q.Enqueue(n);
            }
        }
        float maxX = swim.Max(c => Mathf.Abs(c.x * G)), maxZ = swim.Max(c => Mathf.Abs(c.z * G));
        Check(!leaked && maxX <= world.halfExtent.x + 0.3f && maxZ <= world.halfExtent.y + 0.3f, $"swimming stays inside the walls: reaches |x| {maxX:F1}, |z| {maxZ:F1} ({swim.Count} cells)");
        int open = 0;
        foreach (var y in new[] { -9f, -5f, -0.5f, 3f })
            for (int a = 0; a < 360; a += 2)
                if (!Physics.RaycastAll(new Vector3(0f, y, -20f), Quaternion.Euler(0, a, 0) * Vector3.forward, 90f).Any(h => h.collider.name == "InvisibleWalls")) open++;
        Check(open == 0, $"boundary walls closed at all heights ({open} open rays)");

        var data = M.Load("Map1_TelukPlastik");
        var spawnIds = new[] { PointId.JunkSpawn, PointId.PipeSpawn, PointId.EnemySpawn, PointId.FragmentSpawn, PointId.TankSpawn };
        var problems = new List<string>(); float lo = 99f, hi = -99f; int total2 = 0;
        foreach (var id in spawnIds)
            foreach (var wp in WorldPoint.All(go, id))
            {
                var p = wp.transform.position; total2++;
                float above = p.y - Sand(p);
                if (Mathf.Abs(p.x) > world.halfExtent.x - 0.5f || Mathf.Abs(p.z) > world.halfExtent.y - 0.5f) problems.Add(wp.name + " outside");
                if (above < 0.05f || p.y > -0.5f) problems.Add($"{wp.name} depth: {above:F2} above sand");
                if (Physics.CheckSphere(p, 0.08f) || Inside(p)) problems.Add(wp.name + " buried");
                if (!swim.Any(c => ((Vector3)c * G - p).magnitude < 1.5f && !Physics.Linecast((Vector3)c * G, p))) problems.Add(wp.name + " unreachable");
                if (wp.zone != "near" && wp.zone != "far") problems.Add(wp.name + " zone");
                if (id == PointId.JunkSpawn) { lo = Mathf.Min(lo, above); hi = Mathf.Max(hi, above); }
            }
        Check(problems.Count == 0, $"{total2} spawn points inside the walls, above the sand, not buried, reachable by swimming {string.Join("; ", problems.Take(10))}");
        Log($"junk spawn height above the sand (rocks and landmarks included): {lo:F2}..{hi:F2} m");
        var junk = data.spawns.Where(s => s.type == "junk").ToArray(); var pts = WorldPoint.All(go, PointId.JunkSpawn);
        Check(junk.Length == pts.Length && junk.Select((s, i) => (pts[i].transform.position - M.U(s.pos)).magnitude < 0.005f && pts[i].zone == s.zone).All(v => v),
            $"{pts.Length} JunkSpawn match the JSON ({pts.Count(p => p.zone == "near")} near, {pts.Count(p => p.zone == "far")} far)");
        var frag = P(PointId.FragmentSpawn);
        Check((frag - M.U(data.spawns.Single(s => s.type == "fragment").pos)).magnitude < 0.005f && WorldPoint.Find(go, PointId.FragmentSpawn).zone == "far", "FragmentSpawn matches the JSON, far zone");
        var tanks = WorldPoint.All(go, PointId.TankSpawn);
        Check(tanks.Length <= 2 && tanks.All(t => data.spawns.Any(s => s.type == "tabung" && (t.transform.position - M.U(s.pos)).magnitude < 0.005f)), $"{tanks.Length} TankSpawn from the JSON");
        var enemy = P(PointId.EnemySpawn); float flat = new Vector2(enemy.x, enemy.z).magnitude;
        Check(flat >= 8f && flat <= 15f && enemy.magnitude >= 8f && enemy.magnitude <= 15f && !Physics.CheckSphere(enemy, 1f), $"EnemySpawn {flat:F1} m flat / {enemy.magnitude:F1} m from the ferry, 1 m clear");
        var pipe = P(PointId.PipeSpawn);
        Check((pipe - enemy).magnitude < 6f && pipe.y - Sand(pipe) < 0.6f, $"PipeSpawn {(pipe - enemy).magnitude:F1} m from EnemySpawn, on the sand");
        int seen = 0;
        for (int a = 0; a < 360; a += 15)
        {
            var eye = frag + Quaternion.Euler(0, a, 0) * Vector3.forward * 12f; eye.y = frag.y + 2.5f;
            if (!Physics.Linecast(eye, frag + Vector3.up * 0.15f)) seen++;
        }
        Check(seen >= 12, $"fragment in line of sight from {seen} of 24 viewpoints at 12 m");
        Check(Mathf.Abs(world.water.fogEnd - 28f) < 4f && ColorUtility.ToHtmlStringRGB(world.water.fogColor) == "1F5C66", "underwater fog #1F5C66, about 25 m");
    }
}
