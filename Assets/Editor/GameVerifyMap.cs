using System.Collections;
using System.Linq;
using System.Reflection;
using DeepSeaDive.Game;
using DeepSeaDive.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

// The sea chart (GDD 18.1) and the helm's map (GDD 17.6): the hands and held item leave the chart, M at the helm opens the map
// while steering goes on, E closes it, M on foot still raises the arm radar, every key word fits, and the markers sit where the
// world puts them.
// Headless: -executeMethod GameVerify.RunMap -gameOut <folder>
public static partial class GameVerify
{
    public static void RunMap()
    {
        SessionState.SetBool(Flag + ".map", true);
        Run();
    }

    static IEnumerator MapChecks()
    {
        yield return Setup();
        yield return Button("Tutorial");
        yield return Pause("Skip Tutorial");
        yield return Story(null);
        yield return Rowan("after Skip Tutorial");
        foreach (var c in ui.View<MapView>().cards) c.unlocked = true;
        ui.SetDay(1, 1);
        game.ForceFragment();
        yield return Sail(0);

        // The ferry board on deck: the chart is up, the hands and the HUD step aside, and the ferry marker alone stands for the ship.
        yield return HeadHome();
        yield return Wait(60);      // the board pauses game time, so frames, not seconds
        Check(game.Chart.Shown && !HandsUp() && HudCovered(), "the ferry board shows the chart, the hands are down and the HUD steps aside");
        Check(!MarkerNamed("You") && ChartText().Any(t => t == UIStrings.MapAboard), "on the ferry: no 'You' marker, and 'You are on the ferry' under the title");
        WordsFit("ferry board");
        MarkersMatchWorld("ferry board");
        yield return Shot("map_board");
        yield return Press(Key.Escape);
        yield return Seconds(1);
        Check(!game.Chart.Shown && HandsUp() && !HudCovered(), "after Esc the chart goes, and the hands and HUD are back");
        yield return TrashChecks();

        // A signal: the chart shows it with its distance, and its key row.
        typeof(GameDirector).GetField("signalShown", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(game, true);
        yield return HeadHome();
        yield return Wait(60);
        var texts = ChartText();
        Check(game.ChartSignal.HasValue && texts.Contains(UIStrings.LegendSignal) && MarkerNamed("Signal"), "the signal shows on the chart and in the key");
        Check(texts.Any(t => t.EndsWith(" m") && t != UIStrings.MapScale), "the signal and the containers carry their distance in metres");
        WordsFit("ferry board with signal");
        KeysInPanel("ferry board with signal", 5);     // ferry, closed, opened, trash and signal (You is off aboard)
        yield return Shot("map_signal");
        yield return Press(Key.Escape);
        yield return Seconds(1);

        // The helm: M opens the sea chart over the steering view, the hands stay down and the arm radar stays down.
        yield return Stand(PointId.Helm);
        yield return Press(Key.E);
        Check(game.Steering && !game.MapOpen && !game.Chart.Shown, "E at the helm takes the wheel, with no map yet");
        yield return Press(Key.M);
        yield return Seconds(1);
        Check(game.MapOpen && game.Chart.Shown && !ui.Hud.RadarOpen, "M at the helm opens the sea chart, and the arm radar stays down");
        Check(HudCovered() && !HandsUp(), "the map covers the HUD and the hands are down");
        WordsFit("helm");
        yield return Shot("map_steer");
        yield return Shot("map_trash_steer");

        // Steering goes on under the map: the ferry moves and its marker moves with it.
        var ship = game.World.ferry;
        var start = ship.position;
        var mark = MarkerNamed("Ferry");
        var before = mark.anchoredPosition;
        Hold(Key.W);
        yield return Seconds(2);
        Hold();
        yield return Seconds(1);
        Check(Vector3.Distance(ship.position, start) > 3 && game.MapOpen, "W steers the ferry while the map is open");
        Check((mark.anchoredPosition - before).magnitude > 5, "the ferry marker moves with the ferry");
        MarkersMatchWorld("helm");

        yield return Press(Key.M);
        Check(!game.MapOpen && !game.Chart.Shown && game.Steering && !HudCovered(), "M closes the map and the helm goes on");
        yield return Press(Key.M);
        Check(game.MapOpen && game.Chart.Shown, "M opens the map again");
        yield return Press(Key.E);
        Check(!game.Steering && !game.MapOpen && !game.Chart.Shown, "E leaves the helm and closes the map");

        // On deck, M raises the arm radar as before, and the signal is named under the dial.
        yield return Press(Key.M);
        yield return Seconds(1);
        Check(ui.Hud.RadarOpen && !game.MapOpen && !game.Chart.Shown, "on deck M raises the arm radar, not the map");
        Check(ui.Hud.radar.signalKey && ui.Hud.radar.signalKey.activeSelf, "the arm radar names the signal while it is on the dial");
        yield return Shot("radar_legend");
        yield return Press(Key.M);
        Check(!ui.Hud.RadarOpen, "M lowers the arm radar");

        // In a dive: the arm radar shows the trash still in the sea, and each piece wears its halo (teal trash, gold loot).
        yield return DiveByWalking();
        yield return Press(Key.M);
        yield return Seconds(1);
        int dots = ui.Hud.radar.ActiveJunk;
        Check(ui.Hud.RadarOpen && dots > 0 && dots <= RadarView.JunkDots, $"diving, the arm radar shows {dots} trash dots");
        Check(game.LooseTrash().All(i => i.Halo && i.Halo.color == WorldItem.TrashGlow) && game.Containers.Where(b => b && !b.Opened).All(b => b.Halo && b.Halo.color == WorldItem.LootGlow),
            "trash has the teal halo and the containers the gold one");
        yield return Shot("dive_trash_radar");
        yield return Press(Key.M);
        yield return HeadHome();

        // The sea clear of trash: no dots and no key row for it. It removes every piece, so it is the last trash check.
        yield return HeadHome();
        foreach (var piece in game.LooseTrash().ToList()) UnityEngine.Object.Destroy(piece.gameObject);
        yield return Wait(3);
        yield return HeadHome();
        yield return Wait(60);
        Check(Dots().Length == 0 && !ChartText().Any(t => t.StartsWith(UIStrings.LegendTrash)), "with the sea clear there are no dots and no Loose trash row");
        yield return Press(Key.Escape);
        yield return Seconds(1);

        // Swimming: M still raises the arm radar, never the map.
        yield return DiveByWalking();
        yield return Press(Key.M);
        yield return Seconds(1);
        Check(game.player.Swimming && ui.Hud.RadarOpen && !game.MapOpen && !game.Chart.Shown, "swimming, M raises the arm radar and not the map");
        yield return Press(Key.M);

        yield return Pause("Quit to Menu");
        yield return Menu("after the map checks");
    }

    static bool HandsUp()
    {
        var animator = typeof(PlayerHands).GetField("animator", BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public)
            .GetValue(game.hands) as Animator;
        return animator && animator.gameObject.activeSelf;
    }

    static bool HudCovered()
    {
        var group = ui.Hud.GetComponent<CanvasGroup>();
        return group && group.alpha == 0;
    }

    static string[] ChartText() => game.Chart.GetComponentsInChildren<TMP_Text>(false).Where(t => t.text.Length > 0).Select(t => t.text).ToArray();

    static RectTransform MarkerNamed(string name) =>
        game.Chart.GetComponentsInChildren<RectTransform>(false).FirstOrDefault(t => t.name == name && t.gameObject.activeSelf);

    // Every shown word fits in its own box (the preferred size of the text at its box width is no larger than the box).
    static void WordsFit(string when)
    {
        var bad = game.Chart.GetComponentsInChildren<TMP_Text>(false)
            .Where(t => t.text.Length > 0 && t.isActiveAndEnabled)
            .Where(t =>
            {
                var r = t.rectTransform.rect;
                var p = t.GetPreferredValues(t.text, r.width, 0);
                return p.x > r.width + 1 || p.y > r.height + 1;
            })
            .Select(t => t.text).ToArray();
        Check(bad.Length == 0, "no words overflow their box at the " + when + (bad.Length > 0 ? ": " + string.Join(" | ", bad) : ""));
        var key = ChartText();
        bool aboard = game.Steering || game.OnDeck;
        Check(key.Contains(UIStrings.LegendFerry) && key.Contains(UIStrings.LegendYou) != aboard,
            "the key names the ferry, and You only when Rowan is in the water, at the " + when);
    }

    // Each marker sits where its thing is in the world, within 1 % of the chart's width.
    static void MarkersMatchWorld(string when)
    {
        var picture = game.Chart.GetComponentsInChildren<RectTransform>(false).First(t => t.name == "Chart");
        var centre = game.World.transform.position;
        float half = game.Mood.chartHalf, size = picture.rect.width;
        Vector2 Pixel(Vector3 p) => new Vector2((p.x - centre.x) / (2 * half), (p.z - centre.z) / (2 * half)) * size;
        var ferryMark = MarkerNamed("Ferry");
        float error = Vector2.Distance(ferryMark.anchoredPosition, Pixel(game.World.ferry.position)) / size;
        Note($"ferry marker error at the {when}: {error * 100:F2} % of the chart");
        Check(error < 0.01f, "the ferry marker is where the ferry is (" + when + ")");
        var pins = game.Chart.GetComponentsInChildren<RectTransform>(false).Where(t => t.name == "Container" && t.gameObject.activeSelf).ToArray();
        var boxes = game.Containers.Where(b => b).ToArray();
        float worst = 0;
        for (int i = 0; i < pins.Length && i < boxes.Length; i++)
            worst = Mathf.Max(worst, Vector2.Distance(pins[i].anchoredPosition, Pixel(boxes[i].transform.position)) / size);
        Check(pins.Length == boxes.Length && worst < 0.01f, $"every container marker is where its container is ({pins.Length} shown, worst {worst * 100:F2} %)");

        // One dot per loose piece, each where its piece is.
        var dots = Dots();
        var lost = game.LooseTrash().ToList();
        float worstDot = 0;
        foreach (var piece in lost)
        {
            var p = Pixel(piece.transform.position);
            worstDot = Mathf.Max(worstDot, dots.Length == 0 ? 1f : dots.Min(d => Vector2.Distance(d.anchoredPosition, p)) / size);
        }
        Check(dots.Length == lost.Count && worstDot < 0.01f, $"one dot per loose piece, each where its piece is at the {when} ({dots.Length} dots, {lost.Count} pieces, worst {worstDot * 100:F2} %)");
    }

    static readonly string[] MarkerNames = { "Ferry", "You", "Signal", "Heart", "Container" };

    static RectTransform[] Dots() => game.Chart.GetComponentsInChildren<RectTransform>(false).Where(t => t.name == "Trash" && t.gameObject.activeSelf).ToArray();

    static int InContainers() => game.Containers.Where(b => b && !b.Opened).Sum(b => b.contents.Count);

    // The dots sit under the ferry, the containers, the signal and the Heart: they are the first of the picture's children that are markers.
    static bool DotsBelowMarkers()
    {
        var dotRoot = game.Chart.GetComponentsInChildren<RectTransform>(false).First(t => t.name == "Dots");
        var markers = dotRoot.parent.Cast<Transform>().Where(t => t.gameObject.activeSelf && MarkerNames.Contains(t.name)).ToList();
        return markers.Count > 0 && markers.All(t => dotRoot.GetSiblingIndex() < t.GetSiblingIndex());
    }

    // Every key row shown lies inside the panel's back plate (the ferry board is the narrow layout).
    static void KeysInPanel(string when, int rows)
    {
        var all = game.Chart.GetComponentsInChildren<RectTransform>(false);
        var corners = new Vector3[4];
        all.First(t => t.name == "Back").GetWorldCorners(corners);
        float left = corners[0].x, bottom = corners[0].y, right = corners[2].x, top = corners[2].y;
        var shown = all.Where(t => t.name.StartsWith("Key") && t.gameObject.activeSelf).ToArray();
        var outside = shown.Where(r =>
        {
            var c = new Vector3[4];
            r.GetWorldCorners(c);
            return c.Any(p => p.x < left || p.x > right || p.y < bottom || p.y > top);
        }).Select(r => r.name).ToArray();
        Check(shown.Length == rows && outside.Length == 0,
            $"the {shown.Length} key rows fit in the panel at the {when}" + (outside.Length > 0 ? ": outside " + string.Join(", ", outside) : ""));
    }

    // Loose trash on the sea chart (GDD 18.1): one dot per piece in the sea, counted in the key and in Head Back. A dot goes when
    // its piece is picked up and comes when a piece spills from an opened container. Containers open with the board closed,
    // since the board pauses game time and the pieces pop out in game time.
    static IEnumerator TrashChecks()
    {
        yield return HeadHome();
        yield return Wait(60);
        var lost = game.LooseTrash().ToList();
        Check(lost.Count > 0 && Dots().Length == lost.Count, $"one dot per loose piece ({Dots().Length} dots, {lost.Count} pieces)");
        Check(ChartText().Contains(UIStrings.LegendTrash + " (" + lost.Count + ")"), "the key says Loose trash with the count");
        Check(Dots().Length + InContainers() == InSea(), $"dots and the unopened containers' pieces make the Head Back count ({Dots().Length} + {InContainers()} = {InSea()})");
        Check(DotsBelowMarkers(), "the trash dots draw under the ferry, the containers, the signal and the Heart");
        WordsFit("ferry board with trash");
        yield return Shot("map_trash_board");
        yield return Press(Key.Escape);
        yield return Seconds(1);

        // A picked-up piece leaves the chart at once: the board opened again shows one dot fewer.
        Check(game.inventory.PickUp(Junk()), "a loose piece goes into the bag");
        yield return HeadHome();
        yield return Wait(60);
        Check(Dots().Length == lost.Count - 1 && ChartText().Contains(UIStrings.LegendTrash + " (" + (lost.Count - 1) + ")"),
            $"the picked-up piece leaves the chart: {Dots().Length} dots and the key says {lost.Count - 1}");
        yield return Press(Key.Escape);
        yield return Seconds(1);

        // An opened container spills its pieces: one dot for each, and the key counts one more opened container.
        var box = game.Containers.First(b => b && !b.Opened && b.contents.Count > 0);
        int spill = box.contents.Count, dotsBefore = Dots().Length, openedBefore = game.Containers.Count(b => b && b.Opened);
        box.Work(10);       // held E for its full time: the lid opens
        var known = game.World.GetComponentsInChildren<WorldItem>();
        game.OpenContainer(box);
        box.Pop(game.World.GetComponentsInChildren<WorldItem>().Except(known).ToList());     // the same steps as Interaction
        yield return Seconds(2 + spill * LootBox.PopStagger + LootBox.PopSeconds);
        yield return HeadHome();
        yield return Wait(60);
        Check(Dots().Length == dotsBefore + spill, $"the {spill} pieces from the opened container show as dots ({dotsBefore} before, {Dots().Length} now)");
        Check(ChartText().Contains(UIStrings.LegendOpened + " (" + (openedBefore + 1) + ")"), "the container shows as opened in the key");
        Check(Dots().Length + InContainers() == InSea(), "the Head Back count still matches the dots after the spill");
        MarkersMatchWorld("ferry board after the spill");
        int dotLayer = Dots()[0].parent.GetSiblingIndex();
        Check(game.Chart.GetComponentsInChildren<RectTransform>(false).Where(t => t.name == "Container")
            .All(t => t.GetSiblingIndex() < dotLayer == (t.Find("Opened") && t.Find("Opened").gameObject.activeSelf)),
            "opened containers draw under the dots, closed ones over them");
        yield return Shot("map_trash_spill");
        yield return Press(Key.Escape);
        yield return Seconds(1);
    }
}
