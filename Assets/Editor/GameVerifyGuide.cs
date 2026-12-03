using System.Collections;
using System.Linq;
using DeepSeaDive.Game;
using DeepSeaDive.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

// The goal line, the one-time hints and Rowan's first-day arrows.
// Headless: -executeMethod GameVerify.RunGuide -gameOut <folder>
public static partial class GameVerify
{
    public static void RunGuide()
    {
        SessionState.SetBool(Flag + ".guide", true);
        Run();
    }

    static int ArrowsUp() => game.markers.arrows.Count(a => a.gameObject.activeSelf);

    static IEnumerator GuideChecks()
    {
        yield return Setup();
        yield return Button("Tutorial");
        yield return Pause("Skip Tutorial");
        yield return Story(null);
        yield return Rowan("after Skip Tutorial");
        Check(game.Goal.Text == "Goal: sell 0/450 Credits of trash by Day 3", "goal line on the island: " + game.Goal.Text);
        yield return Shot("guide_goal_island");
        Check(ArrowsUp() == 1 && game.markers.arrows[0].gameObject.activeSelf, "one arrow, over the Map terminal");

        // The goal line is covered by a terminal window, so it hides while the Shop is open (GDD 15.6 v2).
        var shop = Point(PointId.TerminalShop);
        game.player.Place(shop.position + Vector3.up * 0.05f, shop.eulerAngles.y);
        yield return Wait(4);
        yield return Press(Key.E);
        Check(ui.Current == UIScreenId.Shop && game.Goal.Text == "", "the goal line is hidden with the Shop open");
        yield return Press(Key.Escape);
        Check(ui.Current == UIScreenId.Hud && game.Goal.Text != "", "the goal line is back when the Shop closes");

        // The first expedition: the radar line comes once per run, and the signal warning names the radar key until M is used.
        Mark();
        game.ForceFragment();
        yield return Sail(0);
        yield return Until(() => radios.Contains(Voss(UIStrings.RadioRadar)), "the radar line comes after the arrival radio", 25);
        var water = Point(PointId.LadderBottom).position;
        water = new Vector3(water.x, game.World.waterY - 1.35f, water.z);
        game.player.Place(water, 0);
        yield return Seconds(1);
        Check(game.player.Swimming, "swimming");
        yield return Until(() => messages.Contains(UIStrings.Tutorial[1]), "the swim keys come in Play", 30);
        game.player.Place(Point(PointId.FerrySpawn).position + Vector3.up * 0.05f, 0);
        yield return Until(() => messages.Contains(UIStrings.UnknownSignal), "the signal warning", 8);
        Check(ui.Hud.prompt.Value == UIStrings.RadarHint, "the signal names the radar key: " + ui.Hud.prompt.Value);
        yield return Seconds(7);
        Check(ui.Hud.prompt.Value == UIStrings.RadarHint, "the radar key is still named after 7 s: " + ui.Hud.prompt.Value);
        yield return Press(Key.M);
        yield return Wait(3);
        Check(ui.Hud.RadarOpen && ui.Hud.prompt.Value != UIStrings.RadarHint, "after M the hint goes away: " + ui.Hud.prompt.Value);
        yield return Press(Key.M);

        // Each control hint comes once: swimming again does not repeat the swim keys.
        Mark();
        game.player.Place(water, 0);
        yield return Seconds(12);
        Check(game.player.Swimming && !messages.Contains(UIStrings.Tutorial[1]), "the swim keys do not come again");
        game.player.Place(Point(PointId.FerrySpawn).position + Vector3.up * 0.05f, 0);
        yield return Seconds(1);

        // Carrying trash to the cargo area, then the chart table once it is stored.
        game.inventory.PickUp(Junk());
        yield return Until(() => messages.Contains(UIStrings.Tutorial[3]), "the bag hint comes in Play", 30);
        yield return Stand(PointId.CargoArea);
        Check(ArrowsUp() == 1, "carrying trash: an arrow over the cargo area");
        yield return Press(Key.G);
        yield return Stand(PointId.FerrySpawn);
        Check(ArrowsUp() == 1, "trash stored: an arrow over the chart table");
        yield return Shot("guide_chart_arrow");

        // Bag full: the fifth anchor is refused, and the hint comes 3 s later.
        var anchors = Enumerable.Range(0, 5).Select(_ => WorldItem.Make(game.data.Item("junk_jangkar"), game.World.transform, game.SafeCenter)).ToList();
        Mark();
        int taken = anchors.Count(a => game.inventory.PickUp(a));
        yield return Seconds(10);
        Check(taken == 4 && messages.Contains(UIStrings.BagFull), $"four anchors fill the bag, the fifth is refused ({taken})");
        Check(messages.Contains(UIStrings.HintStoreBag), "bag full: the store hint comes");
        foreach (var a in anchors) if (a) game.inventory.Consume(a);

        // Death: the hint once per run only.
        Mark();
        game.vitals.Hit(500);
        yield return Seconds(8);
        Check(messages.Contains(UIStrings.Died), "death: the death message comes");
        Check(messages.Contains(UIStrings.HintDeath), "death: the death hint comes (messages: " + string.Join(" / ", messages) + ")");
        yield return Seconds(2);
        Mark();
        game.vitals.Hit(500);
        yield return Seconds(8);
        Check(messages.Contains(UIStrings.Died) && !messages.Contains(UIStrings.HintDeath), "second death: the hint does not come again");

        yield return HeadHome();
        yield return Button(UIStrings.HeadBack);
        yield return AnswerHeadBack();
        yield return Button("Continue");

        // Day 2 on the island: the arrow to the Map terminal stays up until a site is chosen (GDD 15.6).
        yield return Wait(5);
        Check(ui.day == 2 && ArrowsUp() == 1, $"day 2: one arrow to the Map terminal ({ArrowsUp()} arrows)");

        // Unlock hint: 100 + 1000 Credits is enough for Dead Reef (700).
        Mark();
        yield return Press(Key.K);
        yield return Press(Key.K);
        yield return Seconds(8);
        Check(messages.Contains(UIStrings.HintUnlock.Replace("{map}", "Dead Reef")), "unlock hint for Dead Reef");

        // Day 3 is over: the quota is due.
        ui.SetDay(3, 1);
        Mark();
        yield return Sail(0);
        yield return Seconds(9);
        Check(!radios.Contains(Voss(UIStrings.RadioRadar)), "the radar line is not repeated on a later arrival");
        yield return HeadHome();
        yield return Button(UIStrings.HeadBack);
        yield return AnswerHeadBack();
        yield return Button("Continue");
        yield return Until(() => radios.Contains(Voss(UIStrings.RadioSubmit)), "the quota radio line comes", 12);
        Check(game.Goal.Text == UIStrings.GoalSubmit, "goal line: submit the quota: " + game.Goal.Text);
        yield return Shot("guide_submit");

        // Quitting on the island uses up no day, so no question comes (GDD 15.2).
        yield return Press(Key.Escape);
        yield return Button("Quit to Menu");
        Check(ui.Current == UIScreenId.MainMenu, "quit on the island asks nothing (" + ui.Current + ")");
        yield return Menu("after the guide");
        Check(game.Goal.Text == "", "no goal line on the main menu");
    }
}
