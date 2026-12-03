using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DeepSeaDive.Game;
using DeepSeaDive.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

// The map hazards (GDD 8, 18), the fast hunters (GDD 7.5), the Pari Oli's spit (GDD 17.5) and the refill price (GDD 6.4), as Rowan.
// Headless: -executeMethod GameVerify.RunHazards -gameOut <folder>
public static partial class GameVerify
{
    public static void RunHazards()
    {
        SessionState.SetBool(Flag + ".hazards", true);
        Run();
    }

    static float swum;      // the result of SwimForward, read after the coroutine ends
    static Hazard[] Hazards() => game.World.GetComponentsInChildren<Hazard>();
    static Hazard HazardOf(string type) => Hazards().FirstOrDefault(h => h.type == type);

    // Feet for a diver whose chest is at 'at', and a heading along which 'length' metres are clear of solid things.
    static bool Spot(Vector3 at, float length, out Vector3 feet, out float yaw)
    {
        feet = at - Vector3.up * 1.1f;
        for (int i = 0; i < 16; i++)
        {
            yaw = i * 22.5f;
            var dir = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            if (!Physics.SphereCast(feet + Vector3.up * 1.1f, 0.6f, dir, out _, length, Solid, QueryTriggerInteraction.Ignore)) return true;
        }
        yaw = 0;
        return false;
    }

    // A place just outside every clump of the kind, with a clear heading.
    static bool Outside(Hazard h, float length, out Vector3 feet, out float yaw)
    {
        for (int i = 0; i < 16; i++)
        {
            var at = h.transform.position + Quaternion.Euler(0, i * 22.5f, 0) * Vector3.forward * (h.radius + 3);
            if (!Hazards().Any(o => o.type == h.type && o.Holds(at)) && Spot(at, length, out feet, out yaw)) return true;
        }
        feet = Vector3.zero; yaw = 0;
        return false;
    }

    // Holds W for 'seconds' from where the diver is placed; the metres swum go to 'swum'.
    static IEnumerator SwimForward(Vector3 feet, float yaw, float seconds)
    {
        game.player.Place(feet, yaw);
        yield return Wait(5);
        var start = game.player.transform.position;
        Hold(Key.W);
        yield return Seconds(seconds);
        Hold();
        swum = Flat(game.player.transform.position, start);
    }

    static float Median(List<float> values) => values.Count == 0 ? 0 : values.OrderBy(v => v).ElementAt(values.Count / 2);

    // GDD 8: plastic clumps halve the swimming speed while the diver is inside.
    static IEnumerator PlasticChecks()
    {
        Note("plastic clump");
        var clump = HazardOf("plastik");
        Check(clump, "Map 1 has a plastic clump");
        if (!clump) yield break;
        Check(Spot(clump.transform.position, 3, out var inFeet, out var inYaw), "a clear heading inside the clump");
        yield return SwimForward(inFeet, inYaw, 1f);
        float inside = swum;
        yield return Shot("hazard_plastik");
        Check(Outside(clump, 4, out var outFeet, out var outYaw), "a clear spot just outside the clump");
        yield return SwimForward(outFeet, outYaw, 1f);
        float outside = swum;
        float ratio = outside > 0 ? inside / outside : 0;
        Check(ratio >= 0.4f && ratio <= 0.6f, $"inside a plastic clump the diver swims at half speed: {inside:F2} m against {outside:F2} m in 1 s (ratio {ratio:F2})");
    }

    // GDD 8: the ghost net holds the diver for 2 s, a click with the Dive Knife frees at once, and the same net waits 4 s before it catches again.
    static IEnumerator NetChecks()
    {
        Note("ghost net");
        var net = HazardOf("jaring");
        Check(net, "Map 2 has a ghost net");
        if (!net) yield break;
        Check(Spot(net.transform.position, 3, out var feet, out var yaw), "a clear heading inside the net");
        game.player.Place(feet, yaw);
        Mark();
        yield return Until(() => game.player.Held, "the net holds the diver", 3);
        var at = game.player.transform.position;
        float caught = Time.time;
        Hold(Key.W);
        yield return Seconds(1.5f);
        Hold();
        Check(Flat(game.player.transform.position, at) < 0.1f, "held in the net: no swimming");
        yield return Shot("hazard_net");
        Check(ui.Hud.tangled.activeSelf, "the tangled warning is on screen");
        yield return Until(() => !game.player.Held, "the net lets go", 4);
        float held = Time.time - caught;
        Check(held >= 1.8f && held <= 2.6f, $"held for {held:F1} s (2 s)");
        float released = Time.time;
        yield return Seconds(2.5f);
        Check(!game.player.Held, "the same net cannot catch again within 4 s of letting go");
        yield return Until(() => game.player.Held, "the net catches again after its rest", 4);

        // With the Dive Knife in hand the click frees the diver at once.
        var knife = WorldItem.Make(game.data.Item("weapon_pisau"), game.World.transform, feet);
        bool took = game.inventory.PickUp(knife);
        Check(took, "a Dive Knife to hand");
        if (took) game.inventory.Select(Array.IndexOf(game.inventory.slots, knife));
        yield return Wait(3);
        float clicked = Time.time;
        yield return Click();
        Check(!game.player.Held && Time.time - clicked < 1f, $"a click with the knife frees the diver at once ({Time.time - clicked:F1} s)");
        if (game.inventory.Carried.Contains(knife)) game.inventory.Consume(knife);
        yield return Seconds(1);
    }

    // GDD 7.5: the eel swims at 80% of the diver's speed, and bursts to 150% within 4 m.
    static IEnumerator EelSpeeds(Enemy eel)
    {
        Note("belut " + eel.data.id);
        yield return Lure(eel.Center, 3);
        game.player.LookAt(eel.Center);
        yield return Until(() => eel.Chasing, "the belut comes for the diver", 10);
        var near = new List<float>();
        var far = new List<float>();
        var last = eel.Center;
        Hold(Key.S);       // the diver backs away, so the eel is first close and then far
        float until = Time.time + 6;
        while (Time.time < until)
        {
            yield return null;
            float dt = Time.deltaTime;
            float d = Vector3.Distance(eel.Center, game.player.Chest);
            if (dt > 0 && eel.Current == Enemy.State.Chase)
            {
                float v = Vector3.Distance(eel.Center, last) / dt;
                if (d >= 2.5f && d <= 3.8f) near.Add(v);
                else if (d >= 4.5f && d <= 7.5f) far.Add(v);
            }
            last = eel.Center;
        }
        Hold();
        float nearSpeed = Median(near), farSpeed = Median(far);
        Check(far.Count > 0 && farSpeed >= 2.0f && farSpeed <= 2.9f, $"the belut chases at 2.4 m/s beyond 4 m: {farSpeed:F2} ({far.Count} samples)");
        Check(near.Count > 0 && nearSpeed >= 3.9f && nearSpeed <= 5.0f, $"the belut bursts at 4.5 m/s within 4 m: {nearSpeed:F2} ({near.Count} samples)");
    }

    // GDD 7.2: a shark chasing the diver gives up when the diver goes into a sunken wreck.
    static IEnumerator SharkChecks(Enemy shark)
    {
        Note("shark " + shark.data.id);
        yield return Lure(shark.Center, Mathf.Min(shark.data.detectRange * 0.5f, 5));
        yield return Until(() => shark.Chasing, "the shark chases the diver", 10);
        var wreck = HazardOf("lorong");
        Check(wreck, "Map 3 has a sunken wreck (lorong)");
        if (!wreck) yield break;
        Check(Spot(wreck.transform.position, 3, out var feet, out var yaw), "a clear heading inside the wreck");
        game.player.Place(feet, yaw);
        yield return Until(() => !shark.Chasing, "the shark gives up when the diver is in the wreck", 4);
        Check(shark.Current == Enemy.State.Return || shark.Current == Enemy.State.Patrol, $"the shark leaves the chase ({shark.Current})");
    }

    // GDD 17.5: the Pari Oli spits once at a diver about 3.5 m away and more than 2 m above the seabed, for 20 damage and oil on the screen.
    static void PlaceAbove(Enemy e, float range, float height)
    {
        var feet = OpenWater(e.Center, range);
        float ground = game.Ground(feet + Vector3.up * 2, game.World.seabedY);
        feet.y = ground + height;
        game.player.Place(feet, Mathf.Atan2(e.Center.x - feet.x, e.Center.z - feet.z) * Mathf.Rad2Deg);
    }

    static IEnumerator PariChecks(Enemy pari)
    {
        Note("pari " + pari.data.id);
        float hp = game.vitals.hp;
        for (int i = 0; i < 30; i++) { PlaceAbove(pari, 3.5f, 1); yield return Wait(6); }
        Check(game.vitals.hp == hp, $"no spit with the diver 1 m above the ground: HP {hp} to {game.vitals.hp}");
        hp = game.vitals.hp;
        bool spat = false;
        for (int i = 0; i < 60 && !spat; i++)
        {
            PlaceAbove(pari, 3.5f, 3);
            yield return Wait(6);
            spat = game.vitals.hp < hp;
        }
        Check(spat && hp - game.vitals.hp == pari.data.damage, $"spits at 3.5 m with the diver 3 m above the ground: HP {hp} to {game.vitals.hp}");
        Check(ui.Hud.oil.gameObject.activeSelf, "the oil covers the screen after the spit");
        yield return Seconds(3);
    }

    // GDD 8: toxic water hurts every few seconds, and warns once per entry.
    static IEnumerator PoisonChecks()
    {
        Note("toxic water");
        var pool = HazardOf("racun");
        Check(pool, "Map 4 has a toxic pool (racun)");
        if (!pool) yield break;
        Check(Spot(pool.transform.position, 3, out var feet, out var yaw), "a clear heading inside the pool");
        Mark();
        game.player.Place(feet, yaw);
        float hp = game.vitals.hp;
        yield return Seconds(1);
        yield return Shot("hazard_poison");
        yield return Seconds(3.2f);
        float lost = hp - game.vitals.hp;
        Check(messages.Contains(UIStrings.Poison), "the toxic water warning");
        Check(lost >= 5 && lost <= 15, $"4 s in the toxic pool costs HP: {hp} to {game.vitals.hp}");
    }

    // GDD 6.4: each tank filled costs the refill price, the fitted tank first, then the carried tanks.
    static IEnumerator RefillChecks()
    {
        Note("refill per tank");
        var tank = game.data.Item("util_tabung");
        var a = WorldItem.Make(tank, game.World.transform, game.Point(PointId.CargoArea).position);
        var b = WorldItem.Make(tank, game.World.transform, game.Point(PointId.CargoArea).position);
        Check(game.inventory.PickUp(a) && game.inventory.PickUp(b), "two spare tanks carried");
        a.charge = b.charge = 0.3f;
        game.vitals.oxygen = 0.3f;
        ui.SetMoney(200);
        yield return Stand(PointId.RefillRack);
        yield return Press(Key.E);
        Check(ui.money == 125 && game.vitals.oxygen == 1 && a.charge == 1 && b.charge == 1, $"three tanks refilled at 25 each (money {ui.money})");
        game.vitals.oxygen = 0.3f;
        a.charge = b.charge = 0.3f;
        ui.SetMoney(30);
        yield return Press(Key.E);
        Check(ui.money == 5 && game.vitals.oxygen == 1 && a.charge == 0.3f && b.charge == 0.3f, $"30 Credits fill only the fitted tank (money {ui.money})");
        foreach (var t in game.inventory.Carried.ToList()) game.inventory.Consume(t);

        Note("a spare tank keeps its charge on the rack overnight (GDD 17.2)");
        var used = WorldItem.Make(tank, game.World.transform, game.Point(PointId.CargoArea).position);
        used.charge = 0.3f;
        game.Shelve(used);
        UnityEngine.Object.Destroy(used.gameObject);
        Check(game.rack.Last() == tank && Mathf.Approximately(game.rackTanks.Last(), 0.3f), "the tank goes back to the rack at 30%, not full");
        game.vitals.oxygen = 1;
        ui.SetMoney(25);
        yield return Press(Key.E);
        Check(ui.money == 0 && Mathf.Approximately(game.rackTanks.Last(), 1), $"the rack tank is refilled for 25 (money {ui.money})");
        game.rack.RemoveAt(game.rack.Count - 1);
        game.rackTanks.RemoveAt(game.rackTanks.Count - 1);
        ui.SetMoney(100);
    }

    static IEnumerator HazardChecks()
    {
        yield return Setup();
        yield return Button("Tutorial");
        yield return Pause("Skip Tutorial");
        yield return Story(null);
        yield return Rowan("after Skip Tutorial");
        foreach (var c in ui.View<MapView>().cards) c.unlocked = true;

        var kinds = new HashSet<string>();
        for (int m = 0; m < 4; m++)
        {
            Note(UIStrings.Maps[m]);
            ui.SetDay(1, 1);
            yield return Sail(m);
            game.vitals.oxygen = 1;
            game.vitals.hp = game.vitals.maxHp;

            if (m == 0)
            {
                yield return PlasticChecks();
                yield return RefillChecks();
            }
            if (m == 1 && kinds.Add("net")) yield return NetChecks();
            var eel = game.Enemies.FirstOrDefault(e => e.data.id == "enemy_belut_jaring");
            if (eel && kinds.Add("belut")) yield return EelSpeeds(eel);
            var shark = game.Enemies.FirstOrDefault(e => e.data.id == "enemy_hiu");
            if (shark && kinds.Add("hiu")) yield return SharkChecks(shark);
            var pari = game.Enemies.FirstOrDefault(e => e.data.id == "enemy_pari_oli");
            if (pari && kinds.Add("pari")) yield return PariChecks(pari);
            if (m == 3 && kinds.Add("racun")) yield return PoisonChecks();

            game.vitals.oxygen = 1;
            game.vitals.hp = game.vitals.maxHp;
            yield return HeadHome();
            yield return Button(UIStrings.HeadBack);
            yield return AnswerHeadBack();
            yield return Button("Continue");
            yield return Seconds(1);
        }
        Check(kinds.Count == 5, "every hazard and hunter met: " + string.Join(", ", kinds));
        Check(ui.Current == UIScreenId.Hud && !game.Diving, "back on the island");
    }
}
