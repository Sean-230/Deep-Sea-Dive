using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DeepSeaDive.Game;
using DeepSeaDive.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Step = DeepSeaDive.Game.TutorialSystem.Step;

// How the check gets around: it finds a route past the real colliders, then follows it with the mouse and W, Space, Ctrl.
// Also the reach audits: can every terminal, item and cargo spot be used from places a player can actually get to.
public static partial class GameVerify
{
    const int Solid = ~(1 << 2);        // everything but the player
    const float Clear = 0.42f;          // the player capsule (0.4) and a little air
    static bool keepAlive;

    // ---------------------------------------------------------------- looking

    static float PerCount => Mathf.Lerp(0.02f, 0.3f, PlayerPrefs.GetFloat(SettingsView.Keys[2], SettingsView.Defaults[2]));

    // One mouse movement towards a point; returns how many degrees were still missing.
    static float Steer(Vector3 point)
    {
        var player = game.player;
        var d = point - player.EyePosition;
        float yaw = Mathf.DeltaAngle(player.yaw, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg);
        float pitch = Mathf.Clamp(-Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg, -85, 85) - player.pitch;
        InputSystem.QueueStateEvent(mouse, new MouseState { delta = new Vector2(yaw, -pitch) / PerCount });
        return Mathf.Max(Mathf.Abs(yaw), Mathf.Abs(pitch));
    }

    static IEnumerator Aim(Vector3 point)
    {
        for (int i = 0; i < 10 && game.World && Steer(point) > 0.5f; i++) yield return null;
        yield return Wait(3);
    }

    static bool OnScreen(Vector3 p)
    {
        var v = game.view.WorldToViewportPoint(p);
        return v.z > 0.05f && v.x > 0 && v.x < 1 && v.y > 0 && v.y < 1;
    }

    // ---------------------------------------------------------------- routes

    static bool Stand(Vector3 near, float radius, out Vector3 feet)
    {
        feet = near;
        if (!Physics.Raycast(near + Vector3.up * 0.6f, Vector3.down, out var hit, 1.4f, Solid, QueryTriggerInteraction.Ignore)) return false;
        feet = hit.point;
        return Mathf.Abs(feet.y - near.y) <= 0.36f && !Physics.CheckCapsule(feet + Vector3.up * (0.36f + radius),
            feet + Vector3.up * (1.7f - radius), radius, Solid, QueryTriggerInteraction.Ignore);
    }

    static float SwimTop => game.World.waterY - 1.35f;

    static bool Afloat(Vector3 near, float radius, out Vector3 feet)
    {
        feet = near;
        var world = game.World;
        var c = world.transform.position;
        if (near.y > SwimTop + 0.01f || near.y < world.seabedY - 1 || Mathf.Abs(near.x - c.x) > world.halfExtent.x - 0.5f
            || Mathf.Abs(near.z - c.z) > world.halfExtent.y - 0.5f) return false;
        return !Physics.CheckCapsule(near + Vector3.up * radius, near + Vector3.up * (1.7f - radius), radius, Solid, QueryTriggerInteraction.Ignore);
    }

    static bool Straight(Vector3 a, Vector3 b, bool swim, float radius)
    {
        int n = Mathf.CeilToInt(Vector3.Distance(a, b) / 0.2f);
        var at = a;
        for (int i = 1; i <= n; i++)
        {
            var next = Vector3.Lerp(a, b, i / (float)n);
            if (!swim) next.y = at.y;
            if (!(swim ? Afloat(next, radius, out at) : Stand(next, radius, out at))) return false;
        }
        return swim || Mathf.Abs(at.y - b.y) < 0.4f;
    }

    // A* over a grid anchored at the start. With no 'done' it floods everything reachable into 'visited'.
    static List<Vector3> Search(Vector3 start, bool swim, Func<Vector3, bool> done, Func<Vector3, float> estimate, float radius,
        List<Vector3> visited = null, int limit = 600000)
    {
        float cell = swim ? 0.5f : 0.25f;
        var at = new List<Vector3> { start };
        var from = new List<int> { -1 };
        var cost = new List<float> { 0 };
        var closed = new List<bool> { false };
        var index = new Dictionary<Vector3Int, int> { { Vector3Int.zero, 0 } };
        var open = new SortedSet<(float, int)> { (0, 0) };
        while (open.Count > 0 && at.Count < limit)
        {
            var first = open.Min;
            open.Remove(first);
            int n = first.Item2;
            if (closed[n]) continue;
            closed[n] = true;
            visited?.Add(at[n]);
            if (done != null && done(at[n]))
            {
                var path = new List<Vector3>();
                for (int i = n; i >= 0; i = from[i]) path.Add(at[i]);
                path.Reverse();
                var smooth = new List<Vector3> { path[0] };
                for (int i = 0; i < path.Count - 1;)
                {
                    int j = path.Count - 1;
                    while (j > i + 1 && !Straight(path[i], path[j], swim, radius)) j--;
                    smooth.Add(path[j]);
                    i = j;
                }
                return smooth;
            }
            for (int x = -1; x <= 1; x++)
                for (int y = swim ? -1 : 0; y <= (swim ? 1 : 0); y++)
                    for (int z = -1; z <= 1; z++)
                    {
                        if (x == 0 && y == 0 && z == 0) continue;
                        var next = at[n] + new Vector3(x, y, z) * cell;
                        var key = new Vector3Int(Mathf.RoundToInt((next.x - start.x) / cell),
                            swim ? Mathf.RoundToInt((next.y - start.y) / cell) : 0, Mathf.RoundToInt((next.z - start.z) / cell));
                        bool known = index.TryGetValue(key, out int m);
                        if (known && closed[m]) continue;
                        if (!(swim ? Afloat(next, radius, out var p) : Stand(next, radius, out p))) continue;
                        float g = cost[n] + Vector3.Distance(at[n], p);
                        if (known && g >= cost[m]) continue;
                        if (!known)
                        {
                            index[key] = m = at.Count;
                            at.Add(p); from.Add(n); cost.Add(g); closed.Add(false);
                        }
                        else { at[m] = p; from[m] = n; cost[m] = g; }
                        open.Add((g + (estimate?.Invoke(p) ?? 0), m));
                    }
        }
        return null;
    }

    // ---------------------------------------------------------------- moving

    static void Teleport(Vector3 position)
    {
        game.player.Place(position, game.player.yaw);
        teleports++;
    }

    // Follows a route with real input. Stops when within 'stop' of its end or the screen or medium changes.
    static IEnumerator Follow(List<Vector3> path, float stop, bool swim, bool fast = false)
    {
        var player = game.player;
        var end = path[path.Count - 1];
        float Gap(Vector3 p) => swim ? Vector3.Distance(player.transform.position, p) : Flat(player.transform.position, p);
        // The ferry shot may start before the last step: it takes the player out of the scene.
        bool Going() => game.World && player.isActiveAndEnabled && player.Swimming == swim && ui.Current == UIScreenId.Hud;
        for (int i = 1; i < path.Count && Going(); i++)
        {
            var goal = path[i];
            float best = float.MaxValue, since = Time.time, need = i == path.Count - 1 ? stop : 0.25f;
            while (Going() && Gap(goal) > need && Gap(end) > stop)
            {
                var d = goal - player.transform.position;
                bool vertical = swim && Mathf.Abs(d.y) > 5 * new Vector2(d.x, d.z).magnitude;
                if (vertical)
                {
                    Hold(d.y > 0 ? Key.Space : Key.LeftCtrl);
                }
                else
                {
                    float off = Steer(swim ? player.EyePosition + d : new Vector3(goal.x, player.EyePosition.y, goal.z));
                    if (off > 15) Hold();
                    else if (fast) Hold(Key.W, Key.LeftShift);
                    else Hold(Key.W);
                }
                float gap = Gap(goal);
                if (gap < best - 0.1f) { best = gap; since = Time.time; }
                if (Time.time - since > 2.5f)
                {
                    Check(false, $"  stuck {(swim ? "swimming" : "walking")} at {player.transform.position:F2} on the way to {goal:F2}");
                    Teleport(end + Vector3.up * 0.05f);
                    Hold();
                    yield break;
                }
                yield return null;
            }
        }
        Hold();
        yield return Wait(4);
    }

    static IEnumerator Walk(Vector3 goal, float stop = 0.35f)
    {
        var player = game.player;
        if (!game.World || player.Swimming || ui.Current != UIScreenId.Hud || Flat(player.transform.position, goal) <= stop) yield break;
        Func<Vector3, bool> there = p => Flat(p, goal) <= 0.25f && Mathf.Abs(p.y - goal.y) < 1.2f;
        var path = Search(player.transform.position, false, there, p => Flat(p, goal), Clear, null, 150000);
        if (path == null)
        {
            Note($"only a tight route (no 2 cm to spare) from {player.transform.position:F2} to {goal:F2}");
            path = Search(player.transform.position, false, there, p => Flat(p, goal), 0.4f, null, 150000);
        }
        if (path == null)
        {
            Check(false, $"  no walkable route from {player.transform.position:F2} to {goal:F2}");
            Teleport(goal + Vector3.up * 0.1f);
            yield break;
        }
        yield return Follow(path, stop, false);
    }

    // Swim until 'there' is true for the feet position.
    static IEnumerator SwimUntil(Func<Vector3, bool> there, Vector3 towards, string what, bool fast = false)
    {
        var player = game.player;
        if (!game.World || !player.Swimming || ui.Current != UIScreenId.Hud || there(player.transform.position)) yield break;
        var start = player.transform.position;
        start.y = Mathf.Min(start.y, SwimTop);
        var path = Search(start, true, there, p => Vector3.Distance(p, towards), Clear);
        if (path == null) path = Search(start, true, there, p => Vector3.Distance(p, towards), 0.4f);
        if (path == null)
        {
            Check(false, $"  no swimming route from {start:F2} to {what}");
            Teleport(towards);
            yield break;
        }
        yield return Follow(path, 0.2f, true, fast);
    }

    // Swims the eyes to within about 'stop' of 'goal'.
    static IEnumerator Swim(Vector3 goal, float stop = 0.6f, bool fast = false)
    {
        var feet = goal - Vector3.up * PlayerController.EyeHeight;
        feet.y = Mathf.Min(feet.y, SwimTop);
        float near = Mathf.Max(0.5f, stop);
        yield return SwimUntil(p => Vector3.Distance(p, feet) <= near, feet, goal.ToString("F1"), fast);
    }

    // The same measure Interaction uses: from the body's axis to the closest point of the item.
    static float Reach(Vector3 feet, Bounds b)
    {
        var axis = feet;
        axis.y = Mathf.Clamp(b.center.y, axis.y, axis.y + PlayerController.EyeHeight);
        return Vector3.Distance(axis, b.ClosestPoint(axis));
    }

    static IEnumerator SwimTo(WorldItem item)
    {
        var b = item.Bounds;
        yield return SwimUntil(p => Reach(p, b) <= game.data.interactRange - 0.3f && Flat(p, b.center) >= 0.3f,
            b.center - Vector3.up * 0.4f, item.data.displayName + " at " + b.center.ToString("F1"));
        yield return Aim(item.Bounds.center);
    }

    static IEnumerator LeaveSafeZone()
    {
        var away = game.enemy.Center - game.SafeCenter;
        away.y = 0;
        var edge = game.SafeCenter + away.normalized * 11.5f;
        yield return Swim(new Vector3(edge.x, game.World.waterY - 6, edge.z), 0.5f);
    }

    // From the deck: walk out through the rail gap at the dive point until in the water.
    static IEnumerator DiveIn()
    {
        var player = game.player;
        if (player.Swimming) yield break;
        var gap = Point(PointId.DivePoint);
        yield return Walk(gap.position - gap.forward * 0.9f, 0.3f);
        float until = Time.time + 8;
        while (!player.Swimming && Time.time < until)
        {
            if (Steer(gap.position + gap.forward * 6 + Vector3.up * PlayerController.EyeHeight) < 15) Hold(Key.W);
            yield return null;
        }
        Hold();
        Check(player.Swimming, "  walking out at the dive point puts the diver in the water");
        if (!player.Swimming) Teleport(gap.position + gap.forward * 2 + Vector3.down * 3);
        yield return Seconds(1.5f);
    }

    // Swims to the ladder and pushes forward: no button.
    static IEnumerator Climb()
    {
        if (!game.World || !game.player.Swimming && !game.player.Climbing) yield break;
        var foot = Point(PointId.LadderBottom).position;
        yield return SwimUntil(p => game.player.Climbing || Flat(p, foot) <= 1.4f && p.y >= SwimTop - 0.6f, new Vector3(foot.x, SwimTop, foot.z), "the ladder");
        var deck = Point(PointId.LadderTop).position;
        float until = Time.time + 8;
        while ((game.player.Swimming || game.player.Climbing) && Time.time < until)
        {
            Steer(new Vector3(deck.x, game.player.EyePosition.y + 1, deck.z));      // looking up the ladder
            Hold(Key.W);
            yield return null;
        }
        Hold();
        Check(!game.player.Swimming && !game.player.Climbing && heard.Contains("sfx_tangga"), "  climbed the ladder with W alone");
        yield return Seconds(0.5f);
    }

    // Walk up if it is out of reach, look at it, press E.
    static IEnumerator PickUp(WorldItem item)
    {
        if (!game.player.Swimming && Reach(game.player.transform.position, item.Bounds) > game.data.interactRange - 0.3f)
            yield return Walk(item.transform.position, 1.2f);
        yield return Aim(item.Bounds.center);
        string name = item.data.displayName;
        var expected = "Press [E] to pick up the " + name;
        if (item.data.junk) expected += $"  ·  Est. {game.Worth(item):N0} Credits";
        Check(ui.Hud.prompt.Value == expected, $"  prompt for {name} (is '{ui.Hud.prompt.Value}')");
        yield return Press(Key.E);
    }

    static Vector3 Thing(PointId id) => Point(id).position + Point(id).forward * Interaction.ThingAhead + Vector3.up;

    // Stand on deck beside a thing and look at it.
    static IEnumerator Beside(PointId id)
    {
        yield return Walk(Point(id).position);
        if (id == PointId.RefillRack || id == PointId.GearRack || id == PointId.DivePoint) yield return Aim(Thing(id));
    }

    // Come near a terminal from wherever, stop short of the ideal spot, look at the screen.
    static IEnumerator Use(PointId id, string prompt)
    {
        yield return Walk(Point(id).position, 0.8f);
        yield return Aim(Thing(id) + Vector3.up * 0.1f);
        Check(ui.Hud.prompt.Value == prompt, $"{id}: walked up and looked at it, prompt is '{ui.Hud.prompt.Value}'");
    }

    static IEnumerator PauseResume(string at)
    {
        var step = game.tutorial.Current;
        yield return Press(Key.Escape);
        var where = game.player.transform.position;
        float oxygen = game.vitals.oxygen, hp = game.vitals.hp, real = Time.realtimeSinceStartup;
        while (Time.realtimeSinceStartup < real + 0.5f) yield return null;
        bool held = ui.Current == UIScreenId.Pause && Time.timeScale == 0 && where == game.player.transform.position
            && oxygen == game.vitals.oxygen && hp == game.vitals.hp && game.tutorial.Current == step;
        yield return Press(Key.Escape);
        Check(held && ui.Current == UIScreenId.Hud && Time.timeScale == 1, "pause and resume at " + at);
    }

    // ---------------------------------------------------------------- audits (these do place the player)

    static IEnumerator Look(Vector3 feet, Vector3 at)
    {
        game.player.Place(feet, 0);
        game.player.LookAt(at);
        yield return Wait(2);
    }

    static IEnumerator Audits()
    {
        Note("reach audits");
        yield return Fresh();
        yield return Seconds(2.5f);
        var walkable = new List<Vector3>();
        Search(Point(PointId.PlayerSpawn).position, false, null, null, 0.4f, walkable);
        Note($"island: {walkable.Count} standing cells reachable from the spawn");
        // The scripted Tutorial locks every terminal but the one of the step; this audit is about reach, so the lock goes off for it.
        var currentStep = typeof(TutorialSystem).GetProperty("Current");
        var openedAt = game.tutorial.Current;
        currentStep.GetSetMethod(true).Invoke(game.tutorial, new object[] { Step.Off });
        foreach (var (id, name) in new[] { (PointId.TerminalShop, "Shop"), (PointId.TerminalUpgrade, "Upgrades"),
                     (PointId.TerminalMap, "Map & Progress"), (PointId.TerminalSell, "Sell") })
        {
            var t = Point(id);
            var thing = Thing(id);
            // every reachable place in front of the screen, up to arm's length from where it is used
            var spots = walkable.Where(p => Flat(p, t.position) <= 1.8f && Vector3.Angle(-t.forward, Vector3.ProjectOnPlane(p - thing, Vector3.up)) < 60)
                .GroupBy(p => new Vector2Int(Mathf.RoundToInt(p.x / 0.5f), Mathf.RoundToInt(p.z / 0.5f))).Select(g => g.First()).ToList();
            int ok = 0, away = 0;
            foreach (var p in spots)
            {
                yield return Look(p, thing);
                if (ui.Hud.prompt.Value == "[E] " + name) ok++;
                game.player.yaw += 180;
                yield return Wait(2);
                if (ui.Hud.prompt.Value == "[E] " + name) away++;
            }
            Check(spots.Count >= 8 && ok == spots.Count && away == 0, $"{id}: prompt from {ok} of {spots.Count} places in front, {away} with the back turned");
        }

        currentStep.GetSetMethod(true).Invoke(game.tutorial, new object[] { openedAt });
        yield return Fall(PointId.PlayerSpawn, "on the island");
        yield return ToTravel("Flare");
        yield return AtStep(Step.T6, 12);
        yield return Fall(PointId.FerrySpawn, "at the dive site");
        var deck = new List<Vector3>();
        Search(Point(PointId.FerrySpawn).position, false, null, null, 0.4f, deck);
        yield return Seconds(1);
        // Racks and dive point: from every deck spot within reach, looking at the thing gives its prompt.
        game.vitals.oxygen = 0.5f;
        foreach (var (id, prompt) in new[] { (PointId.GearRack, UIStrings.OpenStorage),
                     (PointId.RefillRack, UIStrings.RefillFree), (PointId.DivePoint, "") })
        {
            var t = Point(id);
            var spots = deck.Where(p => Flat(p, t.position) <= 1.4f && Vector3.Dot(p - Thing(id), -t.forward) > 0.5f)
                .GroupBy(p => new Vector2Int(Mathf.RoundToInt(p.x / 0.5f), Mathf.RoundToInt(p.z / 0.5f))).Select(g => g.First()).ToList();
            var wrong = new List<string>();
            foreach (var p in spots)
            {
                yield return Look(p, Thing(id));
                if (ui.Hud.prompt.Value != prompt) wrong.Add($"{p:F1} '{ui.Hud.prompt.Value}'");
            }
            Check(spots.Count >= 4 && wrong.Count == 0, $"{id}: prompt from {spots.Count - wrong.Count} of {spots.Count} deck spots {string.Join("; ", wrong.Take(6))}");
        }

        // Cargo: fill the first 14 places (every junk the Tutorial has fits) and reach each one from the deck.
        var inv = game.inventory;
        var area = Point(PointId.CargoArea);
        var stored = game.World.GetComponentsInChildren<WorldItem>().Where(i => i.data.junk).Take(14).ToList();
        int dropped = 0;
        foreach (var item in stored)
        {
            game.player.Place(area.position + Vector3.up * 0.05f, area.eulerAngles.y);
            yield return Wait(2);
            if (!inv.PickUp(item)) continue;
            yield return Press(Key.G);
            if (inv.cargo.Contains(item)) dropped++;
        }
        Check(dropped == stored.Count && inv.CargoJunk == stored.Count, $"cargo takes {dropped} of {stored.Count} junk");
        game.player.Place(Point(PointId.FerrySpawn).position, 180);
        game.player.pitch = 25;
        yield return Seconds(2.5f);
        yield return Aim(area.position);
        yield return Shot("A_cargo_full");
        var lost = new List<string>();
        foreach (var item in stored)
        {
            var b = item.Bounds;
            var near = deck.Where(p => Reach(p, b) <= game.data.interactRange - 0.1f).OrderBy(p => Flat(p, b.center)).ToList();
            bool got = false;
            foreach (var p in near.Where((p, i) => i % 7 == 0).Take(8))
            {
                yield return Look(p, item.Bounds.center);
                if (game.interaction.Target == item) { got = true; break; }
            }
            if (!got) lost.Add($"{item.data.id} {b.center:F2} y {b.min.y:F2}");
        }
        Check(lost.Count == 0, "every stored thing can be picked up from the deck again: " + string.Join("; ", lost));

        // Ladder: anywhere at the surface near its foot, facing the ferry shows the key; facing away does not.
        yield return Arrive();
        var foot = Point(PointId.LadderBottom).position;
        var up = Point(PointId.LadderTop).position;
        var surface = new List<Vector3>();
        for (float x = -2; x <= 2; x += 0.5f)
            for (float z = -2; z <= 2; z += 0.5f)
            {
                var p = new Vector3(foot.x + x, game.World.waterY - 1.35f, foot.z + z);
                if (new Vector2(x, z).magnitude <= 1.3f && Afloat(p, 0.4f, out _) && Vector3.Dot(p - up, foot - up) > 0.5f) surface.Add(p);
            }
        int shown = 0, hidden = 0;
        foreach (var p in surface)
        {
            yield return Look(p, new Vector3(up.x, p.y + PlayerController.EyeHeight, up.z));
            if (game.player.Swimming && ui.Hud.prompt.Value == UIStrings.ClimbHint) shown++;
            game.player.yaw += 180;
            yield return Wait(2);
            if (ui.Hud.prompt.Value != UIStrings.ClimbHint) hidden++;
        }
        Check(surface.Count >= 8 && shown == surface.Count && hidden == surface.Count,
            $"ladder: keycap from {shown} of {surface.Count} surface spots facing the ferry, gone from {hidden} when turned away");

        // Every item in the water has a place to take it from that a swimmer can get to from the dive point.
        yield return Arrive();
        var water = new List<Vector3>();
        var entry = Point(PointId.DivePoint).position + Point(PointId.DivePoint).forward * 1.8f;
        entry.y = game.World.waterY - 1.8f;
        Search(entry, true, null, null, Clear, water);
        var fragment = game.SpawnFragment();
        var items = game.World.GetComponentsInChildren<WorldItem>();
        var unreachable = items.Where(i => { var b = i.Bounds; return !water.Any(p => Reach(p, b) <= game.data.interactRange - 0.2f); })
            .Select(i => $"{i.data.id} {i.Bounds.center:F1}").ToList();
        Check(unreachable.Count == 0, $"all {items.Length} items in the water (junk, tanks, pipe, Fragment) are reachable "
            + $"({water.Count} swimming cells) {string.Join("; ", unreachable)}");
        var buried = items.Where(i => { var b = i.Bounds; return !water.Where((p, n) => Reach(p, b) <= game.data.interactRange - 0.2f)
            .Any(p => { var eye = p + Vector3.up * PlayerController.EyeHeight; return !game.Blocked(eye, new Vector3(b.center.x, b.max.y - 0.02f, b.center.z)); }); })
            .Select(i => $"{i.data.id} {i.Bounds.center:F1}").ToList();
        Check(buried.Count == 0, "every item in the water can be seen from where it is taken " + string.Join("; ", buried));
        yield return Pause("Quit to Menu");
        yield return Menu("after the audits");
    }

    // Anyone who gets under the world is put back.
    static IEnumerator Fall(PointId back, string where)
    {
        game.player.Place(Point(back).position + Vector3.down * 40, 0);
        yield return Wait(8);
        Check(Vector3.Distance(game.player.transform.position, Point(back).position) < 1, "falling out of the world " + where + " comes back");
    }

    // A fresh dive site with its junk, whatever state the Tutorial was in.
    static IEnumerator Arrive()
    {
        game.Arrive();
        yield return Wait(5);
    }
}
