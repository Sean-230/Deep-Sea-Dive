using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DeepSeaDive.Game;
using DeepSeaDive.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

// Name tags, jumping, climbing the ladder, setting sail and buying upgrades, as Rowan.
// Headless: -executeMethod GameVerify.RunQol -gameOut <folder>
public static partial class GameVerify
{
    public static void RunQol()
    {
        SessionState.SetBool(Flag + ".qol", true);
        Run();
    }

    static float highest;

    // One press of Space and how far up it goes.
    static IEnumerator Hop()
    {
        float floor = game.player.transform.position.y;
        highest = 0;
        yield return Press(Key.Space);
        for (int i = 0; i < 45; i++)
        {
            highest = Mathf.Max(highest, game.player.transform.position.y - floor);
            yield return null;
        }
    }

    static IEnumerator QolChecks()
    {
        yield return Setup();
        yield return Button("Tutorial");

        // Head Back before T13 is refused: the Day Summary does not open and the FerryBoard stays (GDD 15.6).
        ui.Open(UIScreenId.FerryBoard);
        yield return Wait(2);
        Mark();
        ui.Do(UIAction.HeadBack);
        yield return Wait(2);
        Check(ui.Current == UIScreenId.FerryBoard && heard.Contains("sfx_ui_gagal") && game.tutorial.Current == TutorialSystem.Step.T1,
            "Head Back before T13 keeps the FerryBoard: " + ui.Current);
        yield return Press(Key.Escape);
        // The Tutorial sells only the Oxygen Compressor (2 December 2026).
        ui.Open(UIScreenId.Upgrades);
        yield return Wait(2);
        Check(ui.View<UpgradeView>().entries.All(e => e.card.button.interactable == (e.name == "Oxygen Compressor")), "the Tutorial sells only the Oxygen Compressor");
        yield return Press(Key.Escape);

        // The refill prompt is free in the Tutorial (GDD 6.4): on the first dive's ferry deck, with the tank half empty.
        yield return ToTravel("Flare");
        yield return Until(() => game.Diving && !game.Revealing, "the Tutorial dive", game.data.travelSeconds + GameDirector.RevealSeconds + 5);
        yield return Seconds(1);
        game.vitals.oxygen = 0.5f;
        var rack = Point(PointId.RefillRack);
        game.player.Place(rack.position + Vector3.up * 0.05f, rack.eulerAngles.y);
        yield return Wait(4);
        Check(ui.Hud.prompt.Value == UIStrings.RefillFree, "the refill prompt is free in the Tutorial: " + ui.Hud.prompt.Value);
        game.vitals.oxygen = 1;
        yield return Pause("Skip Tutorial");
        yield return Story(null);
        yield return Rowan("after Skip Tutorial");
        yield return Seconds(5);

        Note("name tags");
        var spawn = Point(PointId.PlayerSpawn).position;
        var seen = new HashSet<string>();
        for (int turn = 0; turn < 360; turn += 45)
        {
            game.player.Place(spawn + Vector3.up * 0.05f, turn);
            yield return Wait(4);
            foreach (var title in game.Signs.Shown) seen.Add(title);
            if (turn % 90 == 0) yield return Shot("signs_" + turn);
        }
        var all = new[] { UIStrings.Shop, UIStrings.Sell, UIStrings.Upgrades, UIStrings.Map, UIStrings.VossLab, UIStrings.Barracks };
        Check(all.All(seen.Contains), "all six buildings are tagged: " + string.Join(", ", seen));

        Note("jumping on the island");
        game.player.Place(spawn + Vector3.up * 0.05f, 90);
        yield return Seconds(0.5f);
        float ground = game.player.transform.position.y;
        yield return Hop();
        Check(highest > 0.55f && highest < 1.1f && Mathf.Abs(game.player.transform.position.y - ground) < 0.15f, $"a hop of {highest:0.00} m that lands again");

        Note("upgrades");
        yield return Press(Key.K);
        yield return Press(Key.K);
        Check(ui.money == 1100 && messages.Contains(UIStrings.TestCredits), "K gives test Credits: " + ui.money);
        var at = Point(PointId.TerminalUpgrade);
        game.player.Place(at.position + Vector3.up * 0.05f, at.eulerAngles.y);
        yield return Wait(4);
        yield return Press(Key.E);
        Check(ui.Current == UIScreenId.Upgrades && !game.Signs.Shown.Any(), "Upgrade screen open, tags hidden");
        Check(!ui.confirmQuit, "on the island quitting asks nothing (GDD 15.2)");
        var bags = ui.Screen(UIScreenId.Upgrades).GetComponentsInChildren<TMP_Text>();
        Check(bags.Any(t => t.text == "Bag 25 total") && bags.Any(t => t.text == "Bag 30 total"), "the bag cards say total (GDD 6.5)");
        var view = ui.View<UpgradeView>();
        UpgradeView.Entry Item(string n) => view.entries.First(e => e.name == n);
        void Buy(string n) => Item(n).card.button.onClick.Invoke();
        Buy("Sorting Rack 2");
        yield return Wait(2);
        Check(!Item("Sorting Rack 2").owned && ui.money == 1100, "level 2 stays locked before level 1");
        Mark();
        Buy(UIStrings.Clinic);
        yield return Wait(2);
        Check(Item(UIStrings.Clinic).owned && ui.money == 850 && game.vitals.maxHp == 120 && game.vitals.hp == 120 && heard.Contains("sfx_upgrade"),
            $"Clinic bought: {ui.money} Credits, HP {game.vitals.maxHp}");
        Buy(UIStrings.Clinic);
        yield return Wait(2);
        Check(ui.money == 850, "not bought twice");
        Buy(UIStrings.Shop + " 2");
        Buy(UIStrings.Lounge);
        yield return Wait(2);
        Check(ui.View<ShopView>().shopLevel == 2 && Item(UIStrings.Lounge).owned && ui.money == 500, "Shop 2 and Lounge: " + ui.money);
        yield return Shot("upgrades_bought");
        Buy(UIStrings.RadarUpgrade);
        yield return Wait(2);
        Check(!Item(UIStrings.RadarUpgrade).owned && ui.money == 500, "too expensive stays unbought");
        yield return Press(Key.Escape);

        Note("setting sail, jumping on deck, the ladder");
        var map = Point(PointId.TerminalMap);
        game.player.Place(map.position + Vector3.up * 0.05f, map.eulerAngles.y);
        yield return Wait(4);
        yield return Press(Key.E);
        // An owned map on a closed day says why it cannot be chosen (GDD 15.6 v2).
        ui.SetDay(3, 1, true);
        var closed = ui.View<MapView>().cards[0].closedMark;
        Check(closed.activeSelf && closed.GetComponentInChildren<TMP_Text>().text == UIStrings.SubmitFirst, "an owned map after day 3 says: submit the quota first");
        ui.SetDay(1, 1);
        ui.View<MapView>().cards[0].go.onClick.Invoke();
        yield return Wait(4);
        yield return Until(() => !game.Filming, "the new buildings have been shown", 15);
        var board = Point(PointId.BoardFerry);
        game.player.Place(board.position + Vector3.up * 0.05f, board.eulerAngles.y + 180);
        yield return Wait(4);
        Check(Prompt != UIStrings.SetSail.Replace("{map}", UIStrings.Maps[0]), "no offer with the back to the ferry");
        var deck = Point(PointId.FerrySpawn);
        game.player.Place(deck.position + Vector3.up * 0.05f, 200);
        yield return Seconds(1);
        Check(!game.Travelling && Prompt == UIStrings.SetSail.Replace("{map}", UIStrings.Maps[0]), "on deck the offer shows: " + Prompt);
        yield return Shot("set_sail_deck");
        yield return Press(Key.E);
        yield return Until(() => game.Diving && !game.Revealing, "arrived", game.data.travelSeconds + GameDirector.RevealSeconds + 4);
        Check(messages.Any(m => m.StartsWith("Heading to " + UIStrings.Maps[0]) && m.Contains("\n")), "the trip shows the map and one trash fact");
        yield return Seconds(1);

        // Running jumps at the rails all round never put the diver over the side (the gap in the rail aside).
        var home = Point(PointId.FerrySpawn);
        int over = 0;
        foreach (int way in new[] { 0, 90, 180, 135, 225 })
        {
            // yaw is relative to the ferry; 270 points at the rail gap and is left out
            game.player.Place(home.position + home.rotation * new Vector3(0, 0.05f, -3), home.eulerAngles.y + way);
            Hold(Key.W, Key.LeftShift);
            for (int i = 0; i < 6; i++) { yield return Press(Key.Space); yield return Seconds(0.5f); }
            Hold();
            if (game.player.Swimming) over++;
        }
        Check(over == 0, "jumping does not clear the rails: " + over);
        game.player.Place(home.position + Vector3.up * 0.05f, home.eulerAngles.y);
        yield return Wait(4);
        yield return Hop();
        Check(highest > 0.55f && !game.player.Swimming, $"a hop on deck ({highest:0.00} m)");

        var foot = Point(PointId.LadderBottom).position;
        var top = Point(PointId.LadderTop).position;
        float heading = Mathf.Atan2(top.x - foot.x, top.z - foot.z) * Mathf.Rad2Deg;
        Vector3 water = new Vector3(foot.x, game.World.waterY - 1.35f, foot.z);
        game.player.Place(water, heading);
        yield return Seconds(1);
        Check(game.player.Swimming && !game.player.Climbing && Prompt == UIStrings.ClimbHint, "at the ladder: only a hint until W: " + Prompt);
        yield return Shot("ladder_hint");
        yield return Press(Key.E);
        Check(game.player.Swimming && !game.player.Climbing, "E does nothing at the ladder");
        Mark();
        Hold(Key.W);
        yield return Seconds(0.8f);
        Hold();
        yield return Seconds(0.5f);
        float height = game.player.transform.position.y;
        Check(game.player.Climbing && height > water.y + 0.6f && heard.Contains("sfx_tangga"), $"climbing, and hanging on when W is let go ({height - water.y:0.00} m up)");
        yield return Shot("ladder_climbing");
        yield return Seconds(1);
        Check(Mathf.Abs(game.player.transform.position.y - height) < 0.05f, "stays on the rung");
        Hold(Key.S);
        yield return Until(() => !game.player.Climbing, "S climbs back down into the water", 5);
        Hold();
        Check(game.player.Swimming, "swimming again");
        game.player.Place(water, heading);
        yield return Wait(4);
        Hold(Key.W);
        yield return Until(() => !game.player.Swimming && !game.player.Climbing, "W takes the diver up onto the deck", 6);
        Hold();
        yield return Seconds(1);
        Check(!game.player.Swimming && game.player.transform.position.y > game.World.waterY + 0.5f, "standing on deck");
        yield return Shot("ladder_top");
        // Quitting on deck, mid-expedition, asks first (GDD 15.2).
        yield return Press(Key.Escape);
        yield return Button("Quit to Menu");
        Check(ui.Current == UIScreenId.Confirm && ui.confirmQuit, "quitting on the ferry asks first: " + ui.Current);
        ui.Do(UIAction.ConfirmYes);
        yield return Wait(2);
        yield return Menu("after the checks");
    }
}
