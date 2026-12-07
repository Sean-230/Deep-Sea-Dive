using System.Collections;
using System.Linq;
using DeepSeaDive.Game;
using DeepSeaDive.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

// Head Back asks first while trash is still in the sea (GDD 15.3). No and Esc keep the dive, Head Back ends the day, and
// with nothing left in the sea there is no question. Walking out through the rail gap dives with W, D or S, not along the
// rail, and not from the ladder top (GDD 18.1).
// Headless: -executeMethod GameVerify.RunHome -gameOut <folder>
public static partial class GameVerify
{
    public static void RunHome()
    {
        SessionState.SetBool(Flag + ".home", true);
        Run();
    }

    // Head Back with trash in the sea opens the box; Head Back in the box is the yes that ends the day.
    static IEnumerator AnswerHeadBack()
    {
        if (ui.Current == UIScreenId.Confirm) ui.Do(UIAction.ConfirmYes);
        yield return Wait(2);
        yield return Until(() => !game.Diving, "the ferry sails home", 40, true);     // the return shot plays before the day ends
    }

    static IEnumerator HomeChecks()
    {
        yield return Setup();
        yield return Button("Tutorial");
        yield return Pause("Skip Tutorial");
        yield return Story(null);
        yield return Rowan("after Skip Tutorial");
        foreach (var c in ui.View<MapView>().cards) c.unlocked = true;
        ui.SetDay(1, 1);

        yield return DepartShot(0);
        yield return AskChecks();
        yield return GapChecks();
        yield return YesChecks();
        yield return NoTrashChecks();
        yield return Pause("Quit to Menu");
        yield return Menu("after the home checks");
    }

    // Trash still in the sea: loose pieces plus what the unopened containers hold.
    static int InSea() =>
        game.World.GetComponentsInChildren<WorldItem>().Count(i => i.data.junk && !game.inventory.cargo.Contains(i) && !game.inventory.Carried.Contains(i))
        + game.Containers.Where(b => b && !b.Opened).Sum(b => b.contents.Count);

    // Head Back from the ferry board with the box answered by the test: the box is open after Head Back (time frozen in it).
    static IEnumerator AskChecks()
    {
        yield return HeadHome();
        int left = InSea();
        Check(left > 1, $"trash is still in the sea: {left} pieces");
        Mark();
        yield return Button(UIStrings.HeadBack);
        Check(ui.Current == UIScreenId.Confirm && game.Diving, "Head Back asks first while trash is in the sea");
        var box = ui.View<ConfirmView>();
        Check(box.message.text == UIStrings.HeadBackAsk.Replace("{n}", left.ToString()), $"the box counts the pieces: '{box.message.text}'");
        Check(box.yesLabel.text == UIStrings.HeadBack && box.noLabel.text == UIStrings.HeadBackNo, "the box says Head Back and Keep Cleaning");
        yield return Shot("home_confirm");

        float clock = game.Clock;
        yield return Wait(90);
        Check(game.Clock == clock && Time.timeScale == 0, "time stands still while the box is open");

        // No: back to the ferry board, the dive goes on and nothing is lost.
        ui.Do(UIAction.Back);
        yield return Wait(3);
        Check(ui.Current == UIScreenId.FerryBoard && game.Diving && InSea() == left, "No keeps the dive");

        // Esc in the box does the same.
        yield return Button(UIStrings.HeadBack);
        Check(ui.Current == UIScreenId.Confirm, "Head Back asks again");
        yield return Press(Key.Escape);
        Check(ui.Current == UIScreenId.FerryBoard && game.Diving && InSea() == left, "Esc keeps the dive");
        yield return Press(Key.Escape);
        yield return Seconds(1);
        Check(ui.Current == UIScreenId.Hud && game.Diving, "Esc closes the ferry board and the dive goes on");
    }

    // E at the rail gap does nothing and the prompts never mention a dive; walking out dives, along the rail and at the ladder does not.
    static IEnumerator GapChecks()
    {
        var gap = Point(PointId.DivePoint);
        Mark();
        game.player.Place(gap.position - gap.forward * 1.0f + Vector3.up * 0.05f, gap.eulerAngles.y);
        yield return Wait(5);
        yield return Press(Key.E);
        Check(!game.player.Swimming && ui.Current == UIScreenId.Hud, "E at the rail gap does nothing");
        Check(!prompts.Any(p => p.ToLower().Contains("dive")) && !game.interaction.Prompt.ToLower().Contains("dive"),
            "no prompt at the rail gap mentions a dive");

        var inside = gap.position - gap.forward * 1.0f + Vector3.up * 0.05f;
        float outward = gap.eulerAngles.y, inward = outward + 180;
        yield return WalkOut("W out of the gap dives", inside, outward, Key.W, true);
        yield return WalkOut("D (turned) out of the gap dives", inside, outward - 90, Key.D, true);
        yield return WalkOut("S (turned round) out of the gap dives", inside, inward, Key.S, true);
        yield return WalkOut("W along the rail does not dive", inside, outward + 90, Key.W, false);

        // The ladder top is 0.5 m from the gap: standing there or walking back inboard does not dive.
        var top = Point(PointId.LadderTop).position + Vector3.up * 0.05f;
        game.player.Place(top, inward);
        yield return Seconds(3);
        Check(!game.player.Swimming, "standing at the ladder top after the climb does not dive again");
        yield return WalkOut("W inboard from the ladder top does not dive", top, inward, Key.W, false);
    }

    // Places the diver on deck at 'at', turned to 'yaw', and holds one key until the dive or 1.5 s.
    static IEnumerator WalkOut(string what, Vector3 at, float yaw, Key key, bool dives)
    {
        game.player.Place(at, yaw);
        yield return Wait(5);
        Hold(key);
        if (dives) yield return Until(() => game.player.Swimming, what, 3f);
        else
        {
            yield return Seconds(1.5f);
            Check(!game.player.Swimming, what);
        }
        Hold();
        yield return Seconds(0.5f);
    }

    // Head Back with the sea down to one piece: the question says 1, Head Back ends the day.
    static IEnumerator YesChecks()
    {
        Mark();
        yield return HeadHome();
        foreach (var box in game.Containers) box.contents.Clear();
        var loose = game.World.GetComponentsInChildren<WorldItem>().Where(i => i.data.junk && !game.inventory.cargo.Contains(i) && !game.inventory.Carried.Contains(i)).ToList();
        for (int i = 1; i < loose.Count; i++) UnityEngine.Object.Destroy(loose[i].gameObject);
        yield return Wait(3);
        Check(InSea() == 1, "one piece left in the sea");
        yield return Button(UIStrings.HeadBack);
        Check(ui.Current == UIScreenId.Confirm && ui.View<ConfirmView>().message.text == UIStrings.HeadBackAskOne, "one piece: the box says 1 piece");
        yield return AnswerHeadBack();      // the ferry shot plays first
        yield return Until(() => ui.Current == UIScreenId.DaySummary, "the day summary after the ferry shot", 40);
        Check(ui.Current == UIScreenId.DaySummary && !game.Diving && heard.Contains("sfx_tombol_pulang"), "Head Back ends the day");
        yield return Button("Continue");
        yield return Seconds(2);
    }

    // A day with nothing left in the sea: Head Back ends the day at once, with no question.
    static IEnumerator NoTrashChecks()
    {
        yield return DepartShot(1);
        yield return HeadHome();
        foreach (var box in game.Containers) box.contents.Clear();
        foreach (var item in game.World.GetComponentsInChildren<WorldItem>().Where(i => i.data.junk && !game.inventory.cargo.Contains(i) && !game.inventory.Carried.Contains(i)).ToList())
            UnityEngine.Object.Destroy(item.gameObject);
        yield return Wait(3);
        Check(InSea() == 0, "no trash left in the sea");
        yield return Button(UIStrings.HeadBack);
        Check(ui.Current != UIScreenId.Confirm, "with no trash in the sea, Head Back asks nothing");
        yield return AnswerHeadBack();
        yield return Until(() => ui.Current == UIScreenId.DaySummary, "the day summary after the ferry shot", 40);
        Check(ui.Current == UIScreenId.DaySummary && !game.Diving, "with no trash in the sea, Head Back ends the day without a question");
        yield return Button("Continue");
        yield return Seconds(2);
    }
}
