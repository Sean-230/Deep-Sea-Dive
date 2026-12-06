using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DeepSeaDive.Game;
using DeepSeaDive.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

// (Re)creates Assets/Data and the Game scene and makes it the build scene. Prefabs are looked up by their fixed paths,
// so run this again after the world prefabs are replaced. Numbers edited in the Inspector are kept.
// Menu: Deep Sea Dive > Build Game. Headless: -executeMethod GameBuild.Build (run UIBuild.Build first).
public static class GameBuild
{
    const string Data = "Assets/Data/", World = "Assets/Prefabs/Game/", ScenePath = "Assets/Scenes/Game.unity";

    [MenuItem("Deep Sea Dive/Build Game")]
    public static void Build()
    {
        AssetDatabase.Refresh();
        Directory.CreateDirectory(Data + "Items");
        Directory.CreateDirectory(Data + "Enemies");
        AssetDatabase.Refresh();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var items = new[]
        {
            Junk("junk_kantong_plastik", "Plastic Bag"), Junk("junk_botol_plastik", "Plastic Bottle"),
            Junk("junk_kaleng", "Tin Can"), Junk("junk_botol_kaca", "Glass Bottle"),
            // GDD 6.3: 15 damage, 1.5 m, 1.5 s, 0.5 s stagger.
            Item("junk_pipa_besi", "Iron Pipe", i => { i.junk = true; Weapon(i, 15, 1.5f, 1.5f, 0.5f, 0, "pukul", "sfx_pipa"); }),
            Junk("junk_aki_mobil", "Car Battery"), Junk("junk_ban", "Old Tire", true), Junk("junk_jaring", "Fishing Net", true),
            Junk("junk_drum_minyak", "Oil Drum", true), Junk("junk_tv", "Old TV"), Junk("junk_jangkar", "Anchor", true),
            Junk("junk_mesin_perahu", "Boat Engine", true), Junk("junk_kotak_hitam", "Flight Recorder", true),
            Item("weapon_pisau", "Dive Knife", i => Weapon(i, 10, 2, 0.8f, 0.3f, 0.5f, "serang_pisau", "sfx_pisau")),
            // GDD 6.3: harpoon 35 damage at 12 m, stagger 1 s; baton 30 damage at 1.5 m, stagger 1.2 s. Ammo lives in GameDirector.
            Item("weapon_harpoon", "Harpoon Gun", i => Weapon(i, 35, 12, 2.5f, 1, 0, "tembak", "sfx_harpoon")),
            Item("weapon_stunbaton", "Stun Baton", i => Weapon(i, 30, 1.5f, 2, 1.2f, 0, "pukul", "sfx_baton")),
            Item("util_scooter", "Underwater Scooter", i => { }),
            Item("util_tabung", "Spare Tank", i => { }),
            Item("util_flare", "Flare", i => i.maxStack = 3, false),
            Item("map_ocean_fragment", "Ocean Fragment", i => i.twoHanded = true)
        };

        // GDD 5: base price and rarity of every piece of junk.
        // Junk goes into the bag by weight; only the Ocean Fragment needs both hands (GDD 4.3, changed 1 December 2026).
        var worth = new Dictionary<string, (int price, int rarity, int weight)>
        {
            { "junk_kantong_plastik", (6, 0, 1) }, { "junk_botol_plastik", (8, 0, 1) }, { "junk_kaleng", (10, 0, 1) }, { "junk_botol_kaca", (12, 0, 2) },
            { "junk_pipa_besi", (22, 1, 2) }, { "junk_aki_mobil", (28, 1, 3) }, { "junk_ban", (30, 1, 3) }, { "junk_jaring", (35, 1, 2) },
            { "junk_drum_minyak", (40, 1, 4) }, { "junk_tv", (70, 2, 3) }, { "junk_jangkar", (90, 2, 5) }, { "junk_mesin_perahu", (110, 2, 5) },
            { "junk_kotak_hitam", (180, 3, 2) }
        };
        foreach (var item in items)
            if (worth.TryGetValue(item.id, out var w))
            {
                item.price = w.price; item.rarity = w.rarity; item.weight = w.weight; item.twoHanded = false;
                EditorUtility.SetDirty(item);
            }

        var puffer = Asset<EnemyData>(Data + "PlasticPuffer.asset", p => { });
        puffer.id = "enemy_ikan_buntal";
        puffer.prefab = Prefab(World + "Creatures/enemy_ikan_buntal.prefab");
        EditorUtility.SetDirty(puffer);

        // GDD 7.3, 7.5 and 21.1 (size = longest side): hp, damage, ranges, speeds, wander radius and clips per creature.
        var enemies = new[]
        {
            puffer,
            Creature("enemy_ubur_kresek", 0.6f, 20, 10, 0, 0, 0, 0.9f, 4, "melayang", "melayang", "sengat", e => e.chases = false),
            Creature("enemy_kepiting_kaleng", 0.25f, 30, 10, 2, 4, 1.5f, 0.3f, 1, "diam", "jalan", "capit", e => { e.floor = true; e.chaseClip = "jalan"; }),
            // GDD 7.5: the eel's 150% is the ambush only, within 4 m; otherwise it swims at 80% of the diver's speed.
            Creature("enemy_belut_jaring", 2.0f, 70, 25, 4, 8, 2.4f, 0, 0, "intai", "sergap", "sergap", e => { e.leash = 6; e.lungeSpeed = 4.5f; }),
            Creature("enemy_lionfish", 0.6f, 40, 20, 2, 5, 2.1f, 0.5f, 2, "renang", "renang", "tusuk"),
            Creature("enemy_bulu_babi", 0.4f, 1, 15, 0, 0, 0, 0, 0, "diam", "diam", "diam", e => { e.chases = false; e.floor = true; e.immune = true; e.stunClip = "diam"; }),
            Creature("enemy_anglerfish", 1.8f, 120, 35, 15, 20, 2.7f, 0.6f, 3, "renang", "kejar", "gigit", e => e.chaseClip = "kejar"),
            // GDD 7.5: 130% only in the lunge; the chase itself is 90% of the diver's speed.
            Creature("enemy_hiu", 3.0f, 110, 30, 12, 18, 2.7f, 1.5f, 10, "patroli", "ancang", "terjang", e => e.lungeSpeed = 3.9f),
            Creature("enemy_kepiting_jangkar", 1.5f, 150, 25, 6, 10, 1.5f, 0.3f, 1, "diam", "jalan", "capit", e => { e.floor = true; e.chaseClip = "jalan"; }),
            Creature("enemy_gurita", 3.0f, 175, 35, 6, 15, 2.85f, 0.5f, 3, "renang", "kejar", "sabet", e => e.chaseClip = "kejar"),
            Creature("enemy_cacing_drum", 1.5f, 80, 30, 3, 4, 0, 0, 0, "getar", "sembul", "gigit", e => e.floor = true),
            // GDD 17.5: one spit per pass from 4 m, then 6 s before the next.
            Creature("enemy_pari_oli", 2.5f, 70, 20, 0, 0, 0, 3.3f, 15, "renang", "renang", "sembur", e => { e.chases = false; e.strikeRange = 4; e.attackInterval = 6; })
        };

        var data = Asset<GameData>(Data + "GameData.asset", d => { });
        data.items = items;
        data.puffer = puffer;
        data.enemies = enemies;
        data.baseIsland = Prefab(World + "BaseIsland.prefab");
        data.diveSite = Prefab(World + "DiveSite.prefab");
        data.mapSites = WorldBuildDive.Names.Select(n => Prefab(World + n + ".prefab")).ToArray();
        data.lootModels = new[] { "loot_tong_sampah", "loot_peti_kayu", "loot_kulkas", "loot_kontainer" }
            .Select(n => AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Models/" + n + ".fbx")).ToArray();
        if (data.lootModels.Any(m => !m)) throw new Exception("GameBuild: a loot model is missing");
        data.hands = Prefab(World + "PlayerHands.prefab");
        data.mutantFish = Prefab(World + "Creatures/enemy_ikan_mutan.prefab");
        data.heart = Prefab(World + "HeartOfOcean.prefab");
        data.diver = Prefab(World + "PlayerDiver.prefab");
        EditorUtility.SetDirty(data);
        AssetDatabase.SaveAssets();
        Validate(data);

        Scene();
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        AssetDatabase.SaveAssets();
        Debug.Log("GameBuild: done");
    }

    // Fails the build with a clear message when a prefab does not meet what the gameplay needs.
    static void Validate(GameData data)
    {
        var problems = new System.Collections.Generic.List<string>();
        void World(GameObject prefab, params PointId[] needed)
        {
            var root = prefab.GetComponent<WorldRoot>();
            if (!root) { problems.Add(prefab.name + " has no WorldRoot"); return; }
            if (!root.ferry) problems.Add(prefab.name + ": WorldRoot.ferry is empty");
            foreach (var id in needed)
                if (!WorldPoint.Find(prefab, id)) problems.Add(prefab.name + " has no point " + id);
        }
        World(data.baseIsland, PointId.PlayerSpawn, PointId.TerminalShop, PointId.TerminalUpgrade, PointId.TerminalMap,
            PointId.TerminalSell, PointId.BoardFerry, PointId.FerrySpawn, PointId.FerryDepartTarget);
        World(data.diveSite, PointId.FerrySpawn, PointId.CargoArea, PointId.GearRack, PointId.RefillRack, PointId.DivePoint,
            PointId.LadderBottom, PointId.LadderTop, PointId.JunkSpawn, PointId.PipeSpawn, PointId.EnemySpawn, PointId.FragmentSpawn);
        void Clips(GameObject prefab, params string[] states)
        {
            var animator = prefab.GetComponentInChildren<Animator>(true);
            var controller = animator ? animator.runtimeAnimatorController as UnityEditor.Animations.AnimatorController : null;
            if (!controller) { problems.Add(prefab.name + " has no Animator controller"); return; }
            var found = controller.layers[0].stateMachine.states.Select(s => s.state.name).ToList();
            foreach (var state in states.Except(found)) problems.Add(prefab.name + " has no animator state " + state);
        }
        Clips(data.hands, "idle", "renang", "ambil", "bawa_2tangan", "serang_pisau", "pukul", "ganti_tabung", "lihat_radar", "radar_tahan");
        Clips(data.puffer.prefab, "renang", "mengembang", "serang", "pingsan");
        foreach (var e in data.enemies)
            Clips(e.prefab, new[] { e.swimClip, e.alertClip, e.attackClip, e.stunClip, e.chaseClip }.Where(s => s != "").Distinct().ToArray());
        Clips(data.mutantFish, "renang", "gigit");
        if (problems.Count > 0) throw new Exception("GameBuild: " + string.Join("; ", problems));
    }

    // One creature asset. Every field is set on each build, so the numbers in this file are the truth.
    static EnemyData Creature(string id, float size, float hp, float damage, float detect, float giveUp, float chase, float patrol, float wander,
        string swim, string alert, string attack, Action<EnemyData> more = null)
    {
        var e = Asset<EnemyData>(Data + "Enemies/" + id + ".asset", d => { });
        e.id = id;
        e.prefab = Prefab(World + "Creatures/" + id + ".prefab");
        e.hp = hp; e.damage = damage; e.detectRange = detect; e.giveUpRange = giveUp; e.chaseSpeed = chase; e.patrolSpeed = patrol;
        e.patrolRadius = wander; e.radius = Mathf.Max(0.15f, size / 2); e.attackRange = e.radius + 0.9f;
        e.swimClip = swim; e.alertClip = alert; e.attackClip = attack; e.stunClip = "pingsan"; e.alertSound = "";
        e.chases = true; e.floor = false; e.immune = false; e.leash = 999; e.chaseClip = "";
        more?.Invoke(e);
        EditorUtility.SetDirty(e);
        return e;
    }

    static GameObject Prefab(string path) => AssetDatabase.LoadAssetAtPath<GameObject>(path)
        ? AssetDatabase.LoadAssetAtPath<GameObject>(path) : throw new Exception("GameBuild: missing prefab " + path);

    static T Asset<T>(string path, Action<T> defaults) where T : ScriptableObject
    {
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset) return asset;
        asset = ScriptableObject.CreateInstance<T>();
        defaults(asset);
        AssetDatabase.CreateAsset(asset, path);
        return asset;
    }

    static ItemData Item(string id, string name, Action<ItemData> defaults, bool model = true)
    {
        var item = Asset<ItemData>(Data + "Items/" + id + ".asset", defaults);
        item.id = id;
        item.displayName = name;
        item.icon = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/ui_ikon_" + id + ".png");
        if (!item.icon) throw new Exception("GameBuild: missing icon for " + id);
        item.prefab = model ? Prefab(World + "Items/" + id + ".prefab") : null;
        EditorUtility.SetDirty(item);
        return item;
    }

    static ItemData Junk(string id, string name, bool twoHanded = false) =>
        Item(id, name, i => { i.junk = true; i.twoHanded = twoHanded; });

    static void Weapon(ItemData i, float damage, float range, float cooldown, float stagger, float push, string clip, string sound)
    {
        i.damage = damage; i.range = range; i.cooldown = cooldown; i.stagger = stagger; i.push = push;
        i.handClip = clip; i.swingSound = sound;
    }

    static void Scene()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Flat;
        // The game sets the colours at run time, but a player build drops the fog shaders unless a build scene has fog on.
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        // Loaded again: NewScene unloads unused assets.
        var data = AssetDatabase.LoadAssetAtPath<GameData>(Data + "GameData.asset");

        var camera = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" }.GetComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.black;
        camera.fieldOfView = 62;
        camera.nearClipPlane = 0.03f;
        camera.farClipPlane = 600;
        var look = camera.GetUniversalAdditionalCameraData();      // the colour grade of each map
        look.renderPostProcessing = true;
        look.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        var ui = ((GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UI/UIRoot.prefab"), scene))
            .GetComponent<UIManager>();

        var body = new GameObject("Player", typeof(CharacterController), typeof(PlayerController)) { layer = 2 };
        var capsule = body.GetComponent<CharacterController>();
        capsule.radius = 0.4f;
        capsule.height = 1.7f;
        capsule.center = Vector3.up * 0.85f;
        capsule.stepOffset = 0.35f;
        capsule.slopeLimit = 45;
        capsule.skinWidth = 0.04f;
        capsule.minMoveDistance = 0;      // tiny steps at very high frame rates still move

        var game = new GameObject("Game");
        var director = game.AddComponent<GameDirector>();
        director.data = data;
        director.ui = ui;
        director.view = camera;
        director.player = body.GetComponent<PlayerController>();
        director.player.game = director;
        director.sound = game.AddComponent<AudioManager>();
        director.sound.clips = AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/Audio" }).Select(AssetDatabase.GUIDToAssetPath)
            .OrderBy(p => p, StringComparer.Ordinal).Select(AssetDatabase.LoadAssetAtPath<AudioClip>).ToArray();
        (director.inventory = game.AddComponent<Inventory>()).game = director;
        (director.interaction = game.AddComponent<Interaction>()).game = director;
        (director.vitals = game.AddComponent<Vitals>()).game = director;
        (director.tutorial = game.AddComponent<TutorialSystem>()).game = director;
        (director.swarm = game.AddComponent<Swarm>()).game = director;
        (director.hands = game.AddComponent<PlayerHands>()).game = director;

        // Both canvases draw under the UI (sorting order 0): arrows first, then the black fade.
        var arrows = Overlay("Markers", -10);
        var markers = director.markers = game.AddComponent<ObjectiveMarkers>();
        markers.view = camera;
        var arrow = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/ui_hud_sonar_panah.png");
        markers.arrows = new RectTransform[2];
        for (int i = 0; i < 2; i++)
        {
            var image = new GameObject("Arrow" + i, typeof(RectTransform), typeof(Image), typeof(Outline)) { layer = 5 }.GetComponent<Image>();
            image.transform.SetParent(arrows.transform, false);
            image.sprite = arrow;
            image.raycastTarget = false;
            var outline = image.GetComponent<Outline>();
            outline.effectColor = new Color(0, 0, 0, 0.9f);
            outline.effectDistance = new Vector2(3, -3);
            var rect = image.rectTransform;
            rect.sizeDelta = new Vector2(72, 72);
            rect.localRotation = Quaternion.Euler(0, 0, 180);
            image.gameObject.SetActive(false);
            markers.arrows[i] = rect;
        }
        var black = Overlay("Fade", -5);
        director.fade = black.AddComponent<CanvasGroup>();
        director.fade.alpha = 0;
        director.fade.blocksRaycasts = director.fade.interactable = false;
        var panel = new GameObject("Black", typeof(RectTransform), typeof(Image)) { layer = 5 }.GetComponent<Image>();
        panel.transform.SetParent(black.transform, false);
        panel.color = Color.black;
        panel.raycastTarget = false;
        panel.rectTransform.anchorMin = Vector2.zero;
        panel.rectTransform.anchorMax = Vector2.one;
        panel.rectTransform.offsetMin = panel.rectTransform.offsetMax = Vector2.zero;

        EditorSceneManager.SaveScene(scene, ScenePath);
    }

    static GameObject Overlay(string name, int order)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler)) { layer = 5 };
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = order;
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        return go;
    }
}
