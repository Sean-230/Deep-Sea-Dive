using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace DeepSeaDive.Game
{
    // A container on the seabed (GDD 5, Tong loot): hold E for 2 seconds, the lid lifts and the crate rocks; when it opens the lid
    // swings back and the junk pops out of it in turn.
    public class LootBox : MonoBehaviour
    {
        public const float OpenSeconds = 2, LidShare = 0.35f, LidSeconds = 0.35f, PopSeconds = 0.4f, PopStagger = 0.08f;
        static readonly Color BubbleColor = new Color(0.9f, 0.97f, 1, 0.8f), SandColor = new Color(0.89f, 0.81f, 0.62f, 0.9f);
        public string title;
        public readonly List<ItemData> contents = new List<ItemData>();
        public readonly List<WorldItem> Junk = new List<WorldItem>();   // the pieces that popped out, in order
        public readonly List<Vector3> Spots = new List<Vector3>();      // where each one came to rest
        public int map;
        public bool Opened { get; private set; }
        public bool Focused;                        // the one the player is holding E at or looking at: a stronger halo
        public Light Halo { get; private set; }
        public float Progress { get; private set; }
        public float Open { get; private set; }     // the lid's openness: 0 shut, 1 fully open (overshoots while it swings)
        Transform lid;
        Quaternion shut, rest;
        Vector3 axis;
        float angle, wobble;

        public Vector3 Center
        {
            get
            {
                var b = new Bounds(transform.position, Vector3.zero);
                foreach (var r in GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
                return b.center;
            }
        }

        public void Init(string name, int origin, bool door)
        {
            title = name;
            map = origin;
            rest = transform.localRotation;
            foreach (var t in GetComponentsInChildren<Transform>()) if (t.name.EndsWith("_tutup")) lid = t;
            AddBodyCollider();
            Halo = WorldItem.AddHalo(transform, WorldItem.LootGlow, 2.5f);
            Halo.transform.localPosition = Vector3.up * 0.6f;
            if (!lid) return;
            shut = lid.localRotation;
            // The fridge door turns on its side, the other lids lift at the back. Whichever way raises the lid is the right one.
            axis = door ? Vector3.up : Vector3.right;
            angle = door ? 100 : 105;
            if (door) return;
            lid.localRotation = shut * Quaternion.AngleAxis(angle, axis);
            float plus = Top();
            lid.localRotation = shut * Quaternion.AngleAxis(-angle, axis);
            if (Top() > plus) angle = -angle;
            lid.localRotation = shut;
        }

        // One box around the body, not the lid, so the diver and the fish cannot swim through it while the lid swings free.
        // shortcut: one box is cheap and fits these box-like models, a mesh collider would hug them exactly.
        void AddBodyCollider()
        {
            var body = new Bounds(Vector3.zero, Vector3.zero);
            bool any = false;
            foreach (var r in GetComponentsInChildren<Renderer>())
            {
                if (lid && r.transform.IsChildOf(lid)) continue;
                var b = r.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = new Vector3(i % 2 == 0 ? b.min.x : b.max.x, i / 2 % 2 == 0 ? b.min.y : b.max.y, i / 4 == 0 ? b.min.z : b.max.z);
                    var local = transform.InverseTransformPoint(corner);
                    if (any) body.Encapsulate(local);
                    else { body = new Bounds(local, Vector3.zero); any = true; }
                }
            }
            if (!any) return;
            var box = gameObject.AddComponent<BoxCollider>();
            box.center = body.center;
            box.size = body.size;
        }

        float Top()
        {
            var r = lid.GetComponentInChildren<Renderer>();
            return r ? r.bounds.max.y : lid.position.y;
        }

        void Update()
        {
            if (Halo && Halo.enabled) Halo.intensity = WorldItem.Pulse(Focused);
        }

        // While E is held: the lid lifts with the progress and the crate rocks on its pivot. True on the moment it opens.
        public bool Work(float dt)
        {
            if (Opened) return false;
            Progress = Mathf.Min(1, Progress + dt / OpenSeconds);
            wobble += dt;
            if (Progress < 1)
            {
                Pose(Progress * LidShare);
                float rock = 2.5f * Progress;
                transform.localRotation = rest * Quaternion.Euler(Mathf.Sin(wobble * 40) * rock, 0, Mathf.Cos(wobble * 33) * rock);
                return false;
            }
            Opened = true;
            Halo.enabled = false;
            transform.localRotation = rest;
            StartCoroutine(Swing(Open));
            return true;
        }

        public void Release()
        {
            if (Opened) return;
            Progress = wobble = 0;
            transform.localRotation = rest;
            Pose(0);
        }

        // The lid swings the rest of the way over LidSeconds and bounces a little past fully open.
        IEnumerator Swing(float from)
        {
            for (float t = 0; t < LidSeconds;)
            {
                t += Time.deltaTime;
                Pose(Mathf.Lerp(from, 1, EaseBack(Mathf.Min(1, t / LidSeconds))));
                yield return null;
            }
            Pose(1);
        }

        static float EaseBack(float u)
        {
            const float c1 = 1.70158f, c3 = c1 + 1;
            return 1 + c3 * Mathf.Pow(u - 1, 3) + c1 * Mathf.Pow(u - 1, 2);
        }

        // The junk comes out of the mouth of the crate, one piece after another in a short arc, and lands where it was placed.
        public void Pop(List<WorldItem> items)
        {
            var mouth = Center + Vector3.up * 0.3f;
            Enemy.Burst(mouth, 16, 0.12f, BubbleColor);
            Enemy.Burst(mouth, 12, 0.25f, SandColor, 0.3f);
            for (int i = 0; i < items.Count; i++)
            {
                Junk.Add(items[i]);
                Spots.Add(items[i].transform.position);
                items[i].gameObject.SetActive(false);
                StartCoroutine(Arc(items[i], mouth, Spots[i], i * PopStagger));
            }
        }

        IEnumerator Arc(WorldItem item, Vector3 from, Vector3 to, float delay)
        {
            yield return new WaitForSeconds(delay);
            item.transform.position = from;
            item.gameObject.SetActive(true);
            for (float t = 0; t < PopSeconds;)
            {
                t += Time.deltaTime;
                float u = Mathf.Min(1, t / PopSeconds);
                item.transform.position = Vector3.Lerp(from, to, u) + Vector3.up * Mathf.Sin(u * Mathf.PI) * 0.6f;
                yield return null;
            }
            item.transform.position = to;
        }

        void Pose(float open)
        {
            Open = open;
            if (lid) lid.localRotation = shut * Quaternion.AngleAxis(angle * open, axis);
        }
    }
}
