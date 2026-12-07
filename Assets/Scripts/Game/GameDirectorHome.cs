using System.Collections.Generic;
using DeepSeaDive.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DeepSeaDive.Game
{
    // Head Back (GDD 15.3): clear the dive site, turn under way in open water, then back down the channel to the dock.
    public partial class GameDirector
    {
        const float LeaveSeconds = 8, ArriveSeconds = 17, LeaveSpeed = 9, HomeTurn = 40;
        const float BerthTurnShare = 0.43f, BerthTurnRadius = 12, BerthTurnDegrees = 135;
        const float LeftBehindSeconds = 12;
        int home;               // 0 none, 1 leaving the dive map, 2 arriving at the dock
        float leftBehind;
        float homeTime, leaveSpeed, leaveClearance;
        bool arriving;          // the arrival shot fades in instead of out
        Vector3 leaveHeading, dockAt, backingStart, alongSea;
        Quaternion dock;

        bool CanFilmHome => Diving && World && World.ferry && CurrentMode != Mode.Menu && !Mission;
        bool UseDepartureClearance => FerryLeft || World.preferOpenSeaDeparture || Mood && Mood.storm;
        public bool FerryLeft => leftBehind > 0;

        // The clearest way out to sea from here, preferring the way the bow already points (islands, wrecks and rocks count).
        Vector3 ClearHeading(Transform ferry)
        {
            var from = ferry.position + Vector3.up * 1.5f;
            bool checkClearance = UseDepartureClearance;
            // The wreck and the Dead Reef spires sit on the north horizon.
            var openSea = -World.transform.forward;
            // Islands and rocks outside the map walls have no colliders, so what shows above the water counts by its bounds as well.
            var low = new Vector3(ferry.position.x, World.waterY + 0.6f, ferry.position.z);
            var blocks = new List<Bounds>();
            foreach (var r in World.GetComponentsInChildren<Renderer>())
            {
                var b = r.bounds;
                if (r.transform.IsChildOf(ferry) || b.size.x > 300 || b.max.y < World.waterY + 1f
                    || b.min.y > (checkClearance ? World.waterY + 4 : low.y)) continue;
                if (checkClearance) b.center = new Vector3(b.center.x, low.y, b.center.z);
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
                    {
                        // A sweep reports a synthetic hit at zero when its wide sphere already overlaps a surface.
                        if (!checkClearance || hit.distance > 0.01f) clear = hit.distance;
                    }
                var ray = new Ray(low, way);
                foreach (var b in blocks)
                {
                    if (checkClearance && b.Contains(low) && Vector3.Dot(b.center - low, way) <= 0) continue;
                    if (b.IntersectRay(ray, out float d) && d < clear) clear = d;
                }
                float score = Mathf.Min(clear, 110) - Mathf.Abs(angle) * 0.12f;
                if (checkClearance)
                {
                    // Only prefer the open-water side among routes long enough for the whole filmed departure.
                    float usable = LeaveSpeed * LeaveSeconds + 8;
                    score = clear >= usable ? 100 + 30 * Vector3.Dot(way, openSea) - Mathf.Abs(angle) * 0.035f : clear - usable;
                }
                if (score <= bestScore) continue;
                bestScore = score;
                best = way;
                leaveClearance = clear;
            }
            return best;
        }

        void StartHome()
        {
            home = 1;
            homeTime = 0;
            leaveSpeed = UseDepartureClearance ? 0 : Mathf.Clamp(FerrySpeed, 0, LeaveSpeed);
            arriving = false;
            ui.Show(UIScreenId.Hud);       // the chart board (Head Back) is still open, and an open screen stops time
            ui.Radio.Hide();
            ui.ShowMessage(UIStrings.HeadingHome, LeaveSeconds);
            leaveHeading = ClearHeading(World.ferry);
            BeginTravel(World.ferry.position + leaveHeading * 120);
        }

        void HomeTick(float dt)
        {
            if (home == 0 || dt <= 0) return;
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
                alongSea = (ferryTo - dockAt).normalized;
                backingStart = ferryTo + alongSea * 13;
                travelEye += alongSea * 7 + Vector3.up * 3;
                Dock(0);
                ui.ShowMessage("", 0);
                return;
            }
            home = 0;
            arriving = false;
            FinishDay();
        }

        // At sunset the ship leaves on schedule. A diver still in the water gets a short, playable final stretch.
        void MissFerry()
        {
            leftBehind = LeftBehindSeconds;
            ferryFrom = World.ferry.position;
            leaveSpeed = 0;
            leaveHeading = ClearHeading(World.ferry);
            player.LetGoOfLadder();
            Warn(UIStrings.MissedFerry);
            ui.Hud.SetAlert(UIStrings.MissedFerry);
            NightSpawn(5, 27);
        }

        void TickMissedFerry(float dt)
        {
            Leave(dt);
            if (leftBehind <= dt || vitals.hp <= 0)
            {
                EndDay(false);
                return;
            }
            leftBehind -= dt;
        }

        // The bow swings round to the clear heading while the ferry gathers speed, then it sails straight out.
        void Leave(float dt)
        {
            var ship = World.ferry;
            float angle = Vector3.SignedAngle(ship.forward, leaveHeading, Vector3.up);
            float steering = Mathf.Min(HomeTurn, Mathf.Abs(angle) * 2.7f) * dt;
            steering = Mathf.Min(steering, Mathf.Abs(angle));
            var heading = Quaternion.AngleAxis(Mathf.Sign(angle) * steering, Vector3.up) * ship.forward;
            // Keep a little steerage while turning, then build speed as the bow clears the site.
            bool checkClearance = UseDepartureClearance;
            float aligned = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(checkClearance ? 10 : 120, checkClearance ? 1 : 12, Mathf.Abs(angle)));
            leaveSpeed = Mathf.MoveTowards(leaveSpeed, Mathf.Lerp(checkClearance ? 0 : 0.7f, LeaveSpeed, aligned), 2.4f * dt);
            float step = leaveSpeed * dt;
            if (checkClearance)
            {
                float remaining = leaveClearance - 8 - Vector3.Dot(ship.position - ferryFrom, leaveHeading);
                step = Mathf.Min(step, Mathf.Max(0, remaining));
            }
            ship.SetPositionAndRotation(ship.position + heading * step, Quaternion.LookRotation(heading));
        }

        // The bow follows the tangent of the turn. Shift to reverse only once the stern points down the clear channel.
        void Dock(float t)
        {
            if (t < BerthTurnShare)
            {
                float u = 1 - Mathf.Sin(t / BerthTurnShare * Mathf.PI * 0.5f);
                float angle = BerthTurnDegrees * u;
                float radians = angle * Mathf.Deg2Rad;
                var side = Vector3.Cross(alongSea, Vector3.up);
                var at = backingStart + BerthTurnRadius * (side * (1 - Mathf.Cos(radians)) - alongSea * Mathf.Sin(radians));
                var heading = Quaternion.AngleAxis(angle, Vector3.up) * alongSea;
                World.ferry.SetPositionAndRotation(at, Quaternion.LookRotation(heading));
                return;
            }

            float approach = Mathf.InverseLerp(BerthTurnShare, 1, t);
            float distance = Mathf.SmoothStep(0, 1, approach);
            var rotation = Quaternion.Slerp(Quaternion.LookRotation(alongSea), dock, Mathf.SmoothStep(0, 1, approach));
            World.ferry.SetPositionAndRotation(Vector3.Lerp(backingStart, dockAt, distance), rotation);
        }
    }
}
