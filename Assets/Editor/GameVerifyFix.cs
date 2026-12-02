using System.Collections;
using System.Linq;
using System.Reflection;
using DeepSeaDive.Game;
using UnityEngine;
using Step = DeepSeaDive.Game.TutorialSystem.Step;

// Checks for the stun, steering and empty tank rules, on the Tutorial dive map.
public static partial class GameVerify
{
    static IEnumerator Fixes()
    {
        Note("stunned fish, swimming around things, the empty tank");
        yield return Button("Tutorial");
        yield return ToTravel("Flare");
        yield return AtStep(Step.T6, 12);
        var fish = game.enemy;

        fish.Damage(1000, 0, Vector3.zero);
        yield return Seconds(1);
        var stars = fish.transform.Find("Dizzy");
        fish.Damage(1000, 0, Vector3.zero);
        Check(fish.Stunned && fish.Hp == 0 && stars.gameObject.activeSelf, "stunned at 0 HP, further hits do nothing");
        float turn = stars.eulerAngles.y;
        yield return Wait(3);
        // Seen from the side, a little below.
        var look = fish.Center;
        game.player.Place(look + new Vector3(0, -1.5f, -2.2f), 0);
        yield return Wait(3);
        game.player.LookAt(look + Vector3.up * 0.25f);
        yield return Wait(2);
        yield return Shot("stunned_side");
        var home = Point(PointId.FerrySpawn);
        game.player.Place(home.position + Vector3.up * 0.05f, home.eulerAngles.y);     // back on deck
        Check(Mathf.Abs(Mathf.DeltaAngle(turn, stars.eulerAngles.y)) > 5, "the stars spin");
        yield return Seconds(fish.data.stunSeconds - 3);
        Check(fish.Stunned, "still stunned just before the time is up");
        yield return Seconds(3);
        Check(!fish.Stunned && fish.Hp == fish.data.hp && !stars.gameObject.activeSelf && fish.transform.up.y > 0.7f, "it comes round with full HP");

        // A wall straight between the fish and its goal, in open water well away from the ferry.
        fish.enabled = false;
        var middle = game.SafeCenter + new Vector3(0, 0, 22);
        middle.y = game.World.waterY - 5;
        var from = middle + Vector3.back * 3;
        var goal = middle + Vector3.forward * 3;
        var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.transform.SetParent(game.World.transform);
        wall.transform.position = middle;
        wall.transform.localScale = new Vector3(3, 2.5f, 0.4f);
        fish.transform.position = from;
        Physics.SyncTransforms();
        var swim = typeof(Enemy).GetMethod("Swim", BindingFlags.NonPublic | BindingFlags.Instance);
        var solid = wall.GetComponent<BoxCollider>();
        float closest = 99;
        int frames = 0;
        while (Vector3.Distance(fish.transform.position, goal) > 0.3f && frames++ < 600)
        {
            swim.Invoke(fish, new object[] { goal, 1.8f, 1f / 30 });
            closest = Mathf.Min(closest, Vector3.Distance(fish.transform.position, solid.ClosestPoint(fish.transform.position)));
        }
        Check(frames < 600 && closest > fish.data.radius * 0.5f, $"the fish swims around a wall ({frames} frames, closest {closest:0.00} m)");
        Object.Destroy(wall);
        fish.transform.position = from + Vector3.up * 2;
        fish.enabled = true;
        fish.Damage(1000, 0, Vector3.zero);     // out of the way for the next check

        // The new hand rules, seen on deck.
        foreach (var id in new[] { "junk_tv", "junk_kotak_hitam" })
        {
            yield return Beside(PointId.FerrySpawn);
            yield return Aim(game.player.EyePosition + new Vector3(0, -1, -6));
            var item = WorldItem.Make(game.data.Item(id), game.World.transform, game.player.Chest);
            Check(game.inventory.PickUp(item), "picked up " + id);
            yield return Seconds(1);
            Check(game.inventory.bag.Contains(item) && !game.inventory.twoHanded, id + " goes into the bag");
            yield return Shot("hold_" + id);
            game.inventory.Drop();
            yield return Seconds(0.5f);
        }

        // Out of air, back to the ferry, in again: the ten seconds are not handed out anew.
        yield return DiveIn();
        game.vitals.oxygen = 0.001f;
        yield return Until(() => game.vitals.OutOfAir, "out of air", 3);
        yield return Seconds(4);      // leaves time to reach the ladder
        yield return Climb();
        yield return Seconds(2);
        Check(!game.vitals.OutOfAir && game.fade.alpha < 0.05f, "on deck the warning clears");
        yield return DiveIn();
        float entered = Time.time;
        yield return Until(() => !game.player.Swimming, "blacks out again without a refill", 8);
        Check(Time.time - entered < 7, $"only the rest of the air was left ({Time.time - entered:0.0} s)");
        yield return Beside(PointId.RefillRack);
        yield return Press(UnityEngine.InputSystem.Key.E);
        yield return DiveIn();
        yield return Seconds(8);
        Check(game.player.Swimming && game.vitals.oxygen > 0.9f, "a refill puts it right");
        yield return Pause("Quit to Menu");
        yield return Menu("after the new checks");
    }
}
