using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DeepSeaDive.Game;
using DeepSeaDive.UI;
using UnityEngine;
using UnityEngine.InputSystem;

// The bag by weight, a container on the seabed and steering the ferry, on Rowan's first dive.
public static partial class GameVerify
{
    static IEnumerator Features()
    {
        var inv = game.inventory;
        Note("the bag");
        Check(game.BagCapacity == GameDirector.StartBag, "the bag starts at " + GameDirector.StartBag + " pieces");
        game.netBag = true;
        var sturdy = ui.View<UpgradeView>().entries.First(e => e.name == UIStrings.SturdyBag2);
        sturdy.owned = true;
        Check(game.BagCapacity == GameDirector.StartBag + 2 + 2, "Net Bag and Sturdy Bag 2 add 4 pieces: " + game.BagCapacity);
        game.netBag = sturdy.owned = false;
        var anchors = Enumerable.Range(0, GameDirector.StartBag + 1).Select(_ => WorldItem.Make(game.data.Item("junk_jangkar"), game.World.transform, game.SafeCenter)).ToList();
        Mark();
        int taken = anchors.Count(a => inv.PickUp(a));
        yield return Wait(2);
        Check(taken == GameDirector.StartBag && inv.Load == GameDirector.StartBag && messages.Contains(UIStrings.BagFull), $"five pieces fill the bag; the sixth is refused ({taken}, load {inv.Load})");
        Check(Mathf.Abs(inv.SpeedFactor - 0.75f) < 0.01f, "a full bag swims at 75%: " + inv.SpeedFactor);
        foreach (var a in anchors) if (a) inv.Consume(a);
        Check(inv.Load == 0 && Mathf.Approximately(inv.SpeedFactor, 1), "empty again");

        Note("a container");
        var box = game.Containers.OrderBy(b => Vector3.Distance(b.transform.position, game.SafeCenter)).First();
        int before = box.contents.Count, loose = JunkInWorld(0);
        var c = box.Center;
        var side = new Vector3(c.x - game.SafeCenter.x, 0, c.z - game.SafeCenter.z).normalized;
        game.player.Place(c - side * 1.6f + Vector3.up * 0.2f - Vector3.up * PlayerController.EyeHeight, 0);
        LookAt(c);
        yield return Wait(4);
        LookAt(c);
        yield return Wait(2);
        Check(Prompt == UIStrings.OpenLoot.Replace("{item}", box.title), "hold-E prompt: " + Prompt);
        yield return Shot("container_closed");
        Mark();
        Hold(Key.E);
        yield return Seconds(1);
        Check(!box.Opened && box.Progress > 0.3f, "the lid starts to open");
        Hold();
        yield return Wait(3);
        Check(box.Progress == 0, "letting go closes it");
        LookAt(c);
        Hold(Key.E);
        yield return Seconds(LootBox.OpenSeconds + 0.4f);
        Hold();
        yield return Seconds(1.5f);
        Check(box.Opened && box.contents.Count == 0 && JunkInWorld(0) == loose + before && heard.Contains("sfx_loot_buka"),
            $"opened after 2 s: {before} pieces drop out");
        yield return Shot("container_open");

        // A container is solid: the diver stops in front of a closed one, and the junk spills out beside it, not inside it.
        Note("containers are solid");
        Check(game.Containers.Count > 0 && game.Containers.All(b => b.GetComponentsInChildren<BoxCollider>().Count(c => c.enabled && !c.isTrigger) == 1
            && !b.GetComponentsInChildren<Transform>().Where(t => t.name.EndsWith("_tutup")).Any(t => t.GetComponentInChildren<Collider>())),
            "every container has one solid body box and a lid with no collider");
        var solid = game.Containers.First(b => !b.Opened);
        var wall = solid.GetComponent<BoxCollider>();
        var sc = solid.Center;
        var away = new Vector3(sc.x - game.SafeCenter.x, 0, sc.z - game.SafeCenter.z).normalized;
        var stand = sc - away * 3;
        game.player.Place(new Vector3(stand.x, sc.y - 1.1f, stand.z), 0);      // chest at the container's middle height
        LookAt(sc);
        yield return Wait(4);
        LookAt(sc);
        Hold(Key.W);
        yield return Seconds(3);
        Hold();
        var chest = game.player.Chest;
        // ClosestPoint, not bounds.Contains: the box is turned, and its world bounds are much bigger than the box.
        Check(Vector3.Distance(chest, wall.ClosestPoint(chest)) >= 0.2f,
            $"the diver stops in front of a closed container ({Vector3.Distance(chest, wall.ClosestPoint(chest)):0.00} m from it)");
        yield return Shot("container_solid");
        int pieces = solid.contents.Count;
        var items = new HashSet<WorldItem>(Loose());
        solid.Work(10);
        game.OpenContainer(solid);
        yield return Seconds(1.5f);
        var dropped = Loose().Where(i => !items.Contains(i) && Flat(i.transform.position, sc) < 6).ToList();
        Check(dropped.Count == pieces && pieces > 0 && dropped.All(i => Vector3.Distance(i.transform.position, wall.ClosestPoint(i.transform.position)) > 0.01f),
            $"{dropped.Count} of {pieces} pieces drop outside the container's box");

        Note("steering");
        yield return Stand(PointId.Helm);
        Check(Prompt == UIStrings.TakeHelm, "helm prompt: " + Prompt);
        yield return Press(Key.E);
        Check(game.Steering && !game.player.gameObject.activeSelf, "at the helm");
        var ship = game.World.ferry;
        var start = ship.position;
        float heading = ship.eulerAngles.y;
        var stored = game.inventory.cargo.First();
        Hold(Key.W, Key.D);
        yield return Seconds(4);
        Hold(Key.W);
        yield return Seconds(1);
        Check(ui.Hud.prompt.Value == UIStrings.SteerHint, "steering hint: " + ui.Hud.prompt.Value);
        yield return Shot("steer_third_person");
        Hold();
        Check(Vector3.Distance(ship.position, start) > 3 && Mathf.Abs(Mathf.DeltaAngle(heading, ship.eulerAngles.y)) > 5
            && game.AtCargo(stored.transform.position), $"the ferry moves and turns, the cargo rides along ({Vector3.Distance(ship.position, start):0.0} m)");
        // Straight at the edge of the map: it stops before the edge.
        ship.rotation = Quaternion.LookRotation(Vector3.forward);
        var edge = game.World.halfExtent.y - 12f;
        ship.position = new Vector3(game.World.transform.position.x, ship.position.y, game.World.transform.position.z + edge);
        Physics.SyncTransforms();
        Mark();
        Hold(Key.W);
        yield return Seconds(4);
        Hold();
        float limit = game.World.transform.position.z + game.World.halfExtent.y - 10f;
        Check(ship.position.z <= limit + 0.01f && messages.Contains(UIStrings.FerryBlocked), $"the map's edge stops it ({ship.position.z:0.0} of {limit:0.0})");
        ship.SetPositionAndRotation(start + Vector3.right * 4, Quaternion.Euler(0, heading, 0));
        Physics.SyncTransforms();
        yield return Press(Key.E);
        yield return Wait(3);
        Check(!game.Steering && game.player.gameObject.activeSelf && !game.player.Swimming, "E leaves the helm, standing on deck");
    }
}
