using UnityEngine;

namespace DeepSeaDive.Game
{
    // An item in the world, in a slot or in the hands. Items never block movement; picking up is by distance.
    public class WorldItem : MonoBehaviour
    {
        public ItemData data;
        public int count = 1;           // flares stack
        public float charge = 1;        // oxygen left in a tank
        public bool found;              // a found tank is thrown away once empty (GDD 4.2)
        public bool counted;            // counts once for Total Trash Removed (GDD 4.3)
        public int origin = -1;         // the map it was found on, for its price (GDD 6.2)
        public bool earlier;            // already in the cargo when the expedition began

        public Vector3 GripPoint { get; private set; }     // where a weapon is held, in the model's own space
        Vector3 tip;
        public Vector3 WeaponTip => transform.TransformPoint(tip);
        public bool Focused;            // the one under the crosshair or in reach: its halo is stronger
        public Glower Halo { get; private set; }

        // Teal for trash, gold for tools and loot: readable in the murky Plastic Cove water.
        const float JunkSize = 1.4f;
        public static readonly Color TrashGlow = new Color(0.3f, 1f, 0.75f), LootGlow = new Color(1f, 0.8f, 0.25f);

        Transform home;
        Vector3 homeScale;
        float sinkTo, sinkSpeed;

        public static WorldItem Make(ItemData data, Transform parent, Vector3 position)
        {
            var go = data.prefab ? Instantiate(data.prefab, position, data.prefab.transform.rotation, parent) : new GameObject(data.id);
            go.transform.SetParent(parent, true);
            go.transform.position = position;
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            var item = go.AddComponent<WorldItem>();
            item.data = data;
            item.home = parent;
            if (data.junk) go.transform.localScale *= JunkSize;     // a little bigger, so a piece is easy to spot in the water
            item.homeScale = go.transform.localScale;
            // The Fragment has its own glow (GameDirector.SpawnFragment).
            if (data.id != "map_ocean_fragment") item.Halo = AddHalo(go.transform, data.junk ? TrashGlow : LootGlow);
            // The weapons point along +Z; the hand closes a fifth of the way up from the back end.
            var b = item.Bounds;
            item.GripPoint = Vector3.forward * Mathf.Min(0, b.min.z - go.transform.position.z + 0.2f * b.size.z);
            if (data.damage > 0) item.tip = go.transform.InverseTransformPoint(new Vector3(b.center.x, b.center.y, b.max.z));
            return item;
        }

        public static Glower AddHalo(Transform root, Color color)
        {
            var glow = root.gameObject.AddComponent<Glower>();
            glow.color = color;
            return glow;
        }

        public void Glow(bool on)
        {
            if (Halo) Halo.enabled = on;
        }

        public Bounds Bounds
        {
            get
            {
                var renderers = GetComponentsInChildren<Renderer>();
                if (renderers.Length == 0) return new Bounds(transform.position, Vector3.zero);
                var b = renderers[0].bounds;
                foreach (var r in renderers) b.Encapsulate(r.bounds);
                return b;
            }
        }

        // Moves into a slot or the hands: hidden, or shown on the camera scaled to fit the view.
        public void Hold(Transform camera, bool visible)
        {
            sinkSpeed = 0;
            transform.SetParent(camera, false);
            transform.localScale = homeScale;
            gameObject.SetActive(visible);
            Glow(false);
            if (!visible) return;
            var model = data.prefab ? data.prefab.transform.rotation : Quaternion.identity;
            transform.localRotation = (data.twoHanded ? Quaternion.Euler(0, 25, 0) : Quaternion.Euler(10, -20, -15)) * model;
            transform.localPosition = Vector3.zero;
            var b = Bounds;
            float size = Mathf.Max(b.size.x, b.size.y, b.size.z);
            float fit = data.damage > 0 ? 0.6f : data.twoHanded ? 0.34f : 0.28f;
            if (size > fit) transform.localScale = homeScale * (fit / size);
            var wanted = camera.TransformPoint(data.twoHanded ? new Vector3(0, -0.29f, 0.72f) : new Vector3(0.24f, -0.18f, 0.55f));
            transform.position += wanted - Bounds.center;
        }

        // Back into the world, resting with its underside on 'ground'. speed > 0 sinks there from 'from'.
        public void Release(Vector3 from, float ground, float speed = 0)
        {
            gameObject.SetActive(true);
            transform.SetParent(home, false);
            transform.localScale = homeScale;
            transform.rotation = data.prefab ? data.prefab.transform.rotation : Quaternion.identity;
            transform.position = from;
            Glow(true);
            sinkTo = ground + (from.y - Bounds.min.y);
            sinkSpeed = speed;
            if (speed <= 0 || sinkTo >= from.y) { sinkSpeed = 0; transform.position = new Vector3(from.x, sinkTo, from.z); }
        }

        void Update()
        {
            if (Halo) Halo.focused = Focused;
            if (sinkSpeed <= 0 || Time.deltaTime <= 0) return;
            var p = transform.position;
            p.y = Mathf.MoveTowards(p.y, sinkTo, sinkSpeed * Time.deltaTime);
            transform.position = p;
            if (p.y == sinkTo) sinkSpeed = 0;
        }
    }

    // A soft pulse on the model's own materials, not a light: a point light paints a big blob on the seabed.
    public class Glower : MonoBehaviour
    {
        public Color color;
        public bool focused;        // the one under the crosshair or in reach shines about four times as bright
        Material[] mats;
        Material rim;                                    // a thin coloured shell behind the model: the glow is only an edge
        readonly System.Collections.Generic.List<GameObject> rims = new System.Collections.Generic.List<GameObject>();
        float phase;       // so the pieces do not all pulse together
        const float RimScale = 1.06f;

        void Awake()
        {
            phase = Random.value * 6.28f;
            var all = new System.Collections.Generic.List<Material>();
            foreach (var r in GetComponentsInChildren<MeshRenderer>(true))
                foreach (var m in r.materials)      // own copies, so one item does not light up all of its kind
                {
                    m.EnableKeyword("_EMISSION");
                    if (m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap")) m.SetTexture("_EmissionMap", m.GetTexture("_BaseMap"));   // the glow follows the paint, so it is not a flat patch
                    all.Add(m);
                }
            mats = all.ToArray();
            BuildRim();
        }

        // The model drawn again a little larger with only its back faces: what sticks out past the edge is a thin outline.
        void BuildRim()
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (!shader) return;
            rim = new Material(shader);
            rim.SetFloat("_Cull", 1);
            foreach (var r in GetComponentsInChildren<MeshRenderer>(true))
            {
                var filter = r.GetComponent<MeshFilter>();
                if (!filter || !filter.sharedMesh) continue;
                var mesh = filter.sharedMesh;
                var go = new GameObject("Rim");
                go.transform.SetParent(r.transform, false);
                go.transform.localScale = Vector3.one * RimScale;
                go.transform.localPosition = mesh.bounds.center * (1 - RimScale);       // grows about the middle of the mesh
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var shell = go.AddComponent<MeshRenderer>();
                var set = new Material[mesh.subMeshCount];
                for (int i = 0; i < set.Length; i++) set[i] = rim;
                shell.sharedMaterials = set;
                shell.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                shell.receiveShadows = false;
                rims.Add(go);
            }
        }

        void OnEnable() { foreach (var go in rims) if (go) go.SetActive(true); }
        void OnDestroy() { if (rim) Destroy(rim); }

        void Update()
        {
            float pulse = 0.75f + 0.25f * Mathf.Sin(Time.time * 3 + phase);
            Set(color.linear * ((focused ? 0.9f : 0.25f) * pulse));      // the paint only warms a little
            if (rim) rim.SetColor("_BaseColor", color * ((focused ? 2.4f : 1.3f) * pulse));
        }

        void OnDisable()
        {
            Set(Color.black);
            foreach (var go in rims) if (go) go.SetActive(false);
        }

        void Set(Color c)
        {
            if (mats != null) foreach (var m in mats) if (m) m.SetColor("_EmissionColor", c);
        }
    }
}
