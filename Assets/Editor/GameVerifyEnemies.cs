using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DeepSeaDive.Game;
using DeepSeaDive.UI;
using UnityEditor;
using UnityEngine;

// The creatures of all four maps (GDD 7.2, 7.3, 7.5, 17.4) as Rowan: who is where, how they sit and how they behave.
// Headless: -executeMethod GameVerify.RunEnemies -gameOut <folder>
public static partial class GameVerify
{
    public static void RunEnemies()
    {
        SessionState.SetBool(Flag + ".enemies", true);
        Run();
    }

    static readonly int[] EnemyCounts = { 9, 9, 5, 7 };     // GDD 17.4

    // A feet position about 'range' metres from 'center', in open water outside the ferry safe zone.
    // 'seen': the eyes also have a clear line to the creature (for the pictures).
    static Vector3 OpenWater(Vector3 center, float range, bool seen = false)
    {
        var world = game.World;
        for (int k = 0; k < 3; k++)
            for (int i = 0; i < 16; i++)
            {
                var feet = center + Quaternion.Euler(0, i * 22.5f, 0) * Vector3.forward * range * (1 + 0.4f * k);
                feet.y = Mathf.Max(center.y - 1.1f, world.seabedY + 1f);     // the chest (1.1 m up) is level with the creature
                if (Flat(feet, game.SafeCenter) > game.data.safeZone + 1 && Mathf.Abs(feet.x) < world.halfExtent.x - 2
                    && Mathf.Abs(feet.z) < world.halfExtent.y - 2 && !Physics.CheckSphere(feet + Vector3.up * 1.1f, 0.5f, Solid)
                    && (!seen || !Physics.Linecast(feet + Vector3.up * PlayerController.EyeHeight, center, Solid)))
                    return feet;
            }
        return center + Vector3.forward * range;
    }

    static IEnumerator Lure(Vector3 center, float range)
    {
        var feet = OpenWater(center, range);
        game.player.Place(feet, Mathf.Atan2(center.x - feet.x, center.z - feet.z) * Mathf.Rad2Deg);
        yield return Wait(3);
        Check(game.player.Swimming, $"  diver in the water {range:F1} m from the creature");
    }

    static IEnumerator EnemyChecks()
    {
        yield return Setup();
        yield return Button("Tutorial");
        yield return Pause("Skip Tutorial");
        yield return Story(null);
        yield return Rowan("after Skip Tutorial");

        var kinds = new HashSet<string>();
        for (int m = 0; m < 4; m++)
        {
            Note(UIStrings.Maps[m]);
            // Every map open and a fresh day, so each visit starts on day one.
            foreach (var c in ui.View<MapView>().cards) c.unlocked = true;
            ui.SetDay(1, 1);
            yield return Sail(m);

            var spawns = WorldPoint.All(game.World.gameObject, PointId.EnemySpawn).Where(p => !string.IsNullOrEmpty(p.what)).ToList();
            var wanted = spawns.Select(p => p.what).OrderBy(x => x, StringComparer.Ordinal).ToList();
            var found = game.Enemies.Select(e => e.data.id).OrderBy(x => x, StringComparer.Ordinal).ToList();
            Check(spawns.Count == EnemyCounts[m] && found.SequenceEqual(wanted),
                $"map {m + 1}: {found.Count} creatures, one per spawn point of the map file ({string.Join(", ", found)})");

            var world = game.World;
            foreach (var e in game.Enemies)
            {
                float above = e.Center.y - game.Ground(e.Center + Vector3.up * 2, e.Center.y);
                bool inside = Mathf.Abs(e.Center.x) < world.halfExtent.x && Mathf.Abs(e.Center.z) < world.halfExtent.y;
                var animator = e.GetComponentInChildren<Animator>();
                bool swimming = e.Current != Enemy.State.Patrol || animator && animator.GetCurrentAnimatorStateInfo(0).IsName(e.data.swimClip);
                bool height = e.data.floor ? Mathf.Abs(above) <= 0.3f : above >= 0.5f;
                Check(inside && Flat(e.Center, game.SafeCenter) > game.data.safeZone && swimming && height,
                    $"{e.data.id} at {e.Center:F1}: {above:F2} m above the ground, state {e.Current}, swim clip {(swimming ? "ok" : "wrong")}");
            }

            // One creature of each kind on the way; the first map with it does the test.
            var chaser = game.Enemies.FirstOrDefault(e => e.data.chases && !e.data.floor && e.data.chaseSpeed > 0 && e.data.detectRange > 0);
            if (chaser && kinds.Add("chaser")) yield return ChaserChecks(chaser);
            var urchin = game.Enemies.FirstOrDefault(e => e.data.immune);
            if (urchin && kinds.Add("urchin")) yield return UrchinChecks(urchin);
            var jelly = game.Enemies.FirstOrDefault(e => !e.data.chases && !e.data.immune && !e.data.floor);
            if (jelly && kinds.Add("jellyfish")) yield return JellyChecks(jelly);
            var eel = game.Enemies.FirstOrDefault(e => e.data.leash < 999);
            if (eel && kinds.Add("eel")) yield return EelChecks(eel);
            var worm = game.Enemies.FirstOrDefault(e => e.data.floor && e.data.chaseSpeed == 0 && !e.data.immune && e.data.detectRange > 0);
            if (worm && kinds.Add("drum worm")) yield return WormChecks(worm);

            // The checks may have cost a life or outlasted a tank; the picture waits out the blackout.
            game.vitals.oxygen = 1;
            game.vitals.hp = game.vitals.maxHp;
            yield return Seconds(4);
            var shown = game.Enemies.FirstOrDefault(e => !e.Stunned) ?? game.Enemies.FirstOrDefault();
            if (shown) yield return View($"enemies_{m + 1}", OpenWater(shown.Center, 5, true), shown.Center);

            yield return HeadHome();
            yield return Button(UIStrings.HeadBack);
            yield return AnswerHeadBack();
            yield return Button("Continue");
            yield return Seconds(1);
        }
        Check(kinds.Count == 5, "every kind met once: " + string.Join(", ", kinds));
        Check(ui.Current == UIScreenId.Hud && !game.Diving, "back on the island");
    }

    // GDD 7.5: the chaser sees the diver, takes damage, and at zero HP is stunned.
    static IEnumerator ChaserChecks(Enemy c)
    {
        Note("chaser " + c.data.id);
        yield return Lure(c.Center, Mathf.Min(c.data.detectRange * 0.5f, 5));
        float hp = c.Hp;
        c.Damage(10, 0.3f, Vector3.zero);
        Check(Mathf.Approximately(c.Hp, hp - 10) && c.HasAlerted, $"{c.data.id} is hit and alerted: HP {hp} to {c.Hp}, state {c.Current}");
        yield return Until(() => c.Chasing, c.data.id + " chases the diver", 6);
        c.Damage(c.Hp, 0, Vector3.zero);
        Check(c.Stunned && c.Hp == 0, $"{c.data.id} at 0 HP is stunned (state {c.Current})");
        yield return Wait(2);
    }

    // GDD 7.3: the urchin is immune to weapons.
    static IEnumerator UrchinChecks(Enemy u)
    {
        Note("urchin " + u.data.id);
        yield return Lure(u.Center, 3);
        float hp = u.Hp;
        u.Damage(50, 0.5f, Vector3.up);
        yield return Wait(2);
        Check(u.Hp == hp && !u.Stunned, $"{u.data.id} takes no harm: HP {hp} to {u.Hp}");
    }

    // GDD 7.5: a jellyfish stings only when the diver is within its reach and never starts a chase.
    static IEnumerator JellyChecks(Enemy j)
    {
        Note("jellyfish " + j.data.id);
        yield return Lure(j.Center, j.data.attackRange + 3);
        float hp = game.vitals.hp;
        bool chased = false;
        for (int i = 0; i < 200; i++) { chased |= j.Current == Enemy.State.Chase; yield return null; }
        Check(!chased && game.vitals.hp == hp, $"{j.data.id} ignores the diver out of reach: HP {hp} to {game.vitals.hp}, chased {chased}");
        yield return Lure(j.Center, j.data.attackRange * 0.5f);
        for (int i = 0; i < 300 && game.vitals.hp >= hp; i++) { chased |= j.Current == Enemy.State.Chase; yield return null; }
        Check(game.vitals.hp < hp && !chased, $"{j.data.id} stings within reach: HP {hp} to {game.vitals.hp}, chased {chased}");
    }

    // GDD 7.5: the eel comes out of its hole for the diver and goes back when the diver is past its leash.
    static IEnumerator EelChecks(Enemy e)
    {
        Note("eel " + e.data.id);
        var hole = e.Center;
        yield return Lure(hole, 3);
        yield return Until(() => e.Current == Enemy.State.Chase, e.data.id + " comes out for the diver", 10);
        yield return Lure(hole, e.data.leash + 2);
        yield return Until(() => e.Current != Enemy.State.Chase, e.data.id + " gives up beyond its leash", 6);
        yield return Until(() => Vector3.Distance(e.Center, hole) < 1f, e.data.id + " swims back to its hole", 20);
    }

    // GDD 7.2: the drum worm alerts and attacks in reach but never leaves its place.
    static IEnumerator WormChecks(Enemy w)
    {
        Note("drum worm " + w.data.id);
        var at = w.Center;
        yield return Lure(at, 1.5f);      // the diver's chest is 2 m up on the seabed; 1.5 m out is inside its 3 m detect range
        float most = 0;
        for (int i = 0; i < 240; i++) { most = Mathf.Max(most, Vector3.Distance(w.Center, at)); yield return null; }
        Check(most <= 0.05f && w.HasAlerted, $"{w.data.id} alerts but never moves: {most:F3} m");
    }
}
