using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DeepSeaDive.Game;
using UnityEditor;
using UnityEngine;

// Shared parts of the two map builders: placement data, Blender-to-Unity conversion, points, lights, water, colliders.
public static class WorldBuildMap
{
    [Serializable] public class Placed { public string name, asset, @object; public float[] pos, rot_deg, scale; }
    [Serializable] public class Spot { public string id, type, zone, enemy; public float[] pos; public float rot_z_deg; }
    [Serializable] public class Hazard { public string id, type; public float[] pos; public float radius; }
    [Serializable] public class MapData { public Placed[] objects; public Spot[] spawns; public Spot[] terminals; public Hazard[] hazards; }

    public static MapData Load(string map) => JsonUtility.FromJson<MapData>(File.ReadAllText(WorldBuild.Data + map + ".json"));

    // Blender (x, y, z) -> Unity (-x, z, -y)
    public static Vector3 U(float x, float y, float z) => new Vector3(-x, z, -y);
    public static Vector3 U(float[] p) => U(p[0], p[1], p[2]);
    // Blender XYZ Euler (R = Rz Ry Rx) seen through the same mirror
    public static Quaternion Rot(float[] r) =>
        Quaternion.AngleAxis(-r[2], Vector3.up) * Quaternion.AngleAxis(r[1], Vector3.forward) * Quaternion.AngleAxis(r[0], Vector3.right);
    // a Blender asset or spawn "front" is -Y, which is Unity +Z; yaw is negated
    public static Quaternion Yaw(float blenderDeg) => Quaternion.Euler(0f, -blenderDeg, 0f);

    // One JSON object as a nested model instance. Multi-mesh files (the island) pick the mesh named in "object".
    public static GameObject Place(Placed p, Transform parent)
    {
        var model = WorldBuild.Model(p.asset);
        GameObject go;
        var part = p.@object == null ? null : model.transform.Find(p.@object);
        if (part != null)
        {
            go = new GameObject(p.name);
            go.transform.SetParent(parent, false);
            var copy = new GameObject(part.name);
            copy.transform.SetParent(go.transform, false);
            copy.transform.localPosition = part.localPosition; copy.transform.localRotation = part.localRotation; copy.transform.localScale = part.localScale;
            copy.AddComponent<MeshFilter>().sharedMesh = part.GetComponent<MeshFilter>().sharedMesh;
            copy.AddComponent<MeshRenderer>().sharedMaterials = part.GetComponent<MeshRenderer>().sharedMaterials;
        }
        else go = WorldBuild.Spawn(p.asset, parent, p.name);
        var root = model.transform;
        if (Quaternion.Angle(root.localRotation, Quaternion.identity) > 0.1f || root.localScale != Vector3.one || root.localPosition != Vector3.zero)
            throw new Exception(p.asset + " model root is not identity; the placement formula assumes it");
        go.transform.localPosition = U(p.pos);
        go.transform.localRotation = Rot(p.rot_deg);
        go.transform.localScale = new Vector3(p.scale[0], p.scale[2], p.scale[1]);
        return go;
    }

    public static void Collide(GameObject go)
    {
        foreach (var f in go.GetComponentsInChildren<MeshFilter>())
            if (f.GetComponent<MeshCollider>() == null) f.gameObject.AddComponent<MeshCollider>().sharedMesh = f.sharedMesh;
    }

    public static void Static(GameObject go)
    {
        foreach (var t in go.GetComponentsInChildren<Transform>()) GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic);
    }

    // Ferry hull collider without the side ladder: its hand rails would pinch the 1.7 m rail gap to 0.9 m.
    public static Mesh FerryCollision()
    {
        var src = WorldBuild.Model("struct_feri").GetComponentInChildren<MeshFilter>().sharedMesh;
        var v = src.vertices;
        bool Ladder(int i) => v[i].x > 2.69f && v[i].z > -1.96f && v[i].z < -0.84f;   // Unity space of the model
        var t = src.triangles; var keep = new List<int>();
        for (int i = 0; i < t.Length; i += 3)
            if (!(Ladder(t[i]) && Ladder(t[i + 1]) && Ladder(t[i + 2]))) { keep.Add(t[i]); keep.Add(t[i + 1]); keep.Add(t[i + 2]); }
        if (keep.Count == t.Length) throw new Exception("ferry ladder not found in the mesh");
        return MeshAsset("struct_feri_col", v, keep.ToArray());
    }

    // Invisible fence along the ferry rail with the gap at DivePoint. The mesh rails alone let the capsule climb the
    // bulwark at the gap and perch on the outside of the hull. Points are Blender ferry (x, y), as in penempatan.md.
    public static void FerryGuards(Transform ferry)
    {
        var rails = new[] {
            new[] { (0f, -7.42f), (-2.17f, -5.82f), (-2.94f, -4.24f), (-2.94f, 0.52f) },       // ladder side, bow part
            new[] { (-2.94f, 2.28f), (-2.94f, 5.7f), (-2.6f, 7.42f), (0f, 7.42f) },            // ladder side, stern part
            new[] { (0f, -7.42f), (2.17f, -5.82f), (2.94f, -4.24f), (2.94f, 5.7f), (2.6f, 7.42f), (0f, 7.42f) } };
        foreach (var line in rails)
            for (int i = 0; i + 1 < line.Length; i++)
            {
                Vector3 a = U(line[i].Item1, line[i].Item2, 0f), b = U(line[i + 1].Item1, line[i + 1].Item2, 0f), mid = (a + b) * 0.5f;
                var side = Vector3.Cross(Vector3.up, (b - a).normalized);
                if (Vector3.Dot(side, mid) < 0f) side = -side;        // outward from the hull centre
                var g = new GameObject("RailGuard").transform;
                g.SetParent(ferry, false);
                g.localPosition = mid + side * 0.19f + Vector3.up * 1.75f;      // inner face just behind the rail
                g.localRotation = Quaternion.LookRotation(b - a);
                g.gameObject.AddComponent<BoxCollider>().size = new Vector3(0.45f, 1.9f, (b - a).magnitude);
            }
    }

    // Cargo pen: tall flat walls instead of the mesh, whose posts let the capsule creep up and over the rail.
    // Blender asset coordinates: 3.0 x 2.2 m, open toward -Y.
    public static void CargoColliders(GameObject go)
    {
        foreach (var (centre, size) in new[] {
            (U(0f, 1.03f, 1.1f), new Vector3(3.0f, 2.2f, 0.16f)),
            (U(1.42f, 0f, 1.1f), new Vector3(0.16f, 2.2f, 2.2f)), (U(-1.42f, 0f, 1.1f), new Vector3(0.16f, 2.2f, 2.2f)) })
        {
            var box = go.AddComponent<BoxCollider>(); box.center = centre; box.size = size;
        }
    }

    public static Mesh MeshAsset(string name, Vector3[] v, int[] t)
    {
        var path = WorldBuild.Models + "Generated/" + name + ".asset";
        var m = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (m == null) { m = new Mesh { name = name }; AssetDatabase.CreateAsset(m, path); }
        m.Clear();
        m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        m.vertices = v; m.triangles = t; m.RecalculateBounds();
        EditorUtility.SetDirty(m);
        return m;
    }

    public static WorldPoint Point(Transform parent, PointId id, Vector3 worldPos, Quaternion worldRot, string zone = "", int index = 0)
    {
        var p = new GameObject(index > 0 ? $"{id}_{index:000}" : id.ToString()).AddComponent<WorldPoint>();
        p.id = id; p.zone = zone;
        p.transform.SetParent(parent, false);
        p.transform.SetPositionAndRotation(worldPos, worldRot);
        return p;
    }

    public static Light PointLight(Transform parent, string name, Vector3 worldPos, Color color, float range, float intensity)
    {
        var l = new GameObject(name).AddComponent<Light>();
        l.transform.SetParent(parent, false); l.transform.position = worldPos;
        l.type = LightType.Point; l.color = color; l.range = range; l.intensity = intensity; l.shadows = LightShadows.None;
        return l;
    }

    public static Light Sun(Transform parent, Atmosphere a)
    {
        var l = new GameObject("Sun").AddComponent<Light>();
        l.transform.SetParent(parent, false);
        l.type = LightType.Directional; l.color = a.sunColor; l.intensity = a.sunIntensity;
        l.transform.rotation = Quaternion.Euler(a.sunEuler);
        l.shadows = LightShadows.Soft; l.shadowStrength = 0.75f;
        return l;
    }

    public static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }

    public static Atmosphere UnderWater => new Atmosphere {
        fogColor = Hex("#1F5C66"), fogStart = 3f, fogEnd = 29f, ambient = new Color(0.46f, 0.66f, 0.68f),
        background = Hex("#1F5C66"), sunColor = new Color(0.72f, 0.95f, 0.9f), sunIntensity = 1.15f, sunEuler = new Vector3(62f, 35f, 0f) };

    // The water surface: one big double-sided plane at y = 0, never a collider.
    public static void Water(Transform parent, Material mat = null)
    {
        if (!mat) mat = WorldBuild.Material("mat_air_laut", "DeepSeaDive/Water");
        var quad = GameObject.CreatePrimitive(PrimitiveType.Plane);
        UnityEngine.Object.DestroyImmediate(quad.GetComponent<Collider>());
        quad.name = "WaterSurface"; quad.transform.SetParent(parent, false);
        quad.transform.localScale = new Vector3(80f, 1f, 80f);     // 800 m, past the fog end of both worlds
        var r = quad.GetComponent<MeshRenderer>();
        r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
    }
}
