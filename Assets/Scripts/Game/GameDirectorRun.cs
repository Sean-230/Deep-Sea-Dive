using System;
using System.Collections.Generic;
using System.Linq;
using DeepSeaDive.UI;
using UnityEngine;
using UnityEngine.UI;
using Random = UnityEngine.Random;

namespace DeepSeaDive.Game
{
    // Rowan's game (GDD 3, 4.4, 6, 15.3, 17.3, 17.4, 15.8): days, expeditions, cargo, selling, the quota and the first Fragment.
    // Nothing is saved yet (GDD 15.5 comes with M5); quitting to the menu ends the run.
    public partial class GameDirector
    {
        public const float DaySeconds = 900, DeathCost = 120, SwarmBite = 5;
        static readonly int[] Quotas = { 450, 600, 750, 950, 1150, 1300, 1450, 1600 };
        static readonly float[] PriceFactor = { 0.65f, 0.8f, 0.95f, 1.1f };
        static readonly int[] JunkPerDay = { 19, 15, 12, 11 };
        static readonly float[][] Rarity =      // Common, Uncommon, Rare, Legendary (GDD 8.1)
        {
            new[] { 0.50f, 0.28f, 0.12f, 0.10f }, new[] { 0.35f, 0.32f, 0.18f, 0.15f },
            new[] { 0.20f, 0.35f, 0.25f, 0.20f }, new[] { 0.10f, 0.33f, 0.32f, 0.25f }
        };
        const float StoryVoss = 11, StoryRowan = 5;

        public class Stored { public ItemData data; public int map; }

        public readonly List<Stored> hold = new List<Stored>();       // junk on the ferry between expeditions
        readonly List<Stored> lostToday = new List<Stored>();
        public int destination = -1;
        public float Clock { get; set; } = DaySeconds;      // seconds left of the day
        public int Fragments { get; private set; }
        public bool FragmentDue { get; private set; }       // a Fragment waits on the maps until it is in the cargo
        public WorldItem Fragment { get; private set; }
        public float Doom => doom;
        public List<Enemy> Enemies => enemies;
        bool lastCycleHadOne, swarmCalled, signalShown, signalEver, swam, twoMinutes, thirtySeconds;
        float story = -1, doom = -1;
        float radarHintTime = -1;       // seconds since the signal warning while M is unused; -1 when no hint is due (GDD 27.3)
        int shownSecond = -1;
        readonly List<Enemy> enemies = new List<Enemy>();

        public static int Quota(int cycle) => cycle <= Quotas.Length ? Quotas[cycle - 1] : Quotas[^1] + 150 * (cycle - Quotas.Length);

        void BeginRun()
        {
            ResetGuide();
            hold.Clear();
            lostToday.Clear();
            destination = -1;
            Fragments = 0;
            FragmentDue = false;
            lastCycleHadOne = true;         // the first cycle is a plain 30% draw
            signalEver = false;
            story = doom = -1;
            ui.SetDay(1, 1);
            ui.SetQuota(0, Quota(1));
            ui.SetFragments(0);
            DrawFragment();
            RefreshSell();
        }

        // GDD 15.8: 30%, certain if the cycle before had none; one at a time.
        void DrawFragment()
        {
            if (Fragments >= UIManager.AllFragments || FragmentDue) return;
            FragmentDue = !lastCycleHadOne || Random.value < 0.3f;
            lastCycleHadOne = FragmentDue;
        }

        // A test hook: makes the next expedition carry a Fragment.
        public void ForceFragment() => FragmentDue = true;

        public int MaxHp => (expertGear ? ExpertHp : basicGear ? (int)data.basicHp : (int)data.hp) + (ui.View<UpgradeView>().Owns(UIStrings.Clinic) ? (int)data.clinicHp : 0);

        int Price(ItemData item, int map)
        {
            var upgrades = ui.View<UpgradeView>();
            float rack = upgrades.Owns("Sorting Rack 2") ? 1.3f : upgrades.Owns("Sorting Rack 1") ? 1.15f : 1;
            return (int)Math.Round(item.price * PriceFactor[Mathf.Clamp(map, 0, 3)] * rack, MidpointRounding.AwayFromZero);
        }

        SellView.Item Row(Stored s) => new SellView.Item { name = s.data.displayName, icon = s.data.icon, price = Price(s.data, s.map) };

        void RefreshSell() => ui.View<SellView>().SetCargo(hold.Select(Row).ToList());

        void Earn(int credits)
        {
            ui.SetQuota(ui.sold + credits, ui.quota);
            ui.SetMoney(ui.money + credits);
        }

        bool Refuse()
        {
            sound.PlayUI("sfx_ui_gagal");
            return false;
        }

        // ---------------------------------------------------------------- the station

        void ChooseDestination(int index)
        {
            var cards = ui.View<MapView>().cards;
            if (Diving || Travelling || ui.quotaDue || index < 0 || index >= data.mapSites.Length || !cards[index].unlocked) { Refuse(); return; }
            destination = index;
            ui.ShowMessage(UIStrings.BoardFor.Replace("{map}", UIStrings.Maps[index]), 5);
        }

        void UnlockMap(int index)
        {
            var cards = ui.View<MapView>().cards;
            if (CurrentMode != Mode.Rowan || index < 0 || index >= cards.Length) { Refuse(); return; }
            var card = cards[index];
            if (card.unlocked || ui.quotaDue || ui.money < card.unlockCost) { Refuse(); return; }
            card.unlocked = true;
            ui.SetMoney(ui.money - card.unlockCost);
            sound.PlayUI("sfx_upgrade");
        }

        void Sell(int index)
        {
            if (!CanTrade || Diving || index < 0 || index >= hold.Count) { Refuse(); return; }
            var row = Row(hold[index]);
            hold.RemoveAt(index);
            Earn(row.price);
            ui.View<SellView>().ShowFact(row);
            sound.PlayUI("sfx_jual");
            RefreshSell();
        }

        void SellAll()
        {
            if (!CanTrade || Diving || hold.Count == 0) { Refuse(); return; }
            var rows = hold.Select(Row).ToList();
            hold.Clear();
            Earn(rows.Sum(r => r.price));
            ui.View<SellView>().ShowFact(rows.OrderByDescending(r => r.price).First());     // one fact per sale (GDD 15.7)
            sound.PlayUI("sfx_jual");
            RefreshSell();
        }

        // After day 3: everything on the ferry is sold, then the quota is checked (GDD 6.1, 15.3).
        void SubmitQuota()
        {
            if (CurrentMode != Mode.Rowan || !ui.quotaDue || doom >= 0) { Refuse(); return; }
            int total = hold.Sum(s => Price(s.data, s.map));
            hold.Clear();
            RefreshSell();
            Earn(total);
            if (total > 0) sound.PlayUI("sfx_jual");
            ui.Show(UIScreenId.Hud);
            if (ui.sold >= ui.quota)
            {
                int next = ui.cycle + 1;
                ui.SetQuota(0, Quota(next));
                ui.SetDay(1, next);
                DrawFragment();
                sound.Play("sfx_kuota_lolos");
                sound.Play("sfx_radio_masuk");
                ui.ShowRadio(UIStrings.Voss, UIStrings.QuotaMet);
                return;
            }
            // Shutdown protocol: five seconds of alarm, then the station goes up (GDD 15.9 S10).
            doom = 0;
            sound.Music(null);
            sound.Play("sfx_alarm");
        }

        // ---------------------------------------------------------------- an expedition

        void Expedition()
        {
            vitals.oxygen = 1;          // the fitted tank starts full (GDD 15.3)
            vitals.hp = vitals.maxHp = MaxHp;
            Clock = DaySeconds;
            shownSecond = -1;
            twoMinutes = thirtySeconds = swarmCalled = signalShown = swam = false;
            radarHintTime = -1;
            ui.confirmQuit = true;          // quitting now uses up the day (GDD 15.2)
            lostToday.Clear();
            int map = destination;

            // Junk by the rarity of the map; rare finds lie in the far zone (GDD 17.4). Containers take their share first (GDD 5).
            var spots = WorldPoint.All(World.gameObject, PointId.JunkSpawn).OrderBy(_ => Random.value).ToList();
            int inside = PlaceContainers(map, spots);
            for (int n = 0; n < JunkPerDay[map] - inside && spots.Count > 0; n++)
            {
                var junk = PickJunk(map);
                var zone = junk.rarity >= 2 ? "far" : "near";
                var spot = spots.FirstOrDefault(p => p.zone == zone) ?? spots[0];
                spots.Remove(spot);
                Spawn(junk.id, spot.transform.position).origin = map;
            }
            foreach (var p in WorldPoint.All(World.gameObject, PointId.TankSpawn).OrderBy(_ => Random.value).Take(Random.Range(0, 3)))
                Spawn("util_tabung", p.transform.position).found = true;

            // Every spawn point of the map file names its creature (GDD 17.4); the Tutorial's own spot has none.
            foreach (var p in WorldPoint.All(World.gameObject, PointId.EnemySpawn).Where(p => !string.IsNullOrEmpty(p.what)))
            {
                var stats = data.Enemy(p.what);
                if (!stats) { Debug.LogWarning("GameDirector: no EnemyData for " + p.what); continue; }
                var fish = Instantiate(stats.prefab, p.transform.position, p.transform.rotation, World.transform).AddComponent<Enemy>();
                fish.Init(this, stats);
                enemies.Add(fish);
            }

            // What was left on the ferry comes along in the cargo area.
            foreach (var s in hold)
            {
                var item = WorldItem.Make(s.data, World.transform, Point(PointId.CargoArea).position);
                item.origin = s.map;
                item.counted = item.earlier = true;
                inventory.Stow(item, false);
            }
            hold.Clear();

            if (FragmentDue) Fragment = SpawnFragment();
        }

        IEnumerable<WorldItem> AllOwnTanks => OwnTanks.Concat(inventory.cargo.Where(i => i.data.id == "util_tabung" && !i.found));
        // A paid item goes back to the ferry rack; a spare tank keeps its charge, the refill is paid (GDD 17.2, 6.4).
        public void Shelve(WorldItem item)
        {
            for (int i = 0; i < item.count; i++) rack.Add(item.data);
            if (item.data.id == "util_tabung") rackTanks.Add(item.charge);
        }

        public int RefillPrice => CurrentMode == Mode.Rowan ? ui.View<UpgradeView>().RefillPrice : 0;

        void RunTick(float dt, bool frozen)
        {
            if (doom >= 0) { Shutdown(dt); return; }
            if (story >= 0) { Story(dt); return; }
            if (!Diving || Travelling || Revealing || frozen || !World) return;      // the day runs on at the helm
            Clock -= dt;
            if (ui.Hud.RadarOpen) radarHintTime = -1;     // M used: the hint is done
            else if (radarHintTime >= 0) radarHintTime += dt;
            int second = Mathf.CeilToInt(Mathf.Max(0, Clock));
            if (second != shownSecond) { shownSecond = second; ui.SetTime(second); }
            if (!twoMinutes && Clock <= 120) { twoMinutes = true; Warn(UIStrings.TwoMinutes); }
            if (!thirtySeconds && Clock <= 30) { thirtySeconds = true; Warn(UIStrings.ThirtySeconds); }

            bool aboard = !player.Swimming && !player.Climbing;
            if (player.Swimming) swam = true;
            if (Fragment)
            {
                bool held = inventory.twoHanded == Fragment, stowed = inventory.cargo.Contains(Fragment);
                // The radar notices the signal the first time the diver is back on the ferry (GDD 17.6).
                if (aboard && swam && !signalShown && !held && !stowed)
                {
                    signalShown = true;
                    ui.ShowRadarWarning();
                    radarHintTime = 0;
                    sound.Play("sfx_radar_peringatan");
                    if (!signalEver)
                    {
                        signalEver = true;
                        sound.Play("sfx_radio_masuk");
                        ui.ShowRadio(UIStrings.Voss, UIStrings.RadioSignal);
                    }
                }
                if (held && !swarmCalled)       // GDD 7.7: five fish, once per expedition
                {
                    swarmCalled = true;
                    swarm.Begin(true);
                    ui.ShowMessage(UIStrings.SomethingComing, 4);
                }
                if (stowed) { StoreFragment(); return; }
            }
            if (vitals.hp <= 0) { Die(); return; }
            if (Clock <= 0) { EndDay(aboard); return; }
            // No air, no full tank and no money for a refill: the day is over (GDD 4.4).
            if (aboard && vitals.oxygen <= 0 && !AllOwnTanks.Any(t => t.charge > 0) && ui.money < RefillPrice) EndDay(true);
        }

        void Warn(string text)
        {
            ui.ShowMessage(text, 5);
            sound.Play("sfx_feri_peringatan");
        }

        // F3, then the temporary ending of the required version (GDD 15.8, 15.9 F3a).
        void StoreFragment()
        {
            Fragments++;
            FragmentDue = false;
            ui.SetFragments(Fragments);
            swarm.Scatter();
            sound.Play("sfx_simpan");
            sound.Play("sfx_radio_masuk");
            ui.ShowRadio(UIStrings.Voss, UIStrings.FragmentFirst, StoryVoss);
            story = 0;
        }

        void Story(float dt)
        {
            float before = story;
            story += dt;
            if (before < StoryVoss && story >= StoryVoss) ui.ShowRadio(UIStrings.Rowan, UIStrings.RowanFirst, StoryRowan);
            if (story < StoryVoss + StoryRowan) return;
            story = -1;
            Unload();
            sound.StopAll();
            sound.Music("mus_menang");
            ui.Show(UIScreenId.EndingEarly);
        }

        void Shutdown(float dt)
        {
            float before = doom;
            doom += dt;
            if (before < 5 && doom >= 5)
            {
                sound.Play("sfx_ledakan");
                fadeImage.color = Color.white;
                black = 1.5f;
            }
            if (doom < 6.5f) return;
            doom = -1;
            Unload();
            sound.StopAll();
            ui.Show(UIScreenId.GameOver);
        }

        // GDD 17.3: everything carried is lost, back on deck with full HP, two minutes gone.
        void Die()
        {
            GuideEvent(EventDied);
            foreach (var item in inventory.Carried.ToList())
            {
                if (item == Fragment)
                {
                    inventory.Forget(item);
                    var home = Point(PointId.FragmentSpawn).position;
                    item.Release(home + Vector3.up * 0.5f, Ground(home + Vector3.up, home.y));
                    swarmCalled = false;
                    continue;
                }
                if (item.data.junk) lostToday.Add(new Stored { data = item.data, map = item.origin >= 0 ? item.origin : destination });
                inventory.Consume(item);
            }
            inventory.Show();
            swarm.ResetState();
            vitals.hp = vitals.maxHp;
            Clock -= DeathCost;
            Respawn();
            black = 3;
            ui.ShowMessage(UIStrings.Died, 4);
            sound.Play("sfx_mati");
            if (Clock <= 0) EndDay(true);
        }

        // Head Back, time up, death late in the day or no air left (GDD 15.3 step 7).
        void EndDay(bool aboard)
        {
            var brought = new List<SellView.Item>();
            var lost = lostToday.Select(Row).ToList();
            void Keep(WorldItem item)
            {
                var s = new Stored { data = item.data, map = item.origin >= 0 ? item.origin : destination };
                hold.Add(s);
                if (!item.earlier) brought.Add(Row(s));
                if (!item.counted) { item.counted = true; inventory.CountTrash(); }
            }
            foreach (var item in inventory.Carried.ToList())
            {
                if (item == Fragment) continue;     // it waits on the map for the next expedition
                if (item.data.junk) { if (aboard) Keep(item); else lost.Add(Row(new Stored { data = item.data, map = destination })); }
                // shortcut: a found tank is left behind instead of going back to the rack.
                else if (!item.found) Shelve(item);
            }
            foreach (var item in inventory.cargo.Where(i => i && i != Fragment))
            {
                if (item.data.junk) Keep(item);
                else if (!item.found) Shelve(item);
            }
            ui.View<SummaryView>().Set(brought, lost);
            destination = -1;
            lostToday.Clear();
            Unload();
            sound.StopAll();
            RefreshSell();
            ui.Show(UIScreenId.DaySummary);
        }

        // Day Summary, Continue: back on the island, one day on; after day 3 the quota is due (GDD 15.3 step 8).
        void NextDay()
        {
            if (!CanTrade) return;
            RestockDaily();
            if (ui.day < 3) ui.SetDay(ui.day + 1, ui.cycle);
            else { ui.SetDay(3, ui.cycle, true); GuideEvent(EventQuotaDue); }
            Load(data.baseIsland, false, PointId.BoardFerry);
            player.yaw += 180;      // facing the island
            ui.SetTime(DaySeconds);
            ui.ShowMessage(UIStrings.Day.Replace("{n}", ui.day.ToString()), 5);
        }

        Image fadeImage => fade.GetComponentInChildren<Image>(true);
    }
}
