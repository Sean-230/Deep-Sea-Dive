using System;
using System.Collections.Generic;
using System.Linq;
using DeepSeaDive.Game;
using DeepSeaDive.UI;
using UnityEngine;
using M = WorldBuildMap;

// Prefabs/Game/BaseIsland.prefab from Map Scene/Base_Pulau.json.
public static class WorldBuildIsland
{
    public static void Build()
    {
        var data = M.Load("Base_Pulau");
        var root = new GameObject("BaseIsland");
        var world = root.AddComponent<WorldRoot>();
        world.air = new Atmosphere {
            fogColor = M.Hex("#6E8F99"), fogStart = 45f, fogEnd = 330f, ambient = new Color(0.50f, 0.55f, 0.64f),
            background = M.Hex("#6E8F99"), sunColor = new Color(1f, 0.77f, 0.56f), sunIntensity = 1.15f, sunEuler = new Vector3(27f, 142f, 0f) };
        world.water = M.UnderWater;
        world.waterY = 0f; world.seabedY = -3.72f; world.halfExtent = new Vector2(65f, 58f);
        world.sun = M.Sun(root.transform, world.air);

        var env = new GameObject("Environment").transform; env.SetParent(root.transform, false);
        // One group per upgrade (BaseUpgrades shows and hides them); the authored props of an upgrade go in its group.
        var upgrades = new GameObject("UpgradeProps").transform; upgrades.SetParent(root.transform, false);
        var groups = UpgradeNames.ToDictionary(n => n, n => { var g = new GameObject(n).transform; g.SetParent(upgrades, false); return g; });
        root.AddComponent<BaseUpgrades>();
        var targets = new List<GameObject>();
        foreach (var p in data.objects)
        {
            bool ferry = p.asset == "struct_feri";
            var part = UpgradeOf(p, groups);
            var go = M.Place(p, ferry ? root.transform : part ?? env);
            if (ferry)
            {
                go.name = "Ferry"; world.ferry = go.transform;
                var c = go.AddComponent<MeshCollider>(); c.sharedMesh = M.FerryCollision();
                M.FerryGuards(go.transform);
                continue;
            }
            // they move, so no collider and not static; hidden until the shooting range starts
            if (p.asset == "mg_target") { go.SetActive(false); targets.Add(go); continue; }
            M.Collide(go);
            if (!part) M.Static(go);     // a bought upgrade rises, so its props are not static
            if (Houses.Contains(p.asset))
                M.PointLight(env, p.asset + "_inside", M.U(p.pos) + Vector3.up * 2.2f, new Color(1f, 0.78f, 0.48f), 5f, 2f);
            if (p.asset == "struct_api_unggun")
                M.PointLight(part ?? env, "campfire_light", M.U(p.pos) + Vector3.up * 0.8f, new Color(1f, 0.55f, 0.2f), 7f, 3f);
        }
        M.Water(root.transform);
        Physics.SyncTransforms();

        // ---- points
        var points = new GameObject("Points").transform; points.SetParent(root.transform, false);
        Vector3 Ground(Vector3 p)
        {
            var ray = new Ray(p + Vector3.up * 1.2f, Vector3.down);
            float y = float.MinValue;
            foreach (var c in root.GetComponentsInChildren<Collider>()) if (c.Raycast(ray, out var h, 4f)) y = Mathf.Max(y, h.point.y);
            if (y == float.MinValue) throw new Exception("no ground under " + p);
            return new Vector3(p.x, y, p.z);
        }
        M.Spot Find(M.Spot[] list, string id) => list.First(s => s.id == id);

        var spawn = Find(data.spawns, "spawn_player");
        M.Point(points, PointId.PlayerSpawn, Ground(M.U(spawn.pos)), M.Yaw(spawn.rot_z_deg));
        var voss = Find(data.spawns, "spawn_voss");
        M.Point(points, PointId.VossSpot, Ground(M.U(voss.pos)), M.Yaw(voss.rot_z_deg));

        foreach (var t in new[] { (PointId.TerminalShop, "terminal_Shop"), (PointId.TerminalUpgrade, "terminal_Upgrade"),
                                  (PointId.TerminalMap, "terminal_Peta"), (PointId.TerminalSell, "terminal_Jual") })
        {
            var s = Find(data.terminals, t.Item2);
            var front = M.Yaw(s.rot_z_deg) * Vector3.forward;
            M.Point(points, t.Item1, Ground(M.U(s.pos) + front * 1.05f), Quaternion.LookRotation(-front));
            M.PointLight(env, t.Item2 + "_light", M.U(s.pos) + front * 0.55f + Vector3.up * 1.75f, new Color(1f, 0.72f, 0.28f), 5f, 1.8f);
        }
        var lab = data.objects.First(o => o.asset == "struct_lab");
        var labFront = M.Yaw(lab.rot_deg[2]) * Vector3.forward;
        M.PointLight(env, "lab_light", M.U(lab.pos) + labFront * 3.0f + Vector3.up * 2.4f, new Color(1f, 0.8f, 0.5f), 8f, 3f);

        // the JSON trigger sits on the deck edge; BoardFerry is the pier end of the gangplank, 1.35 m south of it
        var board = Find(data.spawns, "trigger_naik_feri");
        M.Point(points, PointId.BoardFerry, Ground(M.U(board.pos[0], board.pos[1] - 1.35f, board.pos[2])), M.Yaw(board.rot_z_deg));

        var ferryT = world.ferry;
        M.Point(ferryT, PointId.FerrySpawn, ferryT.TransformPoint(new Vector3(0f, 0.8f, 0f)), ferryT.rotation);

        // camera pose (eye height), not a floor point
        Vector3 eye = M.U(1.4f, -5.5f, 2.5f), look = M.U(-12f, 10f, 3.4f);
        M.Point(points, PointId.IslandView, eye, Quaternion.LookRotation(look - eye));
        M.Point(points, PointId.FerryDepartTarget, M.U(62f, -1f, 0f), M.Yaw(90f));

        // Props the upgrades add. Placed after the points, so they cannot lift one of them.
        void Extra(string group, string asset, float x, float y, float yaw, float scale = 1)
        {
            var p = new M.Placed { name = "extra_" + asset, asset = asset, @object = asset, pos = new[] { x, y, 0f },
                rot_deg = new[] { 0f, 0f, yaw }, scale = new[] { scale, scale, scale } };
            var go = M.Place(p, groups[group]);
            // a spot that is off the land (water edge) moves to the nearest ground around it
            var at = go.transform.position;
            foreach (var d in new[] { Vector2.zero, new Vector2(1, 0), new Vector2(-1, 0), new Vector2(0, 1), new Vector2(0, -1), new Vector2(1.5f, 1.5f), new Vector2(-1.5f, -1.5f) })
            {
                try { go.transform.position = Ground(at + new Vector3(d.x, 0, d.y)); break; }
                catch (Exception) { if (d.x == -1.5f) throw; }
            }
            M.Collide(go);
        }
        Extra("Shop 2", "struct_peti", -13.2f, 20.6f, 30);
        Extra("Shop 2", "struct_peti", -12.4f, 22.6f, 110);
        Extra("Shop 2", "struct_lampu_jalan", -14.6f, 16.2f, 0);
        Extra("Shop 3", "struct_pagar", -4.0f, 12.8f, 0);
        Extra("Shop 3", "struct_pagar", -2.5f, 12.8f, 0);
        Extra("Shop 3", "struct_lampu_jalan", -0.5f, 14.8f, 0);
        Extra("Sorting Rack 2", "struct_upgrade_rak", -25.0f, -13.5f, 93.4f);
        Extra("Sorting Rack 2", "struct_upgrade_rak", -25.0f, -7.5f, 93.4f);
        Extra("Radar Upgrade", "struct_menara_radio", -23.0f, 12.5f, 0, 0.6f);
        Extra("Lounge", "struct_bangku", 19.6f, -30.6f, 200);
        Extra("Sturdy Bag 2", "struct_jemuran", -14.0f, -32.0f, 90);

        MiniGameSpots(root.transform, data.spawns, targets.ToArray(), Ground);
        Signs(root.transform, data);
        WorldBuildMood.ForIsland(root, world);
        WorldBuild.Save(root, WorldBuild.Prefabs + "BaseIsland.prefab");
    }

    static readonly string[] Houses = { "struct_pos_peta", "struct_toko", "struct_gudang", "struct_bengkel", "struct_lab", "struct_barak" };
    // The entry names of UpgradeView (Screen_Upgrades.prefab); each one is a group of the island.
    static readonly string[] UpgradeNames = { "Shop 2", "Shop 3", "Oxygen Compressor", "Clinic", "Sorting Rack 1", "Sorting Rack 2",
        "Radar Upgrade", "Lounge", "Sturdy Bag 1", "Sturdy Bag 2" };

    // The group an authored prop belongs to, or null for the rest of the island.
    static Transform UpgradeOf(M.Placed p, Dictionary<string, Transform> groups)
    {
        switch (p.asset)
        {
            case "struct_upgrade_kompresor": return groups["Oxygen Compressor"];
            case "struct_upgrade_klinik": return groups["Clinic"];
            case "struct_upgrade_rak": return groups["Sorting Rack 1"];
            case "struct_api_unggun": return groups["Lounge"];
            case "struct_jemuran": return groups["Sturdy Bag 1"];
            // the bench by the campfire
            case "struct_bangku" when Mathf.Abs(p.pos[0] - 17.5f) < 0.01f && Mathf.Abs(p.pos[1] + 26.7f) < 0.01f: return groups["Lounge"];
        }
        return null;
    }
    // A name tag over every building, in the colour of its roof.
    static void Signs(Transform root, M.MapData data)
    {
        var group = new GameObject("Signs").transform; group.SetParent(root, false);
        foreach (var (asset, title, colour) in new[] {
            ("struct_toko", UIStrings.Shop, "#B24A38"), ("struct_gudang", UIStrings.Sell, "#4C7C34"), ("struct_bengkel", UIStrings.Upgrades, "#46649A"),
            ("struct_pos_peta", UIStrings.Map, "#D6A43C"), ("struct_lab", UIStrings.VossLab, "#E4E0D2"), ("struct_barak", UIStrings.Barracks, "#966272") })
        {
            var house = data.objects.First(o => o.asset == asset);
            var sign = new GameObject("Sign " + title).AddComponent<WorldSign>();
            sign.transform.SetParent(group, false);
            sign.transform.position = M.U(house.pos) + Vector3.up * 4.9f;
            sign.title = title;
            sign.color = M.Hex(colour);
        }
    }

    // The magnet only lifts things with iron in them.
    static readonly string[] Magnetic = { "junk_kaleng", "junk_pipa_besi", "junk_aki_mobil", "junk_tv", "junk_drum_minyak" };

    // The places the mini games are played at, with every model they show (hidden until then).
    static void MiniGameSpots(Transform root, M.Spot[] spots, GameObject[] targets, Func<Vector3, Vector3> ground)
    {
        var group = new GameObject("MiniGames").transform; group.SetParent(root, false);
        M.Spot Find(string id) => spots.First(s => s.id == id);
        GameObject Model(string asset, Transform parent, Vector3 at, float yaw)
        {
            var go = WorldBuild.Spawn(asset, parent);
            go.transform.SetPositionAndRotation(at, M.Yaw(yaw));
            go.SetActive(false);
            return go;
        }
        MiniGameSpot Spot(MiniGameKind kind, string id)
        {
            var s = Find(id);
            var go = new GameObject(id);
            go.transform.SetParent(group, false);
            go.transform.SetPositionAndRotation(ground(M.U(s.pos)), M.Yaw(s.rot_z_deg));
            var spot = go.AddComponent<MiniGameSpot>();
            spot.kind = kind;
            spot.models = new GameObject[0]; spot.ids = new string[0]; spot.cove = new GameObject[0];
            return spot;
        }

        var range = Spot(MiniGameKind.Range, "mg_range");
        range.models = targets;
        range.tool = Model("weapon_harpoon", range.transform, range.transform.position, 0);
        range.extra = Model("weapon_tombak", range.transform, range.transform.position, 0);

        var fishing = Spot(MiniGameKind.Fishing, "mg_fishing");
        var water = M.U(Find("mg_fishing_water").pos);
        fishing.tool = Model("mg_magnet", fishing.transform, water, 0);
        fishing.ids = Magnetic;
        fishing.models = Magnetic.Select(id => Model(id, fishing.transform, water, 30)).ToArray();
        // A thin line from the reel on the pier post; the game stretches it along +Z.
        var rope = new GameObject("Rope");
        rope.transform.SetParent(fishing.transform, false);
        rope.transform.position = M.U(Find("mg_fishing_reel").pos);
        var line = GameObject.CreatePrimitive(PrimitiveType.Cube);
        UnityEngine.Object.DestroyImmediate(line.GetComponent<Collider>());
        line.transform.SetParent(rope.transform, false);
        line.transform.localPosition = new Vector3(0, 0, 0.5f);
        line.transform.localScale = new Vector3(0.025f, 0.025f, 1);
        const string RopeMat = WorldBuild.Mats + "mat_tali.mat";
        var mat = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(RopeMat);
        if (!mat)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = M.Hex("#C9AE82") };
            UnityEditor.AssetDatabase.CreateAsset(mat, RopeMat);
        }
        line.GetComponent<MeshRenderer>().sharedMaterial = mat;
        rope.SetActive(false);
        fishing.extra = rope;

        var sorting = Spot(MiniGameKind.Sorting, "mg_sort");
        var table = Find("mg_sort_item");
        sorting.ids = WorldBuild.Junk;
        sorting.models = WorldBuild.Junk.Select(id =>
        {
            var go = Model(id, sorting.transform, M.U(table.pos), table.rot_z_deg + 90);
            go.SetActive(true);
            Bounds Box()
            {
                var all = go.GetComponentsInChildren<Renderer>();
                var b = all[0].bounds;
                foreach (var r in all) b.Encapsulate(r.bounds);
                return b;
            }
            var size = Box().size;
            // Big pieces are shown as small samples so they fit on the table.
            go.transform.localScale *= Mathf.Min(1, 0.55f / Mathf.Max(size.x, size.y, size.z));
            var box = Box();
            var at = M.U(table.pos);
            go.transform.position += new Vector3(at.x - box.center.x, at.y - box.min.y, at.z - box.center.z);
            go.SetActive(false);
            return go;
        }).ToArray();

        for (int i = 0; spots.Any(s => s.id == "mg_garden_" + i); i++)
        {
            var plot = Spot(MiniGameKind.Garden, "mg_garden_" + i);
            var soil = M.U(Find($"mg_garden_{i}_soil").pos);
            plot.models = new[] { 1, 2, 3 }.Select(n => Model("mg_tanaman_" + n, plot.transform, soil, 0)).ToArray();
        }

        var coveRoot = new GameObject("Cove").transform; coveRoot.SetParent(group, false);
        var cove = spots.Where(s => s.id.StartsWith("cove_")).OrderBy(s => s.id, StringComparer.Ordinal)
            .Select((s, i) => Model("mg_bakau_3", coveRoot, M.U(s.pos), i * 67)).ToArray();
        for (int i = 0; spots.Any(s => s.id == "mg_nursery_" + i); i++)
        {
            var tub = Spot(MiniGameKind.Nursery, "mg_nursery_" + i);
            var top = M.U(Find($"mg_nursery_{i}_water").pos);
            tub.models = new[] { 1, 2 }.Select(n => Model("mg_bakau_" + n, tub.transform, top, 0)).ToArray();
            tub.cove = cove;
        }
        Debug.Log($"WORLD: mini game spots {group.GetComponentsInChildren<MiniGameSpot>().Length}, targets {targets.Length}, cove {cove.Length}");
    }
}
