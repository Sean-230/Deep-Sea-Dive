using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DeepSeaDive.Game;
using DeepSeaDive.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

// The ferry as Rowan (GDD 18.1): the diver stands on deck while the ferry sails off, the chart matches the world and the
// ferry, the helm steers the ferry the way the keys say, and walking out through the rail gap is the dive.
// Headless: -executeMethod GameVerify.RunFerry -gameOut <folder>
public static partial class GameVerify
{
    public static void RunFerry()
    {
        SessionState.SetBool(Flag + ".ferry", true);
        Run();
    }

    static IEnumerator FerryChecks()
    {
        yield return Setup();
        yield return Button("Tutorial");
        yield return Pause("Skip Tutorial");
        yield return Story(null);
        yield return Rowan("after Skip Tutorial");
        foreach (var c in ui.View<MapView>().cards) c.unlocked = true;
        ui.SetDay(1, 1);

        yield return DepartShot(0);
        yield return StorageChecks();
        yield return ChartChecks();
        yield return HelmChecks();
        yield return DiveByWalking();
        yield return Pause("Quit to Menu");
        yield return Menu("after the ferry checks");
    }

    // Sails off from the island with the diver standing on deck; the diver is in the shot and gone when the ferry arrives.
    static IEnumerator DepartShot(int map)
    {
        yield return Stand(PointId.TerminalMap);
        yield return Press(Key.E);
        ui.View<MapView>().cards[map].go.onClick.Invoke();
        yield return Wait(3);
        var board = Point(PointId.BoardFerry);
        game.player.Place(board.position + Vector3.up * 0.05f, board.eulerAngles.y);
        yield return Wait(4);
        yield return Press(Key.E);
        yield return Until(() => game.ShotDiver != null, "the diver stands on deck when the ferry sails off", 10);
        yield return Seconds(2);

        var diver = game.ShotDiver;
        var cam = game.view;
        if (diver)
        {
            var parts = diver.GetComponentsInChildren<Renderer>();
            var b = parts[0].bounds;
            foreach (var r in parts) b.Encapsulate(r.bounds);
            var mid = cam.WorldToViewportPoint(b.center);
            var top = cam.WorldToViewportPoint(new Vector3(b.center.x, b.max.y, b.center.z));
            var foot = cam.WorldToViewportPoint(new Vector3(b.center.x, b.min.y, b.center.z));
            float share = Mathf.Abs(top.y - foot.y);
            Note($"diver on deck: centre at viewport ({mid.x:F2}, {mid.y:F2}), {share * 100:F1} % of the screen height, in front of the camera {mid.z > 0}");
            Check(diver.activeInHierarchy && mid.z > 0 && mid.x > 0 && mid.x < 1 && mid.y > 0 && mid.y < 1,
                "the diver stands on deck inside the sail-off shot");
            Check(share >= 0.04f, $"the diver is big enough to see in the shot ({share * 100:F1} % of the screen height)");
        }
        else Check(false, "the diver stands on deck when the ferry sails off");
        yield return Shot("depart_diver");
        yield return Until(() => game.Diving && !game.Revealing, "arrived at map " + map, game.data.travelSeconds + GameDirector.RevealSeconds + 5);
        yield return Seconds(1);
        Check(game.ShotDiver == null && !PenyelamInScene(), "the diver is gone after the ferry arrives");
    }

    // Tab at the cargo area opens SHIP STORAGE; a click moves a piece of trash from the cargo to the bag and back; Esc closes it.
    static IEnumerator StorageChecks()
    {
        yield return Stand(PointId.CargoArea);
        var inv = game.inventory;
        var item = WorldItem.Make(game.data.Item("junk_botol_plastik"), game.World.transform, Point(PointId.CargoArea).position);
        inv.Stow(item, false);
        int cargo = inv.CargoJunk, bag = inv.bag.Count;
        yield return Press(Key.Tab);
        Check(ui.Current == UIScreenId.Storage && Cursor.lockState == CursorLockMode.None && Time.timeScale == 0, "Tab at the cargo area opens the ship storage, the cursor is free and time stops");
        // The overlay UI is left out of camera pictures, so the storage canvas draws through the diver's camera for this one shot.
        var canvas = ui.GetComponent<Canvas>();
        var overlay = canvas.renderMode;
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = game.view;
        yield return Shot("storage_open");
        canvas.renderMode = overlay;
        Check(game.Ship.TakeOut(item) && inv.bag.Contains(item) && inv.CargoJunk == cargo - 1 && inv.bag.Count == bag + 1,
            "a click moves the trash from the cargo to the bag");
        game.Ship.StoreAway(item);
        Check(inv.cargo.Contains(item) && !inv.bag.Contains(item) && inv.CargoJunk == cargo && inv.bag.Count == bag,
            "a click moves the trash back into the cargo");
        yield return Press(Key.Escape);
        Check(ui.Current == UIScreenId.Hud && Cursor.lockState == CursorLockMode.Locked, "Esc closes the ship storage and the cursor is locked again (screen " + ui.Current + ", cursor " + Cursor.lockState + ")");
        inv.cargo.Remove(item);
        inv.Consume(item);
    }

    static bool PenyelamInScene() =>
        UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Any(t => t.name.StartsWith("player_penyelam"));

    static float Luminance(Color c) => c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;

    // The chart as written to disk: the imported asset is not readable, a copy loaded from the same PNG is.
    static Texture2D ChartPixels(MapMood mood)
    {
        var file = Path.GetFullPath(Path.Combine(Application.dataPath, "..", AssetDatabase.GetAssetPath(mood.chart)));
        var image = new Texture2D(2, 2, TextureFormat.RGB24, false);
        image.LoadImage(File.ReadAllBytes(file));
        return image;
    }

    // Brightest pixel in a small window around a chart pixel: where the chart has its tall rocks.
    static float Brightest(Texture2D image, float u, float v)
    {
        float best = 0;
        for (int y = -4; y <= 4; y++)
            for (int x = -4; x <= 4; x++)
            {
                int px = Mathf.Clamp(Mathf.RoundToInt(u) + x, 0, image.width - 1), py = Mathf.Clamp(Mathf.RoundToInt(v) + y, 0, image.height - 1);
                best = Mathf.Max(best, Luminance(image.GetPixel(px, py)));
            }
        return best;
    }

    static IEnumerator ChartChecks()
    {
        yield return HeadHome();
        yield return Seconds(1);
        var world = game.World;
        var centre = world.transform.position;
        float half = game.Mood.chartHalf, size = 512;
        Vector2 Pixel(Vector3 p) => new Vector2(((p.x - centre.x) / (2 * half) + 0.5f) * size, ((p.z - centre.z) / (2 * half) + 0.5f) * size);

        // Tall rocks of the map (not the ferry) as landmarks: where the world puts them, the chart must be bright there.
        var rocks = world.GetComponentsInChildren<Renderer>()
            .Where(r => !r.transform.IsChildOf(world.ferry) && r.GetComponent<MeshCollider>() && r.bounds.size.y > 1.5f && Mathf.Abs(r.bounds.center.x - centre.x) < half - 6 && Mathf.Abs(r.bounds.center.z - centre.z) < half - 6 && Mathf.Max(r.bounds.size.x, r.bounds.size.z) < 25)
            .OrderByDescending(r => r.bounds.size.y).ToList();
        var marks = new List<Renderer>();
        foreach (var r in rocks)
            if (marks.Count < 3 && marks.All(m => Flat(m.bounds.center, r.bounds.center) > 12)) marks.Add(r);
        var pixels = ChartPixels(game.Mood);
        int identityWins = 0;
        foreach (var r in marks)
        {
            var c = r.bounds.center;
            var p = Pixel(c);
            float id = Brightest(pixels, p.x, p.y), mirrorX = Brightest(pixels, size - p.x, p.y);
            float mirrorY = Brightest(pixels, p.x, size - p.y), both = Brightest(pixels, size - p.x, size - p.y);
            bool wins = id >= mirrorX && id >= mirrorY && id >= both;
            identityWins += wins ? 1 : 0;
            Note($"rock {r.name} at ({c.x:F1}, {c.z:F1}) m, chart pixel ({p.x:F0}, {p.y:F0}): brightness as placed {id:F2}, "
                + $"mirrored in x {mirrorX:F2}, in y {mirrorY:F2}, both {both:F2}");
        }
        Check(marks.Count >= 2 && identityWins == marks.Count, $"the chart has its tall rocks where the world puts them ({identityWins} of {marks.Count})");

        // The ferry marker: its bow points where the ferry's bow points, and the chart's bow turns with the wheel.
        var bowMarker = game.Chart.GetComponentsInChildren<RectTransform>(true).First(t => t.name == "Bow");
        var ferryMarker = game.Chart.GetComponentsInChildren<RectTransform>(true).First(t => t.name == "Ferry");
        float ChartBow()
        {
            game.Chart.Show(game.Mood, centre, world.ferry, game.player.transform.position, game.Containers);
            var a = bowMarker.position - ferryMarker.position;
            return Mathf.Atan2(a.x, a.y) * Mathf.Rad2Deg;      // degrees clockwise from the chart's up, the same as the ferry's yaw
        }
        float bowAngle = ChartBow(), ship = world.ferry.eulerAngles.y;
        Note($"ferry yaw {ship:F1} deg, chart bow marker at {bowAngle:F1} deg");
        Check(Mathf.Abs(Mathf.DeltaAngle(bowAngle, ship)) < 2, "the chart's bow marker points where the ferry's bow points");
        yield return Shot("chart_before_turn");
        yield return Press(Key.Escape);
        yield return Seconds(1);

        // The hull: its bow is the narrow end. The bow is +Z in the ferry's own coordinates (the helm and cabin are at +Z).
        var hull = world.ferry.GetComponentsInChildren<MeshFilter>().Where(m => m.sharedMesh)
            .OrderByDescending(m => m.sharedMesh.bounds.size.z).First();
        var local = hull.sharedMesh.vertices.Select(v => world.ferry.InverseTransformPoint(hull.transform.TransformPoint(v))).ToList();
        float z0 = local.Min(v => v.z), z1 = local.Max(v => v.z);
        var widths = new float[8];
        for (int i = 0; i < 8; i++)
        {
            float a = z0 + (z1 - z0) * i / 8f, b = z0 + (z1 - z0) * (i + 1) / 8f;
            var slice = local.Where(v => v.z >= a && v.z <= b).ToList();
            widths[i] = slice.Count > 0 ? slice.Max(v => v.x) - slice.Min(v => v.x) : 0;
        }
        Note($"hull {hull.name} from z {z0:F1} to {z1:F1} m, width by eighth from -Z to +Z: {string.Join(" ", widths.Select(w => w.ToString("F1")))}");
        float narrowAtPlus = widths.Skip(6).Average(), narrowAtMinus = widths.Take(2).Average();
        Check(narrowAtPlus < narrowAtMinus, $"the hull is narrower at +Z (the chart's bow) than at -Z ({narrowAtPlus:F1} m against {narrowAtMinus:F1} m)");
    }

    static IEnumerator HelmChecks()
    {
        var ship = game.World.ferry;
        yield return Stand(PointId.Helm);
        yield return Press(Key.E);
        Check(game.Steering, "E at the helm takes the wheel");
        if (!game.Steering) yield break;

        // W: the ferry goes bow-first, along its own forward.
        var start = ship.position;
        var forward = ship.forward;
        Hold(Key.W);
        yield return Seconds(3);
        Hold();
        var moved = ship.position - start;
        Note($"W for 3 s: moved {moved.magnitude:F1} m, {Vector3.Dot(moved, forward) / Mathf.Max(moved.magnitude, 0.01f):F2} along the bow");
        Check(Vector3.Dot(moved, forward) > 3, "W moves the ferry forward");

        // D: the bow turns to the right (clockwise seen from above, the ferry's yaw grows), and the chart's bow turns with it.
        float yaw0 = ship.eulerAngles.y;
        Hold(Key.W, Key.D);
        yield return Seconds(2);
        Hold(Key.W);
        yield return Seconds(0.2f);
        Hold();
        float turned = Mathf.DeltaAngle(yaw0, ship.eulerAngles.y);
        Note($"W and D for 2 s: the ferry turned {turned:F1} deg (positive is to the right)");
        Check(turned > 3, "D at speed turns the bow to the right");
        yield return Press(Key.E);     // leave the wheel, then look at the chart
        Check(!game.Steering, "E leaves the helm");
        yield return HeadHome();
        yield return Seconds(1);
        yield return Shot("chart_after_turn");
        yield return Press(Key.Escape);
        yield return Seconds(1);
    }

    // Walking out through the rail gap, from 1.5 m inside it facing out, drops the diver into the water: no jump in place, no prompt.
    static IEnumerator DiveByWalking()
    {
        var gap = Point(PointId.DivePoint);
        game.player.Place(gap.position - gap.forward * 1.5f + Vector3.up * 0.05f, gap.eulerAngles.y);
        yield return Wait(5);
        Check(ui.Hud.prompt.Value == "", "no prompt at the dive point (is '" + ui.Hud.prompt.Value + "')");
        Hold(Key.W);
        float until = Time.time + 4, biggest = 0;
        var last = game.player.transform.position;
        while (!game.player.Swimming && Time.time < until)
        {
            yield return null;
            var now = game.player.transform.position;
            biggest = Mathf.Max(biggest, (now - last).magnitude - 8 * Time.deltaTime);     // a fall from deck stays under 8 m/s
            last = now;
        }
        Check(game.player.Swimming, "walking out through the rail gap puts the diver in the water");
        Check(biggest < 0.1f, $"the diver falls in and is not teleported ({biggest:F2} m too far in one frame)");
        Hold();
        yield return Seconds(1);
    }
}
