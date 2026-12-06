using System;
using System.Collections;
using System.Linq;
using DeepSeaDive.Game;
using DeepSeaDive.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

// Plays the five island mini games as Rowan with the virtual keyboard and mouse. The player is placed at each spot
// (the walking routes are checked in Blender).
// Headless: -executeMethod GameVerify.RunMini -gameOut <folder>
public static partial class GameVerify
{
    public static void RunMini()
    {
        SessionState.SetBool(Flag + ".mini", true);
        Run();
    }

    static MiniGameSpot MiniSpot(string id) => game.World.GetComponentsInChildren<MiniGameSpot>(true).First(s => s.name == id);
    static void LeftMouse(bool down) => InputSystem.QueueStateEvent(mouse, down ? new MouseState().WithButton(MouseButton.Left) : new MouseState());
    static string Prompt => ui.Hud.prompt.gameObject.activeInHierarchy ? ui.Hud.prompt.Value ?? "" : "";

    static IEnumerator At(MiniGameSpot spot, float pitch = 15)
    {
        game.player.Place(spot.transform.position + Vector3.up * 0.05f, spot.transform.eulerAngles.y);
        game.player.pitch = pitch;
        yield return Wait(4);
    }

    static void LookAt(Vector3 point)
    {
        var d = point - game.player.EyePosition;
        game.player.yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        game.player.pitch = -Mathf.Asin(d.y / d.magnitude) * Mathf.Rad2Deg;
    }

    static IEnumerator View(string name, Vector3 from, Vector3 to)
    {
        game.player.Place(from, 0);
        LookAt(to);
        yield return Wait(3);
        LookAt(to);
        yield return Wait(2);
        yield return Shot(name);
    }

    static IEnumerator MiniChecks()
    {
        yield return Setup();
        var data = game.data;

        Note("the Tutorial offers no mini games");
        yield return Button("Tutorial");
        yield return Seconds(3);
        foreach (var spot in game.World.GetComponentsInChildren<MiniGameSpot>())
        {
            yield return At(spot);
            yield return Press(Key.E);
            if (game.Mini.Busy || Prompt.StartsWith("[E]")) { Check(false, "Tutorial offered " + spot.name); break; }
        }
        Check(!game.Mini.Busy, "nothing started in the Tutorial");
        yield return Pause("Skip Tutorial");
        yield return Story(null);
        yield return Rowan("after Skip Tutorial");

        var spots = game.World.GetComponentsInChildren<MiniGameSpot>(true);
        Check(spots.Length == 13, "13 mini game spots: " + spots.Length);
        var binned = MiniGames.Bins.SelectMany(b => b).ToList();
        var sorting = MiniSpot("mg_sort");
        Check(binned.Count == binned.Distinct().Count() && binned.OrderBy(x => x).SequenceEqual(sorting.ids.OrderBy(x => x)),
            "every piece of trash has exactly one bin");
        Check(sorting.ids.All(id => data.Item(id) && UIStrings.Fact(data.Item(id).displayName).Length > 0), "every piece has a name and a fact");

        Note("walking bob");
        var arms = game.view.transform.GetChild(0);
        var still = arms.localPosition;
        float widest = 0;
        Hold(Key.W);
        for (int i = 0; i < 45; i++) { yield return null; widest = Mathf.Max(widest, Vector3.Distance(arms.localPosition, still)); }
        Check(widest > 0.025f && game.player.Moving, $"the hands bob while walking ({widest:0.000} m)");
        Hold();
        yield return Seconds(1);
        Check(arms.localPosition == still && game.hands.Sway == Vector2.zero, "the hands and head come back to rest");
        var covered = new float[2];
        for (int run = 0; run < 2; run++)
        {
            game.player.Place(Point(PointId.PlayerSpawn).position + Vector3.up * 0.05f, 90);     // towards the pier
            yield return Wait(5);
            var from = game.player.transform.position;
            if (run == 0) Hold(Key.W); else Hold(Key.W, Key.LeftShift);
            yield return Seconds(1);
            covered[run] = Vector3.Distance(from, game.player.transform.position);
            Check(game.player.Fast == (run == 1), run == 1 ? "Shift runs" : "walking without Shift");
            Hold();
            yield return Seconds(0.5f);
        }
        Check(covered[1] > covered[0] * 1.5f, $"running is faster than walking ({covered[0]:0.0} m, {covered[1]:0.0} m in 1 s)");
        Check(data.Item("weapon_pisau").push == 0.5f && data.items.Where(i => i.junk).All(i => !i.twoHanded && i.weight >= 1 && i.weight <= 5),
            "knife knockback 0.5 m; every piece of junk has a weight of 1 to 5 and none needs both hands");

        Note("shooting range");
        var range = MiniSpot("mg_range");
        var home = range.models.Select(m => m.transform.position).ToArray();
        Check(Flat(range.transform.position, game.World.ferry.position) >= 25 && Flat(range.transform.position, Point(PointId.BoardFerry).position) >= 25,
            "the range is 25 m or more from the ferry and the gangplank: " + Flat(range.transform.position, game.World.ferry.position));
        yield return At(range, 3);
        Check(Prompt == UIStrings.RangeStart, "range prompt: " + Prompt);
        yield return Shot("range_before");
        yield return Press(Key.E);
        Check(game.Mini.Busy && range.tool.activeSelf && game.hands.Gun == range.tool.transform, "range started with the harpoon in hand");
        yield return Wait(10);
        yield return Shot("range_playing");
        var target0 = range.models[0].transform;
        for (int shot = 0; shot < 8 && game.Mini.Score == 0; shot++)
        {
            LookAt(target0.TransformPoint(0, MiniGames.TargetHeight, 0));
            yield return Wait(2);
            LookAt(target0.TransformPoint(0, MiniGames.TargetHeight, 0));
            yield return Click();
            if (shot == 0) { yield return Wait(3); yield return Shot("range_shot"); }
            yield return Until(() => game.Mini.Score > 0, "", data.rangeReload + 0.2f, true);
        }
        Check(game.Mini.Score >= 1, "a spear hits a target: score " + game.Mini.Score);
        yield return Wait(5);
        yield return Shot("range_hit");
        int hits = game.Mini.Score;
        game.player.yaw += 90;      // a miss into the open sea scores nothing
        yield return Seconds(data.rangeReload + 0.1f);
        yield return Click();
        yield return Seconds(2);
        Check(game.Mini.Score == hits, "a miss scores nothing");
        Mark();
        yield return Until(() => !game.Mini.Busy, "the range ends on its own when the time runs out", data.rangeSeconds + 2);
        yield return Wait(3);
        Check(messages.Contains(UIStrings.RangeEnd.Replace("{score}", hits.ToString()).Replace("{best}", hits.ToString())), "result message");
        Check(game.Mini.Best == hits && !range.tool.activeSelf && !range.extra.activeSelf && !game.hands.Gun
            && range.models.Select((m, i) => Vector3.Distance(m.transform.position, home[i])).Max() < 0.001f, "range is put back");
        yield return At(range, 3);
        yield return Press(Key.E);
        yield return Press(Key.E);
        Check(!game.Mini.Busy && game.Mini.Best == hits, "E stops the range and the best score stays");
        yield return At(range, 3);
        yield return Press(Key.E);
        game.player.Place(range.transform.position - range.transform.forward * 5, 0);
        yield return Wait(3);
        Check(!game.Mini.Busy && !range.tool.activeSelf, "walking away stops the range");

        Note("magnet fishing");
        var fishing = MiniSpot("mg_fishing");
        var water = fishing.tool.transform.position;
        yield return At(fishing, 25);
        Check(Prompt == UIStrings.FishingStart, "fishing prompt: " + Prompt);
        yield return Press(Key.E);
        yield return Until(() => game.Mini.Step == 1, "magnet in the water", 4);
        Check(Prompt == UIStrings.FishingWait, "waiting prompt");
        yield return Shot("fishing_wait");
        Mark();
        yield return Press(Key.E);
        Check(!game.Mini.Busy && messages.Contains(UIStrings.FishingEarly) && fishing.tool.transform.position == water, "reeling in early catches nothing");
        yield return Press(Key.E);
        yield return Until(() => game.Mini.Step == 2, "a bite", 8);
        Check(Prompt == UIStrings.FishingBite, "bite prompt: " + Prompt);
        Mark();
        yield return Until(() => !game.Mini.Busy, "a missed bite ends the cast", 4);
        yield return Wait(3);
        Check(messages.Contains(UIStrings.FishingLost) && ui.totalTrash == 0, "missed bite: nothing counted");
        yield return Press(Key.E);
        yield return Until(() => game.Mini.Step == 2, "another bite", 8);
        yield return Click();
        Check(game.Mini.Step == 3 && Prompt == UIStrings.FishingReel, "hooked, reeling: " + Prompt);
        yield return Shot("fishing_reel");
        Mark();
        LeftMouse(true);       // holding the reel all the time pulls the line tight
        yield return Until(() => !game.Mini.Busy, "the line snaps", 10);
        LeftMouse(false);
        yield return Wait(3);
        Check(messages.Contains(UIStrings.FishingSnap) && ui.totalTrash == 0 && fishing.models.All(m => !m.activeSelf), "a tight line snaps: " + string.Join(" / ", messages));
        yield return Press(Key.E);
        yield return Until(() => game.Mini.Step == 2, "another bite", 8);
        yield return Click();
        // hold while the marker is under the zone, let go above it: the marker stays in the zone and the catch comes up
        for (int t = 0; t < 2400 && game.Mini.Step == 3; t++)
        {
            LeftMouse(game.Mini.Marker < game.Mini.Zone - 0.02f);
            yield return null;
        }
        LeftMouse(false);
        Check(game.Mini.Step == 4 && ui.totalTrash == 1 && fishing.models.Count(m => m.activeSelf) == 1, "catch counted once as removed trash");
        Check(fishing.tool.transform.position.y - water.y > 1f, "the magnet came up with the catch");
        yield return Seconds(1.5f);
        yield return Shot("fishing_catch");
        yield return Until(() => !game.Mini.Busy, "catch put away", 4);
        Check(fishing.models.All(m => !m.activeSelf) && !fishing.tool.activeSelf && fishing.tool.transform.position == water, "fishing is put back");

        Note("trash sorting");
        yield return At(sorting, 28);
        Check(Prompt == UIStrings.SortStart, "sorting prompt: " + Prompt);
        yield return Press(Key.E);
        Mark();
        for (int i = 0; i < data.sortRounds; i++)
        {
            Check(game.Mini.Busy && sorting.models.Count(m => m.activeSelf) == 1 && Prompt.StartsWith(data.Item(game.Mini.Item).displayName),
                "piece " + (i + 1) + " on the table: " + game.Mini.Item);
            if (i < 2) yield return Shot("sort_" + (i + 1));
            int bin = i == data.sortRounds - 1 ? (game.Mini.Bin + 1) % 4 : game.Mini.Bin;     // the last one wrong
            yield return Press(Key.Digit1 + bin);
        }
        yield return Wait(3);
        Check(!game.Mini.Busy && sorting.models.All(m => !m.activeSelf), "sorting ends after the last piece");
        Check(messages.Contains(UIStrings.SortEnd.Replace("{right}", (data.sortRounds - 1).ToString()).Replace("{total}", data.sortRounds.ToString())),
            "sorting result: " + string.Join(" / ", messages));

        Note("vegetable garden");
        var plots = Enumerable.Range(0, 6).Select(i => MiniSpot("mg_garden_" + i)).ToArray();
        foreach (var plot in plots)
        {
            yield return At(plot, 40);
            Check(Prompt == UIStrings.GardenPlant, plot.name + " prompt: " + Prompt);
        }
        for (int stage = 1; stage <= 2; stage++)
        {
            foreach (var plot in plots.Take(3))
            {
                yield return At(plot, 40);
                if (stage == 1) yield return Press(Key.E);
                Check(Prompt == UIStrings.Water && plot.models[stage - 1].activeSelf, plot.name + " waits for water at stage " + stage);
                yield return Press(Key.E);
                Check(Prompt.StartsWith("Growing"), plot.name + " grows: " + Prompt);
            }
            if (stage == 1)
            {
                var before = Prompt;
                yield return Press(Key.Escape);
                yield return Wait(90);
                yield return Press(Key.Escape);
                Check(Prompt == before, "plants do not grow while paused: " + before + " / " + Prompt);
                yield return Shot("garden_sprout");
            }
            yield return Seconds(data.plantGrowSeconds + 1);
        }
        yield return At(plots[1], 35);
        Check(Prompt == UIStrings.GardenHarvest && plots[1].models[2].activeSelf, "ripe: " + Prompt);
        yield return Shot("garden_ripe");
        Mark();
        yield return Press(Key.E);
        Check(game.Mini.Harvest == 1 && game.Mini.Stage(plots[1]) == 0 && plots[1].models.All(m => !m.activeSelf)
            && messages.Contains(UIStrings.Harvested.Replace("{count}", "1")), "harvest");

        Note("the Lounge upgrade");
        var lounge = ui.View<UpgradeView>().entries.First(e => e.name == UIStrings.Lounge);
        lounge.owned = true;
        yield return At(plots[4], 40);
        yield return Press(Key.E);
        yield return Press(Key.E);
        Check(Prompt == UIStrings.Growing.Replace("{seconds}", Mathf.CeilToInt(data.plantGrowSeconds / 2).ToString()), "half the wait is shown: " + Prompt);
        yield return Seconds(data.plantGrowSeconds / 2 + 1);
        Check(game.Mini.Stage(plots[4]) == 2, "plants grow twice as fast with the Lounge");
        lounge.owned = false;

        Note("mangrove nursery");
        var tubs = Enumerable.Range(0, 4).Select(i => MiniSpot("mg_nursery_" + i)).ToArray();
        var cove = tubs[0].cove;
        Check(cove.Length == 6 && cove.All(c => !c.activeSelf), "the cove starts empty");
        var shore = tubs[1].transform.position;
        yield return View("cove_before", shore, cove[2].transform.position + Vector3.up);
        for (int round = 0; round < 2; round++)
        {
            for (int stage = 1; stage <= 2; stage++)
            {
                foreach (var tub in tubs)
                {
                    yield return At(tub, 35);
                    if (stage == 1) { Check(Prompt == UIStrings.NurseryPlant, tub.name + " prompt: " + Prompt); yield return Press(Key.E); }
                    Check(Prompt == UIStrings.Water, tub.name + " needs water");
                    yield return Press(Key.E);
                    if (round == 0 && stage == 2 && tub == tubs[1]) yield return Shot("nursery_growing");
                }
                yield return Seconds(data.plantGrowSeconds + 1);
            }
            foreach (var tub in tubs)
            {
                yield return At(tub, 35);
                Check(Prompt == UIStrings.NurseryMove, tub.name + " ready: " + Prompt);
                Mark();
                yield return Press(Key.E);
                yield return Wait(2);
                Check(game.Mini.Stage(tub) == 0 && messages.Count > 0, tub.name + " moved: " + string.Join(" / ", messages));
            }
        }
        Check(game.Mini.Planted == 6 && cove.All(c => c.activeSelf) && messages.Contains(UIStrings.CoveFull), "cove full: " + game.Mini.Planted);
        yield return View("cove_after", shore, cove[2].transform.position + Vector3.up);
        Check(ui.money == 100, "no mini game pays Credits");

        Note("views of the island");
        foreach (var (id, name) in new[] { ("TerminalShop", "shop"), ("TerminalSell", "sell"), ("TerminalUpgrade", "upgrade"), ("TerminalMap", "map") })
        {
            var at = Point((PointId)Enum.Parse(typeof(PointId), id));
            var side = Vector3.Cross(Vector3.up, at.forward);
            yield return View("house_" + name, at.position - at.forward * 4 + side * 1.5f, at.position + at.forward * 2 + Vector3.up * 1.4f + side);
        }
        var campfire = game.World.GetComponentsInChildren<Light>(true).First(l => l.name == "campfire_light").transform.position;
        yield return View("camp", campfire + new Vector3(2.5f, -0.7f, 6), campfire);

        yield return Pause("Quit to Menu");
        yield return Menu("after the mini games");
        Check(game.Mini.Planted == 0 && game.Mini.Harvest == 0 && !game.Mini.Busy, "mini games reset with the world");
    }
}
