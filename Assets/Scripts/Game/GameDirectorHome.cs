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
        const float AttackSeconds = 9, BiteAt = 3.6f, ShoreSeconds = 8, AttackSize = 7;
        int home;               // 0 none, 1 leaving the dive map, 2 arriving at the dock, 3 the 7 PM attack, 4 washed up on the island
        float homeTime, leaveSpeed;
        bool arriving;          // the arrival shot fades in instead of out
        Vector3 leaveHeading, dockAt, seaAt, alongSea;
        Quaternion dock;
        Transform ambush;       // the giant fish
        Vector3 shipAt, hitAxis, shoreAt;
        Quaternion shipRot;
        float fishLength;

        bool CanFilmHome => Diving && World && World.ferry && CurrentMode != Mode.Menu && !Mission;
        public bool WashedUp => home == 4;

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
            float length = home == 1 ? LeaveSeconds : home == 3 ? AttackSeconds : home == 4 ? ShoreSeconds : ArriveSeconds;
            bool skip = homeTime > 1 && keys != null && keys.spaceKey.wasPressedThisFrame;
            homeTime += skip ? length : dt;
            float t = Mathf.Clamp01(homeTime / length);
            travelled = t;
            if (home == 1) Leave(dt);
            else if (home == 3) Attack();
            else if (home == 4) { ShoreCamera(t); if (t >= 1) { home = 0; FinishDay(); } return; }
            else Dock(t);
            if (t < 1) return;
            EndSailOff();
            if (home == 3) { EndAttack(); return; }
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

        // 7 PM: a giant fish rams the ship from the side. Filmed from outside, like the sail-off.
        void StartAttack()
        {
            home = 3;
            homeTime = 0;
            arriving = false;
            ui.Show(UIScreenId.Hud);
            ui.Radio.Hide();
            ui.Hud.SetAlert("");
            ui.ShowMessage(UIStrings.ShipAttacked, AttackSeconds);
            var ship = World.ferry;
            shipAt = ship.position;
            shipRot = ship.rotation;
            hitAxis = ship.right;
            BeginTravel(shipAt + ship.forward);      // only for the camera outside the ship; the ship itself stays put
            sound.Play("sfx_heart");
            var stats = data.Enemy("enemy_hiu");
            if (!stats || !stats.prefab) return;
            ambush = Instantiate(stats.prefab, shipAt - hitAxis * 80, Quaternion.LookRotation(hitAxis), World.transform).transform;
            ambush.localScale *= AttackSize;
            var size = new Bounds(ambush.position, Vector3.zero);
            foreach (var r in ambush.GetComponentsInChildren<Renderer>()) size.Encapsulate(r.bounds);
            fishLength = Mathf.Max(size.size.x, size.size.z, 8);
            var animator = ambush.GetComponentInChildren<Animator>();
            if (animator && animator.HasState(0, Animator.StringToHash(stats.attackClip))) animator.CrossFadeInFixedTime(stats.attackClip, 0.4f);
        }

        // The fish comes out of the murk, hits the hull at BiteAt, and the ship heaves over and shakes.
        void Attack()
        {
            float t = homeTime, k = Mathf.Clamp01(t / BiteAt), u = Mathf.Max(0, t - BiteAt);
            if (ambush)
            {
                float gap = t < BiteAt ? 70 * (1 - Mathf.Pow(k, 2.2f)) : u * 5;
                float away = 3.4f + fishLength * 0.5f + gap;
                ambush.position = shipAt - hitAxis * away + Vector3.up * (World.waterY - 0.8f + 0.3f * Mathf.Sin(t * 1.6f));
                ambush.rotation = Quaternion.LookRotation(t < BiteAt ? hitAxis : Quaternion.AngleAxis(Mathf.Min(70, u * 40), Vector3.up) * hitAxis);
            }
            var ship = World.ferry;
            if (t < BiteAt) { ship.SetPositionAndRotation(shipAt, shipRot); return; }
            if (!hit) { hit = true; sound.Play("sfx_feri_peringatan"); sound.Play("sfx_mati"); }
            float shove = 1 - Mathf.Exp(-u * 3), calm = Mathf.Exp(-u * 0.45f);
            var jolt = Random.insideUnitSphere * (0.4f * Mathf.Exp(-u * 2.2f));
            ship.SetPositionAndRotation(shipAt + hitAxis * (3.5f * shove) + jolt + Vector3.down * (0.12f * u),
                shipRot * Quaternion.Euler(6 * calm * Mathf.Sin(u * 2.5f), 0, -26 * calm * Mathf.Cos(u * 2.2f)));
        }
        bool hit;

        // What was carried, in the cargo or bought for the dive is gone; the island is next.
        void EndAttack()
        {
            hit = false;
            if (ambush) Destroy(ambush.gameObject);
            ambush = null;
            var lost = lostToday.Select(Row).ToList();
            foreach (var item in inventory.Carried.Concat(inventory.cargo).Where(i => i && !IsFragment(i)).Distinct())
                if (item.data.junk) lost.Add(Row(new Stored { data = item.data, map = item.origin >= 0 ? item.origin : destination }));
            ui.View<SummaryView>().Set(new List<SellView.Item>(), lost);
            lostToday.Clear();
            story = -1;
            destination = -1;
            Load(data.baseIsland, false, PointId.PlayerSpawn, false);      // clears the inventory with the old world
            black = 1;
            home = 4;
            homeTime = 0;
            var spot = Point(PointId.PlayerSpawn);
            shoreAt = spot.position + spot.right * 3.5f;      // on the sand beside the dock, not on the planks
            if (Physics.Raycast(shoreAt + Vector3.up * 3, Vector3.down, out var ground, 8, ~0, QueryTriggerInteraction.Ignore)) shoreAt = ground.point;
            player.Place(shoreAt, spot.eulerAngles.y);
            ui.ShowMessage(UIStrings.WashedUp, ShoreSeconds - 1);
            sound.StopAll();
            sound.Play("sfx_cebur");
        }

        // Lying on the sand at the water's edge, the eye just above it, then getting up.
        Vector3 shoreEye;
        Quaternion shoreLook;
        void ShoreCamera(float t)
        {
            float rise = Mathf.SmoothStep(0, 1, (t - 0.4f) / 0.55f);
            shoreEye = shoreAt + Vector3.up * Mathf.Lerp(0.3f, 1.55f, rise);
            shoreLook = Quaternion.Euler(Mathf.Lerp(-18, 6, rise), player.yaw, Mathf.Lerp(78, 0, rise) + 3 * Mathf.Sin(Time.time * 1.7f) * (1 - rise));
        }
        public Vector3 ShoreEye => shoreEye;
        public Quaternion ShoreLook => shoreLook;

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
