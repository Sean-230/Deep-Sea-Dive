using System.Collections.Generic;
using System.Linq;
using DeepSeaDive.UI;
using UnityEngine;

namespace DeepSeaDive.Game
{
    // The main menu's backdrop: a diver swims through each dive map past its creatures, fading from map to map.
    // shortcut: the route only skips stops that something solid blocks (no path finding), and creatures just circle their spawn point.
    public partial class GameDirector
    {
        const float TourSpeed = 3.4f, TourMaxLength = 120, TourFade = 1.3f, TourBehind = 4.2f;
        static readonly Vector3 TourDiverOffset = new Vector3(0, -0.9f, 0);     // the swim clip lies the body down around the pivot

        class TourFish
        {
            public Transform body;
            public Animator animator;
            public EnemyData stats;
            public Vector3 home;
            public float phase, roarAt = -99;
            public bool roaring;
        }

        GameObject tourRoot, tourPicture;       // tourRoot holds the map, the diver, the creatures and the lamp
        WorldRoot tourWorld;
        MapMood tourMood;
        Transform tourDiver;
        Vector3[] tourPoints;
        float[] tourAt;                         // the distance along the route at each point
        float tourS, tourTime;
        int tourMap = -1;
        bool tourFailed;
        Vector3 tourCam;
        float tourSide = 1.6f, tourFocus;
        Quaternion tourLook;
        readonly List<TourFish> tourFish = new List<TourFish>();

        // Called every frame while no world is up: starts the tour on the main menu, stops it anywhere else.
        void MenuTick()
        {
            bool want = !Application.isBatchMode && !tourFailed && !World && CurrentMode == Mode.Menu
                && ui.Root == UIScreenId.MainMenu && data.mapSites.Length > 0;
            if (!want) { if (tourRoot) StopTour(); return; }
            if (tourRoot) return;
            var menu = ui.View<MainMenuView>();
            tourPicture = menu && menu.transform.childCount > 0 ? menu.transform.GetChild(0).gameObject : null;
            if (!StartTour(tourMap + 1)) { tourFailed = true; StopTour(); return; }
            if (tourPicture) tourPicture.SetActive(false);
        }

        void StopTour()
        {
            if (tourRoot) Destroy(tourRoot);
            tourRoot = null;
            tourWorld = null;
            tourMood = null;
            tourDiver = null;
            tourPoints = null;
            tourFish.Clear();
            if (tourPicture) tourPicture.SetActive(true);
            tourPicture = null;
            fade.alpha = 0;
        }

        // The first map from 'from' on (wrapping) that has a route.
        bool StartTour(int from)
        {
            for (int i = 0; i < data.mapSites.Length; i++)
            {
                int map = (from + i) % data.mapSites.Length;
                if (!BuildTour(map)) continue;
                tourMap = map;
                tourS = tourTime = 0;
                return true;
            }
            return false;
        }

        bool BuildTour(int map)
        {
            if (tourRoot) Destroy(tourRoot);
            tourFish.Clear();
            tourPoints = null;
            tourRoot = new GameObject("MenuTour");
            var world = Instantiate(data.mapSites[map], tourRoot.transform);
            tourWorld = world.GetComponent<WorldRoot>();
            tourMood = world.GetComponent<MapMood>();
            if (!tourWorld) return false;
            Murk(tourWorld, tourMood);
            Physics.SyncTransforms();

            // The creatures to meet: the nearest one to the ferry first, then the nearest to that, two of a kind at most.
            var ferry = tourWorld.ferry ? tourWorld.ferry.position : Vector3.zero;
            var spots = WorldPoint.All(world, PointId.EnemySpawn).Where(p => !string.IsNullOrEmpty(p.what)).ToList();
            var order = new List<WorldPoint>();
            var seen = new Dictionary<string, int>();
            var from = ferry;
            while (spots.Count > 0 && order.Count < 8)
            {
                var next = spots.OrderBy(p => (p.transform.position - from).sqrMagnitude).First();
                spots.Remove(next);
                var stats = data.Enemy(next.what);
                seen.TryGetValue(next.what, out int n);
                if (!stats || !stats.prefab || n >= 2) continue;
                seen[next.what] = n + 1;
                order.Add(next);
                from = next.transform.position;
            }

            // The route passes each creature a few metres to one side, alternating, skipping stops that are blocked.
            var way = new List<Vector3>();
            var last = new Vector3(ferry.x, tourWorld.waterY - 3, ferry.z);
            float length = 0;
            bool flip = false;
            foreach (var spot in order)
            {
                var dir = spot.transform.position - last;
                dir.y = 0;
                dir = dir.sqrMagnitude > 1 ? dir.normalized : Vector3.forward;
                float gap = Mathf.Max(3.5f, data.Enemy(spot.what).radius * 3 + 2.5f);
                // Either side, low or high (over the corals and rocks): the first way past that is not blocked.
                Vector3? found = null;
                foreach (float up in new[] { 0.6f, 2.5f, 6f, 10f, 14f })
                    foreach (float side in new[] { flip ? 1f : -1f, flip ? -1f : 1f })
                    {
                        var w = spot.transform.position + Vector3.Cross(Vector3.up, dir) * side * gap;
                        w.y = Mathf.Clamp(spot.transform.position.y + up, tourWorld.seabedY + 1.8f, tourWorld.waterY - 2);
                        if (found == null && !Physics.CheckSphere(w, 0.5f, ~0, QueryTriggerInteraction.Ignore) && (way.Count == 0 || !TourBlocked(way[way.Count - 1], w)))
                            found = w;
                    }
                if (found == null) continue;
                if (way.Count > 0) length += Vector3.Distance(way[way.Count - 1], found.Value);
                way.Add(found.Value);
                last = found.Value;
                flip = !flip;
                if (length > TourMaxLength) break;
            }
            if (way.Count == 0) return false;
            // A lead-in from the ferry's side, if it is clear.
            var lead = way[0] + Vector3.ProjectOnPlane(ferry - way[0], Vector3.up).normalized * 14;
            if (!Physics.CheckSphere(lead, 0.5f, ~0, QueryTriggerInteraction.Ignore) && !TourBlocked(lead, way[0])) way.Insert(0, lead);
            if (way.Count < 2) return false;
            Smooth(way);

            tourDiver = Instantiate(data.diver, tourRoot.transform).transform;
            foreach (var c in tourDiver.GetComponentsInChildren<Collider>()) c.enabled = false;
            var swim = tourDiver.GetComponentInChildren<Animator>();
            if (swim) swim.Play("renang");
            var lamp = new GameObject("Lamp").AddComponent<Light>();
            lamp.transform.SetParent(tourDiver, false);
            lamp.transform.localPosition = new Vector3(0, 1.6f, 0.4f);
            lamp.type = LightType.Spot;
            lamp.spotAngle = 70;
            lamp.range = 18;
            lamp.intensity = 6;
            lamp.color = new Color(1, 0.96f, 0.85f);

            foreach (var spot in order)
            {
                var stats = data.Enemy(spot.what);
                var at = spot.transform.position;
                if (Physics.Raycast(at + Vector3.up * 2, Vector3.down, out var ground, 40, ~0, QueryTriggerInteraction.Ignore))
                    at.y = stats.floor ? ground.point.y + 0.05f : Mathf.Max(at.y, ground.point.y + 1.2f);
                var body = Instantiate(stats.prefab, at, spot.transform.rotation, tourRoot.transform).transform;
                foreach (var c in body.GetComponentsInChildren<Collider>()) c.enabled = false;
                body.localScale *= Mathf.Clamp(0.9f / stats.radius, 1, 2.5f);      // the small ones are made big enough to see
                var dizzy = body.Find("Dizzy");
                if (dizzy) dizzy.gameObject.SetActive(false);
                var animator = body.GetComponentInChildren<Animator>();
                if (animator && animator.HasState(0, Animator.StringToHash(stats.swimClip))) animator.Play(stats.swimClip);
                tourFish.Add(new TourFish { body = body, animator = animator, stats = stats, home = at, phase = Random.value * 6.3f });
            }
            return true;
        }

        bool TourBlocked(Vector3 a, Vector3 b)
        {
            var d = b - a;
            return Physics.SphereCastAll(a, 0.6f, d.normalized, d.magnitude, ~0, QueryTriggerInteraction.Ignore)
                .Any(h => h.collider.name != "InvisibleWalls" && !h.collider.name.StartsWith("batas"));
        }

        // Catmull-Rom through the stops, as a dense polyline with its running length.
        void Smooth(List<Vector3> way)
        {
            var points = new List<Vector3>();
            for (int i = 0; i < way.Count - 1; i++)
            {
                Vector3 p0 = way[Mathf.Max(i - 1, 0)], p1 = way[i], p2 = way[i + 1], p3 = way[Mathf.Min(i + 2, way.Count - 1)];
                for (int k = 0; k < 14; k++)
                {
                    float t = k / 14f;
                    points.Add(0.5f * (2 * p1 + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (3 * p1 - p0 - 3 * p2 + p3) * t * t * t));
                }
            }
            points.Add(way[way.Count - 1]);
            tourPoints = points.ToArray();
            tourAt = new float[tourPoints.Length];
            for (int i = 1; i < tourPoints.Length; i++) tourAt[i] = tourAt[i - 1] + Vector3.Distance(tourPoints[i - 1], tourPoints[i]);
        }

        Vector3 TourPoint(float s)
        {
            s = Mathf.Clamp(s, 0, tourAt[tourAt.Length - 1]);
            int i = System.Array.BinarySearch(tourAt, s);
            if (i < 0) i = ~i;
            i = Mathf.Clamp(i, 1, tourAt.Length - 1);
            return Vector3.Lerp(tourPoints[i - 1], tourPoints[i], Mathf.InverseLerp(tourAt[i - 1], tourAt[i], s));
        }

        // Every frame, from LateUpdate while no world is up: the diver and creatures move, the camera follows, the water is set.
        void TourFrame()
        {
            if (!tourRoot || tourPoints == null) return;
            float dt = Time.deltaTime, end = tourAt[tourAt.Length - 1];
            tourTime += dt;
            // Slower beside a creature, so it stays in the picture for a while.
            float close = tourFish.Count == 0 ? 99 : tourFish.Min(f => Vector3.Distance(f.body.position, TourPoint(tourS)));
            tourS += TourSpeed * Mathf.Lerp(0.45f, 1, Mathf.SmoothStep(0, 1, (close - 4) / 10)) * dt;
            if (tourS >= end)
            {
                if (!StartTour(tourMap + 1)) { tourFailed = true; StopTour(); }
                return;
            }

            var at = TourPoint(tourS);
            var fwd = (TourPoint(tourS + 1.5f) - at).normalized;
            if (fwd == Vector3.zero) fwd = Vector3.forward;
            tourDiver.SetPositionAndRotation(at + TourDiverOffset, Quaternion.LookRotation(fwd));

            // Behind and a little to the right and above, so the diver is in the lower middle and the way ahead is clear.
            // The camera sits on the side away from the nearest creature, so the diver is in front of it.
            var right = Vector3.Cross(Vector3.up, fwd).normalized;
            var nearest = tourFish.OrderBy(f => (f.body.position - at).sqrMagnitude).FirstOrDefault();
            float sideWanted = nearest != null && Vector3.Distance(nearest.body.position, at) < 16 ? (Vector3.Dot(right, nearest.body.position - at) > 0 ? -2.2f : 2.2f) : 1.6f;
            tourSide = tourTime < 0.05f ? sideWanted : Mathf.Lerp(tourSide, sideWanted, 1 - Mathf.Exp(-1.5f * dt));
            var wanted = at - fwd * Mathf.Lerp(TourBehind, 3, tourFocus) + right * tourSide + Vector3.up * 1.1f;
            wanted.y = Mathf.Min(wanted.y, tourWorld.waterY - 0.8f);
            var pull = wanted - at;
            if (Physics.SphereCast(at, 0.3f, pull.normalized, out var wall, pull.magnitude, ~0, QueryTriggerInteraction.Ignore))
                wanted = at + pull.normalized * Mathf.Max(0.8f, wall.distance - 0.2f);
            tourCam = tourTime < 0.05f ? wanted : Vector3.Lerp(tourCam, wanted, 1 - Mathf.Exp(-3 * dt));

            // Looks ahead along the route, and a little towards the nearest creature in front.
            var gaze = TourPoint(tourS + 6);
            var near = tourFish.Where(f => Vector3.Dot(f.body.position - at, fwd) > 0 && Vector3.Distance(f.body.position, at) < 14)
                .OrderBy(f => (f.body.position - at).sqrMagnitude).FirstOrDefault();
            tourFocus = Mathf.Lerp(tourFocus, near != null ? 1 : 0, 1 - Mathf.Exp(-2 * dt));
            if (near != null) gaze = Vector3.Lerp(gaze, near.body.position, 0.75f * tourFocus);
            var look = Quaternion.LookRotation(gaze - tourCam);
            tourLook = tourTime < 0.05f ? look : Quaternion.Slerp(tourLook, look, 1 - Mathf.Exp(-2.5f * dt));
            view.transform.SetPositionAndRotation(tourCam, tourLook);

            foreach (var f in tourFish) TourCreature(f, at, dt);

            // Dark at the start and end of each map, by fog, so the menu on top is left as it is.
            float remaining = (end - tourS) / TourSpeed;
            float black = Mathf.Max(1 - tourTime / TourFade, 1 - remaining / TourFade);
            black = Mathf.Clamp01(black);
            bool under = tourCam.y < tourWorld.waterY;
            var a = under ? tourWorld.water : tourWorld.air;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Color.Lerp(a.fogColor, Color.black, black);
            RenderSettings.fogStartDistance = Mathf.Lerp(a.fogStart, 0.5f, black);
            RenderSettings.fogEndDistance = Mathf.Lerp(a.fogEnd, 3, black);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = a.ambient;
            view.backgroundColor = Color.Lerp(a.background, Color.black, black);
            var sky = !under && tourMood ? tourMood.Sky : null;
            RenderSettings.skybox = sky;
            view.clearFlags = sky ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            if (tourWorld.sun)
            {
                tourWorld.sun.color = a.sunColor;
                tourWorld.sun.intensity = a.sunIntensity;
                tourWorld.sun.transform.rotation = Quaternion.Euler(a.sunEuler);
            }
            if (tourMood) tourMood.Apply(view, under, tourWorld.sun, sound, dt);
        }

        // A creature circles its spawn point, and bares its teeth once as the diver swims by.
        void TourCreature(TourFish f, Vector3 diver, float dt)
        {
            if (f.stats.patrolRadius > 0 && !f.stats.floor)
            {
                float a = Time.time * 0.35f + f.phase, r = Mathf.Min(f.stats.patrolRadius, 2.5f);
                var offset = new Vector3(Mathf.Sin(a), Mathf.Sin(a * 2) * 0.15f, Mathf.Cos(a)) * r;
                var heading = new Vector3(Mathf.Cos(a), 0, -Mathf.Sin(a));
                f.body.position = f.home + offset;
                f.body.rotation = Quaternion.Slerp(f.body.rotation, Quaternion.LookRotation(heading), 1 - Mathf.Exp(-4 * dt));
            }
            if (!f.animator) return;
            float near = Vector3.Distance(f.body.position, diver);
            if (!f.roaring && near < 9 && Time.time - f.roarAt > 14 && f.animator.HasState(0, Animator.StringToHash(f.stats.attackClip)))
            {
                f.roaring = true;
                f.roarAt = Time.time;
                f.animator.CrossFadeInFixedTime(f.stats.attackClip, 0.3f);
            }
            else if (f.roaring && Time.time - f.roarAt > 1.8f)
            {
                f.roaring = false;
                f.animator.CrossFadeInFixedTime(f.stats.swimClip, 0.3f);
            }
        }
    }
}
