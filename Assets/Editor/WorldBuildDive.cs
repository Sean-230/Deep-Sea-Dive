using System.Linq;
using DeepSeaDive.Game;
using UnityEngine;
using M = WorldBuildMap;

// The four dive maps as fixed layouts from Map Scene/*.json. DiveSite.prefab (Plastic Cove) is also the Tutorial map.
public static class WorldBuildDive
{
    public static readonly string[] Scenes = { "Map1_TelukPlastik", "Map2_KarangMati", "Map3_KuburanKapal", "Map4_Palung" };
    public static readonly string[] Names = { "DiveSite", "DiveSite_Karang", "DiveSite_Kapal", "DiveSite_Palung" };
    static readonly float[] Half = { 39f, 49f, 49f, 59f }, Depth = { 12f, 20f, 30f, 50f };
    // Each map is stretched about its middle: 1.22 times wider each way, 1.5 times the area. Decoration counts follow (WorldBuildLife).
    public const float Grow = 1.22f;
    static readonly string[] OnBoard = { "struct_feri", "struct_area_kargo", "struct_rak_feri" };
    public const float RockTop = -0.4f;     // boundary rocks stay under the surface: above water it is open sea

    public static void Build()
    {
        for (int i = 0; i < Scenes.Length; i++) Build(i);
    }

    // The dive maps alone, without importing every model again.
    public static void Maps()
    {
        Build();
        UnityEditor.AssetDatabase.SaveAssets();
        Debug.Log("WORLD: maps done");
    }

    static void Build(int map)
    {
        var data = M.Load(Scenes[map]);
        Stretch(data);
        float halfExtent = Half[map] * Grow;
        var root = new GameObject(Names[map]);
        var world = root.AddComponent<WorldRoot>();
        var look = WorldBuildMood.Maps[map];
        world.air = look.air;
        world.water = look.water;
        world.waterY = 0f; world.halfExtent = new Vector2(halfExtent, halfExtent);
        world.preferOpenSeaDeparture = map == 1;  // Dead Reef has tall spires on the north horizon
        world.sun = M.Sun(root.transform, world.air);

        var env = new GameObject("Environment").transform; env.SetParent(root.transform, false);
        var ferry = new GameObject("Ferry").transform; ferry.SetParent(root.transform, false);
        world.ferry = ferry;
        WorldBuildMood.Feel(ferry);
        float floor = 0f;
        if (map == 3)       // the trench floor is one mesh of its own, authored 50 m down
        {
            var trench = WorldBuild.Spawn("map_jurang", env);
            trench.transform.position = M.U(0f, 0f, -Depth[map]);
            trench.transform.localScale = Vector3.Scale(trench.transform.localScale, new Vector3(Grow, 1f, Grow));
            M.Collide(trench); M.Static(trench);
            floor = trench.GetComponentInChildren<Renderer>().bounds.min.y;
        }
        foreach (var p in data.objects)
        {
            bool onFerry = OnBoard.Contains(p.asset);
            var go = M.Place(p, onFerry ? ferry : env);
            if (p.asset == "struct_feri") { go.AddComponent<MeshCollider>().sharedMesh = M.FerryCollision(); M.FerryGuards(go.transform); }
            else if (p.asset == "struct_area_kargo") M.CargoColliders(go);
            // GDD 18: the garbage mountain is solid; the slowing clumps (hazard_*) and the seaweed can be swum through
            else if (!p.asset.StartsWith("map_rumput") && !p.name.StartsWith("hazard_") && p.asset != "map_jaring_hantu") M.Collide(go);
            if (p.name.StartsWith("batas")) Submerge(go);
            if (!onFerry) M.Static(go);
            if (p.asset == "map_dasar_laut") floor = Mathf.Min(floor, go.GetComponentInChildren<Renderer>().bounds.min.y);
        }
        if (floor > -1f) floor = -Depth[map];
        world.seabedY = floor;
        M.Water(root.transform, WorldBuildMood.Sea(map));

        // tanks on the refill rack (penempatan.md), decoration only
        var rack = data.objects.Where(o => o.asset == "struct_rak_feri")      // rack B stands on the refill side
            .OrderBy(o => Vector3.Distance(M.U(o.pos), M.U(-0.72f, -2.55f, 0.8f))).First();
        var rackT = ferry.Find(rack.name);
        foreach (var x in new[] { 0.18f, 0.45f, 0.72f })
        {
            var tank = WorldBuild.Spawn("util_tabung", ferry, "rack_tank");
            tank.transform.position = rackT.TransformPoint(M.U(x, -0.02f, 0.441f));
            tank.transform.rotation = rackT.rotation;
        }

        // invisible boundary box, from under the sand to above a swimmer at the surface
        var walls = new GameObject("InvisibleWalls").transform; walls.SetParent(root.transform, false);
        float bottom = floor - 2f, top = 8f, edge = halfExtent + 0.25f;
        foreach (var dir in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
        {
            var box = walls.gameObject.AddComponent<BoxCollider>();
            box.center = dir * (edge + 0.5f) + Vector3.up * (bottom + top) * 0.5f;
            box.size = new Vector3(dir.x != 0 ? 1f : 2f * edge + 2f, top - bottom, dir.z != 0 ? 1f : 2f * edge + 2f);
        }

        // ---- ferry points (penempatan.md; Blender ferry coordinates). Stern with the cargo area is -Z, bow +Z.
        void OnFerry(PointId id, Vector3 pos, float unityYaw) => M.Point(ferry, id, pos, Quaternion.Euler(0f, unityYaw, 0f));
        OnFerry(PointId.FerrySpawn, M.U(0f, 0f, 0.8f), 0f);
        OnFerry(PointId.CargoArea, M.U(0f, 5.2f, 0.8f), 180f);
        OnFerry(PointId.GearRack, M.U(0.72f, -2.55f, 0.8f), -90f);   // stands in front of rack A (-X), facing it
        OnFerry(PointId.RefillRack, M.U(-0.72f, -2.55f, 0.8f), 90f); // rack B (+X)
        OnFerry(PointId.Helm, M.U(0.2f, -3.85f, 0.8f), 0f);          // wheel and Head Back button
        OnFerry(PointId.DivePoint, M.U(-2.65f, 1.4f, 0.8f), 90f);    // deck edge in the rail gap, facing out (+X)
        OnFerry(PointId.LadderTop, M.U(-2.1f, 1.4f, 0.8f), -90f);
        OnFerry(PointId.LadderBottom, M.U(-3.75f, 1.4f, -1.4f), -90f);
        // the chart table on the starboard deck, opposite the dive point (GDD 18.1)
        var table = WorldBuild.Spawn("struct_meja_peta", ferry, "ChartTable");
        table.transform.localPosition = M.U(2.05f, 1.0f, 0.8f);
        table.transform.localRotation = M.Yaw(90f);      // this model's sloping map faces Blender +Y, towards the reader
        M.Collide(table);
        OnFerry(PointId.ChartTable, M.U(1.15f, 1.0f, 0.8f), -90f);

        // ---- hazard markers from the map file; the game reads them while the diver swims (GDD 8, 18)
        var hazardRoot = new GameObject("Hazards").transform; hazardRoot.SetParent(root.transform, false);
        foreach (var h in data.hazards)
        {
            var marker = new GameObject(h.id).AddComponent<Hazard>();
            marker.transform.SetParent(hazardRoot, false);
            marker.transform.localPosition = M.U(h.pos);
            marker.type = h.type; marker.radius = h.radius;
        }

        // ---- water points
        var points = new GameObject("Points").transform; points.SetParent(root.transform, false);
        WorldPoint FromJson(PointId id, M.Spot s, int index) => M.Point(points, id, M.U(s.pos), M.Yaw(s.rot_z_deg), s.zone, index);
        int n = 0; foreach (var s in data.spawns.Where(s => s.type == "junk")) FromJson(PointId.JunkSpawn, s, ++n);
        n = 0; foreach (var s in data.spawns.Where(s => s.type == "tabung" && s.zone == "near")) FromJson(PointId.TankSpawn, s, ++n);
        FromJson(PointId.FragmentSpawn, data.spawns.Single(s => s.type == "fragment"), 0);
        n = 0; foreach (var s in data.spawns.Where(s => s.type == "enemy")) FromJson(PointId.EnemySpawn, s, ++n).what = s.enemy;
        Physics.SyncTransforms();
        if (map == 0) TutorialSpots(points, env);
        WorldBuildMood.ForMap(root, world, map, data, env);
        WorldBuildLife.ForMap(world, map, data, env);
        var mood = root.GetComponent<MapMood>();
        mood.chart = Chart(Names[map], world, ferry, halfExtent);
        mood.chartHalf = halfExtent;

        WorldBuild.Save(root, WorldBuild.Prefabs + Names[map] + ".prefab");
    }

    // The map file is drawn for the old size: every place and horizontal size grows by Grow about the origin, where the
    // ferry starts. Vertical numbers stay, so the seabed still meets the rocks and the wrecks keep their height.
    static void Stretch(M.MapData data)
    {
        foreach (var o in data.objects)
        {
            if (OnBoard.Contains(o.asset)) continue;
            o.pos[0] *= Grow; o.pos[1] *= Grow;
            o.scale[0] *= Grow; o.scale[1] *= Grow;
        }
        foreach (var s in data.spawns) { s.pos[0] *= Grow; s.pos[1] *= Grow; }
        foreach (var h in data.hazards) { h.pos[0] *= Grow; h.pos[1] *= Grow; h.radius *= Grow; }
    }

    static void TutorialSpots(Transform points, Transform env)
    {
        // the JSON has no near-zone puffer, so the tutorial enemy gets its own spot: 11 m out, 8 m down
        var enemy = M.U(9f, 6.4f, -8f);
        M.Point(points, PointId.EnemySpawn, enemy, Quaternion.LookRotation(new Vector3(-enemy.x, 0f, -enemy.z)), "near");
        var pipe = M.U(8.6f, 4.6f, 0f);
        float sand = float.MinValue;
        foreach (var c in env.GetComponentsInChildren<Collider>())
            if (c.Raycast(new Ray(pipe + Vector3.up * -2f, Vector3.down), out var hit, 20f)) sand = Mathf.Max(sand, hit.point.y);
        M.Point(points, PointId.PipeSpawn, new Vector3(pipe.x, sand + 0.3f, pipe.z), Quaternion.identity, "near");

    }

    // The map from above as a sonar chart: depth in blues, lit from the north-west, a 10 m grid. The ferry is left out
    // because it moves; the chart draws it as a marker.
    static Texture2D Chart(string name, WorldRoot world, Transform ferry, float half)
    {
        const int Size = 512;
        var heights = new float[Size, Size];
        float floor = world.seabedY;
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                var from = new Vector3(-half + (x + 0.5f) * 2 * half / Size, 40, -half + (y + 0.5f) * 2 * half / Size);
                float top = floor;
                foreach (var hit in Physics.RaycastAll(from, Vector3.down, 200, ~0, QueryTriggerInteraction.Ignore))
                    if (!hit.transform.IsChildOf(ferry) && hit.collider is not BoxCollider) top = Mathf.Max(top, hit.point.y);
                heights[x, y] = Mathf.Min(top, world.waterY);
            }
        var image = new Texture2D(Size, Size, TextureFormat.RGB24, false);
        Color deep = new Color(0.03f, 0.09f, 0.15f), shallow = new Color(0.16f, 0.44f, 0.5f), high = new Color(0.78f, 0.86f, 0.8f);
        float metre = Size / (2 * half);
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float h = heights[x, y];
                float dx = heights[Mathf.Min(x + 1, Size - 1), y] - heights[Mathf.Max(x - 1, 0), y];
                float dy = heights[x, Mathf.Min(y + 1, Size - 1)] - heights[x, Mathf.Max(y - 1, 0)];
                var normal = new Vector3(-dx * metre * 0.5f, 1, -dy * metre * 0.5f).normalized;
                float light = Mathf.Clamp01(Vector3.Dot(normal, new Vector3(-0.5f, 0.75f, 0.45f).normalized));
                float depth = Mathf.InverseLerp(floor, world.waterY, h);
                var c = Color.Lerp(deep, shallow, Mathf.Sqrt(depth));
                if (h > floor + 0.8f) c = Color.Lerp(c, high, 0.35f + 0.45f * depth);      // things on the seabed stand out
                c *= 0.55f + 0.6f * light;
                float wx = (x + 0.5f) / metre - half, wy = (y + 0.5f) / metre - half;
                if (Mathf.Abs(wx - Mathf.Round(wx / 10) * 10) < 0.5f / metre * 1.2f || Mathf.Abs(wy - Mathf.Round(wy / 10) * 10) < 0.5f / metre * 1.2f)
                    c = Color.Lerp(c, new Color(0.5f, 0.75f, 0.8f), 0.18f);
                c.a = 1;
                image.SetPixel(x, y, c);
            }
        var path = "Assets/Art/Mood/chart_" + name + ".png";
        System.IO.File.WriteAllBytes(path, image.EncodeToPNG());
        Object.DestroyImmediate(image);
        UnityEditor.AssetDatabase.ImportAsset(path);
        var importer = (UnityEditor.TextureImporter)UnityEditor.AssetImporter.GetAtPath(path);
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.textureCompression = UnityEditor.TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();
        return UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // Flattens a boundary rock about its origin until its highest vertex is at RockTop.
    static void Submerge(GameObject go)
    {
        float top = go.GetComponentsInChildren<MeshFilter>().Max(f => f.sharedMesh.vertices.Max(v => f.transform.TransformPoint(v).y));
        if (top <= RockTop) return;
        var scale = go.transform.localScale;
        scale.y *= (RockTop - go.transform.position.y) / (top - go.transform.position.y);
        go.transform.localScale = scale;
    }
}
