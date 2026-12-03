using System.Collections;
using System.Linq;
using DeepSeaDive.Game;
using DeepSeaDive.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

// The island grows with the upgrades (GDD 6.5): hidden until bought, the reveal shot after the terminal closes, the
// same groups on the next day, and the shooting range targets that only stand up while the range is played.
// Headless: -executeMethod GameVerify.RunBase -gameOut <folder>
public static partial class GameVerify
{
    public static void RunBase()
    {
        SessionState.SetBool(Flag + ".base", true);
        Run();
    }

    // A floor point next to 'p' (the Ground of the island), with the eye height from the view.
    static Vector3 Floor(Vector3 p) => new Vector3(p.x, game.Ground(p + Vector3.up * 2, p.y), p.z);

    // A few metres from the compressor, on the path side, to take the pictures from.
    static readonly Vector3 Viewpoint = new Vector3(14f, 0f, 19f);

    static bool Shown(Transform group) => group.gameObject.activeSelf;

    static bool AtFullSize(Transform group)
    {
        foreach (Transform part in group) if (Mathf.Abs(part.localScale.x - 1) > 0.01f) return false;
        return true;
    }

    static IEnumerator BaseChecks()
    {
        yield return Setup();
        yield return Button("Tutorial");
        yield return Pause("Skip Tutorial");
        yield return Story(null);
        yield return Rowan("after Skip Tutorial");
        ui.SetMoney(9999);

        var upgrades = game.World.GetComponent<BaseUpgrades>();
        var compressor = upgrades.Group("Oxygen Compressor");
        var lounge = upgrades.Group("Lounge");
        var rack2 = upgrades.Group("Sorting Rack 2");
        Check(!Shown(compressor) && !Shown(lounge) && !Shown(rack2), "no upgrade props before anything is bought");
        yield return View("base_before", Floor(Viewpoint), compressor.GetChild(0).position + Vector3.up * 1.2f);

        Note("the Oxygen Compressor: bought, shown when the terminal closes");
        yield return Use(PointId.TerminalUpgrade, "[E] Upgrades");
        yield return Press(Key.E);
        var entries = ui.View<UpgradeView>().entries;
        var entry = entries.First(e => e.name == "Oxygen Compressor");
        ui.Do(UIAction.BuyUpgrade, System.Array.IndexOf(entries, entry));
        yield return Wait(2);
        Check(entry.owned && !Shown(compressor), "bought, and still hidden while the terminal is open");
        yield return Press(Key.Escape);
        yield return Seconds(1);
        Check(game.Filming && upgrades.Revealing && Shown(compressor), "closing the terminal plays the reveal shot");
        var stood = game.player.transform.position;
        Hold(Key.W);
        yield return Seconds(1);
        Hold();
        Check(Flat(game.player.transform.position, stood) < 0.05f, "the player cannot move during the reveal");
        yield return Shot("base_reveal");
        yield return Seconds(3);
        Check(!game.Filming && !upgrades.Revealing && AtFullSize(compressor), "after 4 s the compressor is at full size and control is back");
        yield return View("base_after", Floor(Viewpoint), compressor.GetChild(0).position + Vector3.up * 1.2f);

        Note("the Lounge, a second visit");
        yield return Use(PointId.TerminalUpgrade, "[E] Upgrades");
        yield return Press(Key.E);
        var lounger = entries.First(e => e.name == "Lounge");
        ui.Do(UIAction.BuyUpgrade, System.Array.IndexOf(entries, lounger));
        yield return Wait(2);
        yield return Press(Key.Escape);
        yield return Seconds(4);
        Check(lounger.owned && Shown(lounge) && AtFullSize(lounge) && !game.Filming, "Lounge: shown at full size after its shot");
        Check(!Shown(rack2), "Sorting Rack 2 is still hidden");

        Note("the next day: the same groups");
        yield return Sail(0);
        yield return HeadHome();
        yield return Button(UIStrings.HeadBack);
        yield return AnswerHeadBack();
        yield return Button("Continue");
        yield return Seconds(2);
        upgrades = game.World.GetComponent<BaseUpgrades>();
        Check(ui.day == 2 && game.World && !game.Diving, "day 2 on the island");
        Check(Shown(upgrades.Group("Oxygen Compressor")) && Shown(upgrades.Group("Lounge")) && AtFullSize(upgrades.Group("Lounge")),
            "bought upgrades are still shown on the next day");
        Check(!Shown(upgrades.Group("Sorting Rack 2")) && !Shown(upgrades.Group("Clinic")) && !Shown(upgrades.Group("Shop 2")),
            "the others stay hidden on the next day");

        Note("shooting range: the targets stand up while the game runs");
        var range = MiniSpot("mg_range");
        yield return At(range, 3);
        Check(range.models.All(t => !t.activeSelf), "range targets are hidden before E");
        yield return Shot("range_idle");
        yield return Press(Key.E);
        Check(game.Mini.Busy, "range started");
        yield return Wait(10);
        Check(range.models.All(t => t.activeSelf), "range targets stand up after E");
        yield return Shot("range_play");
        yield return Press(Key.E);
        Check(!game.Mini.Busy && range.models.All(t => !t.activeSelf), "range targets hidden after Finish");
    }
}
