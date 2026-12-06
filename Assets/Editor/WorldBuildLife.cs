using System;
using System.Collections.Generic;
using System.Linq;
using DeepSeaDive.Game;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using M = WorldBuildMap;

// What makes each dive map worth looking at: one landmark nobody forgets, plants and corals over the sand, and animals.
// All shapes are made here; every seed is fixed, so a map is the same each time it is built.
// Solid landmarks keep clear of every spawn point; the rest has no colliders, so nothing about the dives changes.
public static class WorldBuildLife
{
    public const float Clear = 1.6f;        // metres from any solid landmark part to a spawn point

    static System.Random rng;
    static Transform env, group;
    static WorldRoot world;
    static int map;
    static List<Vector3> points;            // spawn points and hazards
    static List<Vector3> taken;             // landmark places: xyz = centre
    static Dictionary<(int, int), Kit> chunks;
    static Material plant;

    static float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
    static Color H(string hex, float glow = 0) { var c = M.Hex(hex); c.a = glow; return c; }
    static Color Pick(params Color[] from) => from[rng.Next(from.Length)];

    // ---------------------------------------------------------------- mesh kit

    class Kit
    {
        public readonly List<Vector3> v = new List<Vector3>();
        public readonly List<Color> c = new List<Color>();
        public readonly List<Vector2> uv = new List<Vector2>();
        public Matrix4x4 at = Matrix4x4.identity;

        public void Tri(Vector3 a, Vector3 b, Vector3 d, Color ca, Color cb, Color cd, float sa = 0, float sb = 0, float sd = 0)
        {
            v.Add(at.MultiplyPoint3x4(a)); v.Add(at.MultiplyPoint3x4(b)); v.Add(at.MultiplyPoint3x4(d));
            c.Add(Linear(ca)); c.Add(Linear(cb)); c.Add(Linear(cd));
            uv.Add(new Vector2(sa, 0)); uv.Add(new Vector2(sb, 0)); uv.Add(new Vector2(sd, 0));
        }

        static Color Linear(Color k) { var l = k.linear; l.a = k.a; return l; }

        public void Quad(Vector3 a, Vector3 b, Vector3 d, Vector3 e, Color ca, Color cb, float sa = 0, float sb = 0)
        {
            Tri(a, b, d, ca, ca, cb, sa, sa, sb);
            Tri(a, d, e, ca, cb, cb, sa, sb, sb);
        }

        // A pipe along a path; a radius of 0 at an end makes a point.
        public void Tube(Vector3[] path, Func<float, float> radius, int sides, Color from, Color to, float swayTop = 0, bool caps = true)
        {
            var rings = new Vector3[path.Length][];
            Vector3 up = Vector3.right;
            for (int i = 0; i < path.Length; i++)
            {
                var dir = (path[Mathf.Min(i + 1, path.Length - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
                up = Vector3.ProjectOnPlane(up, dir).normalized;
                if (up.sqrMagnitude < 0.01f) up = Vector3.ProjectOnPlane(Vector3.forward, dir).normalized;
                var side = Vector3.Cross(dir, up);
                float r = radius(i / (path.Length - 1f));
                rings[i] = new Vector3[sides];
                for (int k = 0; k < sides; k++)
                {
                    float a = k * Mathf.PI * 2 / sides;
                    rings[i][k] = path[i] + (up * Mathf.Cos(a) + side * Mathf.Sin(a)) * r;
                }
            }
            for (int i = 0; i + 1 < path.Length; i++)
            {
                float t0 = i / (path.Length - 1f), t1 = (i + 1) / (path.Length - 1f);
                Color c0 = Color.Lerp(from, to, t0), c1 = Color.Lerp(from, to, t1);
                for (int k = 0; k < sides; k++)
                {
                    int n = (k + 1) % sides;
                    Quad(rings[i][k], rings[i][n], rings[i + 1][n], rings[i + 1][k], c0, c1, swayTop * t0 * t0, swayTop * t1 * t1);
                }
            }
            if (!caps) return;
            for (int k = 0; k < sides; k++)
            {
                int n = (k + 1) % sides, e = path.Length - 1;
                Tri(path[0], rings[0][n], rings[0][k], from, from, from);
                Tri(path[e], rings[e][k], rings[e][n], to, to, to, swayTop, swayTop, swayTop);
            }
        }

        // A lumpy ball, squashed by 'size'. 'from' 0 = whole ball, 0.5 = only the upper half.
        public void Ball(Vector3 centre, Vector3 size, int sides, int rows, Color low, Color high, float lump = 0, float from = 0, float sway = 0)
        {
            Vector3 P(int row, int k)
            {
                float lat = Mathf.Lerp(-Mathf.PI / 2 + Mathf.PI * from, Mathf.PI / 2, row / (float)rows), lon = (k % sides) * Mathf.PI * 2 / sides + row * 0.4f;
                var d = new Vector3(Mathf.Cos(lat) * Mathf.Cos(lon), Mathf.Sin(lat), Mathf.Cos(lat) * Mathf.Sin(lon));
                float n = 1 + lump * (Mathf.PerlinNoise(d.x * 2.3f + centre.x + 40, d.z * 2.3f + d.y * 1.7f + centre.z + 40) * 2 - 1);
                return centre + Vector3.Scale(d, size) * n;
            }
            for (int r = 0; r < rows; r++)
            {
                Color a = Color.Lerp(low, high, r / (float)rows), b = Color.Lerp(low, high, (r + 1f) / rows);
                for (int k = 0; k < sides; k++) Quad(P(r, k), P(r, k + 1), P(r + 1, k + 1), P(r + 1, k), a, b, sway, sway);
            }
        }

        public void Box(Vector3 centre, Vector3 size, Color col, Color top)
        {
            Vector3 P(int i) => centre + Vector3.Scale(size / 2, new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2 & 1) * 2 - 1));
            foreach (var f in new[] { new[] { 0, 1, 3, 2 }, new[] { 5, 4, 6, 7 }, new[] { 4, 0, 2, 6 }, new[] { 1, 5, 7, 3 }, new[] { 2, 3, 7, 6 }, new[] { 4, 5, 1, 0 } })
                Quad(P(f[0]), P(f[1]), P(f[2]), P(f[3]), f[0] == 2 ? top : col, f[0] == 2 || f[2] == 3 || f[2] == 7 ? top : col);
        }

        // A leaf or blade: two triangles folded along the middle.
        public void Blade(Vector3 foot, Vector3 tip, float width, Color low, Color high, float s0, float s1)
        {
            var side = Vector3.Cross(tip - foot, Mathf.Abs((tip - foot).normalized.y) > 0.9f ? Vector3.forward : Vector3.up).normalized * width;
            var mid = Vector3.Lerp(foot, tip, 0.45f);
            Tri(foot, mid + side, tip, low, low, high, s0, (s0 + s1) / 2, s1);
            Tri(foot, tip, mid - side, low, high, low, s0, s1, (s0 + s1) / 2);
        }

        public Mesh Save(string name)
        {
            var m = M.MeshAsset("life_" + name, v.ToArray(), Enumerable.Range(0, v.Count).ToArray());
            m.SetColors(c);
            m.SetUVs(0, uv);
            m.RecalculateNormals();     // no shared vertices, so the faces stay flat
            m.RecalculateBounds();
            EditorUtility.SetDirty(m);
            return m;
        }
    }

    static Material Mat(string name, float glow = 1, float rim = 0, float sway = 0.35f, float wiggle = 0, float rate = 8, float flap = 0, float pulse = 0, Color? tint = null, float stroke = 0)
    {
        var mat = WorldBuild.Material("mat_life_" + name, "DeepSeaDive/Life");
        mat.SetColor("_Tint", tint ?? Color.white);
        mat.SetFloat("_Glow", glow); mat.SetFloat("_Rim", rim); mat.SetFloat("_Sway", sway);
        mat.SetFloat("_Wiggle", wiggle); mat.SetFloat("_WiggleRate", rate); mat.SetFloat("_Flap", flap); mat.SetFloat("_Pulse", pulse); mat.SetFloat("_Stroke", stroke);
        mat.enableInstancing = true;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static Vector3[] Path(int n, Func<float, Vector3> at) => Enumerable.Range(0, n).Select(i => at(i / (n - 1f))).ToArray();

    // ---------------------------------------------------------------- entry

    public static void ForMap(WorldRoot root, int index, M.MapData data, Transform environment)
    {
        map = index;
        world = root;
        env = environment;
        rng = new System.Random(900 + index);
        group = new GameObject("Life").transform;
        group.SetParent(root.transform, false);
        chunks = new Dictionary<(int, int), Kit>();
        taken = new List<Vector3>();
        points = root.GetComponentsInChildren<WorldPoint>().Where(p => !p.transform.IsChildOf(root.ferry)).Select(p => p.transform.position)
            .Concat(data.hazards.Select(h => M.U(h.pos))).ToList();
        plant = Mat("tumbuhan", glow: 1.6f);
        if (index == 0) Cove(); else if (index == 1) Reef(); else if (index == 2) Graveyard(); else Trench();
        int n = 0;
        foreach (var pair in chunks.OrderBy(p => p.Key))
            Put($"Plants{n}", pair.Value.Save($"m{index}_{n++}"), plant, group, Vector3.zero, Quaternion.identity);
    }

    static GameObject Put(string name, Mesh mesh, Material mat, Transform parent, Vector3 at, Quaternion turn, bool still = true, bool shadows = true)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(at, turn);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        if (still) M.Static(go);
        return go;
    }

    // The sand under a place; false on a rock, wreck or outside.
    static bool Sand(float x, float z, out Vector3 at)
    {
        at = default;
        float edge = world.halfExtent.x - 2;
        if (Mathf.Abs(x) > edge || Mathf.Abs(z) > edge) return false;
        var hits = Physics.RaycastAll(new Vector3(x, -0.6f, z), Vector3.down, 120, ~0, QueryTriggerInteraction.Ignore)
            .Where(h => !h.collider.transform.IsChildOf(world.ferry)).OrderByDescending(h => h.point.y).ToArray();
        if (hits.Length == 0) return false;
        var top = hits[0];
        at = top.point;
        return top.collider.name.StartsWith("map_dasar") || top.collider.transform.root != top.collider.transform && Under(top.collider.transform, "map_dasar", "map_jurang", "dasar");
    }

    static bool Under(Transform t, params string[] names)
    {
        for (; t; t = t.parent) if (names.Any(n => t.name.StartsWith(n))) return true;
        return false;
    }

    static bool Free(Vector3 at, float radius) => points.All(p => (p - at).magnitude > radius) && taken.All(p => new Vector2(p.x - at.x, p.z - at.z).magnitude > radius + 3);

    // The chunk mesh this plant goes into, set to its place.
    static Kit Plant(Vector3 at, float scale = 1, float tilt = 4)
    {
        var key = (Mathf.FloorToInt(at.x / 25), Mathf.FloorToInt(at.z / 25));
        if (!chunks.TryGetValue(key, out var kit)) chunks[key] = kit = new Kit();
        kit.at = Matrix4x4.TRS(at, Quaternion.Euler(R(-tilt, tilt), R(0, 360), R(-tilt, tilt)), Vector3.one * scale);
        return kit;
    }

    // Tries places around a centre (or the whole map) until 'count' stood on free sand.
    // The map is Grow times wider each way: the same decoration per square metre needs Grow squared as many.
    static int Density(int count) => Mathf.RoundToInt(count * WorldBuildDive.Grow * WorldBuildDive.Grow);

    static int Scatter(int count, Vector3? centre, float spread, float clear, Action<Vector3> make)
    {
        count = Density(count);
        int made = 0;
        float edge = world.halfExtent.x - 3;
        for (int i = 0; i < count * 6 && made < count; i++)
        {
            float a = R(0, Mathf.PI * 2), d = Mathf.Sqrt(R(0, 1)) * spread;
            float x = centre.HasValue ? centre.Value.x + Mathf.Cos(a) * d : R(-edge, edge), z = centre.HasValue ? centre.Value.z + Mathf.Sin(a) * d : R(-edge, edge);
            if (!Sand(x, z, out var at) || !Free(at, clear)) continue;
            make(at);
            made++;
        }
        return made;
    }

    // Middles of groves and gardens, spread over the map.
    static List<Vector3> Places(int count, float apart, float near = 7)
    {
        count = Density(count);
        var found = new List<Vector3>();
        for (int i = 0; i < 900 && found.Count < count; i++)
        {
            float e = world.halfExtent.x - 7;
            if (!Sand(R(-e, e), R(-e, e), out var at) || new Vector2(at.x, at.z).magnitude < near) continue;
            if (found.All(p => (p - at).magnitude > apart) && taken.All(p => (p - at).magnitude > apart * 0.6f)) found.Add(at);
        }
        return found;
    }

    // Puts a solid landmark where none of its parts blocks a spawn point and it cuts least into the rocks.
    static Transform Landmark(string name, Kit kit, Material mat, Vector2 wish, float search, float sink = 0.3f, bool solid = true, Quaternion? lean = null)
    {
        var mesh = kit.Save(name);
        var sample = kit.v.Where((_, i) => i % 5 == 0).ToArray();
        Vector3 best = default; Quaternion bestTurn = Quaternion.identity; float bestScore = float.MinValue;
        for (int i = 0; i < 700; i++)
        {
            float a = R(0, Mathf.PI * 2), d = Mathf.Sqrt(R(0, 1)) * search;
            if (!Sand(wish.x + Mathf.Cos(a) * d, wish.y + Mathf.Sin(a) * d, out var at)) continue;
            at.y -= sink;
            var turn = Quaternion.Euler(0, R(0, 360), 0) * (lean ?? Quaternion.identity);
            float nearest = 99, edge = world.halfExtent.x - 1;
            int cuts = 0;
            bool outside = false;
            foreach (var s in sample)
            {
                var w = at + turn * s;
                if (Mathf.Abs(w.x) > edge || Mathf.Abs(w.z) > edge || w.y > -1.2f) { outside = true; break; }
                foreach (var p in points) nearest = Mathf.Min(nearest, (p - w).sqrMagnitude);
            }
            if (outside || solid && nearest < Clear * Clear * 1.6f) continue;
            for (int k = 0; k < sample.Length; k += 4)
            {
                var w = at + turn * sample[k];
                if (Physics.OverlapSphere(w, 0.4f).Any(c => !Under(c.transform, "map_dasar", "map_jurang", "dasar"))) cuts++;
            }
            float score = -cuts * 1.5f - d * 0.15f - taken.Count(t => (t - at).magnitude < 14) * 40;
            if (score > bestScore) { bestScore = score; best = at; bestTurn = turn; }
        }
        if (bestScore == float.MinValue) throw new Exception("no place for landmark " + name + " on map " + map);
        var go = Put("Landmark_" + name, mesh, mat, group, best, bestTurn);
        if (solid) go.AddComponent<MeshCollider>().sharedMesh = mesh;
        Physics.SyncTransforms();
        taken.Add(best);
        Debug.Log($"LIFE: {name} on map {map} at {best}, score {bestScore:0.0}");
        return go.transform;
    }

    static void Lamp(Transform at, Vector3 local, Color colour, float range, float power) => M.PointLight(group, "life_light", at.TransformPoint(local), colour, range, power);

    // ---------------------------------------------------------------- plants and corals

    static void Grass(Kit k, Color low, Color high, float tall, int blades)
    {
        for (int i = 0; i < blades; i++)
        {
            float a = R(0, 6.28f), h = tall * R(0.6f, 1.2f);
            var foot = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * R(0, 0.35f);
            k.Blade(foot, foot * 1.6f + new Vector3(R(-0.1f, 0.1f), h, R(-0.1f, 0.1f)), 0.05f, low, high, 0, 0.5f);
        }
    }

    static void Kelp(Kit k, float tall, Color low, Color high)
    {
        float bend = R(0.2f, 0.8f), twist = R(0, 6);
        Vector3 At(float t) => new Vector3(Mathf.Sin(t * 3 + twist) * bend, t * tall, Mathf.Cos(t * 2.4f + twist) * bend - Mathf.Cos(twist) * bend);
        k.Tube(Path(6, At), t => Mathf.Lerp(0.05f, 0.02f, t), 4, low, high, 2.2f, false);
        int leaves = Mathf.RoundToInt(tall * 4.5f);
        for (int i = 1; i < leaves; i++)
        {
            float t = i / (float)leaves, s = 2.2f * t * t;
            float a = i * 2.4f;
            var foot = At(t);
            k.Blade(foot, foot + new Vector3(Mathf.Cos(a), 0.45f, Mathf.Sin(a)) * R(0.45f, 0.95f), 0.1f, low, Color.Lerp(low, high, 0.4f + t * 0.6f), s, s + 0.25f);
        }
    }

    static void Branches(Kit k, Vector3 from, Vector3 dir, float length, float thick, int depth, Color low, Color high)
    {
        var to = from + dir * length;
        k.Tube(new[] { from, (from + to) / 2 + new Vector3(R(-1, 1), R(-1, 1), R(-1, 1)) * length * 0.08f, to }, t => Mathf.Lerp(thick, thick * 0.65f, t), 4, low, Color.Lerp(low, high, depth == 0 ? 1 : 0.45f), 0, depth == 0);
        if (depth == 0) return;
        int n = 2 + rng.Next(2);
        for (int i = 0; i < n; i++)
            Branches(k, to, (dir + new Vector3(R(-0.8f, 0.8f), R(0.1f, 0.7f), R(-0.8f, 0.8f))).normalized, length * R(0.6f, 0.8f), thick * 0.65f, depth - 1, Color.Lerp(low, high, 0.3f), high);
    }

    static void Fan(Kit k, float size, Color low, Color high)
    {
        // a flat lace of ribs
        for (int i = 0; i < 11; i++)
        {
            float a = Mathf.Lerp(-1.15f, 1.15f, i / 10f), h = size * (1 - 0.3f * Mathf.Abs(a)) * R(0.85f, 1.1f);
            k.Tube(Path(4, t => new Vector3(Mathf.Sin(a * t) * h * t, Mathf.Cos(a * t) * h * t, 0)), t => Mathf.Lerp(0.07f, 0.015f, t) * size, 3, low, high, 0.2f, false);
            for (int j = 1; j < 4; j++)
            {
                float t = j / 4f;
                var p = new Vector3(Mathf.Sin(a * t) * h * t, Mathf.Cos(a * t) * h * t, 0);
                k.Blade(p, p + new Vector3(Mathf.Sin(a + 0.7f), Mathf.Cos(a + 0.7f), 0.1f) * size * 0.3f, 0.07f * size, low, high, 0.1f * t, 0.2f);
                k.Blade(p, p + new Vector3(Mathf.Sin(a - 0.7f), Mathf.Cos(a - 0.7f), -0.1f) * size * 0.3f, 0.07f * size, low, high, 0.1f * t, 0.2f);
            }
        }
    }

    static void Table(Kit k, float size, Color low, Color high)
    {
        k.Tube(new[] { Vector3.zero, Vector3.up * size * 0.45f }, t => size * Mathf.Lerp(0.22f, 0.14f, t), 6, low, low, 0, false);
        for (int layer = 0; layer < 2; layer++)
        {
            float r = size * (layer == 0 ? 1 : 0.6f), y = size * (0.45f + layer * 0.22f);
            for (int i = 0; i < 10; i++)
            {
                float a = i * 0.6283f, b = (i + 1) * 0.6283f;
                float ra = r * (0.85f + 0.2f * Mathf.PerlinNoise(i % 10 * 0.9f, layer * 5)), rb = r * (0.85f + 0.2f * Mathf.PerlinNoise((i + 1) % 10 * 0.9f, layer * 5));
                Vector3 pa = new Vector3(Mathf.Cos(a) * ra, y + size * 0.1f, Mathf.Sin(a) * ra), pb = new Vector3(Mathf.Cos(b) * rb, y + size * 0.1f, Mathf.Sin(b) * rb);
                k.Tri(new Vector3(0, y, 0), pb, pa, low, high, high);
                k.Tri(new Vector3(0, y - size * 0.12f, 0), pa, pb, low, high, high);
            }
        }
    }

    static void Tubes(Kit k, float size, Color low, Color high)
    {
        for (int i = 0, n = 4 + rng.Next(4); i < n; i++)
        {
            var foot = new Vector3(R(-0.5f, 0.5f), 0, R(-0.5f, 0.5f)) * size;
            float h = size * R(0.5f, 1.3f), w = size * R(0.12f, 0.2f);
            k.Tube(new[] { foot, foot + new Vector3(foot.x * 0.3f, h, foot.z * 0.3f), foot + new Vector3(foot.x * 0.3f, h * 0.8f, foot.z * 0.3f) },
                t => w * (t < 0.4f ? 0.8f : t < 0.8f ? 1.15f : 0.75f), 6, low, high, 0, false);
        }
    }

    static void Anemone(Kit k, float size, Color low, Color high)
    {
        k.Ball(Vector3.up * size * 0.1f, new Vector3(0.45f, 0.3f, 0.45f) * size, 7, 3, low, low, 0.1f, 0.4f);
        for (int i = 0; i < 18; i++)
        {
            float a = i * 2.4f, d = Mathf.Sqrt(i / 18f) * 0.45f * size;
            var foot = new Vector3(Mathf.Cos(a) * d, size * 0.3f, Mathf.Sin(a) * d);
            k.Tube(new[] { foot, foot * 1.25f + Vector3.up * size * 0.3f, foot * 1.6f + Vector3.up * size * R(0.45f, 0.65f) }, t => size * 0.05f * (1 - 0.6f * t), 3, low, high, 0.5f, true);
        }
    }

    static void Coral(Kit k, float size, Color colour, float glow)
    {
        Color low = Color.Lerp(colour, Color.black, 0.45f), high = Color.Lerp(colour, Color.white, 0.25f);
        low.a = glow * 0.25f; high.a = glow;
        switch (rng.Next(6))
        {
            case 0: Branches(k, Vector3.zero, Vector3.up, size * 0.45f, size * 0.09f, 3, low, high); break;
            case 1: Fan(k, size, low, high); break;
            case 2: Table(k, size * 0.9f, low, high); break;
            case 3: Tubes(k, size * 0.8f, low, high); break;
            case 4: Anemone(k, size * 0.9f, low, high); break;
            default: k.Ball(Vector3.up * size * 0.15f, new Vector3(0.6f, 0.5f, 0.6f) * size, 8, 5, low, high, 0.18f, 0.3f); break;
        }
    }

    static void Shell(Kit k, Color colour)
    {
        if (rng.Next(2) == 0)       // a starfish
            for (int i = 0; i < 5; i++)
            {
                float a = i * 1.2566f;
                k.Blade(new Vector3(0, 0.06f, 0), new Vector3(Mathf.Cos(a) * 0.3f, 0.02f, Mathf.Sin(a) * 0.3f), 0.07f, colour, colour, 0, 0);
            }
        else k.Ball(Vector3.zero, new Vector3(0.16f, 0.1f, 0.13f), 6, 3, colour, Color.Lerp(colour, Color.white, 0.4f), 0.1f, 0.5f);
    }

    static void Crystals(Kit k, float size, Color colour)
    {
        Color low = Color.Lerp(colour, Color.black, 0.5f), high = Color.Lerp(colour, Color.white, 0.35f);
        low.a = 0.5f; high.a = 1;
        for (int i = 0, n = 5 + rng.Next(4); i < n; i++)
        {
            var dir = new Vector3(R(-0.7f, 0.7f), 1, R(-0.7f, 0.7f)).normalized;
            if (i == 0) dir = new Vector3(R(-0.15f, 0.15f), 1, R(-0.15f, 0.15f)).normalized;
            float h = size * (i == 0 ? 1 : R(0.3f, 0.75f)), w = h * 0.13f;
            k.Tube(new[] { -dir * 0.2f, dir * h * 0.78f, dir * h }, t => t < 0.9f ? w * (1 - t * 0.3f) : 0.001f, 6, low, high, 0, false);
        }
    }

    static void Mushroom(Kit k, float size, Color colour)
    {
        Color stem = Color.Lerp(colour, new Color(0.75f, 0.8f, 0.85f), 0.6f), cap = colour, rim = Color.Lerp(colour, Color.white, 0.5f);
        stem.a = 0.15f; cap.a = 0.55f; rim.a = 1;
        var lean = new Vector3(R(-0.2f, 0.2f), 1, R(-0.2f, 0.2f)) * size;
        k.Tube(new[] { Vector3.zero, lean * 0.5f + new Vector3(0.05f, 0, 0), lean }, t => size * Mathf.Lerp(0.1f, 0.07f, t), 5, stem, stem, 0.1f, false);
        k.Ball(lean, new Vector3(0.45f, 0.34f, 0.45f) * size, 8, 3, rim, cap, 0.06f, 0.5f);
    }

    // ---------------------------------------------------------------- animals

    static Mesh FishMesh(string name, Color back, Color belly, Color stripe, float tall)
    {
        var k = new Kit();
        Vector3 nose = new Vector3(0, 0, 0.5f), tail = new Vector3(0, 0, -0.3f), top = new Vector3(0, 0.2f * tall, 0.1f), low = new Vector3(0, -0.18f * tall, 0.1f);
        foreach (var s in new[] { -1f, 1f })
        {
            var side = new Vector3(0.09f * s, 0, 0.12f);
            k.Tri(nose, top, side, stripe, back, stripe);
            k.Tri(nose, side, low, stripe, stripe, belly);
            k.Tri(tail, side, top, back, stripe, back);
            k.Tri(tail, low, side, back, belly, stripe);
        }
        k.Tri(tail, new Vector3(0, 0.17f * tall, -0.5f), new Vector3(0, -0.02f, -0.42f), back, stripe, back);
        k.Tri(tail, new Vector3(0, -0.02f, -0.42f), new Vector3(0, -0.17f * tall, -0.5f), back, back, stripe);
        k.Tri(top, new Vector3(0, 0.3f * tall, -0.08f), new Vector3(0, 0.06f, -0.15f), back, stripe, back);
        return k.Save(name);
    }

    static void School(string name, Mesh mesh, Vector3 at, int count, float radius, float height, float speed, float size, float glow = 0)
    {
        var go = new GameObject("School_" + name);
        go.transform.SetParent(group, false);
        go.transform.position = at;
        var s = go.AddComponent<FishSchool>();
        s.mesh = mesh;
        s.material = Mat("ikan_" + (glow > 0 ? "nyala" : "biasa"), glow: glow > 0 ? glow : 1, sway: 0, wiggle: 0.11f, rate: 13);
        s.count = count; s.radius = radius; s.height = height; s.speed = speed; s.size = size;
    }

    static Drifter Drift(string name, Mesh mesh, Material mat, Vector3 at, Vector2 oval, float speed, float bob, float scale)
    {
        var go = Put(name, mesh, mat, group, at, Quaternion.Euler(0, R(0, 360), 0), false, false);
        go.transform.localScale = Vector3.one * scale;
        var d = go.AddComponent<Drifter>();
        d.oval = oval; d.speed = speed; d.bob = bob; d.phase = R(0, 6.28f);
        return d;
    }

    static Mesh JellyMesh(string name, Color bell, Color tip)
    {
        var k = new Kit();
        Color rim = Color.Lerp(bell, Color.white, 0.5f);
        rim.a = 1; bell.a = 0.5f;
        k.Ball(Vector3.zero, new Vector3(0.5f, 0.42f, 0.5f), 10, 4, rim, bell, 0, 0.45f);
        for (int i = 0; i < 9; i++)
        {
            float a = i * 0.698f, d = i % 3 == 0 ? 0.15f : 0.4f;
            var foot = new Vector3(Mathf.Cos(a) * d, -0.05f, Mathf.Sin(a) * d);
            k.Tube(Path(5, t => foot + Vector3.down * t * (i % 3 == 0 ? 1.5f : 1.1f) + new Vector3(Mathf.Sin(t * 6 + i), 0, Mathf.Cos(t * 5 + i)) * 0.06f), t => 0.035f * (1 - t * 0.8f), 3, rim, tip, 0.6f, false);
        }
        return k.Save(name);
    }

    static void Jellies(int count, Mesh mesh, Material mat, Vector3 centre, float spread, float low, float high, float small, float big)
    {
        for (int i = 0; i < count; i++)
        {
            var at = centre + new Vector3(R(-spread, spread), 0, R(-spread, spread));
            at.y = R(low, high);
            Drift("Jelly", mesh, mat, at, Vector2.zero, 0, R(0.6f, 1.4f), R(small, big));
        }
    }

    // Sea turtle, head towards +z: a smooth domed shell with scute colours, a pale plastron, a head and four flippers.
    // Flipper tips carry uv.y = 1, which the shader strokes (Mat "penyu", stroke). Triangles are wound to the normals.
    public static Mesh TurtleMesh()
    {
        var vs = new List<Vector3>(); var ns = new List<Vector3>(); var cs = new List<Color>(); var uv = new List<Vector2>(); var tris = new List<int>();
        Color plate = H("#4F6E34"), plateLite = H("#6C8A44"), dark = H("#24361A"), seam = H("#BDB47A");
        Color plastron = H("#E8DCA6"), plastronEdge = H("#B3A46A"), back = H("#6E8E4E"), belly = H("#C9C58A"), beak = H("#3A3A26"), eye = H("#0B0F10");

        Color Lin(Color k) { var l = k.linear; l.a = k.a; return l; }

        void Tri(int a, int b, int c)
        {
            if (Vector3.Dot(Vector3.Cross(vs[b] - vs[a], vs[c] - vs[a]), ns[a] + ns[b] + ns[c]) < 0) (b, c) = (c, b);
            tris.Add(a); tris.Add(b); tris.Add(c);
        }

        // A grid over u, v in 0..1. f gives the point, a point inside the part (which fixes the normal's side), colour and flap weight.
        void Patch(int nu, int nv, Func<float, float, int, int, (Vector3 p, Vector3 o, Color c, float w)> f)
        {
            int first = vs.Count;
            for (int j = 0; j <= nv; j++)
                for (int i = 0; i <= nu; i++)
                {
                    float u = i / (float)nu, v = j / (float)nv, e = 0.002f;
                    var q = f(u, v, i, j);
                    var du = f(Mathf.Min(u + e, 1), v, i, j).p - f(Mathf.Max(u - e, 0), v, i, j).p;
                    var dv = f(u, Mathf.Min(v + e, 1), i, j).p - f(u, Mathf.Max(v - e, 0), i, j).p;
                    var n = Vector3.Cross(du, dv) * 1e4f;     // the cross of two 2 mm steps is under Unity's 1e-5 limit and would normalise to zero
                    n = n.sqrMagnitude > 1e-4f ? n.normalized : (q.p - q.o).normalized;
                    if (Vector3.Dot(n, q.p - q.o) < 0) n = -n;
                    vs.Add(q.p); ns.Add(n); cs.Add(Lin(q.c)); uv.Add(new Vector2(0, q.w));
                }
            int row = nu + 1;
            for (int j = 0; j < nv; j++)
                for (int i = 0; i < nu; i++)
                {
                    int a = first + j * row + i;
                    Tri(a, a + 1, a + row + 1); Tri(a, a + row + 1, a + row);
                }
        }

        // An ellipsoid from latitude la to lb (radians); colour runs from a at la to b at lb.
        void Ell(Vector3 c, Vector3 r, float la, float lb, Color a, Color b, int nu = 10, int nv = 6)
        {
            Patch(nu, nv, (u, v, i, j) =>
            {
                float lat = Mathf.Lerp(la, lb, v), lon = u * Mathf.PI * 2;
                var d = new Vector3(Mathf.Cos(lat) * Mathf.Cos(lon), Mathf.Sin(lat), Mathf.Cos(lat) * Mathf.Sin(lon));
                return (c + Vector3.Scale(d, r), c, Color.Lerp(a, b, v), 0f);
            });
        }

        // A paddle from root to tip: an oval section that thins towards the tip.
        void Flipper(Vector3 root, Vector3 tip, float chord, float thick)
        {
            Vector3 across = Vector3.Cross((tip - root).normalized, Vector3.up).normalized;
            Patch(8, 10, (u, v, i, j) =>
            {
                float g = Mathf.Pow(Mathf.Sin(Mathf.PI * (0.06f + 0.9f * v)), 0.5f), a = u * Mathf.PI * 2;
                Vector3 o = Vector3.Lerp(root, tip, v);
                Vector3 p = o + across * Mathf.Cos(a) * chord * g + Vector3.up * Mathf.Sin(a) * thick * g;
                return (p, o, Color.Lerp(belly, back, (Mathf.Sin(a) + 1) / 2), v);
            });
        }

        // Carapace: half-ellipse rings from the tail (s = 0) to the front (s = 1), a slight spine ridge, scutes in colour.
        Patch(16, 20, (t, s, i, j) =>
        {
            float g = Mathf.Max(0, Mathf.Sin(Mathf.PI * s));     // sin(pi) is a hair below 0: keeps Pow off negatives (NaN)
            float ws = Mathf.Pow(g, 0.45f) * (1.1f - 0.3f * s), hs = Mathf.Pow(g, 0.6f);
            float ang = t * Mathf.PI, x = 0.42f * ws * Mathf.Cos(ang);
            var p = new Vector3(x, 0.2f * hs * Mathf.Sin(ang) + 0.02f * hs * Mathf.Exp(-x * x / 0.002f), -0.62f + 1.24f * s);
            float ax = Mathf.Abs(Mathf.Cos(ang));       // 0 on the spine, 1 at the rim
            bool edge = Mathf.Sin(ang) < 0.25f;
            bool seamHere = (ax < 0.35f ? j % 4 == 0 : (j + 2) % 4 == 0) || Mathf.Abs(ax - 0.35f) < 0.04f;
            Color c = edge ? dark : seamHere ? seam : Color.Lerp(plate, plateLite, ((j / 4) * 7 + i * 3) % 5 * 0.06f);
            return (p, Vector3.zero, c, 0f);
        });

        Ell(Vector3.zero, new Vector3(0.4f, 0.07f, 0.6f), -Mathf.PI / 2, 0, plastron, plastronEdge, 16, 8);    // plastron
        Ell(new Vector3(0, 0.03f, 0.74f), new Vector3(0.12f, 0.1f, 0.16f), -Mathf.PI / 2, Mathf.PI / 2, belly, back);
        Ell(new Vector3(0, 0.02f, 0.6f), new Vector3(0.1f, 0.09f, 0.1f), -Mathf.PI / 2, Mathf.PI / 2, back, back);
        Ell(new Vector3(0, 0, 0.86f), new Vector3(0.07f, 0.05f, 0.06f), -Mathf.PI / 2, Mathf.PI / 2, beak, beak);
        Ell(new Vector3(0, -0.02f, -0.64f), new Vector3(0.05f, 0.04f, 0.1f), -Mathf.PI / 2, Mathf.PI / 2, back, belly);
        foreach (var s in new[] { -1f, 1f })
        {
            Ell(new Vector3(0.105f * s, 0.075f, 0.79f), new Vector3(0.03f, 0.03f, 0.03f), -Mathf.PI / 2, Mathf.PI / 2, eye, eye, 6, 4);
            Flipper(new Vector3(0.3f * s, 0, 0.2f), new Vector3(1.25f * s, -0.02f, -0.45f), 0.13f, 0.035f);
            Flipper(new Vector3(0.28f * s, -0.03f, -0.42f), new Vector3(0.62f * s, -0.04f, -0.85f), 0.07f, 0.025f);
        }

        var m = M.MeshAsset("life_penyu", vs.ToArray(), tris.ToArray());
        m.SetColors(cs); m.SetUVs(0, uv); m.SetNormals(ns);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Mesh MantaMesh()
    {
        var k = new Kit();
        Color back = H("#24323F"), mid = H("#3C5163"), belly = H("#D8E2E6");
        Vector3 nose = new Vector3(0, 0, 0.8f), rear = new Vector3(0, 0, -0.75f), top = new Vector3(0, 0.2f, 0), low = new Vector3(0, -0.14f, 0);
        foreach (var s in new[] { -1f, 1f })
        {
            Vector3 mw = new Vector3(0.85f * s, 0.02f, 0.25f), tip = new Vector3(1.9f * s, 0, -0.35f), mr = new Vector3(0.8f * s, 0, -0.45f);
            k.Tri(nose, top, mw, back, back, mid); k.Tri(top, mr, mw, back, mid, mid); k.Tri(top, rear, mr, back, back, mid); k.Tri(mw, mr, tip, mid, mid, back);
            k.Tri(nose, mw, low, belly, belly, belly); k.Tri(low, mw, mr, belly, belly, belly); k.Tri(low, mr, rear, belly, belly, belly); k.Tri(mw, tip, mr, belly, belly, belly);
            k.Blade(new Vector3(0.2f * s, 0, 0.75f), new Vector3(0.28f * s, -0.04f, 1.15f), 0.07f, back, mid, 0, 0);
        }
        k.Tube(Path(5, t => rear + Vector3.back * t * 1.7f), t => 0.05f * (1 - t * 0.9f), 4, back, back, 0, false);
        return k.Save("pari");
    }

    // The giant of the trench: a glowing serpent of 34 m.
    static Mesh GiantMesh()
    {
        var k = new Kit();
        Color back = H("#0B1A2E"), side = H("#1D4A78", 0.12f), glow = H("#39E6FF", 1), eye = H("#FF5AC8", 1), belly = H("#214B66", 0.15f);
        float Body(float t) => t < 0.12f ? Mathf.Lerp(0.9f, 1.7f, t / 0.12f) : Mathf.Lerp(1.7f, 0.08f, Mathf.Pow((t - 0.12f) / 0.88f, 1.2f));
        k.Tube(Path(26, t => new Vector3(0, 0, 17 - 34 * t)), Body, 9, side, back);
        // jaws
        foreach (var s in new[] { -1f, 1f })
        {
            k.Tube(new[] { new Vector3(0, 0.35f * s, 16.5f), new Vector3(0, 0.5f * s, 18.5f), new Vector3(0, 0.3f * s, 20.5f) }, t => Mathf.Lerp(0.85f, 0.12f, t), 7, side, belly);
            k.Ball(new Vector3(0.95f * s, 0.55f, 15.8f), Vector3.one * 0.34f, 7, 4, eye, eye);
            for (int i = 0; i < 6; i++)
                k.Tube(new[] { new Vector3((i % 2 * 2 - 1) * 0.35f, 0.1f * s, 17.4f + i * 0.45f), new Vector3((i % 2 * 2 - 1) * 0.33f, -0.35f * s, 17.5f + i * 0.45f) }, t => 0.09f * (1 - t), 3, H("#DFF7FF", 0.3f), H("#DFF7FF", 0.5f));
            for (int i = 0; i < 22; i++)        // the light spots down its sides
            {
                float t = 0.08f + i * 0.04f, r = Body(t);
                k.Ball(new Vector3(r * 0.93f * s, r * 0.15f, 17 - 34 * t), Vector3.one * Mathf.Lerp(0.26f, 0.08f, t), 5, 3, glow, glow);
            }
            k.Blade(new Vector3(1.2f * s, -0.3f, 11.5f), new Vector3(5.5f * s, -1.2f, 8), 1.1f, side, glow, 0, 0);
        }
        for (int i = 0; i < 15; i++)        // the fin along the back
        {
            float t = 0.14f + i * 0.055f, r = Body(t);
            k.Blade(new Vector3(0, r * 0.8f, 17 - 34 * t), new Vector3(0, r + 1.3f - t, 15.6f - 34 * t), 0.5f, back, glow, 0, 0);
        }
        k.Blade(new Vector3(0, 0, -15.5f), new Vector3(0, 2.6f, -19.5f), 0.8f, side, glow, 0, 0);
        k.Blade(new Vector3(0, 0, -15.5f), new Vector3(0, -2.2f, -19.5f), 0.8f, side, glow, 0, 0);
        return k.Save("raksasa");
    }

    // ---------------------------------------------------------------- landmarks

    static Kit Temple()
    {
        var k = new Kit();
        Color stone = H("#8E9C93"), pale = H("#C9CDB6"), moss = H("#4F7A55"), gold = H("#E8C35A", 0.25f), blue = H("#5FE9FF", 1);
        for (int s = 0; s < 3; s++)
            k.Tube(new[] { Vector3.up * (s * 0.35f - 0.6f), Vector3.up * (s * 0.35f + 0.35f) }, _ => 6.6f - s * 1.1f, 12, moss, Color.Lerp(stone, pale, s * 0.4f));
        var tops = new Vector3[8];
        for (int i = 0; i < 8; i++)
        {
            float a = i * Mathf.PI / 4, h = i == 3 ? 2.1f : i == 5 ? 3.2f : 5.4f;
            var foot = new Vector3(Mathf.Cos(a) * 4, 1, Mathf.Sin(a) * 4);
            k.Box(foot + Vector3.up * 0.15f, new Vector3(1.1f, 0.35f, 1.1f), stone, pale);
            k.Tube(Path(6, t => foot + Vector3.up * t * h), t => 0.42f - 0.07f * t + (Mathf.RoundToInt(t * 5) % 2) * 0.03f, 8, Color.Lerp(stone, moss, 0.5f), pale);
            if (h > 5) k.Box(foot + Vector3.up * (h + 0.15f), new Vector3(1.05f, 0.35f, 1.05f), pale, pale);
            tops[i] = foot + Vector3.up * (h + 0.6f);
        }
        foreach (var i in new[] { 0, 1, 6, 7 })     // what is left of the ring of beams
        {
            var a = tops[i]; var b = tops[(i + 1) % 8];
            k.Tube(new[] { a, b }, _ => 0.48f, 4, stone, pale);
        }
        k.Tube(new[] { new Vector3(-5.6f, 0.7f, 3.6f), new Vector3(-1.6f, 0.95f, 6.1f) }, _ => 0.42f, 8, moss, stone);      // the fallen column
        k.Tube(new[] { Vector3.up * 1, Vector3.up * 2.1f }, t => Mathf.Lerp(0.75f, 0.5f, t), 8, stone, gold);
        k.Ball(Vector3.up * 2.85f, Vector3.one * 0.55f, 10, 6, blue, blue);
        for (int i = 0; i < 3; i++)         // golden rings round the orb
        {
            var tilt = Quaternion.Euler(i * 60, i * 40, 20);
            k.Tube(Path(17, t => Vector3.up * 2.85f + tilt * new Vector3(Mathf.Cos(t * 6.2832f), 0, Mathf.Sin(t * 6.2832f)) * (0.85f + i * 0.13f)), _ => 0.045f, 4, gold, gold, 0, false);
        }
        return k;
    }

    static Kit Arch(float wide, float tall, Color low, Color high)
    {
        var k = new Kit();
        var bumps = Enumerable.Range(0, 15).Select(_ => R(0.75f, 1.3f)).ToArray();
        k.Tube(Path(15, t => new Vector3(-Mathf.Cos(t * Mathf.PI) * wide, Mathf.Sin(t * Mathf.PI) * tall, Mathf.Sin(t * 5) * 0.8f)),
            t => (1.05f + 0.75f * Mathf.Abs(t - 0.5f) * 2) * bumps[Mathf.RoundToInt(t * 14)], 8, low, high);
        for (int i = 0; i < 26; i++)        // corals growing on top
        {
            float t = R(0.25f, 0.75f);
            var p = new Vector3(-Mathf.Cos(t * Mathf.PI) * wide, Mathf.Sin(t * Mathf.PI) * tall + 0.9f, Mathf.Sin(t * 5) * 0.8f + R(-0.6f, 0.6f));
            var was = k.at;
            k.at = Matrix4x4.TRS(p, Quaternion.Euler(R(-15, 15), R(0, 360), R(-15, 15)), Vector3.one);
            Coral(k, R(0.5f, 1.1f), Pick(Living), 0.25f);
            k.at = was;
        }
        return k;
    }

    // A whale laid out on the sand: the ribs make a tunnel to swim through.
    static Kit Whale(Color bone, Color dark, float glow)
    {
        var k = new Kit();
        bone.a = glow; dark.a = glow * 0.4f;
        for (int i = 0; i < 24; i++)        // the spine
        {
            float z = -13 + i * 0.95f, s = i < 8 ? Mathf.Lerp(0.2f, 0.5f, i / 8f) : 0.55f;
            float y = i < 8 ? Mathf.Lerp(0.5f, 4.3f, i / 8f) : 4.3f + Mathf.Sin((i - 8) * 0.2f) * 0.4f;
            k.Ball(new Vector3(0, y, z), new Vector3(s, s, s * 0.8f), 6, 4, dark, bone, 0.1f);
            k.Blade(new Vector3(0, y + s * 0.6f, z), new Vector3(0, y + s * 2.3f, z - 0.3f), 0.2f, dark, bone, 0, 0);
        }
        for (int i = 0; i < 11; i++)        // the ribs
        {
            float z = -4.6f + i * 1.35f, w = 3.4f - Mathf.Abs(i - 5) * 0.17f;
            if (i == 3 || i == 8) continue;
            foreach (var s in new[] { -1f, 1f })
            {
                bool broken = i == 6 && s > 0;
                k.Tube(Path(broken ? 5 : 8, t => { float a = t * (broken ? 1.2f : 2.35f); return new Vector3(Mathf.Sin(a) * w * s, 1.7f + Mathf.Cos(a) * 2.7f, z + a * 0.22f); }),
                    t => Mathf.Lerp(0.26f, 0.1f, t), 5, bone, dark);
            }
        }
        // the skull with its long jaws
        k.Ball(new Vector3(0, 1.9f, 11.6f), new Vector3(1.7f, 1.35f, 1.9f), 9, 6, dark, bone, 0.12f);
        foreach (var s in new[] { -1f, 1f })
        {
            k.Tube(Path(7, t => new Vector3(s * (1.5f - t * 1.25f + Mathf.Sin(t * 3.1f) * 0.9f), 0.45f + t * 0.1f, 11 + t * 6.8f)), t => Mathf.Lerp(0.36f, 0.14f, t), 5, dark, bone);
            k.Tube(Path(5, t => new Vector3(s * (0.7f - t * 0.5f), 2.3f - t * 1.2f, 12.6f + t * 4.6f)), t => Mathf.Lerp(0.55f, 0.18f, t), 5, bone, bone);
            k.Ball(new Vector3(s * 1.45f, 1.9f, 12.1f), Vector3.one * 0.42f, 6, 4, H("#0E1418"), H("#0E1418"));
        }
        foreach (var s in new[] { -1f, 1f })        // the flipper bones on the sand
            for (int f = 0; f < 4; f++)
                k.Tube(Path(4, t => new Vector3(s * (4 + t * 2.6f), 0.25f, 8.6f - f * 0.45f - t * (1 + f * 0.4f))), t => Mathf.Lerp(0.18f, 0.08f, t), 4, bone, dark);
        return k;
    }

    static Kit Submarine()
    {
        var k = new Kit();
        Color steel = H("#3D4F57"), rust = H("#8A4A2C"), dark = H("#1B262B"), amber = H("#FFB347", 1), red = H("#FF3B30", 1);
        float Hull(float t) => 2.1f * Mathf.Pow(Mathf.Clamp01(Mathf.Sin(Mathf.Clamp(t, 0.02f, 0.98f) * Mathf.PI)), 0.42f);
        k.Tube(Path(17, t => new Vector3(0, 1.7f, -11 + 22 * t)), Hull, 11, rust, steel);
        k.Tube(new[] { new Vector3(0, 3.4f, 2.2f), new Vector3(0, 5.3f, 2) }, t => Mathf.Lerp(1.25f, 1, t), 8, steel, steel);
        k.Tube(new[] { new Vector3(0, 5.2f, 2.3f), new Vector3(0.2f, 7.4f, 2.3f), new Vector3(0.2f, 7.5f, 2.9f) }, _ => 0.11f, 5, dark, dark);
        k.Box(new Vector3(0, 4.6f, 2), new Vector3(4.4f, 0.16f, 1.2f), rust, steel);
        foreach (var s in new[] { -1f, 1f })
        {
            k.Box(new Vector3(s * 1.4f, 1.7f, -9.3f), new Vector3(2.4f, 0.16f, 1.5f), rust, steel);
            for (int i = 0; i < 5; i++) k.Ball(new Vector3(s * 1.97f, 2.15f, -4 + i * 2.6f), new Vector3(0.14f, 0.3f, 0.3f), 6, 4, i == 1 ? dark : amber, i == 1 ? dark : amber);
            k.Ball(new Vector3(s * 0.75f, 2, 10.1f), new Vector3(0.36f, 0.36f, 0.36f), 7, 4, amber, amber);
        }
        k.Box(new Vector3(0, 3.1f, -9.3f), new Vector3(0.16f, 2.4f, 1.6f), rust, steel);
        for (int i = 0; i < 4; i++)
        {
            float a = i * Mathf.PI / 2 + 0.4f;
            k.Blade(new Vector3(0, 1.7f, -11.1f), new Vector3(Mathf.Cos(a) * 1.7f, 1.7f + Mathf.Sin(a) * 1.7f, -11.4f), 0.4f, dark, rust, 0, 0);
        }
        k.Ball(new Vector3(0, 5.5f, 1.6f), Vector3.one * 0.16f, 6, 4, red, red);
        for (int i = 0; i < 24; i++)        // barnacles and rust blooms
        {
            float a = R(0, 6.28f), z = R(-8, 8);
            float r = Hull((z + 11) / 22);
            k.Ball(new Vector3(Mathf.Cos(a) * r, 1.7f + Mathf.Sin(a) * r, z), Vector3.one * R(0.12f, 0.38f), 5, 3, rust, H("#C9B7A0"), 0.2f);
        }
        return k;
    }

    static Kit Plane()
    {
        var k = new Kit();
        Color body = H("#7C8C8A"), worn = H("#5A4A40"), dark = H("#1C2426"), red = H("#A63A32");
        k.Tube(Path(11, t => new Vector3(0, 1.2f, -6.5f + 13 * t)), t => t < 0.1f ? 0.35f : t > 0.93f ? 0.45f : Mathf.Lerp(0.5f, 1.15f, Mathf.Clamp01(t * 1.6f)), 9, worn, body);
        k.Box(new Vector3(-4.2f, 1, 2.2f), new Vector3(6.6f, 0.18f, 2), body, worn);
        k.Box(new Vector3(2.6f, 0.9f, 2.2f), new Vector3(3.4f, 0.18f, 2), body, worn);      // the other wing is broken off
        var was = k.at;
        k.at = Matrix4x4.TRS(new Vector3(6.6f, 0.35f, 3.6f), Quaternion.Euler(8, 35, 12), Vector3.one);
        k.Box(Vector3.zero, new Vector3(3.2f, 0.18f, 1.8f), worn, body);
        k.at = was;
        k.Box(new Vector3(0, 1.4f, -5.8f), new Vector3(4.2f, 0.14f, 1.1f), body, worn);
        k.Box(new Vector3(0, 2.6f, -5.9f), new Vector3(0.14f, 2.2f, 1.2f), red, red);
        k.Ball(new Vector3(0, 2.2f, 2.8f), new Vector3(0.62f, 0.55f, 1.2f), 7, 4, dark, H("#4F7F88", 0.1f));
        k.Tube(new[] { new Vector3(0, 1.2f, 6.4f), new Vector3(0, 1.2f, 7.1f) }, t => Mathf.Lerp(0.4f, 0.05f, t), 6, red, red);
        for (int i = 0; i < 3; i++)
        {
            float a = i * 2.09f + 0.5f;
            k.Blade(new Vector3(0, 1.2f, 6.8f), new Vector3(Mathf.Cos(a) * 1.5f, 1.2f + Mathf.Sin(a) * 1.1f, 6.8f), 0.2f, dark, dark, 0, 0);
        }
        return k;
    }

    static Kit Containers()
    {
        var k = new Kit();
        var paints = new[] { H("#A8452F"), H("#2F6E8A"), H("#C08A2E"), H("#4C7A4A") };
        var was = k.at;
        int n = 0;
        foreach (var (x, y, z, yaw, roll) in new[] { (0f, 1.2f, 0f, 0f, 0f), (2.7f, 1.2f, 0.6f, 6f, 0f), (0.4f, 3.65f, 0.3f, -4f, 0f), (-3.2f, 1.25f, 1.4f, 24f, 7f), (2.6f, 3.5f, -1.2f, 18f, 12f) })
        {
            k.at = Matrix4x4.TRS(new Vector3(x, y, z), Quaternion.Euler(roll, yaw, roll * 0.6f), Vector3.one);
            var paint = paints[n++ % 4];
            var old = Color.Lerp(paint, H("#4A2C20"), 0.55f);
            k.Box(Vector3.zero, new Vector3(2.4f, 2.4f, 6), paint, old);
            for (int i = 0; i < 9; i++)
                foreach (var s in new[] { -1f, 1f }) k.Box(new Vector3(1.22f * s, 0, -2.6f + i * 0.65f), new Vector3(0.1f, 2.1f, 0.25f), old, old);
            k.Box(new Vector3(0, 0, 3.03f), new Vector3(0.12f, 2.1f, 0.08f), old, old);
        }
        k.at = was;
        return k;
    }

    static Kit Vent(Color low, Color hot)
    {
        var k = new Kit();
        Color warm = Color.Lerp(low, hot, 0.12f);
        warm.a = 0;
        foreach (var (x, z, h, w) in new[] { (0f, 0f, 4.6f, 1.2f), (1.5f, 0.7f, 2.8f, 0.8f), (-1.2f, 1.1f, 2.1f, 0.7f) })
        {
            float b = R(0, 9);
            k.Tube(Path(6, t => new Vector3(x + Mathf.Sin(t * 4 + b) * 0.2f, t * h - 0.4f, z + Mathf.Cos(t * 3 + b) * 0.2f)), t => w * (1 - 0.55f * t) * (0.9f + 0.2f * Mathf.Sin(t * 11 + b)), 7, low, warm, 0, false);
            for (int i = 0; i < 4; i++)      // lumps of crust on the chimney
                k.Ball(new Vector3(x + R(-w, w) * 0.7f, R(0.1f, 0.75f) * h, z + R(-w, w) * 0.7f), Vector3.one * w * R(0.3f, 0.55f), 6, 4, low, warm, 0.25f);
            var mouth = new Vector3(x + Mathf.Sin(4 + b) * 0.2f, h - 0.42f, z + Mathf.Cos(3 + b) * 0.2f);
            k.Ball(mouth, new Vector3(w * 0.46f, 0.12f, w * 0.46f), 8, 3, hot, hot);      // the glowing mouth, with cracks of heat running down
            for (int i = 0; i < 5; i++)
            {
                float a = i * 1.26f + b;
                var lip = mouth + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * w * 0.5f;
                k.Blade(lip, lip + new Vector3(Mathf.Cos(a) * w * 0.25f, -h * R(0.2f, 0.4f), Mathf.Sin(a) * w * 0.25f), 0.07f, hot, warm, 0, 0);
            }
        }
        return k;
    }

    // ---------------------------------------------------------------- the four maps

    static readonly Color[] Living = { M.Hex("#FF6B5E"), M.Hex("#FFB03A"), M.Hex("#F25CA2"), M.Hex("#9A5CF2"), M.Hex("#38C6B0"), M.Hex("#F2E15C") };

    static void Cove()      // Plastic Cove: alive and golden, with a drowned temple
    {
        var temple = Landmark("Temple", Temple(), Mat("batu", glow: 2.2f), new Vector2(-19, 15), 16, 0.4f);
        Lamp(temple, Vector3.up * 3.4f, new Color(0.35f, 0.9f, 1), 12, 3);
        Landmark("Arch", Arch(5.2f, 6.2f, H("#4E6460"), H("#8FA38C")), plant, new Vector2(18, -17), 14, 0.8f);
        foreach (var at in Places(7, 13))
            Scatter(20, at, 5, 1, p => Kelp(Plant(p, 1, 2), Mathf.Min(R(5.5f, 10), -p.y - 1.5f), H("#123F2C"), H("#6F8F35")));
        foreach (var at in Places(11, 8))
            Scatter(11, at, 3.2f, 0.9f, p => Coral(Plant(p), R(0.5f, 1.3f), Pick(Living), 0.2f));
        Scatter(1000, null, 0, 0.5f, p => Grass(Plant(p), H("#2C6A3E"), H("#9CC25A"), 0.75f, 5));
        Scatter(150, null, 0, 0.4f, p => Shell(Plant(p), Pick(H("#FF8A5C"), H("#F2D9B0"), H("#E8608A"), H("#B7A3E8"))));
        var clown = FishMesh("ikan_oranye", H("#E8641E"), H("#FFB46A"), H("#FFF4E0"), 1.1f);
        var blue = FishMesh("ikan_biru", H("#1E5FD0"), H("#8FD4FF"), H("#FFE24A"), 1);
        var silver = FishMesh("ikan_perak", H("#6F8E99"), H("#E6F4F6"), H("#B8D6DC"), 0.7f);
        School("temple", blue, temple.position + Vector3.up * 5, 110, 6.5f, 1.2f, 1.8f, 0.38f);
        School("dive", silver, new Vector3(7, -5, 3), 160, 8, 1.4f, 2.2f, 0.3f);
        foreach (var at in Places(4, 16)) School("reef", clown, at + Vector3.up * 2.2f, 60, 4, 0.9f, 1.3f, 0.3f);
        var turtle = TurtleMesh();
        var skin = Mat("penyu", sway: 0, stroke: 0.1f);
        Drift("Turtle", turtle, skin, new Vector3(0, -6, 0), new Vector2(17, 12), 1.1f, 0.8f, 1.5f);
        Drift("Turtle", turtle, skin, new Vector3(-12, -5, 8), new Vector2(9, 12), 0.9f, 0.7f, 1.1f);
        Drift("Turtle", turtle, skin, new Vector3(10, -7.5f, -12), new Vector2(11, 8), 1, 0.6f, 1.3f);
    }

    static void Reef()      // Dead Reef: bone white, a whale's skeleton, and one garden that still lives
    {
        var whale = Landmark("Whale", Whale(H("#E9E6DA"), H("#8F9088"), 0), Mat("tulang", glow: 0.6f, sway: 0), new Vector2(20, 16), 20, 0.3f);
        var garden = Places(1, 10, 18)[0];
        taken.Add(garden);
        foreach (var (count, spread, size) in new[] { (46, 4.5f, 1.5f), (46, 8f, 1) })
        {
            var keep = taken.ToList();
            taken.Remove(garden);
            Scatter(count, garden, spread, 0.9f, p => Coral(Plant(p), R(0.6f, 1.4f) * size, Pick(Living), 0.55f));
            taken = keep;
        }
        foreach (var (x, z, c) in new[] { (-3f, 2f, new Color(1, 0.45f, 0.65f)), (3.5f, 1f, new Color(0.35f, 0.95f, 0.85f)), (0f, -4f, new Color(1, 0.75f, 0.35f)) })
            M.PointLight(group, "life_light", garden + new Vector3(x, 2.4f, z), c, 10, 4.5f);
        var mark = new GameObject("Landmark_Garden").transform;
        mark.SetParent(group, false);
        mark.position = garden;
        Color bone = H("#E4E0D4"), ash = H("#B9B6AC");
        foreach (var at in Places(26, 7, 3))
            Scatter(9, at, 4.2f, 1, p => Coral(Plant(p), R(0.6f, 1.6f), Pick(bone, ash, H("#CFC6B4")), 0));
        Scatter(600, null, 0, 0.5f, p => Grass(Plant(p), H("#6E6A58"), H("#B8B093"), 0.5f, 4));
        Scatter(120, null, 0, 0.4f, p => Shell(Plant(p), Pick(bone, ash)));
        School("garden", FishMesh("ikan_ungu", H("#8A3FD0"), H("#FFB0E0"), H("#FFE24A"), 1.2f), garden + Vector3.up * 3, 130, 5.5f, 1.4f, 1.6f, 0.34f);
        School("garden", FishMesh("ikan_oranye", H("#E8641E"), H("#FFB46A"), H("#FFF4E0"), 1.1f), garden + Vector3.up * 1.6f, 70, 3.5f, 0.7f, 1.1f, 0.28f);
        School("whale", FishMesh("ikan_perak", H("#6F8E99"), H("#E6F4F6"), H("#B8D6DC"), 0.7f), whale.position + Vector3.up * 7, 150, 9, 1.5f, 2, 0.3f);
        var manta = MantaMesh();
        var skin = Mat("pari", sway: 0, flap: 0.32f);
        Drift("Manta", manta, skin, whale.position + Vector3.up * 9, new Vector2(13, 10), 1.7f, 1, 1.6f);
        Drift("Manta", manta, skin, new Vector3(0, -8, 0), new Vector2(22, 18), 2, 1.2f, 2);
        Drift("Manta", manta, skin, new Vector3(-10, -11, -8), new Vector2(12, 16), 1.6f, 1, 1.4f);
    }

    static void Graveyard()     // Ship Graveyard: a lit submarine, a lost plane, and glowing jellyfish
    {
        var metal = Mat("besi", glow: 2.6f, sway: 0);
        var sub = Landmark("Submarine", Submarine(), metal, new Vector2(-20, 14), 20, 0.5f, true, Quaternion.Euler(-4, 0, 13));
        Lamp(sub, new Vector3(0, 6, 2), new Color(1, 0.25f, 0.2f), 9, 4);
        Lamp(sub, new Vector3(2.8f, 2.4f, 0), new Color(1, 0.7f, 0.3f), 10, 4);
        Lamp(sub, new Vector3(-2.8f, 2.4f, 0), new Color(1, 0.7f, 0.3f), 10, 4);
        var beam = Beam(new Color(1, 0.8f, 0.45f, 0.28f));
        foreach (var s in new[] { -1f, 1f })
            Put("SubBeam", beam.mesh, beam.mat, sub, sub.TransformPoint(new Vector3(s * 0.75f, 2, 10.3f)), sub.rotation * Quaternion.Euler(4, s * 7, 0), false, false);
        Landmark("Plane", Plane(), metal, new Vector2(20, -16), 20, 0.35f, true, Quaternion.Euler(5, 0, -6));
        Landmark("Containers", Containers(), metal, new Vector2(18, 20), 20, 0.3f);
        for (int i = 0; i < 9; i++)         // anchor chains hanging from the surface
        {
            float e = world.halfExtent.x - 10;
            if (!Sand(R(-e, e), R(-e, e), out var at) || new Vector2(at.x, at.z).magnitude < 14) continue;
            var k = Plant(at, 1, 0);
            for (float y = 0; y < -at.y - 1; y += 0.55f)
                k.Box(new Vector3(0.1f * Mathf.Sin(y), y, 0.1f * Mathf.Cos(y)), Mathf.RoundToInt(y / 0.55f) % 2 == 0 ? new Vector3(0.34f, 0.6f, 0.1f) : new Vector3(0.1f, 0.6f, 0.34f), H("#3A2A22"), H("#6B4230"));
        }
        foreach (var at in Places(8, 13)) Scatter(13, at, 4.5f, 1, p => Kelp(Plant(p, 1, 2), R(4, 11), H("#0F3A3F"), H("#2F8C7A", 0.08f)));
        foreach (var at in Places(9, 10)) Scatter(8, at, 3, 0.9f, p => Coral(Plant(p), R(0.5f, 1.2f), Pick(H("#2F9CC0"), H("#C0622F"), H("#3FC0A0"), H("#6F5CC0")), 0.45f));
        Scatter(650, null, 0, 0.5f, p => Grass(Plant(p), H("#1E4A4A"), H("#4F9A86"), 0.6f, 4));
        var jelly = JellyMesh("ubur_biru", H("#3FA8FF"), H("#B8F2FF", 0.8f));
        var skin = Mat("ubur_biru", glow: 1.7f, rim: 0.9f, sway: 0.25f, pulse: 0.1f);
        Jellies(20, jelly, skin, sub.position + new Vector3(8, 0, 0), 11, -25, -8, 0.6f, 1.5f);
        foreach (var at in Places(5, 16)) Jellies(5, jelly, skin, at, 6, -26, -9, 0.5f, 1.2f);
        M.PointLight(group, "life_light", sub.position + new Vector3(8, 13, 0), new Color(0.3f, 0.65f, 1), 16, 4);
        School("ships", FishMesh("ikan_perak", H("#6F8E99"), H("#E6F4F6"), H("#B8D6DC"), 0.7f), new Vector3(8, -16, 8), 200, 10, 2.2f, 2.4f, 0.36f);
        School("sub", FishMesh("ikan_hijau", H("#1F6F6A"), H("#9AE8D0"), H("#E8F28A", 0.5f), 0.9f), sub.position + Vector3.up * 5, 90, 8, 1.6f, 1.7f, 0.32f, 1.4f);
    }

    static void Trench()        // Waste Trench: the poison glows green, but the deep has lights of its own
    {
        var heart = points.Where(p => p.y < -20).OrderByDescending(p => new Vector2(p.x, p.z).magnitude).First();      // the Heart of the Ocean stands at the farthest spot
        taken.Add(heart);
        var bones = Landmark("Giant bones", Whale(H("#9FB8C9"), H("#2A3A4A"), 0.22f), Mat("tulang_dalam", glow: 0.9f, sway: 0), new Vector2(-18, 18), 28, 0.3f);
        Lamp(bones, new Vector3(0, 3, 2), new Color(0.35f, 0.8f, 1), 13, 4);
        var paints = new[] { H("#3FE0FF"), H("#C04CFF"), H("#FF4FB0"), H("#4C7BFF") };
        int n = 0;
        foreach (var at in Places(15, 12))
        {
            var paint = paints[n++ % 4];
            Scatter(7, at, 3.6f, 1.4f, p => Crystals(Plant(p, 1, 8), R(0.9f, 3.1f), paint));
            M.PointLight(group, "life_light", at + Vector3.up * 2, paint, 11, 4.5f);
        }
        foreach (var at in Places(14, 9)) { var paint = Pick(paints); Scatter(10, at, 3.2f, 0.8f, p => Mushroom(Plant(p, 1, 5), R(0.5f, 2.1f), paint)); }
        Scatter(700, null, 0, 0.5f, p => Grass(Plant(p), H("#0E2A3A"), Pick(H("#2FD0E0", 0.8f), H("#8A5CFF", 0.8f)), 0.55f, 3));
        var stone = Mat("cerobong", glow: 2, sway: 0);
        for (int i = 0; i < 4; i++)
        {
            float a = i * 1.57f + 0.6f;
            var vent = Landmark("Vent" + i, Vent(H("#14181C"), H("#FF7A2E", 0.9f)), stone, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 24, 18, 0.2f);
            Lamp(vent, Vector3.up * 4.8f, new Color(1, 0.5f, 0.2f), 10, 4);
            WorldBuildMood.Smoke(vent, Vector3.up * 4.3f);
        }
        var pink = JellyMesh("ubur_ungu", H("#C04CFF"), H("#FFB8F2", 0.8f));
        var skin = Mat("ubur_ungu", glow: 1.9f, rim: 1.1f, sway: 0.25f, pulse: 0.1f);
        foreach (var at in Places(8, 14)) Jellies(5, pink, skin, at, 7, at.y + 4, -14, 0.6f, 2.2f);
        Drift("Giant", GiantMesh(), Mat("raksasa", glow: 3, rim: 0.5f, sway: 0, wiggle: 1.6f, rate: 1.4f), new Vector3(0, -24, 0), new Vector2(30, 24), 3.4f, 3, 1);
        Jellies(26, pink, skin, new Vector3(0, 0, 0), 20, -40, -5, 0.7f, 1.9f);      // the way down is lit too
        School("deep", FishMesh("ikan_nyala", H("#1C3CFF", 0.5f), H("#39E6FF", 1), H("#FF5AC8", 1), 0.8f), new Vector3(10, -10, 4), 140, 7, 1.8f, 1.8f, 0.3f, 2.4f);
        School("glow", FishMesh("ikan_nyala", H("#1C3CFF", 0.5f), H("#39E6FF", 1), H("#FF5AC8", 1), 0.8f), new Vector3(8, -38, 8), 150, 9, 2, 1.9f, 0.3f, 2.4f);
        School("glow", FishMesh("ikan_nyala", H("#1C3CFF", 0.5f), H("#39E6FF", 1), H("#FF5AC8", 1), 0.8f), bones.position + Vector3.up * 6, 90, 6, 1.5f, 1.4f, 0.26f, 2.4f);
    }

    // A cone of light in murky water, from two crossed cards: bright at the lamp, gone at the end.
    static (Mesh mesh, Material mat) Beam(Color colour)
    {
        var v = new List<Vector3>();
        var uv = new List<Vector2>();
        var t = new List<int>();
        for (int i = 0; i < 2; i++)
        {
            var side = i == 0 ? Vector3.right : Vector3.up;
            int b = v.Count;
            v.AddRange(new[] { -side * 0.35f, side * 0.35f, Vector3.forward * 15 + side * 2.6f, Vector3.forward * 15 - side * 2.6f });
            uv.AddRange(new[] { new Vector2(0, 0.88f), new Vector2(1, 0.88f), new Vector2(1, 0), new Vector2(0, 0) });
            t.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
        }
        var mesh = M.MeshAsset("life_beam", v.ToArray(), t.ToArray());
        mesh.SetUVs(0, uv);
        mesh.RecalculateNormals();
        var mat = WorldBuild.Material("mat_life_beam", "DeepSeaDive/Shaft");
        mat.SetColor("_Color", colour);
        EditorUtility.SetDirty(mat);
        return (mesh, mat);
    }
}
