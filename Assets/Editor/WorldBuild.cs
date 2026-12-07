using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DeepSeaDive.Game;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// Builds every world prefab of the Tutorial from the Blender assets. Safe to run again (GUIDs are kept).
// Batch: -executeMethod WorldBuild.Run      Check: -executeMethod WorldBuildVerify.Run
// Source files are copied from the Blender folder (env DSD_BLENDER) when it exists, else the project copies are used.
public static class WorldBuild
{
    public const string Models = "Assets/Art/Models/", Textures = "Assets/Art/Textures/", Mats = "Assets/Art/Materials/",
        Anims = "Assets/Art/Animations/", Data = "Assets/Art/MapData/", Prefabs = "Assets/Prefabs/Game/";

    public static readonly string[] Junk = {
        "junk_aki_mobil", "junk_ban", "junk_botol_kaca", "junk_botol_plastik", "junk_drum_minyak", "junk_jangkar", "junk_jaring",
        "junk_kaleng", "junk_kantong_plastik", "junk_kotak_hitam", "junk_mesin_perahu", "junk_pipa_besi", "junk_tv" };
    // BuildItems makes one prefab per id here; the rack items that carry a model must be listed.
    public static IEnumerable<string> ItemIds => Junk.Concat(new[] { "util_tabung", "weapon_pisau", "weapon_harpoon", "weapon_stunbaton", "util_scooter", "util_flare", "map_ocean_fragment" });

    // The 11 new creatures (GDD 21.2) and the clip each one starts in.
    static readonly (string id, string start)[] NewCreatures = {
        ("enemy_ubur_kresek", "melayang"), ("enemy_kepiting_kaleng", "diam"), ("enemy_belut_jaring", "intai"), ("enemy_lionfish", "renang"),
        ("enemy_bulu_babi", "diam"), ("enemy_anglerfish", "renang"), ("enemy_hiu", "patroli"), ("enemy_kepiting_jangkar", "diam"),
        ("enemy_gurita", "renang"), ("enemy_cacing_drum", "getar"), ("enemy_pari_oli", "renang") };

    static readonly Dictionary<string, string[]> Folders = new Dictionary<string, string[]> {
        { "Base Asset", new[] { "struct_pulau", "struct_dermaga", "struct_barak", "struct_bengkel", "struct_gudang", "struct_lab",
            "struct_menara_radio", "struct_mercusuar", "struct_peledak", "struct_pos_peta", "struct_toko", "struct_upgrade_klinik",
            "struct_upgrade_kompresor", "struct_upgrade_rak", "veg_palem", "veg_pohon_01", "veg_pohon_02",
            "struct_lampu_jalan", "struct_pagar", "struct_bangku", "struct_peti", "struct_api_unggun", "struct_jemuran",
            "struct_lapangan_tembak", "struct_meja_pilah", "struct_pancing_magnet", "struct_bedeng_kebun", "struct_bak_semai",
            "struct_papan_arah", "struct_papan_panah",
            "fx_bintang_pusing", "struct_meja_peta", "mg_target", "mg_magnet", "mg_tanaman_1", "mg_tanaman_2", "mg_tanaman_3", "mg_bakau_1", "mg_bakau_2", "mg_bakau_3" } },
        { "Structure Asset", new[] { "struct_feri", "struct_area_kargo", "struct_rak_feri", "struct_terminal", "struct_meja_analisis", "struct_perahu_karam", "struct_kapal_kargo" } },
        { "Map Asset", new[] { "map_batu_01", "map_batu_02", "map_batu_03", "map_dasar_laut", "map_gumpalan_plastik", "map_ocean_fragment",
            "map_rumput_laut_01", "map_rumput_laut_02", "map_karang_01", "map_karang_02", "map_karang_03", "map_karang_lengkung",
            "map_jaring_hantu", "map_drum_limbah", "map_kolam_racun", "map_jurang", "map_heart_of_ocean" } },
        { "Trash Asset", Junk },
        { "Loot Asset", new[] { "loot_tong_sampah", "loot_peti_kayu", "loot_kulkas", "loot_kontainer" } },
        { "Utility Asset", new[] { "util_tabung", "util_grappling", "util_scooter", "util_senter_upgrade", "util_gear_expert", "util_flare" } },
        { "Weapon Asset", new[] { "weapon_pisau", "weapon_harpoon", "weapon_tombak", "weapon_stunbaton" } },
        { "Enemy Asset", new[] { "enemy_ikan_buntal", "enemy_ikan_mutan" }.Concat(NewCreatures.Select(c => c.id)).ToArray() },
        { "Player Asset", new[] { "player_tangan", "player_penyelam" } } };

    static readonly string[] OwnTexture = new[] { "junk_kotak_hitam", "enemy_ikan_buntal", "enemy_ikan_mutan", "player_tangan", "player_penyelam" }
        .Concat(NewCreatures.Select(c => c.id)).ToArray();

    // Loop flags per GDD 21.2
    static readonly Dictionary<string, string[]> Loops = new Dictionary<string, string[]> {
        { "player_tangan", new[] { "idle", "renang", "bawa_2tangan", "scooter", "radar_tahan" } },
        { "player_penyelam", new[] { "idle", "renang" } },
        { "map_heart_of_ocean", new[] { "redup", "denyut" } },
        { "enemy_ikan_buntal", new[] { "renang", "pingsan" } },
        { "enemy_ikan_mutan", new[] { "renang" } },
        { "enemy_ubur_kresek", new[] { "melayang", "pingsan" } }, { "enemy_kepiting_kaleng", new[] { "diam", "jalan", "pingsan" } },
        { "enemy_belut_jaring", new[] { "intai", "pingsan" } }, { "enemy_lionfish", new[] { "renang", "pingsan" } },
        { "enemy_bulu_babi", new[] { "diam" } }, { "enemy_anglerfish", new[] { "renang", "kejar", "pingsan" } },
        { "enemy_hiu", new[] { "patroli", "pingsan" } }, { "enemy_kepiting_jangkar", new[] { "diam", "jalan", "pingsan" } },
        { "enemy_gurita", new[] { "renang", "kejar", "pingsan" } }, { "enemy_cacing_drum", new[] { "getar", "pingsan" } },
        { "enemy_pari_oli", new[] { "renang", "pingsan" } } };

    [MenuItem("Deep Sea Dive/World Build")]
    public static void Run()
    {
        SyncSources();
        foreach (var f in Folders) foreach (var n in f.Value) ImportModel(n, f.Key);
        AssetDatabase.SaveAssets();
        BuildItems();
        BuildCreature("enemy_ikan_buntal", Prefabs + "Creatures/enemy_ikan_buntal.prefab", "renang", false);
        BuildCreature("enemy_ikan_mutan", Prefabs + "Creatures/enemy_ikan_mutan.prefab", "renang", false);
        foreach (var c in NewCreatures) BuildCreature(c.id, Prefabs + "Creatures/" + c.id + ".prefab", c.start, false);
        BuildCreature("player_tangan", Prefabs + "PlayerHands.prefab", "idle", true);
        BuildCreature("player_penyelam", Prefabs + "PlayerDiver.prefab", "idle", false);     // the diver on deck in the sail-off shot
        BuildCreature("map_heart_of_ocean", Prefabs + "HeartOfOcean.prefab", "redup", false);
        WorldBuildIsland.Build();
        WorldBuildDive.Build();
        AssetDatabase.SaveAssets();
        Debug.Log("WORLD: build done");
    }

    static void SyncSources()
    {
        var src = Environment.GetEnvironmentVariable("DSD_BLENDER");
        if (string.IsNullOrEmpty(src))
            src = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Documents/Blender/ALP Comgraph");
        foreach (var d in new[] { Models, Textures, Mats, Anims, Data, Prefabs + "Items", Prefabs + "Creatures", Models + "Generated" }) Directory.CreateDirectory(d);
        void Copy(string from, string to)
        {
            if (!File.Exists(from)) { if (!File.Exists(to)) throw new FileNotFoundException("missing source and project copy: " + from); return; }
            if (!File.Exists(to) || !File.ReadAllBytes(from).SequenceEqual(File.ReadAllBytes(to))) File.Copy(from, to, true);
        }
        foreach (var f in Folders) foreach (var n in f.Value) Copy($"{src}/{f.Key}/{n}.fbx", Models + n + ".fbx");
        Copy(src + "/palet_utama.png", Textures + "palet_utama.png");
        Copy(src + "/palet_pulau.png", Textures + "palet_pulau.png");
        foreach (var f in Folders) foreach (var n in f.Value.Intersect(OwnTexture)) Copy($"{src}/{f.Key}/{n}.png", Textures + n + ".png");
        foreach (var j in WorldBuildDive.Scenes.Prepend("Base_Pulau")) Copy($"{src}/Map Scene/{j}.json", Data + j + ".json");
        AssetDatabase.Refresh();
    }

    // same settings as M0Setup
    static Texture2D ImportTexture(string name)
    {
        var path = Textures + name + ".png";
        var ti = (TextureImporter)AssetImporter.GetAtPath(path);
        bool palette = name.StartsWith("palet_") || name == "junk_kotak_hitam";
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        if (palette) { ti.filterMode = FilterMode.Point; ti.mipmapEnabled = false; ti.wrapMode = TextureWrapMode.Clamp; }
        if (EditorUtility.IsDirty(ti)) ti.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    internal static void ImportModel(string name, string folder)
    {
        var path = Models + name + ".fbx";
        var mi = (ModelImporter)AssetImporter.GetAtPath(path);
        bool rigged = Loops.ContainsKey(name);
        mi.globalScale = 1f; mi.useFileScale = true; mi.importCameras = false; mi.importLights = false;
        mi.isReadable = true;     // non-uniformly scaled mesh colliders are cooked at runtime
        mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        mi.animationType = rigged ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.None;
        mi.importAnimation = rigged;
        mi.SaveAndReimport();

        var names = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>().Select(m => m.name)
            .Concat(mi.GetExternalObjectMap().Keys.Where(k => k.type == typeof(Material)).Select(k => k.name)).Distinct().ToList();
        foreach (var n in names)
        {
            var texName = n.StartsWith("mat_player_radar") ? "palet_utama" : OwnTexture.Contains(name) ? name
                : folder == "Base Asset" ? "palet_pulau" : "palet_utama";
            var tex = ImportTexture(texName);
            var mat = Material(n, "Universal Render Pipeline/Lit");
            mat.SetTexture("_BaseMap", tex); mat.SetColor("_BaseColor", Color.white); mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Smoothness", rigged || name == "junk_kaleng" ? 0.3f : 0.12f);
            // flat-colour worlds: the default skybox reflection would tint everything blue, also under water
            mat.SetFloat("_EnvironmentReflections", 0f); mat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            if (n.EndsWith("_nyala") || n.EndsWith("_glow"))
            {
                mat.EnableKeyword("_EMISSION"); mat.SetTexture("_EmissionMap", tex);
                // terminal screens are large and pale: mostly emission, or they clip to white
                if (name == "struct_terminal") mat.SetColor("_BaseColor", new Color(0.25f, 0.25f, 0.25f));
                mat.SetColor("_EmissionColor", Color.white * (name == "struct_terminal" ? 0.8f : name == "map_ocean_fragment" ? 2.2f : 1.5f));
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            EditorUtility.SetDirty(mat);
            mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), n), mat);
        }
        if (rigged)
        {
            var clips = mi.defaultClipAnimations;
            foreach (var c in clips) { c.name = c.takeName.Split('|').Last(); c.loopTime = Loops[name].Contains(c.name); }
            mi.clipAnimations = clips;
        }
        AssetDatabase.SaveAssets();
        mi.SaveAndReimport();
    }

    public static Material Material(string name, string shader)
    {
        var path = Mats + name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        var s = Shader.Find(shader);
        if (s == null) throw new Exception("shader not found: " + shader);
        if (mat == null) { mat = new Material(s); AssetDatabase.CreateAsset(mat, path); }
        mat.shader = s;
        return mat;
    }

    public static GameObject Model(string asset)
    {
        var go = AssetDatabase.LoadAssetAtPath<GameObject>(Models + asset + ".fbx");
        if (go == null) throw new Exception("model not imported: " + asset);
        return go;
    }

    public static GameObject Spawn(string asset, Transform parent, string name = null)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(Model(asset), parent);
        if (name != null) go.name = name;
        return go;
    }

    public static void Save(GameObject go, string path)
    {
        PrefabUtility.SaveAsPrefabAsset(go, path, out bool ok);
        UnityEngine.Object.DestroyImmediate(go);
        if (!ok) throw new Exception("prefab not saved: " + path);
    }

    static void BuildItems()
    {
        foreach (var id in ItemIds)
        {
            var root = new GameObject(id);
            root.AddComponent<PickupTag>().id = id;
            var model = Spawn(id, root.transform, "model");
            var rs = model.GetComponentsInChildren<Renderer>();
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            var box = root.AddComponent<BoxCollider>(); box.center = b.center; box.size = b.size;
            if (id == "map_ocean_fragment")
            {
                var l = new GameObject("glow").AddComponent<Light>(); l.transform.SetParent(root.transform, false);
                l.transform.localPosition = new Vector3(0f, 0.55f, 0f);
                l.type = LightType.Point; l.color = new Color(0.35f, 1f, 0.9f); l.range = 7f; l.intensity = 3.5f; l.shadows = LightShadows.None;
            }
            Save(root, Prefabs + "Items/" + id + ".prefab");
        }
    }

    public static AnimationClip[] Clips(string asset) => AssetDatabase.LoadAllAssetsAtPath(Models + asset + ".fbx").OfType<AnimationClip>()
        .Where(c => !c.name.StartsWith("__preview")).OrderBy(c => c.name, StringComparer.Ordinal).ToArray();

    static void BuildCreature(string asset, string prefabPath, string defaultState, bool hands)
    {
        var path = Anims + asset + ".controller";
        var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(path) ?? AnimatorController.CreateAnimatorControllerAtPath(path);
        var sm = ctrl.layers[0].stateMachine;
        var clips = Clips(asset);
        foreach (var s in sm.states.Where(s => clips.All(c => c.name != s.state.name)).ToArray()) sm.RemoveState(s.state);
        foreach (var c in clips)
        {
            var st = sm.states.Select(s => s.state).FirstOrDefault(s => s.name == c.name) ?? sm.AddState(c.name);
            st.motion = c;
            if (c.name == defaultState) sm.defaultState = st;
        }
        EditorUtility.SetDirty(ctrl);

        var go = Spawn(asset, null, Path.GetFileNameWithoutExtension(prefabPath));
        var an = go.GetComponent<Animator>(); if (an == null) an = go.AddComponent<Animator>();
        an.runtimeAnimatorController = ctrl; an.applyRootMotion = false;
        an.cullingMode = hands ? AnimatorCullingMode.AlwaysAnimate : AnimatorCullingMode.CullUpdateTransforms;
        if (hands)
            foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>())
            { r.updateWhenOffscreen = true; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
        if (asset == "enemy_ikan_buntal")
        {
            var stars = Spawn("fx_bintang_pusing", go.transform, "Dizzy");      // shown while stunned
            stars.transform.localPosition = Vector3.up * 0.7f;
            stars.transform.localScale = Vector3.one * 0.55f;     // small enough to keep the fish in sight
            stars.SetActive(false);
        }
        else if (asset != "enemy_bulu_babi" && asset != "enemy_ikan_mutan" && asset != "player_penyelam" && asset != "map_heart_of_ocean")     // immune to stun, and a swarm (GDD 7.3, 7.7); the diver is no creature
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            var stars = Spawn("fx_bintang_pusing", go.transform, "Dizzy");
            stars.transform.localPosition = Vector3.up * (b.max.y + 0.15f);
            stars.transform.localScale = Vector3.one * Mathf.Clamp(Mathf.Max(b.size.x, b.size.y, b.size.z) * 0.5f, 0.4f, 1.2f);
            stars.SetActive(false);
        }
        Save(go, prefabPath);
    }
}
