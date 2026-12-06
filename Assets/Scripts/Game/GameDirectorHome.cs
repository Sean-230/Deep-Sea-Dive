using System.Collections.Generic;
using System.Linq;
using DeepSeaDive.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DeepSeaDive.Game
{
    // Head Back (GDD 15.3): the ferry turns away from whatever is ahead and sails off the dive map, seen from outside; then,
    // on the island, it comes in from the sea, turns round in open water and backs into the dock (the dock faces the sea).
    public partial class GameDirector
    {
        const float LeaveSeconds = 8, ArriveSeconds = 14, LeaveSpeed = 9, HomeTurn = 45, TurnStop = 30, ApproachShare = 0.5f, TurnShare = 0.22f;
        int home;               // 0 none, 1 leaving the dive map, 2 arriving at the dock
        float homeTime, leaveSpeed;
        bool arriving;          // the arrival shot fades in instead of out
        Vector3 leaveHeading, dockAt, seaAt, alongSea;
        Quaternion dock;

        bool CanFilmHome => Diving && World && World.ferry && CurrentMode != Mode.Menu && !Mission;

        // The clearest way out to sea from here, preferring the way the bow already points (islands, wrecks and rocks count).
        Vector3 ClearHeading(Transform ferry)
        {
            var from = ferry.position + Vector3.up * 1.5f;
            // Islands and rocks outside the map walls have no colliders, so what shows above the water counts by its bounds as well.
            var low = new Vector3(ferry.position.x, World.waterY + 0.6f, ferry.position.z);
            var blocks = new List<Bounds>();
            foreach (var r in World.GetComponentsInChildren<Renderer>())
            {
                var b = r.bounds;
                if (r.transform.IsChildOf(ferry) || b.size.x > 300 || b.max.y < World.waterY + 1f || b.min.y > low.y) continue;     // not the ferry, the sea or the sky
                b.Expand(new Vector3(11, 0, 11));       // the ferry is wide: keep it a hull away
                blocks.Add(b);
            }
            Vector3 best = ferry.forward;
            float bestScore = float.MinValue;
            for (int angle = -180; angle < 180; angle += 15)
            {
                var way = Quaternion.Euler(0, angle, 0) * Vector3.ProjectOnPlane(ferry.forward, Vector3.up).normalized;
                float clear = 120;
                foreach (var hit in Physics.SphereCastAll(from, 5.5f, way, 120, ~0, QueryTriggerInteraction.Ignore))
                    if (!hit.transform.IsChildOf(ferry) && !hit.collider.GetComponentInParent<PlayerController>() && hit.collider.name != "InvisibleWalls" && !hit.collider.name.StartsWith("batas") && hit.distance < clear && hit.point.y > World.seabedY + 1.5f)
                        clear = hit.distance;
                var ray = new Ray(low, way);
                foreach (var b in blocks)
                    if (b.IntersectRay(ray, out float d) && d < clear) clear = d;
                float score = Mathf.Min(clear, 110) - Mathf.Abs(angle) * 0.12f;
                if (score > bestScore) { bestScore = score; best = way; }
            }
            return best;
        }

        void StartHome()
        {
            home = 1;
            homeTime = 0;
            leaveSpeed = 0;
            arriving = false;
            ui.Show(UIScreenId.Hud);       // the chart board (Head Back) is still open, and an open screen stops time
            ui.Radio.Hide();
            ui.ShowMessage(UIStrings.HeadingHome, LeaveSeconds);
            leaveHeading = ClearHeading(World.ferry);
            BeginTravel(World.ferry.position + leaveHeading * 120);
        }

        void HomeTick(float dt)
        {
            if (home == 0) return;
            var keys = Keyboard.current;
            float length = home == 1 ? LeaveSeconds : ArriveSeconds;
            bool skip = homeTime > 1 && keys != null && keys.spaceKey.wasPressedThisFrame;
            homeTime += skip ? length : dt;
            float t = Mathf.Clamp01(homeTime / length);
            travelled = t;
            if (home == 1) Leave(dt);
            else Dock(t);
            if (t < 1) return;
            EndSailOff();
            if (home == 1)
            {
                home = 2;
                homeTime = 0;
                Load(data.baseIsland, false, PointId.BoardFerry, false);
                black = 0;
                BeginTravel();
                arriving = true;
                dock = World.ferry.rotation;
                dockAt = ferryFrom;
                seaAt = ferryTo;
                alongSea = Vector3.ProjectOnPlane(seaAt - dockAt, Vector3.up).normalized;
                Dock(0);
                ui.ShowMessage("", 0);
                return;
            }
            home = 0;
            arriving = false;
            FinishDay();
        }

        // The bow swings round to the clear heading while the ferry gathers speed, then it sails straight out.
        void Leave(float dt)
        {
            var ship = World.ferry;
            var heading = Vector3.RotateTowards(ship.forward, leaveHeading, HomeTurn * Mathf.Deg2Rad * dt, 0);
            // Turn first, then gather speed: the bow must not push on toward what it is turning away from.
            float aligned = Mathf.Clamp01(Vector3.Dot(ship.forward, leaveHeading));
            leaveSpeed = Mathf.MoveTowards(leaveSpeed, LeaveSpeed * Mathf.Max(0.1f, aligned * aligned * aligned), 3 * dt);
            ship.SetPositionAndRotation(ship.position + heading * (leaveSpeed * dt), Quaternion.LookRotation(heading));
        }

        // In from the sea along the way the ferry sails out (it is clear), a stop, a turn on the spot, then backing in to the dock.
        void Dock(float t)
        {
            float far = Vector3.Distance(dockAt, seaAt), stop = TurnStop;
            Vector3 at, heading;
            if (t < ApproachShare)
            {
                at = dockAt + alongSea * Mathf.Lerp(far, stop, Mathf.SmoothStep(0, 1, t / ApproachShare));
                heading = -alongSea;
            }
            else if (t < ApproachShare + TurnShare)
            {
                at = dockAt + alongSea * stop;
                heading = Quaternion.AngleAxis(180 * Mathf.SmoothStep(0, 1, (t - ApproachShare) / TurnShare), Vector3.up) * -alongSea;
            }
            else
            {
                float u = Mathf.SmoothStep(0, 1, (t - ApproachShare - TurnShare) / (1 - ApproachShare - TurnShare));
                at = dockAt + alongSea * Mathf.Lerp(stop, 0, u);
                heading = alongSea;      // stern first
            }
            at.y = dockAt.y;
            World.ferry.SetPositionAndRotation(at, Quaternion.LookRotation(heading));
        }
    }
}
