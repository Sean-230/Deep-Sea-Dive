using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DeepSeaDive.Game;
using DeepSeaDive.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using Mode = DeepSeaDive.Game.GameDirector.Mode;

// The saved game (GDD 15.5) and the arm radar's two rules: the signal only after the ferry noticed it, rare trash only with
// the Radar Upgrade (GDD 6.5, 17.6). In batch mode the save lies in the temporary folder, never at the player's own.
// Headless: -executeMethod GameVerify.RunSave -gameOut <folder>
public static partial class GameVerify
{
    public static void RunSave()
    {
        if (File.Exists(GameDirector.SavePath)) File.Delete(GameDirector.SavePath);
        SessionState.SetBool(Flag + ".save", true);
        Run();
    }

    static GameDirector.SaveData OnDisk() =>
        File.Exists(GameDirector.SavePath) ? JsonUtility.FromJson<GameDirector.SaveData>(File.ReadAllText(GameDirector.SavePath)) : null;

    static bool ContinueShown => ui.View<MainMenuView>().continueButton.activeSelf;

    static IEnumerator QuitAndContinue(string when)
    {
        yield return Pause("Quit to Menu");
        yield return Menu(when);
        Check(ContinueShown, "Continue is offered " + when);
        yield return Button("Continue");
        yield return Seconds(2);
        Check(game.CurrentMode == Mode.Rowan && game.World && !game.Diving && ui.Current == UIScreenId.Hud, "Continue: back on the island " + when);
    }

    static IEnumerator SaveChecks()
    {
        yield return Setup();
        Check(GameDirector.SavePath.StartsWith(Application.temporaryCachePath), "a test never uses the player's save");
        Check(!ContinueShown, "no save: no Continue");
        yield return Button("Play");
        yield return Story(null);
        yield return Rowan("after Play");
        Check(OnDisk() != null && OnDisk().money == 100, "the new run is saved");

        Note("everything owned comes back");
        game.rack.Add(game.data.Item("weapon_harpoon"));
        game.rack.Add(game.data.Item("util_tabung"));
        game.rackTanks.Add(0.4f);
        game.spears = 7;
        game.fins = game.expertGear = true;
        ui.View<ShopView>().entries.First(e => e.name == "Swift Fins").owned = true;
        ui.View<ShopView>().shopLevel = 2;
        ui.View<UpgradeView>().entries.First(e => e.name == UIStrings.Clinic).owned = true;
        ui.View<MapView>().cards[1].unlocked = true;
        game.hold.Add(new GameDirector.Stored { data = game.data.Item("junk_ban"), map = 1 });
        game.inventory.trashRemoved = 12;
        ui.SetTotalTrash(12);
        ui.SetMoney(777);
        ui.SetQuota(333, GameDirector.Quota(2));
        ui.SetDay(2, 2);
        game.ForceFragment();
        yield return Until(() => OnDisk().money == 777, "a change is saved by itself", 5);
        yield return QuitAndContinue("from the base");
        Check(ui.money == 777 && ui.sold == 333 && ui.quota == GameDirector.Quota(2) && ui.day == 2 && ui.cycle == 2 && ui.totalTrash == 12 && !ui.quotaDue,
            $"money, quota, day, cycle and trash: {ui.money} {ui.sold}/{ui.quota} day {ui.day} cycle {ui.cycle} trash {ui.totalTrash}");
        Check(game.rack.Count == 2 && game.rackTanks.Count == 1 && game.rackTanks[0] == 0.4f && game.spears == 7, "the ferry rack, the tank's air and the spears");
        Check(game.fins && game.expertGear && !game.grappling && ui.View<ShopView>().shopLevel == 2 && ui.View<ShopView>().entries.First(e => e.name == "Swift Fins").owned
            && ui.View<UpgradeView>().Owns(UIStrings.Clinic) && ui.View<MapView>().cards[1].unlocked && !ui.View<MapView>().cards[2].unlocked, "gear, shop, upgrades and maps");
        Check(game.hold.Count == 1 && game.hold[0].data.id == "junk_ban" && game.hold[0].map == 1 && game.FragmentDue, "the cargo and the waiting Fragment");
        Check(game.vitals.maxHp == game.MaxHp && game.vitals.hp == game.MaxHp, "full HP with the gear's own maximum");

        Note("quitting during a dive uses up the day");
        yield return Sail(0);
        Check(OnDisk().day == 3 && !OnDisk().quotaDue, "on the dive the save already counts the day");
        var stored = Junk();
        game.inventory.PickUp(stored);
        yield return Stand(PointId.CargoArea);
        yield return Press(Key.G);
        yield return Stand(PointId.GearRack);
        yield return Press(Key.E);      // the harpoon, then lost
        var lost = Junk();
        game.inventory.PickUp(lost);
        Check(game.inventory.Carried.Any(i => i.data.id == "weapon_harpoon") && game.inventory.CarriesJunk, "the harpoon and one piece are carried, one is in the cargo");

        Note("the radar");
        ui.View<MapView>().cards[0].unlocked = true;
        Check(game.Fragment && !game.SignalSeen, "a Fragment lies on the map and the ferry has not noticed it");
        yield return Press(Key.M);
        yield return Seconds(1);
        var radar = ui.Hud.radar;
        Check(ui.Hud.RadarOpen && !radar.fragment.gameObject.activeSelf && !radar.rare.gameObject.activeSelf && !radar.rareKey.activeSelf,
            "the arm radar shows no signal yet, and no rare trash without the upgrade");
        ui.View<UpgradeView>().entries.First(e => e.name == UIStrings.RadarUpgrade).owned = true;
        var rare = WorldItem.Make(game.data.items.First(i => i.junk && i.rarity >= 2), game.World.transform, game.player.transform.position + Vector3.right * 4);
        yield return Wait(3);
        var spot = new Vector2(4, 0) * radar.radius / RadarView.Range;
        var at = (Vector2)(Quaternion.Euler(0, 0, -game.player.yaw) * radar.rare.anchoredPosition);
        Check(radar.rare.gameObject.activeSelf && radar.rareKey.activeSelf && (at - spot).magnitude < 3, $"with the upgrade the nearest rare piece is on the dial: {at} for {spot}");
        game.inventory.cargo.Add(rare);
        yield return Wait(3);
        at = (Vector2)(Quaternion.Euler(0, 0, -game.player.yaw) * radar.rare.anchoredPosition);
        Check(!radar.rare.gameObject.activeSelf || (at - spot).magnitude > 3, "a piece on the ferry is not on the dial any more");
        game.inventory.cargo.Remove(rare);
        Object.Destroy(rare.gameObject);
        typeof(GameDirector).GetField("signalShown", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(game, true);
        yield return Wait(3);
        Check(radar.fragment.gameObject.activeSelf && radar.signalKey.activeSelf, "once noticed, the signal is on the dial");
        yield return Shot("radar_rare");
        yield return Press(Key.M);
        yield return QuitAndContinue("from a dive");
        Check(ui.day == 3 && !ui.quotaDue && game.Clock > 0, "the day was used: day " + ui.day);
        Check(game.hold.Count == 2 && game.hold[0].data.id == "junk_ban", "the cargo stayed, the carried piece is lost: " + game.hold.Count);
        Check(game.rack.Count == 1 && game.rack[0].id == "util_tabung" && game.spears == 0 && game.fins, "the carried harpoon and its spears are lost, the rest stays");
        Check(game.FragmentDue, "the Fragment still waits");

        Note("day 3: the quota is due");
        yield return Sail(0);
        yield return QuitAndContinue("from the dive of day 3");
        Check(ui.day == 3 && ui.quotaDue, "after day 3 the quota is due");
        yield return Until(() => ui.Radio.Playing, "Voss asks for the quota", 12, true);

        Note("Play with a save asks first");
        yield return Pause("Quit to Menu");
        yield return Menu("with a save");
        int money = OnDisk().money;
        yield return Button("Play");
        Check(ui.Current == UIScreenId.Confirm && ui.View<ConfirmView>().message.text == UIStrings.NewGameConfirm, "Play asks before erasing");
        yield return Shot("save_confirm");
        yield return Press(Key.Escape);
        Check(ui.Current == UIScreenId.MainMenu && OnDisk().money == money, "Esc keeps the save");

        Note("after the Tutorial's story");
        yield return Button("Tutorial");
        yield return Pause("Skip Tutorial");
        yield return Story(null);
        Check(ui.Current == UIScreenId.Confirm && ui.Root == UIScreenId.MainMenu, "the end of the story asks too");
        yield return Press(Key.Escape);
        yield return Wait(3);
        Check(ui.Current == UIScreenId.MainMenu && game.CurrentMode == Mode.Menu && OnDisk().money == money, "Esc there: the Main Menu, the save is kept");
        yield return Button("Tutorial");
        yield return Pause("Skip Tutorial");
        yield return Story(null);
        ui.Do(UIAction.ConfirmYes);
        yield return Rowan("after the Tutorial's story with yes");
        Check(OnDisk().money == 100 && OnDisk().day == 1 && game.hold.Count == 0, "the new run replaced the save");

        Note("Play, yes");
        ui.SetMoney(555);
        yield return Until(() => OnDisk().money == 555, "the changed money is saved", 5);
        yield return Pause("Quit to Menu");
        yield return Button("Play");
        ui.Do(UIAction.ConfirmYes);
        yield return Story(null);
        yield return Rowan("after Play with yes");
        Check(OnDisk().money == 100, "one question is enough, and the run starts over");

        Note("Continue from the Main Menu after the quota failed");
        ui.SetDay(3, 1, true);
        yield return Seconds(2);
        ui.Do(UIAction.SubmitQuota);
        ui.Do(UIAction.ConfirmYes);
        yield return Wait(3);
        Check(game.Doom >= 0 && OnDisk() == null && !ui.HasSave, "the save is gone before the alarm ends");
        yield return Until(() => ui.Current == UIScreenId.GameOver, "game over", 15);
        yield return Button("Main Menu");
        yield return Wait(5);
        Check(!ContinueShown && OnDisk() == null, "a lost run leaves no Continue");

        Note("a broken save");
        File.WriteAllText(GameDirector.SavePath, "{ broken");
        ui.SetHasSave(true);
        yield return Button("Continue");
        yield return Wait(3);
        Check(ui.Current == UIScreenId.MainMenu && game.CurrentMode == Mode.Menu && !ContinueShown, "a broken save: back on the Main Menu without Continue, no error");
        File.Delete(GameDirector.SavePath);
    }
}
