using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DeepSeaDive.UI;
using UnityEngine;

namespace DeepSeaDive.Game
{
    // One saved game for Rowan's run, as JSON (GDD 15.5, 22). Once a second the run is turned into what Continue would load
    // and written when it changed, so buying, selling, departing, cargo, planting and story all save the same way.
    public partial class GameDirector
    {
        [Serializable] public class SavedItem { public string id; public int map; }

        [Serializable]
        public class SaveData
        {
            public int version = 1, money, cycle, day, sold, totalTrash, shopLevel, spears, fragments, planted;
            public bool quotaDue, basicGear, fins, netBag, expertGear, betterTorch, grappling, fragmentDue, lastCycleHadOne, signalEver;
            public List<SavedItem> hold = new List<SavedItem>();
            public List<string> rack = new List<string>(), shop = new List<string>(), upgrades = new List<string>(), hints = new List<string>();
            public List<float> rackTanks = new List<float>();
            public List<int> maps = new List<int>();
        }

        // A batch run (the tests) must never touch the player's own save.
        public static string SavePath => Path.Combine(Application.isBatchMode ? Application.temporaryCachePath : Application.persistentDataPath, "save.json");

        bool runOver = true;        // no run, or it was lost or won: nothing to save
        string lastSave;
        float saveDue;

        // What Continue would load now. During a dive that is the next day at the base: what is carried is lost, the cargo stays.
        SaveData Snapshot()
        {
            bool dayUsed = Diving || home != 0 || !World;  // the return trip and Day Summary both consume the expedition day
            var s = new SaveData
            {
                money = ui.money, cycle = ui.cycle, sold = ui.sold, totalTrash = inventory.trashRemoved,
                day = dayUsed ? Mathf.Min(3, ui.day + 1) : ui.day,
                quotaDue = ui.quotaDue || dayUsed && ui.day >= 3,
                shopLevel = ui.View<ShopView>().shopLevel, fragments = Fragments, planted = Planted,
                basicGear = basicGear, fins = fins, netBag = netBag, expertGear = expertGear, betterTorch = betterTorch, grappling = grappling,
                fragmentDue = FragmentDue, lastCycleHadOne = lastCycleHadOne, signalEver = signalEver
            };
            s.hold.AddRange(hold.Select(h => new SavedItem { id = h.data.id, map = h.map }));
            s.rack.AddRange(rack.Select(i => i.id));
            s.rackTanks.AddRange(rackTanks);
            if (Diving)
                foreach (var item in inventory.cargo.Where(i => i && !IsFragment(i)))
                {
                    if (item.data.junk) s.hold.Add(new SavedItem { id = item.data.id, map = item.origin >= 0 ? item.origin : destination });
                    else if (!item.found)       // as Shelve does at the end of a day
                    {
                        for (int i = 0; i < item.count; i++) s.rack.Add(item.data.id);
                        if (item.data.id == "util_tabung") s.rackTanks.Add(item.charge);
                    }
                }
            s.spears = s.rack.Contains("weapon_harpoon") ? spears : 0;      // lost with the last harpoon (GDD 17.3)
            s.shop.AddRange(ui.View<ShopView>().entries.Where(e => e.owned).Select(e => e.name));
            s.upgrades.AddRange(ui.View<UpgradeView>().entries.Where(e => e.owned).Select(e => e.name));
            var cards = ui.View<MapView>().cards;
            s.maps.AddRange(Enumerable.Range(0, cards.Length).Where(i => cards[i].unlocked));
            s.hints.AddRange(shown);
            return s;
        }

        void SaveTick()
        {
            if (ui.DeveloperSession || CurrentMode != Mode.Rowan || runOver) return;
            if (doom < 0 && !Finale && Time.unscaledTime < saveDue) return;
            SaveRun();
        }

        // Also called when the player leaves to the menu or closes the game. A lost or won run has no save (GDD 15.5).
        void SaveRun()
        {
            if (ui.DeveloperSession || CurrentMode != Mode.Rowan || runOver) return;
            saveDue = Time.unscaledTime + 1;
            try
            {
                if (doom >= 0 || Finale)
                {
                    runOver = true;
                    lastSave = null;
                    ui.SetHasSave(false);
                    File.Delete(SavePath);
                    return;
                }
                var json = JsonUtility.ToJson(Snapshot());
                if (json == lastSave) return;
                // Written beside and then swapped in, so a crash while writing cannot spoil the old save.
                var part = SavePath + ".new";
                File.WriteAllText(part, json);
                if (File.Exists(SavePath)) File.Replace(part, SavePath, null);
                else File.Move(part, SavePath);
                lastSave = json;
                ui.SetHasSave(true);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("Save failed: " + e.Message);
                ui.ShowMessage(UIStrings.SaveFailed, 4);
                saveDue = Time.unscaledTime + 30;
            }
        }

        void OnApplicationQuit() => SaveRun();

        // Null when there is no save or it cannot be read.
        static SaveData ReadSave()
        {
            try
            {
                var s = File.Exists(SavePath) ? JsonUtility.FromJson<SaveData>(File.ReadAllText(SavePath)) : null;
                return s != null && s.version == 1 && s.cycle >= 1 && s.day >= 1 && s.day <= 3 ? s : null;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException)
            {
                Debug.LogWarning("The save cannot be read: " + e.Message);
                return null;
            }
        }

        // UIManager already shows the island's screen.
        void ContinueRun()
        {
            SetDeveloperSession(false);
            var s = ReadSave();
            if (s == null)
            {
                ui.SetHasSave(false);
                ui.Show(UIScreenId.MainMenu);
                return;
            }
            CurrentMode = Mode.Rowan;
            sound.StopAll();
            ResetData(s.money);
            BeginRun();
            basicGear = s.basicGear; fins = s.fins; netBag = s.netBag; expertGear = s.expertGear; betterTorch = s.betterTorch; grappling = s.grappling;
            spears = s.spears;
            ApplyTorch();
            var shop = ui.View<ShopView>();
            shop.shopLevel = s.shopLevel;
            foreach (var e in shop.entries) e.owned = s.shop.Contains(e.name);
            foreach (var e in ui.View<UpgradeView>().entries) e.owned = s.upgrades.Contains(e.name);
            var cards = ui.View<MapView>().cards;
            for (int i = 0; i < cards.Length; i++) cards[i].unlocked = i == 0 || s.maps.Contains(i);
            foreach (var h in s.hold)
                if (data.Item(h.id) is ItemData junk) hold.Add(new Stored { data = junk, map = h.map });
            rack.AddRange(s.rack.Select(data.Item).Where(i => i));
            rackTanks.AddRange(s.rackTanks);
            inventory.trashRemoved = s.totalTrash;
            Fragments = Mathf.Clamp(s.fragments, 0, UIManager.AllFragments);
            Planted = Mathf.Clamp(s.planted, 0, UIManager.AllFragments - 1);
            FragmentDue = s.fragmentDue;
            lastCycleHadOne = s.lastCycleHadOne;
            signalEver = s.signalEver;
            shown.UnionWith(s.hints);
            vitals.hp = vitals.maxHp = MaxHp;
            ui.SetTotalTrash(s.totalTrash);
            ui.SetFragments(Fragments);
            ui.SetQuota(s.sold, Quota(s.cycle));
            ui.SetDay(s.day, s.cycle, s.quotaDue);
            RefreshSell();
            Load(data.baseIsland, false, PointId.PlayerSpawn);
            black = 1.3f;
            if (s.quotaDue) GuideEvent(EventQuotaDue);
            ui.ShowMessage(UIStrings.Day.Replace("{n}", s.day.ToString()), 5);
        }
    }
}
