using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// Milestone M0 (GDD 23): import one junk, the hands and one enemy, build prefabs and a test scene, and check them.
public static class M0Setup
{
    const string Models = "Assets/Art/Models/", Textures = "Assets/Art/Textures/", Mats = "Assets/Art/Materials/";
    static readonly List<string> report = new List<string>();
    static int failed;
    static void Log(string s) { report.Add(s); Debug.Log("M0: " + s); }
    static void Check(bool ok, string s) { if (!ok) failed++; Log((ok ? "LOLOS " : "GAGAL ") + s); }

    class Asset { public string name, texture; public string[] loops; public float size; }

    [MenuItem("Deep Sea Dive/M0 Import Test")]
    public static void Run()
    {
        report.Clear(); failed = 0;
        ShaderUtil.allowAsyncCompilation = false;   // screenshots must not use placeholder shaders
        var assets = new[] {
            new Asset { name = "junk_kaleng", texture = "palet_utama", loops = null, size = 0.12f },
            new Asset { name = "player_tangan", texture = "player_tangan", loops = new[] { "idle", "renang", "bawa_2tangan", "scooter", "radar_tahan" }, size = 0f },
            new Asset { name = "enemy_ikan_buntal", texture = "enemy_ikan_buntal", loops = new[] { "renang", "pingsan" }, size = 0.8f } };
        AssetDatabase.Refresh();
        foreach (var a in assets) Import(a);
        BuildScene(assets);
        Log(failed == 0 ? "SEMUA LOLOS" : failed + " pemeriksaan gagal");
        var outDir = Environment.GetEnvironmentVariable("M0_OUT");
        if (!string.IsNullOrEmpty(outDir)) File.WriteAllLines(Path.Combine(outDir, "m0_report.txt"), report);
    }

    static void Import(Asset a)
    {
        var texPath = Textures + a.texture + ".png";
        var ti = (TextureImporter)AssetImporter.GetAtPath(texPath);
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        if (a.texture == "palet_utama") { ti.filterMode = FilterMode.Point; ti.mipmapEnabled = false; ti.wrapMode = TextureWrapMode.Clamp; }
        ti.SaveAndReimport();
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);

        var path = Models + a.name + ".fbx";
        var mi = (ModelImporter)AssetImporter.GetAtPath(path);
        mi.globalScale = 1f; mi.useFileScale = true; mi.importCameras = false; mi.importLights = false;
        mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        mi.animationType = a.loops == null ? ModelImporterAnimationType.None : ModelImporterAnimationType.Generic;
        mi.importAnimation = a.loops != null;
        mi.SaveAndReimport();

        // one URP material per source material, remapped on the importer
        var names = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>().Select(m => m.name)
            .Concat(mi.GetExternalObjectMap().Keys.Where(k => k.type == typeof(Material)).Select(k => k.name)).Distinct().ToList();
        foreach (var n in names)
        {
            var matPath = Mats + n + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, matPath); }
            // the wrist radar on the hands uses the shared palette, not the hand texture
            var map = n.StartsWith("mat_player_radar") ? AssetDatabase.LoadAssetAtPath<Texture2D>(Textures + "palet_utama.png") : tex;
            mat.SetTexture("_BaseMap", map); mat.SetColor("_BaseColor", Color.white); mat.SetFloat("_Smoothness", 0.3f); mat.SetFloat("_Metallic", 0f);
            if (n.EndsWith("_nyala")) { mat.EnableKeyword("_EMISSION"); mat.SetTexture("_EmissionMap", map); mat.SetColor("_EmissionColor", Color.white * 1.5f); mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; }
            EditorUtility.SetDirty(mat);
            mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), n), mat);
        }
        if (a.loops != null)
        {
            var clips = mi.defaultClipAnimations;
            foreach (var c in clips)
            {
                c.name = c.takeName.Split('|').Last();
                c.loopTime = a.loops.Contains(c.name);
            }
            mi.clipAnimations = clips;
        }
        AssetDatabase.SaveAssets();
        mi.SaveAndReimport();

        var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path));
        PrefabUtility.SaveAsPrefabAsset(go, "Assets/Prefabs/" + a.name + ".prefab");
        UnityEngine.Object.DestroyImmediate(go);
        Log(a.name + ": material " + string.Join(", ", names));
    }

    static Bounds MeshBounds(GameObject go)       // world-space bounds of the actual vertices
    {
        var pts = new List<Vector3>();
        foreach (var s in go.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            var m = new Mesh(); s.BakeMesh(m, true);
            pts.AddRange(m.vertices.Select(v => s.transform.TransformPoint(v)));
        }
        foreach (var f in go.GetComponentsInChildren<MeshFilter>()) pts.AddRange(f.sharedMesh.vertices.Select(v => f.transform.TransformPoint(v)));
        var b = new Bounds(pts[0], Vector3.zero); foreach (var p in pts) b.Encapsulate(p); return b;
    }

    // all skinned meshes: the hands also carry the radar, and many clips only move the right hand
    static Vector3[] Pose(GameObject go) => go.GetComponentsInChildren<SkinnedMeshRenderer>().SelectMany(s =>
    {
        var m = new Mesh(); s.BakeMesh(m, true);
        return m.vertices.Select(v => s.transform.TransformPoint(v));
    }).ToArray();

    static void BuildScene(Asset[] assets)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(0.45f, 0.5f, 0.55f);
        var sun = new GameObject("Directional Light").AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 1.2f;
        sun.transform.rotation = Quaternion.Euler(45f, 150f, 0f);
        var cam = new GameObject("Main Camera").AddComponent<Camera>(); cam.tag = "MainCamera";
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.12f, 0.36f, 0.40f); cam.nearClipPlane = 0.03f; cam.fieldOfView = 62f;
        cam.transform.position = new Vector3(0f, 1.6f, -3f);

        GameObject Spawn(string n) => (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/" + n + ".prefab"));
        var cube = GameObject.CreatePrimitive(PrimitiveType.Cube); cube.name = "Pembanding 1 m"; cube.transform.position = new Vector3(-0.9f, 0.5f, 0f);
        var can = Spawn("junk_kaleng"); can.transform.position = new Vector3(0f, 0.06f, -0.4f);
        var fish = Spawn("enemy_ikan_buntal"); fish.transform.position = new Vector3(1.0f, 0.8f, 0f);
        var hands = Spawn("player_tangan");

        // ---- can: scale, upright, texture
        var cb = MeshBounds(can);
        Check(can.transform.localScale == Vector3.one, "kaleng scale " + can.transform.localScale);
        Check(Mathf.Abs(cb.size.y - 0.12f) < 0.006f && cb.size.y > cb.size.x * 1.4f && cb.size.y > cb.size.z * 1.4f, "kaleng tegak, ukuran (x,y,z) " + cb.size.ToString("F3"));
        // ---- puffer: size and facing
        var fb = MeshBounds(fish); var longest = Mathf.Max(fb.size.x, fb.size.y, fb.size.z);
        Check(fish.transform.localScale == Vector3.one && Mathf.Abs(longest - 0.8f) < 0.06f, "ikan buntal scale " + fish.transform.localScale + ", ukuran " + fb.size.ToString("F2"));
        Check(fb.size.z >= fb.size.x * 0.9f, "ikan buntal memanjang di sumbu Z");
        Log("tulang ikan: " + string.Join("; ", fish.GetComponentsInChildren<Transform>().Where(t => !t.GetComponent<Renderer>()).Take(30).Select(t => t.name + " " + fish.transform.InverseTransformPoint(t.position).ToString("F2"))));
        // ---- hands: fingers forward (+Z), right hand on +X
        var bones = hands.GetComponentsInChildren<Transform>().GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
        var r = bones["RightHand"].position; var rf = bones["RightMiddle2"].position; var elbow = bones["RightLowerArm"].position; var l = bones["LeftHand"].position;
        Check(rf.z > r.z && r.z > elbow.z, "tangan menghadap +Z (siku " + elbow.ToString("F2") + ", pergelangan " + r.ToString("F2") + ", jari " + rf.ToString("F2") + ")");
        Check(r.x > l.x, "tangan kanan di kanan (kanan x " + r.x.ToString("F2") + ", kiri x " + l.x.ToString("F2") + ")");
        Check(hands.transform.localScale == Vector3.one && Mathf.Abs(r.x - l.x) > 0.2f && Mathf.Abs(r.x - l.x) < 0.35f, "tangan scale 1, jarak pergelangan " + Mathf.Abs(r.x - l.x).ToString("F3") + " m");
        // ---- materials and textures
        foreach (var go in new[] { can, fish, hands })
        {
            var ms = go.GetComponentsInChildren<Renderer>().SelectMany(x => x.sharedMaterials).ToList();
            Check(ms.Count > 0 && ms.All(m => m != null && m.GetTexture("_BaseMap") != null && m.shader.name.StartsWith("Universal Render Pipeline")),
                go.name + " tekstur dan material URP: " + string.Join(", ", ms.Select(m => m == null ? "KOSONG" : m.name + "/" + (m.GetTexture("_BaseMap") ? m.GetTexture("_BaseMap").name : "tanpa tekstur"))));
        }
        // ---- animations: names, loop flags, and that each one really moves the mesh
        foreach (var pair in new[] { (go: hands, n: "player_tangan", count: 14), (go: fish, n: "enemy_ikan_buntal", count: 4) })
        {
            var clips = AssetDatabase.LoadAllAssetsAtPath(Models + pair.n + ".fbx").OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview")).OrderBy(c => c.name).ToList();
            Check(clips.Count == pair.count, pair.n + " jumlah klip " + clips.Count + ": " + string.Join(", ", clips.Select(c => c.name + (c.isLooping ? "(loop)" : "") + " " + c.length.ToString("F2") + "s")));
            var still = new List<string>();
            foreach (var c in clips)
            {
                c.SampleAnimation(pair.go, 0f); var p0 = Pose(pair.go); float move = 0f;
                for (int k = 1; k <= 6; k++) { c.SampleAnimation(pair.go, c.length * k / 7f); var p1 = Pose(pair.go); for (int i = 0; i < p0.Length; i++) move = Mathf.Max(move, (p1[i] - p0[i]).magnitude); }
                if (move < 0.003f || move > 3f) still.Add(c.name + " " + move.ToString("F3"));
            }
            Check(still.Count == 0, pair.n + " semua klip menggerakkan mesh" + (still.Count > 0 ? ": " + string.Join(", ", still) : ""));
        }
        // pose used in the screenshots
        AnimationClip Clip(string n, string c) => AssetDatabase.LoadAllAssetsAtPath(Models + n + ".fbx").OfType<AnimationClip>().First(x => x.name == c);
        Clip("player_tangan", "idle").SampleAnimation(hands, 0f);
        Clip("enemy_ikan_buntal", "renang").SampleAnimation(fish, 0.3f);

        // ---- screenshots
        var outDir = Environment.GetEnvironmentVariable("M0_OUT");
        hands.transform.position = new Vector3(0f, -50f, 0f);
        Shot(cam, null, null); Shot(cam, outDir, "warmup.png"); Shot(cam, outDir, "warmup.png");
        cam.transform.position = new Vector3(0f, 0.9f, -2.4f); cam.transform.rotation = Quaternion.Euler(10f, 0f, 0f); cam.fieldOfView = 45f;
        Shot(cam, outDir, "m0_depan.png");
        cam.transform.position = new Vector3(0.05f, 0.35f, -1.05f); cam.transform.rotation = Quaternion.Euler(18f, 0f, 0f); cam.fieldOfView = 35f;
        Shot(cam, outDir, "m0_kaleng.png");
        cam.transform.position = new Vector3(0f, 1.6f, -3f); cam.transform.rotation = Quaternion.identity; cam.fieldOfView = 62f;
        // same view as the Blender first-person camera (0.42 m behind, 0.17 m above, tilted 6 degrees)
        hands.transform.SetParent(cam.transform, false); hands.transform.localPosition = new Vector3(0f, -0.125f, 0.436f); hands.transform.localRotation = Quaternion.Euler(-6f, 0f, 0f);
        Shot(cam, outDir, "m0_first_person.png");
        cam.transform.position = new Vector3(0f, 0.9f, -2.4f); cam.transform.rotation = Quaternion.Euler(10f, 0f, 0f);
        Shot(cam, outDir, "m0_play.png");

        // ---- give the animated objects a controller so Play shows them moving
        Directory.CreateDirectory("Assets/Art/Animations");
        foreach (var pair in new[] { (go: hands, n: "player_tangan", c: "idle"), (go: fish, n: "enemy_ikan_buntal", c: "renang") })
        {
            AssetDatabase.DeleteAsset("Assets/Art/Animations/" + pair.n + "_m0.controller");
            var ctrl = UnityEditor.Animations.AnimatorController.CreateAnimatorControllerAtPathWithClip("Assets/Art/Animations/" + pair.n + "_m0.controller", Clip(pair.n, pair.c));
            var an = pair.go.GetComponent<Animator>(); if (an == null) an = pair.go.AddComponent<Animator>();
            an.runtimeAnimatorController = ctrl;
        }
        Directory.CreateDirectory("Assets/Scenes");
        EditorSceneManager.SaveScene(scene, "Assets/Scenes/M0_Test.unity");
        AssetDatabase.SaveAssets();
        Log("scene disimpan: Assets/Scenes/M0_Test.unity");
    }

    static void Shot(Camera cam, string dir, string file)
    {
        if (string.IsNullOrEmpty(dir)) return;
        var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
        var request = new RenderPipeline.StandardRequest { destination = rt };
        if (RenderPipeline.SupportsRenderRequest(cam, request)) RenderPipeline.SubmitRenderRequest(cam, request);
        else { cam.targetTexture = rt; cam.Render(); cam.targetTexture = null; }
        var old = RenderTexture.active; RenderTexture.active = rt;
        var t = new Texture2D(1280, 720, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); t.Apply();
        RenderTexture.active = old;
        File.WriteAllBytes(Path.Combine(dir, file), t.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(rt); UnityEngine.Object.DestroyImmediate(t);
    }
}
