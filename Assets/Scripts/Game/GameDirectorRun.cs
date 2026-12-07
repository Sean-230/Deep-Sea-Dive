using System;
using System.Collections.Generic;
using System.Linq;
using DeepSeaDive.UI;
using UnityEngine;
using UnityEngine.UI;
using Random = UnityEngine.Random;

namespace DeepSeaDive.Game
{
    // Rowan's game (GDD 3, 4.4, 6, 15.3, 17.3, 17.4, 15.8): days, expeditions, cargo, selling, the quota and the Fragments.
    public partial class GameDirector
    {
        public const float DaySeconds = UIManager.DaySeconds, DeathCost = 60, SwarmBite = 5;
        static readonly int[] Quotas = { 450, 600, 750, 950, 1150, 1300, 1450, 1600 };
        static readonly float[] PriceFactor = { 0.65f, 0.8f, 0.95f, 1.1f };
        static readonly int[] JunkPerDay = { 28, 22, 18, 16 };   // 19, 15, 12, 11 on the old maps: the same per square metre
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
        bool lastCycleHadOne, swarmCalled, signalShown, signalEver, swam, returnWarning, thirtySeconds;
        float story = -1, doom = -1;
        float radarHintTime = -1;       // seconds since the signal warning while M is unused; -1 when no hint is due (GDD 27.3)
        int shownSecond = -1;
        readonly List<Enemy> enemies = new List<Enemy>();

        public static int Quota(int cycle) => cycle <= Quotas.Length ? Quotas[cycle - 1] : Quotas[^1] + 150 * (cycle - Quotas.Length);

        void BeginRun()
        {
            ResetGuide();
            runOver = false;
            saveDue = 0;        // a new run replaces the old save at once
            hold.Clear();
            lostToday.Clear();
            destination = -1;
            Fragments = 0;
            FragmentDue = false;
            lastCycleHadOne = false;        // none in the first cycle, where Rowan learns the job; so one for sure in the second
            Planted = 0;
            finale = -1;
            signalEver = false;
            story = doom = -1;
            ui.SetDay(1, 1);
            ui.SetQuota(0, Quota(1));
            ui.SetFragments(0);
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

        // What the ferry's cargo would sell for now, and how far that and the sales so far carry toward the quota.
        public string QuotaProgress(IEnumerable<WorldItem> cargo)
        {
            int worth = cargo.Where(i => i.data.junk).Sum(i => Price(i.data, i.origin));
            return UIStrings.QuotaProgress.Replace("{cargo}", worth.ToString()).Replace("{have}", (ui.sold + worth).ToString()).Replace("{quota}", ui.quota.ToString());
        }

        public int Worth(WorldItem item) => item && item.data.junk ? Price(item.data, item.origin) : 0;

        // The quota counter: sold so far, what the cargo would bring, and the credits just put in.
        QuotaBoard quotaBoard, cargoQuota;
        public void ShowQuota(int added = 0, string what = "")
        {
            if (!quotaBoard) quotaBoard = QuotaBoard.Create(ui.Hud, ui.Radio.text.font);
            quotaBoard.Show(ui.sold, inventory.cargo.Sum(Worth), ui.quota, added, what);
        }

        void CreateCargoQuota()
        {
            var area = Point(PointId.CargoArea);
            if (!Diving || Mission || !area) return;
            cargoQuota = QuotaBoard.CreateCargo(area, ui.Radio.text.font);
            RefreshCargoQuota();
        }

        public void RefreshCargoQuota()
        {
            if (cargoQuota) cargoQuota.SetProgress(ui.sold, inventory.cargo.Sum(Worth), ui.quota);
        }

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
            // Shutdown protocol: the alarm, a camera lift-off and the island going up (GDD 15.9 S10, GameDirectorBlast).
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
            returnWarning = thirtySeconds = swarmCalled = signalShown = swam = false;
            spawnStage = 0;
            nextMonster = 0;
            radarHintTime = -1;
            saveDue = 0;                    // and the save says so from the first moment
            ui.confirmQuit = true;          // quitting now uses up the day (GDD 15.2)
            lostToday.Clear();
            if (Mission) { BeginMission(); SpawnEnemies(); LoadHold(); return; }
            int map = destination;

            // Junk by the rarity of the map; rare finds lie in the far zone (GDD 17.4). Containers take their share first (GDD 5).
            var spots = WorldPoint.All(World.gameObject, PointId.JunkSpawn).OrderBy(_ => Random.value).ToList();
            // The Fragment first: one of the five spots farthest from the ferry (GDD 15.8), before trash can take it.
            var hidden = FragmentDue ? FarSpots().Take(5).OrderBy(_ => Random.value).First() : null;
            spots.Remove(hidden);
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

            SpawnEnemies();
            LoadHold();

            if (hidden) Fragment = SpawnFragment(hidden.transform);
        }

        // The far-zone spots of the map, the farthest from the ferry first.
        IEnumerable<WorldPoint> FarSpots() => WorldPoint.All(World.gameObject, PointId.JunkSpawn)
            .Where(p => p.zone == "far").OrderByDescending(p => Flat(p.transform.position));

        float Flat(Vector3 p) => new Vector2(p.x - SafeCenter.x, p.z - SafeCenter.z).magnitude;

        void SpawnEnemies()
        {
            // Every spawn point of the map file names its creature (GDD 17.4); the Tutorial's own spot has none.
            foreach (var p in WorldPoint.All(World.gameObject, PointId.EnemySpawn).Where(p => !string.IsNullOrEmpty(p.what)))
            {
                var stats = data.Enemy(p.what);
                if (!stats) { Debug.LogWarning("GameDirector: no EnemyData for " + p.what); continue; }
                AddEnemy(stats, p.transform.position, p.transform.rotation);
            }
        }

        Enemy AddEnemy(EnemyData stats, Vector3 at, Quaternion facing, float scale = 1)
        {
            var fish = Instantiate(stats.prefab, at, facing, World.transform).AddComponent<Enemy>();
            fish.transform.localScale *= scale;
            fish.Init(this, stats);
            enemies.Add(fish);
            return fish;
        }

        void LoadHold()
        {
            // What was left on the ferry comes along in the cargo area.
            foreach (var s in hold)
            {
                var item = WorldItem.Make(s.data, World.transform, Point(PointId.CargoArea).position);
                item.origin = s.map;
                item.counted = item.earlier = true;
                inventory.Stow(item, false);
            }
            hold.Clear();
        }

        IEnumerable<WorldItem> AllOwnTanks => OwnTanks.Concat(inventory.cargo.Where(i => i.data.id == "util_tabung" && !i.found));
        // A paid item goes back to the ferry rack; a spare tank keeps its charge, the refill is paid (GDD 17.2, 6.4).
        public void Shelve(WorldItem item)
        {
            for (int i = 0; i < item.count; i++) rack.Add(item.data);
            if (item.data.id == "util_tabung") rackTanks.Add(item.charge);
        }

        public int RefillPrice => CurrentMode == Mode.Rowan ? ui.View<UpgradeView>().RefillPrice : 0;

        // One clock second is one in-game minute. Only spawn pressure changes as the light fades.
        public float DayProgress => Diving && CurrentMode == Mode.Rowan && !Mission ? Mathf.Clamp01(1 - Clock / DaySeconds) : 0;
        readonly List<Enemy> lateEnemies = new List<Enemy>();
        int spawnStage;
        float nextMonster;

        void RampSpawns(float dt)
        {
            int stage = Clock > 240 ? 0 : Clock > 120 ? 1 : Clock > 60 ? 2 : 3;
            if (stage == 0) return;
            if (stage != spawnStage)
            {
                spawnStage = stage;
                nextMonster = 0;
                if (stage == 2)
                {
                    sound.Play("sfx_radio_masuk");
                    ui.ShowRadio(UIStrings.Voss, UIStrings.PredatorsGathering);
                }
            }
            if ((nextMonster -= dt) > 0) return;
            switch (stage)
            {
                case 1:
                    nextMonster = Mathf.Lerp(32, 17, Mathf.InverseLerp(240, 120, Clock));
                    NightSpawn(1, 5);
                    break;
                case 2:
                    nextMonster = Mathf.Lerp(14, 10, Mathf.InverseLerp(120, 60, Clock));
                    NightSpawn(1, 12);
                    break;
                case 3:
                    nextMonster = Mathf.Lerp(8, 5, Mathf.InverseLerp(60, 0, Clock));
                    NightSpawn(2, 22);
                    break;
            }
        }

        void NightSpawn(int count, int limit)
        {
            lateEnemies.RemoveAll(e => !e);
            var diver = player.Chest;
            var spots = WorldPoint.All(World.gameObject, PointId.EnemySpawn)
                .Where(p => !string.IsNullOrEmpty(p.what))
                .Select(p => (point: p.transform, stats: data.Enemy(p.what)))
                .Where(p => p.stats && p.stats.chases && !p.stats.floor && p.stats.patrolRadius > 0)
                .ToList();
            for (int i = 0; i < count && lateEnemies.Count < limit; i++)
            {
                // Use the map's own predators and give the diver room to see the approach.
                var options = spots.SelectMany(p => Enumerable.Range(0, 5).Select(_ => (p.stats, p.point.rotation,
                    at: Clamp(p.point.position + Quaternion.Euler(0, Random.Range(0f, 360f), 0) *
                        Vector3.forward * Random.Range(5f, 17f), 2))))
                    .Where(p => Vector3.Distance(p.at, diver) >= 12 && Flat(p.at) >= data.safeZone + 5 &&
                        enemies.All(e => !e || (e.Center - p.at).sqrMagnitude > 36))
                    .OrderBy(p => Vector3.Distance(p.at, diver)).Take(3).ToList();
                if (options.Count == 0) continue;
                var pick = options[Random.Range(0, options.Count)];
                var creature = AddEnemy(pick.stats, pick.at, pick.rotation);
                lateEnemies.Add(creature);
                if (spawnStage >= 3 || FerryLeft) creature.Approach(true);
            }
        }

        void RunTick(float dt, bool frozen)
        {
            if (doom >= 0) { Shutdown(dt); return; }
            if (Finale) { if (!frozen) FinaleTick(dt); return; }
            if (story >= 0 && !frozen) Story(dt);
            if (!Diving || Travelling || Revealing || frozen || !World) return;      // the day runs on at the helm
            if (FerryLeft)
            {
                TickMissedFerry(dt);
                return;
            }
            Clock = Mathf.Max(0, Clock - dt);
            if (!Mission && Clock > 0) RampSpawns(dt);
            if (ui.Hud.RadarOpen) radarHintTime = -1;     // M used: the hint is done
            else if (radarHintTime >= 0) radarHintTime += dt;
            int second = Mathf.CeilToInt(Mathf.Max(0, Clock));
            if (second != shownSecond) { shownSecond = second; ui.SetTime(second); }
            if (!returnWarning && Clock <= 60) { returnWarning = true; Warn(UIStrings.ReturnToShip); }      // 6 PM
            if (!thirtySeconds && Clock <= 30) { thirtySeconds = true; Warn(UIStrings.ThirtySeconds); }

            bool aboard = !player.Swimming && !player.Climbing;
            if (player.Swimming) swam = true;
            if (Fragment)
            {
                bool held = inventory.twoHanded == Fragment, stowed = inventory.cargo.Contains(Fragment);
                // The radar notices the signal the first time the diver is back on the ferry (GDD 17.6).
                if (swam && (aboard || DaySeconds - Clock > 60) && !signalShown && !held && !stowed)   // after a minute even a diver who stays in the water gets the signal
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
                if (stowed) StoreFragment();
            }
            if (vitals.hp <= 0) { Die(); return; }
            if (Clock <= 0)
            {
                ui.Hud.SetAlert("");
                bool boarded = Steering || OnDeck;
                if (Steering) LeaveHelm();
                if (boarded || !CanFilmHome) EndDay(boarded);
                else MissFerry();
                return;
            }
            ui.Hud.SetAlert(Clock <= 60 && !Steering && !OnDeck ? UIStrings.ReturnToShip : "");
            // No air, no full tank and no money for a refill: the day is over (GDD 4.4).
            if (aboard && vitals.oxygen <= 0 && !AllOwnTanks.Any(t => t.charge > 0) && ui.money < RefillPrice) EndDay(true);
        }

        void Warn(string text)
        {
            ui.ShowMessage(text, 5);
            sound.Play("sfx_feri_peringatan");
        }

        // F3 to F6 (GDD 15.9): the Fragment is safe in the cargo; after the fourth the special mission opens.
        void StoreFragment()
        {
            Fragments++;
            FragmentDue = false;
            ui.SetFragments(Fragments);
            swarm.Scatter();
            sound.Play("sfx_simpan");
            sound.Play("sfx_radio_masuk");
            ui.ShowMessage(UIStrings.FragmentStatus.Replace("{n}", Fragments.ToString()), 5);
            ui.ShowRadio(UIStrings.Voss, UIStrings.FragmentLines[Fragments - 1], StoryVoss);
            if (Fragments == 1) story = 0;      // Rowan answers
            if (Fragments == UIManager.AllFragments) sound.Play("sfx_misi_spesial");
            Fragment = null;
        }

        void Story(float dt)
        {
            float before = story;
            story += dt;
            if (before >= StoryVoss || story < StoryVoss) return;
            ui.ShowRadio(UIStrings.Rowan, UIStrings.RowanFirst, StoryRowan);
            story = -1;
        }

        // GDD 17.3: everything carried is lost, back on deck with full HP, two minutes gone.
        void Die()
        {
            if (Finale) return;
            GuideEvent(EventDied);
            foreach (var item in inventory.Carried.ToList())
            {
                if (item == Fragment)
                {
                    inventory.Forget(item);
                    var home = fragmentHome;
                    item.Release(home + Vector3.up * 0.5f, Ground(home + Vector3.up, home.y));
                    swarmCalled = false;
                    continue;
                }
                if (IsFragment(item)) { inventory.Forget(item); inventory.Stow(item, false); continue; }     // the mission: back to the cargo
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

        // Head Back asks first while trash is still in the sea: loose pieces and what the unopened containers hold (GDD 15.3).
        int TrashInSea() => LooseTrash().Count() + Containers.Where(b => b && !b.Opened).Sum(b => b.contents.Count);

        // The pieces lying in the sea: not in the cargo and not in hand or bag. The sea chart draws one dot for each.
        public IEnumerable<WorldItem> LooseTrash() =>
            World.GetComponentsInChildren<WorldItem>().Where(i => i.data.junk && !inventory.cargo.Contains(i) && !inventory.Carried.Contains(i));

        // Head Back, time up, death late in the day or no air left (GDD 15.3 step 7).
        void EndDay(bool aboard)
        {
            if (home != 0) return;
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
                if (IsFragment(item)) continue;     // it waits on the map for the next expedition
                if (item.data.junk) { if (aboard) Keep(item); else lost.Add(Row(new Stored { data = item.data, map = item.origin >= 0 ? item.origin : destination })); }
                // shortcut: a found tank is left behind instead of going back to the rack.
                else if (!item.found && !FerryLeft) Shelve(item);
            }
            foreach (var item in inventory.cargo.Where(i => i && !IsFragment(i)))
            {
                if (item.data.junk) Keep(item);
                else if (!item.found) Shelve(item);
            }
            // The manifest has moved to hold/rack. The models stay on deck for the return shot.
            inventory.cargo.Clear();
            ui.View<SummaryView>().Set(brought, lost);
            if (aboard && CanFilmHome) { StartHome(); return; }       // the ferry sails home first
            FinishDay();
        }

        void FinishDay()
        {
            story = -1;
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
