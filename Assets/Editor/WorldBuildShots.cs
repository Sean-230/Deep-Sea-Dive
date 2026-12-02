using System.IO;
using System.Linq;
using DeepSeaDive.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using M = WorldBuildMap;

// Screenshots for the visual check, several with the same cameras as the Blender previews in Map Scene.
public static class WorldBuildShots
{
    static Camera cam;
    static WorldRoot world;
    static string dir;

    public static void Run(string outDir)
    {
        dir = outDir; Directory.CreateDirectory(dir); File.Delete(Path.Combine(dir, "frame_times.txt"));
        Island(); Dive();
    }

    static GameObject Open(string prefab)
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var go = WorldBuildVerify.Instance(prefab);
        world = go.GetComponent<WorldRoot>();
        cam = new GameObject("cam").AddComponent<Camera>(); cam.tag = "MainCamera";
        cam.clearFlags = CameraClearFlags.SolidColor; cam.nearClipPlane = 0.03f; cam.farClipPlane = 700f;
        Physics.SyncTransforms();
        return go;
    }

    // what the gameplay code does with an Atmosphere
    static void Apply(Atmosphere a, bool fog)
    {
        RenderSettings.fog = fog; RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = a.fogColor; RenderSettings.fogStartDistance = a.fogStart; RenderSettings.fogEndDistance = a.fogEnd;
        RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = a.ambient;
        cam.backgroundColor = a.background;
        world.sun.color = a.sunColor; world.sun.intensity = a.sunIntensity; world.sun.transform.rotation = Quaternion.Euler(a.sunEuler);
        RenderSettings.sun = world.sun;
    }

    static void Shot(string file, Vector3 eye, Vector3 look, float vfov = 60f, bool fog = true, int w = 1600, int h = 900)
    {
        Apply(eye.y < world.waterY ? world.water : world.air, fog);
        cam.orthographic = false; cam.fieldOfView = vfov;
        cam.transform.position = eye; cam.transform.rotation = Quaternion.LookRotation(look - eye);
        Render(file, w, h);
    }

    // Blender camera: position, target, focal length on a 36 mm wide sensor
    static void Blender(string file, Vector3 eye, Vector3 look, float lens, int w, int h, bool fog) =>
        Shot(file, eye, look, 2f * Mathf.Atan(18f / lens * h / w) * Mathf.Rad2Deg, fog, w, h);

    // top view with Blender +Y up and +X right, centred on Blender (0, y)
    static void Top(string file, float y, float width, int w, int h, Atmosphere a)
    {
        Apply(a, false);
        cam.orthographic = true; cam.orthographicSize = width * h / w * 0.5f;
        cam.transform.position = M.U(0f, y, 60f); cam.transform.rotation = Quaternion.Euler(90f, 180f, 0f);
        Render(file, w, h);
    }

    static void Render(string file, int w, int h)
    {
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
        var request = new RenderPipeline.StandardRequest { destination = rt };
        for (int i = 0; i < 2; i++) RenderPipeline.SubmitRenderRequest(cam, request);
        var old = RenderTexture.active; RenderTexture.active = rt;
        var t = new Texture2D(w, h, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, w, h), 0, 0); t.Apply();
        RenderTexture.active = old;
        File.WriteAllBytes(Path.Combine(dir, file + ".png"), t.EncodeToPNG());
        Object.DestroyImmediate(rt); Object.DestroyImmediate(t);
    }

    // rough cost of one 1080p frame in the editor (camera render only, no gameplay or UI)
    static void Time1080(string label, Vector3 eye, Vector3 look)
    {
        Apply(eye.y < world.waterY ? world.water : world.air, true);
        cam.orthographic = false; cam.fieldOfView = 62f; cam.transform.position = eye; cam.transform.rotation = Quaternion.LookRotation(look - eye);
        var rt = new RenderTexture(1920, 1080, 24);
        var t = new Texture2D(1, 1);
        void Frame() => RenderPipeline.SubmitRenderRequest(cam, new RenderPipeline.StandardRequest { destination = rt });
        void Flush() { RenderTexture.active = rt; t.ReadPixels(new Rect(0, 0, 1, 1), 0, 0); RenderTexture.active = null; }   // waits for the GPU
        for (int i = 0; i < 10; i++) Frame(); Flush();
        var watch = System.Diagnostics.Stopwatch.StartNew();
        for (int i = 0; i < 120; i++) Frame(); Flush();
        Debug.Log($"WORLD frame time {label}: {watch.Elapsed.TotalMilliseconds / 120:F1} ms at 1920x1080 in the editor");
        File.AppendAllText(Path.Combine(dir, "frame_times.txt"), $"{label}: {watch.Elapsed.TotalMilliseconds / 120:F1} ms\n");
        Object.DestroyImmediate(rt); Object.DestroyImmediate(t);
    }

    static void Island()
    {
        var go = Open("BaseIsland.prefab");
        Shot("warmup", new Vector3(0, 5, 0), new Vector3(10, 2, 10));
        Top("island_top", 2f, 134f, 1500, 1300, world.air);
        Blender("island_aerial_compare", M.U(66, -68, 52), M.U(-4, -2, 0), 34f, 1600, 1000, false);
        Blender("island_aerial_game", M.U(66, -68, 52), M.U(-4, -2, 0), 34f, 1600, 1000, true);
        var spawn = WorldPoint.Find(go, PointId.PlayerSpawn).transform;
        var eye = spawn.position + Vector3.up * 1.6f;
        Shot("island_spawn", eye, eye + spawn.forward);
        Blender("island_spawn_compare", M.U(-16.1f, -1.8f, 2.6f), M.U(8f, -1.5f, 1.6f), 20f, 1200, 750, true);
        Blender("island_dermaga_compare", M.U(5f, -16f, 3.4f), M.U(-12f, 4f, 2f), 24f, 1200, 750, true);
        Blender("island_toko_compare", M.U(-6.5f, 7.5f, 2.5f), M.U(-9.5f, 17f, 1.9f), 22f, 1200, 750, true);
        foreach (var id in new[] { PointId.TerminalShop, PointId.TerminalUpgrade, PointId.TerminalMap, PointId.TerminalSell, PointId.BoardFerry, PointId.VossSpot })
        {
            var p = WorldPoint.Find(go, id).transform;
            var e = p.position + Vector3.up * 1.6f - p.forward * (id == PointId.VossSpot ? -3.5f : 0.5f);
            Shot("island_" + id, e, e + (id == PointId.VossSpot ? -p.forward : p.forward) + Vector3.down * 0.25f);
        }
        var view = WorldPoint.Find(go, PointId.IslandView).transform;
        Shot("island_view", view.position, view.position + view.forward);
        var deck = WorldPoint.Find(go, PointId.FerrySpawn).transform;
        Shot("island_ferry_deck", deck.position + Vector3.up * 1.6f, deck.position + Vector3.up * 1.2f - deck.right * 4f + deck.forward * 1f, 70f);
        Shot("island_departure", M.U(3f, -14f, 4.5f), M.U(18f, 0f, 1f), 55f);
        Time1080("island aerial (everything in view)", M.U(66, -68, 52), M.U(-4, -2, 0));
    }

    static void Dive()
    {
        var go = Open("DiveSite.prefab");
        Shot("warmup", new Vector3(0, -5, 0), new Vector3(10, -8, 10));
        var floor = go.GetComponentsInChildren<MeshCollider>().Where(c => c.name.StartsWith("dasar_")).ToArray();
        float Ground(float x, float y)
        {
            foreach (var c in floor) if (c.Raycast(new Ray(M.U(x, y, 1f), Vector3.down), out var h, 30f)) return h.point.y;
            return -12f;
        }
        var water = go.transform.Find("WaterSurface").gameObject;
        water.SetActive(false);
        var bright = world.water; bright.ambient = new Color(0.62f, 0.66f, 0.66f);
        Top("dive_top", 0f, 90f, 1400, 1400, bright);
        water.SetActive(true);
        Time1080("dive site, looking across the map from 6 m down", new Vector3(30f, -6f, -30f), new Vector3(-20f, -10f, 20f));
        Vector3 Eye(float x, float y) => M.U(x, y, Ground(x, y) + 2.6f);
        Blender("dive_cam1_clumps", M.U(-4f, 4f, -6f), M.U(-14f, 13.5f, -10.6f), 20f, 1280, 720, true);
        Blender("dive_cam2_mountain", Eye(-12f, 10f), M.U(-23.5f, 22.5f, -8.3f), 22f, 1280, 720, true);
        Blender("dive_cam3_wreck", Eye(21.5f, 19.5f), M.U(27.4f, 16.4f, -11.4f), 27f, 1280, 720, true);
        Blender("dive_cam4_weeds", Eye(7.5f, -20f), M.U(1f, -31f, -10.6f), 22f, 1280, 720, true);
        var spawn = WorldPoint.Find(go, PointId.FerrySpawn).transform;
        var eye = spawn.position + Vector3.up * 1.6f;
        Shot("dive_ferry_spawn", eye, eye + spawn.forward + Vector3.down * 0.15f, 65f);
        Shot("dive_ferry_cargo", eye, eye - spawn.forward + Vector3.down * 0.3f, 65f);
        var gear = WorldPoint.Find(go, PointId.GearRack).transform; var refill = WorldPoint.Find(go, PointId.RefillRack).transform;
        Shot("dive_gear_rack", gear.position + Vector3.up * 1.6f - gear.forward * 0.4f, gear.position + gear.forward * 0.8f + Vector3.up * 0.7f, 75f);
        Shot("dive_refill_rack", refill.position + Vector3.up * 1.6f - refill.forward * 0.4f, refill.position + refill.forward * 0.8f + Vector3.up * 0.7f, 75f);
        var dive = WorldPoint.Find(go, PointId.DivePoint).transform;
        Shot("dive_point", dive.position + Vector3.up * 1.6f - dive.forward * 1.2f, dive.position + dive.forward * 1.2f, 65f);
        Shot("dive_ferry_outside", new Vector3(14f, 5f, -13f), new Vector3(0f, 1f, 0f), 50f);
        Shot("dive_under_ferry", new Vector3(8f, -6f, -9f), new Vector3(0f, -1f, 0f), 62f);
        var ladder = WorldPoint.Find(go, PointId.LadderBottom).transform;
        Shot("dive_ladder", ladder.position + new Vector3(2.6f, 0.4f, -1.2f), ladder.position + new Vector3(-0.6f, 0.9f, 0f), 62f);
        Shot("dive_look_up", new Vector3(6f, -8f, 4f), new Vector3(2f, 0f, 0f), 70f);
        Shot("dive_descent", new Vector3(4.5f, -2.5f, -1.4f), new Vector3(14f, -10f, 6f), 62f);
        var frag = WorldPoint.Find(go, PointId.FragmentSpawn).transform.position;
        var item = WorldBuildVerify.Instance("Items/map_ocean_fragment.prefab"); item.transform.position = frag;
        var from = frag * ((new Vector2(frag.x, frag.z).magnitude - 13f) / new Vector2(frag.x, frag.z).magnitude); from.y = frag.y + 2.2f;
        Shot("dive_fragment_far", from, frag, 62f);
        Shot("dive_fragment_near", frag + (from - frag).normalized * 2.2f, frag, 62f);
        var enemy = WorldPoint.Find(go, PointId.EnemySpawn).transform.position;
        var fish = WorldBuildVerify.Instance("Creatures/enemy_ikan_buntal.prefab"); fish.transform.position = enemy;
        fish.transform.rotation = Quaternion.LookRotation(new Vector3(-enemy.x, 0f, -enemy.z));
        var swarm = Enumerable.Range(0, 6).Select(i => { var f = WorldBuildVerify.Instance("Creatures/enemy_ikan_mutan.prefab");
            var d = Quaternion.Euler(-10 + i * 7, -35 + i * 14, 0) * fish.transform.forward; f.transform.position = enemy + fish.transform.forward * 0.4f + d * 1.2f + Vector3.up * 0.4f;
            f.transform.rotation = Quaternion.LookRotation(-d + fish.transform.right * 0.5f); return f; }).ToArray();
        var pipe = WorldBuildVerify.Instance("Items/junk_pipa_besi.prefab"); pipe.transform.position = WorldPoint.Find(go, PointId.PipeSpawn).transform.position;
        Shot("dive_enemy", enemy + fish.transform.forward * 3.2f + fish.transform.right * 0.8f + Vector3.up * 0.8f, enemy + Vector3.down * 0.3f, 55f);
        foreach (var f in swarm) Object.DestroyImmediate(f);

        // item line-up on the sand
        var ids = WorldBuild.ItemIds.ToArray();
        for (int i = 0; i < ids.Length; i++)
        {
            var it = WorldBuildVerify.Instance("Items/" + ids[i] + ".prefab");
            var p = M.U(-3.6f + (i % 8) * 1.05f, -7f - (i / 8) * 1.3f, 0f); p.y = Ground(-p.x, -p.z) + 0.65f; it.transform.position = p;
        }
        Shot("dive_items", M.U(0f, -2.6f, Ground(0f, -3f) + 2.9f), M.U(0f, -8f, Ground(0f, -8f) + 0.2f), 55f);

        // hands as the camera child of the contract
        var clips = WorldBuild.Clips("player_tangan");
        foreach (var (name, at, under) in new[] { ("idle", 0f, true), ("renang", 0.4f, true), ("lihat_radar", 1f, true), ("radar_tahan", 0.2f, true), ("idle", 0f, false) })
        {
            // a fresh instance per pose: edit mode does not re-skin a mesh twice in one editor frame
            var hands = WorldBuildVerify.Instance("PlayerHands.prefab");
            Vector3 e = under ? new Vector3(6f, -9.5f, -6f) : spawn.position + Vector3.up * 1.6f;
            cam.transform.position = e; cam.transform.rotation = Quaternion.LookRotation(under ? new Vector3(1f, -0.12f, 1f) : spawn.forward);
            hands.transform.SetParent(cam.transform, false);
            hands.transform.localPosition = new Vector3(0f, -0.125f, 0.436f); hands.transform.localRotation = Quaternion.Euler(-6f, 0f, 0f);
            var c = clips.First(x => x.name == name); c.SampleAnimation(hands, c.length * Mathf.Min(at, 0.999f));
            Apply(under ? world.water : world.air, true); cam.orthographic = false; cam.fieldOfView = 62f;
            Render("hands_" + name + (under ? "" : "_deck"), 1600, 900);
            Object.DestroyImmediate(hands);
        }
    }
}
