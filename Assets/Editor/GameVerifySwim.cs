using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DeepSeaDive.Game;
using DeepSeaDive.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

// The swimming feel (GDD 17.1): momentum, the arm stroke, buoyancy, walls, the net and the camera, as Rowan in open water.
// Headless: -executeMethod GameVerify.RunSwim -gameOut <folder>
public static partial class GameVerify
{
    public static void RunSwim()
    {
        SessionState.SetBool(Flag + ".swim", true);
        Run();
    }

    struct SwimFrame
    {
        public float t, fov, roll, bob;
        public Vector3 p;
        public bool held;
    }

    static readonly List<SwimFrame> track = new List<SwimFrame>();

    // Holds the 'first' keys until 'release' seconds, then the 'then' keys (none if null), and records every frame until 'seconds' are over.
    static IEnumerator SwimTrack(float seconds, float release, Key[] first, Key[] then = null)
    {
        track.Clear();
        Hold(first);
        float start = Time.time;
        bool changed = false;
        while (Time.time - start < seconds)
        {
            if (!changed && Time.time - start >= release) { changed = true; Hold(then ?? new Key[0]); }
            track.Add(new SwimFrame { t = Time.time, p = game.player.transform.position, fov = game.view.fieldOfView,
                roll = game.player.Roll, bob = game.player.SwimSway.y, held = game.player.Held });
            yield return null;
        }
        Hold();
    }

    static float SwimT0 => track[0].t;

    // Horizontal speed over the frame that ends 'after' seconds into the track.
    static float SpeedAfter(float after)
    {
        for (int i = 1; i < track.Count; i++)
            if (track[i].t >= SwimT0 + after) return Flat(track[i].p, track[i - 1].p) / Mathf.Max(track[i].t - track[i - 1].t, 1e-4f);
        return 0;
    }

    // The biggest stroke bob (camera dip) recorded in the track from 'from' seconds on.
    static float PeakBob(float from)
    {
        float peak = 0;
        foreach (var f in track) if (f.t >= SwimT0 + from) peak = Mathf.Max(peak, Mathf.Abs(f.bob));
        return peak;
    }

    static SwimFrame FrameAfter(float after)
    {
        foreach (var f in track) if (f.t >= SwimT0 + after) return f;
        return track[track.Count - 1];
    }

    // Horizontal distance covered by the frames that end within 'from'..'to' seconds into the track.
    static float Covered(float from, float to)
    {
        float sum = 0;
        for (int i = 1; i < track.Count; i++)
            if (track[i].t > SwimT0 + from && track[i].t <= SwimT0 + to) sum += Flat(track[i].p, track[i - 1].p);
        return sum;
    }

    // Seconds after 'from' until the speed first drops below 'limit'.
    static float StopTime(float from, float limit)
    {
        for (int i = 1; i < track.Count; i++)
        {
            if (track[i].t < SwimT0 + from) continue;
            float v = Flat(track[i].p, track[i - 1].p) / Mathf.Max(track[i].t - track[i - 1].t, 1e-4f);
            if (v < limit) return track[i].t - (SwimT0 + from);
        }
        return float.PositiveInfinity;
    }

    static IEnumerator SwimPlace(Vector3 feet, float yaw)
    {
        game.player.Place(feet, yaw);
        yield return Wait(5);
    }

    static IEnumerator SwimChecks()
    {
        yield return Setup();
        yield return Button("Tutorial");
        yield return Pause("Skip Tutorial");
        yield return Story(null);
        yield return Rowan("after Skip Tutorial");
        foreach (var c in ui.View<MapView>().cards) c.unlocked = true;
        ui.SetDay(1, 1);
        keepAlive = true;           // a creature must not end the run; the diver's oxygen is kept full below
        yield return Sail(0);
        yield return SwimOpen();
        yield return SwimMomentum();
        yield return SwimBuoyancy();
        yield return SwimWalls();
        yield return SwimCamera();
        yield return SwimDeck();
        yield return SwimNet();
        keepAlive = false;
        yield return Pause("Quit to Menu");
        yield return Menu("after the swim checks");
    }

    static Vector3 swOpen;        // the feet of the diver in open water, inside the safe zone
    static float swYaw, swTop, swSurface, swFov0;

    static IEnumerator SwimOpen()
    {
        swSurface = game.World.waterY;
        swTop = game.data.swimSpeed * game.inventory.SpeedFactor * (game.fins ? game.data.finFactor : 1);
        var chest = new Vector3(game.SafeCenter.x, swSurface - 3.5f, game.SafeCenter.z);
        Check(Spot(chest, 16, out swOpen, out swYaw), "a clear 16 m heading in open water, inside the safe zone");
        Check(Mathf.Abs(swTop - 3) < 0.001f, $"top swim speed is 3 m/s with no fins or load ({swTop:F2})");
        swFov0 = game.view.fieldOfView;
        Note($"base field of view {swFov0:F1}");
        game.vitals.oxygen = 1;
        yield return SwimPlace(swOpen, swYaw);
    }

    // GDD 17.1: speeding up, gliding, reversing, and the average over five seconds of W.
    static IEnumerator SwimMomentum()
    {
        Note("momentum");
        yield return SwimPlace(swOpen, swYaw);
        yield return SwimTrack(1.6f, 99, new[] { Key.W });
        float s01 = SpeedAfter(0.1f), s10 = SpeedAfter(1.0f);
        Check(s01 < 0.6f * swTop, $"W from rest: {s01:F2} m/s after 0.1 s (under 60% of {swTop:F0})");
        Check(s10 >= 0.88f * swTop && s10 <= 1.12f * swTop, $"W from rest: {s10:F2} m/s after 1 s (88..112%)");

        yield return SwimPlace(swOpen, swYaw);
        yield return SwimTrack(4.5f, 2.0f, new[] { Key.W });
        float s3 = SpeedAfter(2.0f + 0.3f), s2 = SpeedAfter(2.0f + 2.0f);
        Check(s3 > 0.25f * swTop, $"released: {s3:F2} m/s still 0.3 s after (over 25%)");
        Check(s2 < 0.12f * swTop, $"released: {s2:F2} m/s 2 s after (under 12%)");

        // Reversing: W for 1.5 s, then S. Compared with gliding from the same speed to the same 0.3 m/s.
        yield return SwimPlace(swOpen, swYaw);
        yield return SwimTrack(4.0f, 1.5f, new[] { Key.W }, new[] { Key.S });
        float reverse = StopTime(1.5f, 0.3f);
        yield return SwimPlace(swOpen, swYaw);
        yield return SwimTrack(4.0f, 1.5f, new[] { Key.W });
        float glide = StopTime(1.5f, 0.3f);
        Note($"time to 0.3 m/s: reversing {reverse:F2} s, gliding {glide:F2} s");
        Check(reverse < glide, $"reversing stops sooner than gliding ({reverse:F2} s against {glide:F2} s)");

        yield return SwimPlace(swOpen, swYaw);
        yield return SwimTrack(5.2f, 99, new[] { Key.W });
        float average = Covered(0, 5) / 5;
        Check(average >= 2.85f && average <= 3.15f, $"average over 5 s of W: {average:F3} m/s (2.85..3.15)");
    }

    // GDD 17.1: the diver keeps its depth at rest, bobs near the surface, and never rises above the limit.
    static IEnumerator SwimBuoyancy()
    {
        Note("buoyancy");
        var limit = swSurface - 1.35f;
        // Under the ferry (the safe zone's centre) the hull overhead stops the drift, so the spot must have nothing above it.
        var overhead = Physics.Raycast(new Vector3(swOpen.x, limit - 0.4f, swOpen.z), Vector3.up, out var roof, 4, Solid, QueryTriggerInteraction.Ignore);
        Note("overhead at the safe zone's centre: " + (overhead ? roof.collider.name : "nothing"));
        var at = swOpen;
        bool clear = false;
        for (int r = 8; r <= 14 && !clear; r += 2)
            for (int i = 0; i < 8 && !clear; i++)
            {
                var c = swOpen + Quaternion.Euler(0, i * 45, 0) * Vector3.forward * r;
                clear = !Physics.Raycast(new Vector3(c.x, limit - 0.4f, c.z), Vector3.up, 4, Solid, QueryTriggerInteraction.Ignore);
                if (clear) at = c;
            }
        Check(clear, "a spot in the safe zone with nothing overhead to stop the drift");
        yield return SwimPlace(new Vector3(at.x, limit - 2, at.z), swYaw);
        yield return SwimTrack(4f, 99, new Key[0]);
        float rise = track.Max(f => f.p.y) - track.Min(f => f.p.y);
        Check(rise < 0.02f, $"2 m down with no keys the depth holds (moved {rise:F3} m in 4 s)");
        yield return SwimPlace(new Vector3(at.x, limit - 0.1f, at.z), swYaw);
        yield return SwimTrack(6f, 99, new Key[0]);
        float highest = track.Max(f => f.p.y), lowest = track.Min(f => f.p.y);
        Check(highest <= limit + 0.001f, $"at the surface with no keys the feet stay under the limit (highest {highest - limit:F3} m above it)");
        Note($"at the surface: feet between {lowest - limit:F3} and {highest - limit:F3} m from the limit");
        Check(highest - lowest > 0.02f, "at the surface the body bobs with no keys");
    }

    // Swimming into a wall and then letting go: the diver must not keep pushing.
    static IEnumerator SwimWalls()
    {
        Note("walls");
        var forward = Quaternion.Euler(0, swYaw, 0) * Vector3.forward;
        var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.name = "swim_test_wall";
        wall.transform.localScale = new Vector3(14, 14, 1);
        wall.transform.SetPositionAndRotation(swOpen + Vector3.up * 1.1f + forward * 4.5f, Quaternion.Euler(0, swYaw, 0));
        yield return Wait(3);
        yield return SwimPlace(swOpen, swYaw);
        yield return SwimTrack(2.5f, 2.0f, new[] { Key.W });
        var hit = FrameAfter(2.0f).p;
        var later = FrameAfter(2.5f).p;
        float pushed = Flat(hit, swOpen), slid = Flat(later, hit);
        UnityEngine.Object.DestroyImmediate(wall);
        Check(pushed > 1 && pushed < 4.1f, $"into the wall: moved {pushed:F2} m towards it in 2 s (wall 4 m ahead)");
        Check(slid <= 0.3f, $"released at the wall: {slid:F2} m more in the next 0.5 s (max 0.3)");
    }

    // First-person camera while swimming: roll into strafes, the stroke bob, and the wider view for Shift.
    static IEnumerator SwimCamera()
    {
        Note("camera");
        yield return SwimPlace(swOpen, swYaw);
        yield return SwimTrack(1.2f, 99, new[] { Key.D });
        float roll = FrameAfter(1.0f).roll;
        Check(roll <= -2 && roll >= -3.05f, $"strafing right leans the view {-roll:F2} degrees (2..3)");

        yield return SwimPlace(swOpen, swYaw);
        yield return SwimTrack(3f, 99, new[] { Key.W });
        float slowBob = PeakBob(0);
        yield return SwimTrack(3f, 2.0f, new[] { Key.W, Key.LeftShift });
        float fastBob = PeakBob(0), run = SpeedAfter(1.5f), wide = FrameAfter(1.5f).fov;
        Check(fastBob > 1.3f * slowBob, $"Shift: the stroke bob is bigger than on a slow swim ({fastBob:F2} against {slowBob:F2})");
        Check(run >= 0.88f * 1.5f * swTop && run <= 1.12f * 1.5f * swTop, $"Shift: {run:F2} m/s (4.5 with the stroke's swing)");
        Check(wide >= swFov0 + 4.9f && wide <= swFov0 + 5.1f, $"Shift: view widens to {wide:F2} (base {swFov0:F1} + 5)");
        yield return Seconds(1);
        Check(Mathf.Abs(game.view.fieldOfView - swFov0) < 0.05f, $"after Shift the view is back at {game.view.fieldOfView:F2} (base {swFov0:F1})");
        // Screenshots mid-swim: the slow stroke, then Shift.
        yield return SwimPlace(swOpen, swYaw);
        Hold(Key.W);
        yield return Seconds(1.5f);
        yield return Shot("swim_slow");
        Hold(Key.W, Key.LeftShift);
        yield return Seconds(1.5f);
        yield return Shot("swim_fast");
        Hold();
        yield return Seconds(1);
    }

    // Back on deck (the ferry's chart table): no roll and the normal view, after swimming.
    static IEnumerator SwimDeck()
    {
        yield return HeadHome();
        yield return Seconds(1);
        Check(!game.player.Swimming && Mathf.Abs(game.player.Roll) < 0.05f && Mathf.Abs(Mathf.DeltaAngle(0, game.view.transform.eulerAngles.z)) < 0.05f,
            $"on deck the roll is back to zero ({game.player.Roll:F3} degrees)");
        Check(Mathf.Abs(game.view.fieldOfView - swFov0) < 0.05f, $"on deck the view is the normal {swFov0:F1} ({game.view.fieldOfView:F2})");
        yield return Button(UIStrings.HeadBack);
        yield return AnswerHeadBack();
        yield return Button("Continue");
        yield return Seconds(1);
    }

    // A ghost net holds the diver whatever it does: the swim stops within 0.2 s of being caught.
    static IEnumerator SwimNet()
    {
        yield return Sail(1);
        var net = HazardOf("jaring");
        Check(net, "Map 2 has a ghost net");
        if (!net) yield break;
        var centre = net.transform.position;
        Vector3 feet = Vector3.zero;
        float yaw = 0;
        bool found = false;
        for (int i = 0; i < 8 && !found; i++)
        {
            yaw = i * 45;
            feet = centre - Quaternion.Euler(0, yaw, 0) * Vector3.forward * 3.5f - Vector3.up * 1.1f;
            found = !Physics.SphereCast(feet + Vector3.up * 1.1f, 0.6f, Quaternion.Euler(0, yaw, 0) * Vector3.forward, out _, 3.5f, Solid, QueryTriggerInteraction.Ignore);
        }
        Check(found, "a clear 3.5 m run-up to the net");
        if (!found) yield break;
        yield return SwimPlace(feet, yaw);
        yield return SwimTrack(3.0f, 99, new[] { Key.W });
        int caught = track.FindIndex(f => f.held);
        Check(caught > 0, "the net catches the diver on the run-up");
        if (caught <= 0) yield break;
        float before = Flat(track[caught].p, track[caught - 1].p) / Mathf.Max(track[caught].t - track[caught - 1].t, 1e-4f);
        float after = SpeedAfter(track[caught].t - SwimT0 + 0.2f);
        Check(before > 1.5f, $"the diver is swimming when the net catches it ({before:F2} m/s)");
        Check(after < 0.05f, $"held by the net: {after:F3} m/s 0.2 s after the catch (stops within 0.2 s)");
        yield return Shot("swim_net");
        yield return Until(() => !game.player.Held, "the net lets go", 4);
    }
}
