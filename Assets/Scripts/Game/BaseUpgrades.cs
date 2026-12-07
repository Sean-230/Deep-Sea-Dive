using System.Collections.Generic;
using DeepSeaDive.UI;
using UnityEngine;

namespace DeepSeaDive.Game
{
    // The island grows with the upgrades (GDD 6.5). Each upgrade's props sit in one group under UpgradeProps and stay
    // hidden until bought. After a purchase, the group rises out of the ground in a short camera shot when the Upgrade
    // terminal is closed. Every purchase gets its own shot in purchase order.
    // Runs after GameDirector's camera, so the shot is not overwritten.
    [DefaultExecutionOrder(1000)]
    public class BaseUpgrades : MonoBehaviour
    {
        public const float ShotSeconds = 3, GrowFrom = 0.3f, GrowSeconds = 1.5f;

        readonly List<Transform> pending = new List<Transform>();
        readonly Queue<Transform> shots = new Queue<Transform>();
        readonly Dictionary<Transform, Vector3> size = new Dictionary<Transform, Vector3>();
        Bounds[] partBounds;
        Transform props, current;
        Vector3 centre, side;     // of the shot: fixed when it starts, the group has no size yet while it rises
        float back, rise, shotLength, stagger;
        GameDirector game;
        float shot = -1;
        bool applied, wasOpen;

        public bool Revealing => shot >= 0;
        public Transform Group(string name) => props.Find(name);

        void Awake()
        {
            props = transform.Find("UpgradeProps");
            foreach (Transform group in props)
            {
                group.gameObject.SetActive(false);
                foreach (Transform part in group) size[part] = part.localScale;     // the built size, before any growing
            }
        }

        // A bought group is queued here; it is shown when the Upgrade terminal closes.
        public void Bought(string name)
        {
            var group = Group(name);
            if (group && group.childCount > 0 && !pending.Contains(group)) pending.Add(group);
        }

        // Called every frame on the island; dt is 0 while a window is open, the shot runs in game time.
        public void Tick(float dt, GameDirector director)
        {
            game = director;
            var ui = game.ui;
            // Shown on the island: owned groups stay, the rest stay hidden.
            if (!applied)
            {
                applied = true;
                var view = ui.View<UpgradeView>();
                foreach (Transform group in props) group.gameObject.SetActive(view.Owns(group.name) && !pending.Contains(group));
            }
            bool open = ui.Current == UIScreenId.Upgrades;
            if (wasOpen && !open && pending.Count > 0) StartReveal();
            wasOpen = open;
            if (shot < 0) return;
            float before = shot;
            shot += dt;
            Grow(current, before, shot);
            if (shot < shotLength) return;
            Show(current);
            NextShot();
        }

        void StartReveal()
        {
            game.Card.Hide();
            foreach (var group in pending) shots.Enqueue(group);
            pending.Clear();
            NextShot();
        }

        // The next queued group rises; with none left the shot ends and control comes back.
        void NextShot()
        {
            if (shots.Count == 0) { shot = -1; return; }
            current = shots.Dequeue();
            shot = 0;
            bool shop = current.name == UIStrings.Shop + " 2";
            stagger = shop ? 0.46f : 0.24f;
            shotLength = Mathf.Max(ShotSeconds, GrowFrom + GrowSeconds + (current.childCount - 1) * stagger + 0.75f);
            Show(current);
            Frame(current, shop);
            partBounds = new Bounds[current.childCount];
            for (int i = 0; i < current.childCount; i++)
            {
                var part = current.GetChild(i);
                if (part.GetComponentInChildren<Renderer>()) partBounds[i] = Whole(part);
                part.localScale = Vector3.zero;
            }
            game.sound.Play("sfx_upgrade");
        }

        void Show(Transform group)
        {
            group.gameObject.SetActive(true);
            foreach (Transform part in group) part.localScale = size[part];
        }

        // 0 -> 1.08 with an ease-out, then settles at 1.
        void Grow(Transform group, float before, float t)
        {
            if (!group) return;
            int index = 0;
            foreach (Transform part in group)
            {
                float start = GrowFrom + index * stagger;
                if (before < start && t >= start && partBounds[index].size != Vector3.zero) Dust(partBounds[index]);
                float u = Mathf.Clamp01((t - start) / GrowSeconds);
                float k = u < 0.5f ? 1.08f * (1 - Mathf.Pow(1 - u * 2, 3)) : Mathf.Lerp(1.08f, 1, (u - 0.5f) * 2);
                part.localScale = size[part] * k;
                index++;
            }
        }

        // Drifts slowly round the new group.
        void LateUpdate()
        {
            if (shot < 0 || game == null || !current) return;
            float k = Mathf.SmoothStep(0, 1, shot / shotLength);
            var eye = Eye(20 * k - 10);
            game.view.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(centre - eye));
        }

        Vector3 Eye(float turn) => centre + Quaternion.Euler(0, turn, 0) * side * back + Vector3.up * rise;

        // The first side, starting with the player's, from which nothing (a tree, a house) hides the group; else from high up.
        void Frame(Transform group, bool shop)
        {
            var bounds = Whole(group);
            centre = bounds.center;
            float size = bounds.extents.magnitude;
            var start = game.player.transform.position - centre;
            start.y = 0;
            start = start.sqrMagnitude < 1 ? Vector3.back : start.normalized;
            foreach (float up in shop ? new[] { 1.8f, 3.5f, 6f, 10f } : new[] { 3f, 6f, 10f })
                for (int i = 0; i < 12; i++)
                {
                    side = Quaternion.Euler(0, (i % 2 == 0 ? 1 : -1) * (i + 1) / 2 * 30, 0) * start;
                    back = shop ? Mathf.Max(5, size * 1.9f) : Mathf.Max(6, size * 2.2f);
                    rise = up;
                    if (Clear(group, -10) && Clear(group, 0) && Clear(group, 10)) return;
                }
            side = start;
            back = 3;
            rise = 16;
        }

        bool Clear(Transform group, float turn)
        {
            var eye = Eye(turn);
            if (Physics.CheckSphere(eye, 0.5f, ~0, QueryTriggerInteraction.Ignore)) return false;
            foreach (var hit in Physics.SphereCastAll(eye, 0.4f, centre - eye, Vector3.Distance(eye, centre), ~0, QueryTriggerInteraction.Ignore))
                if (!hit.transform.IsChildOf(group) && hit.transform != game.player.transform && hit.distance < Vector3.Distance(eye, centre) - 1.5f) return false;
            return true;
        }

        static Bounds Whole(Transform group)
        {
            var renderers = group.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return new Bounds(group.position, Vector3.one);
            var bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            return bounds;
        }

        // Keep the dust at the foot of each new prop so it doesn't cover the whole shot.
        void Dust(Bounds bounds)
        {
            var go = new GameObject("Dust");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(bounds.center.x, bounds.min.y + 0.1f, bounds.center.z);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);      // a new system plays at once, and its duration is fixed while it plays
            var main = ps.main;
            main.loop = false;
            main.duration = 1;
            main.startLifetime = 1.6f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.35f, 0.95f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.35f);
            main.startColor = new Color(0.82f, 0.76f, 0.62f, 0.55f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.stopAction = ParticleSystemStopAction.Destroy;
            var emission = ps.emission;
            emission.rateOverTime = 0;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = Mathf.Clamp(Mathf.Min(bounds.extents.x, bounds.extents.z), 0.18f, 0.55f);
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = Enemy.PuffMaterial;
            ps.Play();
            ps.Emit(10);
        }
    }
}
