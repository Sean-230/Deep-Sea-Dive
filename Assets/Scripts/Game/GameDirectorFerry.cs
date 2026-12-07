using System.Collections.Generic;
using System.Linq;
using DeepSeaDive.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DeepSeaDive.Game
{
    // Rowan steers the ferry around the dive map in third person (GDD 18.1, changed 1 December 2026), the chart table,
    // the bag's capacity and the containers on the seabed.
    public partial class GameDirector
    {
        const float TopSpeed = 5, Reverse = 1.5f, Accel = 2, TurnRate = 24, EdgeMargin = 10;   // the maps are 1.22x wider: the crossing takes as long as before
        public bool Steering { get; private set; }
        public float FerrySpeed { get; private set; }
        public bool netBag;
        readonly List<LootBox> containers = new List<LootBox>();
        public IReadOnlyList<LootBox> Containers => containers;
        public FerryChart Chart { get; private set; }
        bool blockedShown, itemsHidden;
        int tookHelm;          // the frame of the E that took the wheel, so it does not also let go
        Vector3 steerEye;

        // Five items; the Net Bag adds 2, Sturdy Bag 1 adds 1 and Sturdy Bag 2 adds 2: ten at most, all bought with credits.
        public const int StartBag = 5;
        public int BagCapacity
        {
            get
            {
                var upgrades = ui.View<UpgradeView>();
                return StartBag + (netBag ? 2 : 0) + (upgrades.Owns(UIStrings.SturdyBag1) ? 1 : 0) + (upgrades.Owns(UIStrings.SturdyBag2) ? 2 : 0);
            }
        }

        public bool CanSteer => (CurrentMode == Mode.Rowan || CurrentMode == Mode.Tutorial && tutorial.Current == TutorialSystem.Step.T16)
            && Diving && !Filming && !FerryLeft && World && World.ferry;

        public void TakeHelm()
        {
            if (!CanSteer) return;
            Steering = true;
            tookHelm = Time.frameCount;
            FerrySpeed = 0;
            blockedShown = false;
            player.gameObject.SetActive(false);
            steerEye = World.ferry.position - World.ferry.forward * 17 + Vector3.up * 8;
            sound.Play("sfx_tangga");
        }

        // M at the helm opens the sea chart over the steering view; it shuts with the helm (E), Pause, the day or the dive.
        bool mapOpen;
        CanvasGroup hudCover;
        public bool MapOpen => mapOpen && Steering;
        public bool SignalSeen => signalShown;
        public bool ChartUp => CurrentMode != Mode.Menu && CurrentMode != Mode.Story && Diving && (ui.Current == UIScreenId.FerryBoard || MapOpen);
        public Vector3? ChartSignal => (SignalSeen || CurrentMode == Mode.Tutorial) && Fragment && inventory.twoHanded != Fragment ? Fragment.transform.position : (Vector3?)null;     // the Tutorial's signal is known from T16
        public Vector3? ChartHeart => Heart ? heartCenter : (Vector3?)null;

        // Standing on the deck (not swimming or climbing, and inside the hull's outline).
        public bool OnDeck
        {
            get
            {
                if (!World || !World.ferry || FerryLeft || player.Swimming || player.Climbing) return false;
                var local = World.ferry.InverseTransformPoint(player.transform.position);
                return Mathf.Abs(local.x) < 3.6f && Mathf.Abs(local.z) < 8.2f;
            }
        }

        public void ToggleMap()
        {
            if (Steering) mapOpen = !mapOpen;
        }

        void MapTick()
        {
            if (!Steering || !Diving || tutorial.Dead || ui.Current != UIScreenId.Hud) mapOpen = false;
        }

        // The chart needs the room: the expedition HUD steps aside while it is up.
        void CoverHud(bool covered)
        {
            if (!hudCover)
            {
                hudCover = ui.Hud.GetComponent<CanvasGroup>();
                if (!hudCover) hudCover = ui.Hud.gameObject.AddComponent<CanvasGroup>();
            }
            hudCover.alpha = covered ? 0 : 1;
            hudCover.blocksRaycasts = !covered;
        }

        public void LeaveHelm()
        {
            if (!Steering) return;
            Steering = false;
            mapOpen = false;
            FerrySpeed = 0;
            Feel(0);
            player.gameObject.SetActive(true);
            var helm = Point(PointId.Helm);
            player.Place(helm.position + Vector3.up * 0.05f, helm.eulerAngles.y);
        }

        // W and S set the throttle, A and D turn (more slowly when the ferry barely moves), E lets go of the wheel.
        void Steer(float dt)
        {
            var keys = Keyboard.current;
            if (keys != null && keys.eKey.wasPressedThisFrame && Time.frameCount != tookHelm) { LeaveHelm(); return; }
            float throttle = keys == null ? 0 : (keys.wKey.isPressed ? 1 : 0) - (keys.sKey.isPressed ? 1 : 0);
            float turn = keys == null ? 0 : (keys.dKey.isPressed ? 1 : 0) - (keys.aKey.isPressed ? 1 : 0);
            float wanted = throttle > 0 ? TopSpeed : throttle < 0 ? -Reverse : 0;
            FerrySpeed = Mathf.MoveTowards(FerrySpeed, wanted, Accel * dt);
            var ship = World.ferry;
            float grip = Mathf.Clamp(Mathf.Abs(FerrySpeed) / 2, 0.35f, 1);
            var turned = ship.rotation * Quaternion.Euler(0, turn * TurnRate * grip * dt * (FerrySpeed < -0.05f ? -1 : 1), 0);
            var moved = ship.position + turned * Vector3.forward * (FerrySpeed * dt);
            if (Clear(moved, turned))
            {
                ship.SetPositionAndRotation(moved, turned);
                Physics.SyncTransforms();
                blockedShown = false;
            }
            else
            {
                FerrySpeed = 0;
                if (!blockedShown) { blockedShown = true; ui.ShowMessage(UIStrings.FerryBlocked, 3); sound.Play("sfx_ui_gagal"); }
            }
        }

        // Inside the map with room to spare, and the hull touches nothing (rocks, wrecks, the map's walls).
        bool Clear(Vector3 at, Quaternion facing)
        {
            var c = World.transform.position;
            if (Mathf.Abs(at.x - c.x) > World.halfExtent.x - EdgeMargin || Mathf.Abs(at.z - c.z) > World.halfExtent.y - EdgeMargin) return false;
            var ship = World.ferry;
            foreach (var hit in Physics.OverlapBox(at + Vector3.down * 0.6f, new Vector3(3.2f, 1.1f, 7.8f), facing, ~0, QueryTriggerInteraction.Ignore))
                if (!hit.transform.IsChildOf(ship) && hit.transform != player.transform && !hit.GetComponentInParent<WorldItem>() && !hit.GetComponentInParent<LootBox>() && !hit.GetComponentInParent<Enemy>()) return false;   // loose things never stop the hull
            return true;
        }

        // Behind and above the stern, swinging round smoothly as the ferry turns. Speed shows: the lens widens, the engine
        // shakes and rolls the view a little, and the bow foam and the streaks past the view grow with the throttle.
        void SteerCamera()
        {
            var ship = World.ferry;
            var wanted = ship.position - ship.forward * 17 + Vector3.up * 8;
            steerEye = Vector3.Lerp(steerEye, wanted, 1 - Mathf.Exp(-3 * Time.deltaTime));
            var look = ship.position + ship.forward * 6 + Vector3.up * 1.5f - steerEye;
            float power = Mathf.Abs(FerrySpeed) / TopSpeed, t = Time.time;
            float roll = Mathf.Sin(t * 2.1f) * 1.2f * power;
            var shake = new Vector3(Mathf.Sin(t * 13f), Mathf.Sin(t * 17f + 1f), 0) * 0.03f * power;
            view.transform.SetPositionAndRotation(steerEye + shake, Quaternion.LookRotation(look) * Quaternion.Euler(0, 0, roll));
            if (fovBase == 0) fovBase = view.fieldOfView;
            view.fieldOfView = Mathf.MoveTowards(view.fieldOfView, fovBase + 10 * power, Time.deltaTime * 20);
            var streaks = ship.Find("Streaks");
            if (streaks) streaks.position = steerEye + look.normalized * 4;
            Feel(power);
        }

        // The bow foam and the streaks come on with the throttle (see WorldBuildMood.Feel).
        void Feel(float power)
        {
            foreach (var (name, rate) in new[] { ("BowFoam", 45f), ("Streaks", 70f) })
            {
                var fx = World.ferry.Find(name);
                if (!fx) continue;
                var emission = fx.GetComponent<ParticleSystem>().emission;
                emission.rateOverTime = rate * power;
            }
        }

        // ---------------------------------------------------------------- containers (GDD 5, 17.4)

        // Three to five containers on the seabed. Their contents come out of the day's junk, at most half of it.
        int PlaceContainers(int map, List<WorldPoint> spots)
        {
            int count = Random.Range(3, 6), cap = JunkPerDay[map] / 2;
            int inside = Mathf.Min(cap, Random.Range(count, count * 3 + 1));
            for (int i = 0; i < count && spots.Count > 0; i++)
            {
                var spot = spots[spots.Count - 1];
                spots.RemoveAt(spots.Count - 1);
                int kind = Random.Range(0, data.lootModels.Length);
                var at = spot.transform.position;
                at.y = Ground(at + Vector3.up * 2, at.y);
                var box = Instantiate(data.lootModels[kind], at, Quaternion.Euler(0, Random.Range(0, 360f), 0), World.transform).AddComponent<LootBox>();
                box.Init(UIStrings.Containers[kind], map, kind == 2);
                containers.Add(box);
            }
            // one each first, then more while the share lasts, at most 3 in one container
            for (int n = 0, k = 0; n < inside && containers.Count > 0; k++)
            {
                var box = containers[k % containers.Count];
                if (box.contents.Count >= 3) { if (containers.All(b => b.contents.Count >= 3)) break; continue; }
                box.contents.Add(PickJunk(map));
                n++;
            }
            return containers.Sum(b => b.contents.Count);
        }

        ItemData PickJunk(int map)
        {
            float roll = Random.value;
            int rarity = 0;
            for (float sum = Rarity[map][0]; rarity < 3 && roll > sum; sum += Rarity[map][++rarity]) { }
            var choices = data.items.Where(i => i.junk && i.rarity == rarity).ToArray();
            return choices[Random.Range(0, choices.Length)];
        }

        public void OpenContainer(LootBox box)
        {
            sound.Play("sfx_loot_buka");
            var toward = (player.transform.position - box.transform.position).normalized;
            var side = Vector3.Cross(Vector3.up, toward);
            // Start just outside the body's collider on the diver's side, so a big container does not spill junk inside itself.
            var edge = box.GetComponent<BoxCollider>().ClosestPoint(player.transform.position);
            for (int i = 0; i < box.contents.Count; i++)
            {
                var at = edge + toward * 0.4f + side * (i - 1) * 0.6f;
                Spawn(box.contents[i].id, at).origin = box.map;
            }
            box.contents.Clear();
        }
    }
}
