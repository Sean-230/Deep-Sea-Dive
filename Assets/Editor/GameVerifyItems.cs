using System.Collections;
using System.Linq;
using DeepSeaDive.Game;
using DeepSeaDive.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

// Every shop item as Rowan (GDD 6.3, 6.4, 17.5): bought at the shop, then used on the dives.
// Headless: -executeMethod GameVerify.RunItems -gameOut <folder>
public static partial class GameVerify
{
    public static void RunItems()
    {
        SessionState.SetBool(Flag + ".items", true);
        Run();
    }

    // The shop rows in order. The third refill must be refused: harpoon 5 + two refills = 15, a third would be 20.
    static readonly (string name, bool accepted)[] ShopOrder =
    {
        ("Dive Knife", true), ("Harpoon Gun", true), ("Spear Refill", true), ("Spear Refill", true), ("Spear Refill", false),
        ("Stun Baton", true), ("Spare Tank", true), ("Upgraded Flashlight", true), ("Basic Diving Gear", true),
        ("Expert Diving Gear", true), ("Swift Fins", true), ("Grappling Hook", true), ("Net Bag", true),
        ("Underwater Scooter", true), ("Flare", true)
    };

    static IEnumerator ItemChecks()
    {
        yield return Setup();
        yield return Button("Tutorial");
        yield return Pause("Skip Tutorial");
        yield return Story(null);
        yield return Rowan("after Skip Tutorial");
        ui.SetMoney(9999);
        ui.View<ShopView>().shopLevel = 3;
        keepAlive = true;           // a creature's hits must not end the run during the baton test

        Note("the shop: every row sells");
        yield return Stand(PointId.TerminalShop);
        yield return Press(Key.E);
        var shop = ui.View<ShopView>();
        foreach (var (name, accepted) in ShopOrder)
        {
            var entry = shop.entries.First(e => e.name == name);
            int before = ui.money;
            yield return Buy(name);
            bool bought = ui.money == before - entry.price;
            Check(bought == accepted, $"  {name}: {(accepted ? "bought" : "refused")} at {before} Credits, now {ui.money}");
        }
        yield return Press(Key.Escape);
        Check(game.spears == 15 && game.OwnsHarpoon, $"harpoon with 15 spears, got {game.spears}");

        Note("passive gear (GDD 6.4, 17.2)");
        Check(game.Torch.range == 17 && game.Torch.spotAngle == 73, $"upgraded flashlight: range {game.Torch.range} (16 m from the diver), beam {game.Torch.spotAngle} degrees");
        Check(game.MaxHp == 150, $"expert gear: max HP {game.MaxHp}");
        Check(game.TankSeconds == 405, $"expert gear: tank {game.TankSeconds} s (Vitals still drains at the basic rate until it reads TankSeconds)");

        Note("dive 1: the harpoon");
        yield return Sail(0);
        yield return Fetch("weapon_harpoon");
        Check(game.Holding("weapon_harpoon"), "the harpoon is in hand");
        var puffer = game.Enemies.FirstOrDefault(e => e.data.id == "enemy_ikan_buntal");
        if (!puffer) { Check(false, "a puffer on Plastic Cove"); yield break; }
        yield return Standoff(puffer, 8);
        float hp = puffer.Hp;
        yield return Click();
        yield return Until(() => puffer.Hp < hp, "the traveling spear reaches the puffer", 1);
        Check(Mathf.Approximately(puffer.Hp, hp - 35) && game.spears == 14, $"harpoon at 8 m: HP {hp} to {puffer.Hp}, spears 15 to {game.spears}");
        yield return Shot("items_harpoon");

        game.spears = 0;
        yield return Seconds(2.6f);        // the harpoon's cooldown
        hp = puffer.Hp;
        yield return Standoff(puffer, 8);
        yield return Click();
        Check(puffer.Hp == hp && game.spears == 0, $"no spears, no damage: HP {hp} to {puffer.Hp}");

        Note("the stun baton: 8 charges a day");
        yield return Press(Key.G);         // the empty harpoon goes down at the feet
        yield return Fetch("weapon_stunbaton");
        Check(game.Holding("weapon_stunbaton") && game.batonUses == 8, $"the baton is in hand with {game.batonUses} charges");
        for (int swing = 1; swing <= 9; swing++)
        {
            yield return Seconds(2.1f);    // the baton's cooldown
            if (!puffer.Stunned) puffer.Damage(-puffer.data.hp, 0, Vector3.zero);     // top the puffer up so it can take 8 hits
            yield return Standoff(puffer, 1.2f);
            float before = puffer.Hp;
            int charges = game.batonUses;
            yield return Click();
            yield return Seconds(0.4f);
            if (swing <= 8)
                Check(Mathf.Approximately(puffer.Hp, before - 30) && game.batonUses == charges - 1,
                    $"baton hit {swing} at 1.2 m: HP {before} to {puffer.Hp}, charges {charges} to {game.batonUses}");
            else
                Check(puffer.Hp == before && game.batonUses == 0, $"the 9th swing does nothing: HP {before} to {puffer.Hp}, charges {game.batonUses}");
        }

        Note("day 2: the charges are back");
        yield return HeadHome();
        yield return Button(UIStrings.HeadBack);
        yield return AnswerHeadBack();
        yield return Until(() => ui.Current == UIScreenId.DaySummary, "the ferry docks before the day summary", 32);
        yield return Button("Continue");
        yield return Seconds(1);
        Check(game.batonUses == 8 && game.battery == 60 && game.spears == 0, $"a new day: {game.batonUses} charges, {game.battery} s of scooter battery, {game.spears} spears");

        Note("dive 2: the flare, the scooter and the grappling hook");
        yield return Sail(0);
        yield return Fetch("util_flare");
        yield return Fetch("util_scooter");
        Check(game.Holding("util_scooter") && game.inventory.slots[0] && game.inventory.slots[0].data.id == "util_flare", "the flare and the scooter are in the slots");
        yield return DiveIn();
        yield return Press(Key.Digit1);    // the flare

        // Scooter: two seconds of swimming on foot, then the same two seconds with the scooter and the button held.
        var spot = OpenWater(game.SafeCenter, 14);      // open water, facing away from the ferry
        var outward = spot - game.SafeCenter;
        outward.y = 0;
        var p = game.player;
        p.Place(spot, Mathf.Atan2(outward.x, outward.z) * Mathf.Rad2Deg);
        yield return Wait(10);
        Hold(Key.W);
        yield return Seconds(1);        // up to speed
        var start = p.transform.position;
        float since = Time.time;
        yield return Seconds(1.1f);     // one whole arm stroke
        float plain = Vector3.Distance(start, p.transform.position) / (Time.time - since);
        Hold();
        yield return Wait(10);
        p.Place(spot, Mathf.Atan2(outward.x, outward.z) * Mathf.Rad2Deg);
        yield return Wait(10);
        yield return Press(Key.Digit2);
        Check(game.Holding("util_scooter") && p.Swimming, "the scooter is in hand while swimming");
        InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
        Hold(Key.W);
        yield return Shot("items_scooter");
        yield return Seconds(0.5f);
        start = p.transform.position;
        since = Time.time;
        yield return Seconds(1.1f);
        float boosted = Vector3.Distance(start, p.transform.position) / (Time.time - since);
        Hold();
        InputSystem.QueueStateEvent(mouse, new MouseState());
        yield return Wait(4);
        float ratio = boosted / Mathf.Max(0.01f, plain);
        Check(ratio >= 1.7f && ratio <= 2.3f, $"scooter: {boosted:F1} m/s against {plain:F1} m/s on foot ({ratio:F2}x)");
        Check(game.battery > 56 && game.battery < 59.5f, $"the scooter battery runs while held: {game.battery:F1} s left");
        yield return Press(Key.Digit1);

        // Grappling hook: Q pulls the diver to a hull 10 m away.
        Check(game.grappling, "the grappling hook was bought");
        if (!HullSpot(out var feet, out var yaw, out var pitch, out var hit))
        {
            Check(false, "a spot 10 m from the ferry hull");
            yield break;
        }
        p.Place(feet, yaw);
        p.pitch = pitch;
        yield return Wait(10);
        var from = p.transform.position;
        float t0 = Time.time;
        yield return Press(Key.Q);
        while (p.Hooked && Time.time < t0 + 3) yield return null;
        float took = Time.time - t0;
        float moved = Vector3.Distance(from, p.transform.position);
        // The diver cannot rise above the surface: a hook point over the water is reached just beneath it.
        var goal = hit;
        goal.y = Mathf.Min(goal.y, game.World.waterY - 1.35f);
        Note($"hook point {hit.y - game.World.waterY:F2} m above the water");
        Check(!p.Hooked && took < 2 && moved > 7 && Vector3.Distance(p.transform.position, goal) <= 1.8f,
            $"hook: pulled {moved:F1} m in {took:F2} s, {Vector3.Distance(p.transform.position, goal):F1} m from the hull");
        yield return Press(Key.Q);
        Check(!p.Hooked, "the hook cools down after it lets go");

        // Flare: a chasing puffer goes to the flare and does not sting the diver for 8 s; a jellyfish does not go.
        Note("flare: the chasing puffer");
        keepAlive = false;
        var chaser = game.Enemies.FirstOrDefault(e => e.data.id == "enemy_ikan_buntal" && !e.Stunned);
        var jelly = game.Enemies.FirstOrDefault(e => e.data.id == "enemy_ubur_kresek");
        if (!chaser) { Check(false, "a puffer for the flare test"); yield break; }
        yield return Standoff(chaser, 3);
        game.vitals.hp = game.vitals.maxHp;
        yield return Until(() => chaser.Chasing, "the puffer chases the diver", 8);
        // Look away from the puffer, so the flare lands on the far side of the diver, 8 m out.
        var away = p.transform.position - chaser.Center;
        away.y = 0;
        p.yaw = Mathf.Atan2(away.x, away.z) * Mathf.Rad2Deg;
        p.pitch = 0;
        yield return Wait(3);
        yield return Click();
        Check(game.interaction.FlareLit && !game.World.transform.Find("Flare"), "first click lights the flare in hand");
        yield return Seconds(0.4f);
        yield return Click();
        yield return Seconds(0.75f);
        var lure = game.World.transform.Find("Flare");
        Check(lure != null && !game.interaction.FlareLit, "second click throws the flare");
        yield return Shot("items_flare");
        float hpAtThrow = game.vitals.hp, minHp = game.vitals.hp, closest = float.MaxValue;
        bool attacked = false, jellyChased = false;
        float until = Time.time + 7.5f;
        while (Time.time < until && lure)
        {
            closest = Mathf.Min(closest, Vector3.Distance(chaser.Center, lure.position));
            attacked |= chaser.Current == Enemy.State.Attack;
            minHp = Mathf.Min(minHp, game.vitals.hp);
            jellyChased |= jelly && (jelly.Current == Enemy.State.Alert || jelly.Current == Enemy.State.Chase);
            yield return null;
        }
        Check(closest <= 3 && !attacked && minHp >= hpAtThrow, $"the flare draws the puffer in: {closest:F1} m from it, attacked {attacked}, HP {hpAtThrow} to {minHp}");
        Check(!jellyChased, "the jellyfish ignores the flare");
        yield return Until(() => chaser.Current == Enemy.State.Return, "the puffer goes back when the flare is out", 6);
        Check(game.inventory.Carried.All(i => i.data.id != "util_flare"), "the flare was used up");
    }

    // Takes the rack item of this id to hand: the test moves it to the front of the rack first.
    static IEnumerator Fetch(string id)
    {
        var item = game.rack.FirstOrDefault(r => r.id == id);
        if (item == null) { Check(false, "  " + id + " is in the rack"); yield break; }
        game.rack.Remove(item);
        game.rack.Insert(0, item);
        yield return Stand(PointId.GearRack);
        yield return Press(Key.E);
        Check(ui.Current == UIScreenId.Storage, "gear rack opens ship storage");
        if (ui.Current != UIScreenId.Storage) yield break;
        game.Ship.TakeOut(0);
        yield return Press(Key.Escape);
    }

    // The diver 'dist' m from the creature in open water, turned to it.
    static IEnumerator Standoff(Enemy e, float dist)
    {
        var feet = OpenWater(e.Center, dist, true);
        game.player.Place(feet, 0);
        yield return Wait(3);
        game.player.LookAt(e.Center);
        yield return Wait(2);
    }

    // A spot in the water 8 to 40 m from the ferry, turned to its hull, where the first thing in front is the hull 10 m away.
    static bool HullSpot(out Vector3 feet, out float yaw, out float pitch, out Vector3 hit)
    {
        var ferry = game.World.ferry;
        var renderers = ferry.GetComponentsInChildren<Renderer>();
        var bounds = renderers[0].bounds;
        foreach (var r in renderers) bounds.Encapsulate(r.bounds);
        var center = bounds.center;
        var p = game.player;
        feet = center;
        yaw = pitch = 0;
        hit = center;
        for (float reach = 8; reach <= 40; reach += 0.5f)
            for (int i = 0; i < 16; i++)
            {
                var at = center + Quaternion.Euler(0, i * 22.5f, 0) * Vector3.forward * reach;
                at.y = game.World.waterY - 2;
                p.Place(at, 0);
                p.LookAt(center);
                Physics.SyncTransforms();
                var forward = Quaternion.Euler(p.pitch, p.yaw, 0) * Vector3.forward;
                var first = Physics.RaycastAll(p.EyePosition, forward, 15, ~0, QueryTriggerInteraction.Ignore)
                    .Where(h => !h.collider.transform.IsChildOf(p.transform)).OrderBy(h => h.distance).FirstOrDefault();
                if (first.collider && first.distance > 9.5f && first.distance < 10.5f && first.collider.transform.IsChildOf(ferry))
                {
                    feet = at;
                    yaw = p.yaw;
                    pitch = p.pitch;
                    hit = first.point;
                    return true;
                }
            }
        return false;
    }
}
