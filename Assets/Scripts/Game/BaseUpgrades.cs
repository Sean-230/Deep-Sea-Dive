using System.Collections.Generic;
using DeepSeaDive.UI;
using UnityEngine;

namespace DeepSeaDive.Game
{
    // The island grows with the upgrades (GDD 6.5). Each upgrade's props sit in one group under UpgradeProps and stay
    // hidden until bought. After a purchase, the group rises out of the ground in a short camera shot when the Upgrade
    // terminal is closed. Up to three per visit get a shot; any others appear at once.
    // Runs after GameDirector's camera, so the shot is not overwritten.
    [DefaultExecutionOrder(1000)]
    public class BaseUpgrades : MonoBehaviour
    {
        public const float ShotSeconds = 3, GrowFrom = 0.3f, GrowSeconds = 1.5f;
        const int MaxShots = 3;

        readonly List<Transform> pending = new List<Transform>();
        readonly Queue<Transform> shots = new Queue<Transform>();
        readonly Dictionary<Transform, Vector3> size = new Dictionary<Transform, Vector3>();
        Transform props, current;
        Vector3 centre, side;     // of the shot: fixed when it starts, the group has no size yet while it rises
        float back, rise;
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
            if (group && !pending.Contains(group)) pending.Add(group);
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
                foreach (Transform group in props) group.gameObject.SetActive(view.Owns(group.name));
            }
            bool open = ui.Current == UIScreenId.Upgrades;
            if (wasOpen && !open && pending.Count > 0) StartReveal();
            wasOpen = open;
            if (shot < 0) return;
            shot += dt;
            Grow(current, shot);
            if (shot < ShotSeconds) return;
            NextShot();
        }

        void StartReveal()
        {
            foreach (var group in pending)
            {
                if (shots.Count < MaxShots) shots.Enqueue(group);
                else Show(group);
            }
            pending.Clear();
            NextShot();
        }

        // The next queued group rises; with none left the shot ends and control comes back.
        void NextShot()
        {
            if (shots.Count == 0) { shot = -1; return; }
            current = shots.Dequeue();
            shot = 0;
            Show(current);
            Frame(current);
            Dust(current);
            foreach (Transform part in current) part.localScale = Vector3.zero;
            game.sound.Play("sfx_upgrade");
        }

        void Show(Transform group)
        {
            group.gameObject.SetActive(true);
            foreach (Transform part in group) part.localScale = size[part];
        }

        // 0 -> 1.08 with an ease-out, then settles at 1.
        void Grow(Transform group, float t)
        {
            if (!group) return;
            float u = Mathf.Clamp01((t - GrowFrom) / GrowSeconds);
            float k = u < 0.5f ? 1.08f * (1 - Mathf.Pow(1 - u * 2, 3)) : Mathf.Lerp(1.08f, 1, (u - 0.5f) * 2);
            foreach (Transform part in group) part.localScale = size[part] * k;
        }

        // Drifts slowly round the new group.
        void LateUpdate()
        {
            if (shot < 0 || game == null || !current) return;
            float k = Mathf.SmoothStep(0, 1, shot / ShotSeconds);
            var eye = Eye(20 * k - 10);
            game.view.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(centre - eye));
        }

        Vector3 Eye(float turn) => centre + Quaternion.Euler(0, turn, 0) * side * back + Vector3.up * rise;

        // The first side, starting with the player's, from which nothing (a tree, a house) hides the group; else from high up.
        void Frame(Transform group)
        {
            var bounds = Whole(group);
            centre = bounds.center;
            float size = bounds.extents.magnitude;
            var start = game.player.transform.position - centre;
            start.y = 0;
            start = start.sqrMagnitude < 1 ? Vector3.back : start.normalized;
            foreach (float up in new[] { 3f, 6f, 10f })
                for (int i = 0; i < 12; i++)
                {
                    side = Quaternion.Euler(0, (i % 2 == 0 ? 1 : -1) * (i + 1) / 2 * 30, 0) * start;
                    back = Mathf.Max(6, size * 2.2f);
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

        // A puff of dust where the group meets the ground. It removes itself when done.
        void Dust(Transform group)
        {
            var renderers = group.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return;
            var bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            var go = new GameObject("Dust");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(bounds.center.x, bounds.min.y + 0.1f, bounds.center.z);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);      // a new system plays at once, and its duration is fixed while it plays
            var main = ps.main;
            main.loop = false;
            main.duration = 1;
            main.startLifetime = 1.6f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.5f, 1.2f);
            main.startColor = new Color(0.82f, 0.76f, 0.62f, 0.55f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.stopAction = ParticleSystemStopAction.Destroy;
            var emission = ps.emission;
            emission.rateOverTime = 0;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.6f;
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = Enemy.PuffMaterial;
            ps.Play();
            ps.Emit(30);
        }
    }
}
