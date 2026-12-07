using System.Collections;
using System.Linq;
using System;
using DeepSeaDive.Game;
using DeepSeaDive.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

// The hit feel (red tint, knock-back, attack timing, a sting that pushes the diver off) and the crate's lid and pop-out (GDD 5, 7.3).
// Headless: -executeMethod GameVerify.RunCombat -gameOut <folder>
public static partial class GameVerify
{
    public static void RunCombat()
    {
        SessionState.SetBool(Flag + ".combat", true);
        Run();
    }

    static bool Tinted(Enemy e)
    {
        var block = new MaterialPropertyBlock();
        return e.GetComponentsInChildren<Renderer>().Any(r => { r.GetPropertyBlock(block); return !block.isEmpty; });
    }

    static IEnumerator CombatChecks()
    {
        yield return Setup();
        yield return Button("Tutorial");
        yield return Pause("Skip Tutorial");
        yield return Story(null);
        yield return Rowan("after Skip Tutorial");
        keepAlive = true;           // a creature's sting must not end the run

        yield return Sail(0);
        var knife = WorldItem.Make(game.data.Item("weapon_pisau"), game.World.transform, game.player.transform.position);
        bool took = game.inventory.PickUp(knife);
        Check(took && game.Holding("weapon_pisau"), "the Dive Knife is in hand");
        if (took) game.inventory.Select(Array.IndexOf(game.inventory.slots, knife));
        var puffer = game.Enemies.FirstOrDefault(e => e.data.id == "enemy_ikan_buntal");
        if (!puffer) { Check(false, "a puffer on Plastic Cove"); yield break; }

        Note("knife: a landed hit pushes the puffer back, tints it and bursts bubbles");
        yield return Standoff(puffer, 1.2f);       // the knife reaches 1 m past the puffer's edge
        float hp = puffer.Hp;
        float near = Vector3.Distance(puffer.Center, game.player.Chest);
        // The press, then the picture within the 0.15 s tint (Click() alone waits too long for that).
        InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
        yield return Wait(2);
        Check(Mathf.Approximately(puffer.Hp, hp), "the target takes no damage during knife windup");
        yield return Until(() => puffer.Hp < hp, "the knife deals damage as the blade sweeps forward", 0.6f);
        Check(puffer.Hp < hp, $"knife at 1.2 m: HP {hp} to {puffer.Hp}");
        Check(Tinted(puffer), "the puffer is tinted red right after the hit");
        yield return Shot("combat_hit");
        InputSystem.QueueStateEvent(mouse, new MouseState());
        yield return Wait(2);
        yield return Seconds(0.4f);
        float far = Vector3.Distance(puffer.Center, game.player.Chest);
        Check(far - near >= 1.5f, $"the puffer is knocked back {far - near:F2} m within 0.4 s (from {near:F2} m)");
        Check(!Tinted(puffer), "the red tint is gone 0.4 s after the hit");
        yield return Seconds(0.3f);
        Check(Time.timeScale == 1, $"hits leave the controls and clock at normal speed (timeScale {Time.timeScale})");

        Note("sting: the screen flashes red and the diver is pushed off");
        yield return Lure(puffer.Center, 2.5f);
        Vector3 before = game.player.transform.position;
        bool hurt = false;
        for (int i = 0; i < 900 && !hurt; i++)
        {
            before = game.player.transform.position;
            yield return null;
            hurt = game.ui.Hud.hurtFlash.color.a > 0.2f;
        }
        Check(hurt, "the puffer stings the diver, and the screen flashes red");
        Check(game.ui.Hud.hurtFlash.color.a > 0.2f, $"HurtFlash alpha right after the sting: {game.ui.Hud.hurtFlash.color.a:F2}");
        yield return Shot("combat_hurt");
        yield return Seconds(0.5f);
        float moved = Vector3.Distance(game.player.transform.position, before);
        Check(moved >= 0.8f, $"the diver is knocked back {moved:F2} m within 0.5 s");
        keepAlive = false;

        Note("crate: the lid lifts while E is held, then it swings open and the junk pops out");
        var box = game.Containers.FirstOrDefault(b => b && !b.Opened && b.contents.Count > 0);
        if (!box) { Check(false, "a container with junk on Plastic Cove"); yield break; }
        var center = box.Center;
        game.player.Place(OpenWater(center, 1), 0);
        yield return Wait(3);
        game.player.LookAt(center);
        yield return Wait(2);
        var rest = box.transform.localRotation;
        Check(Vector3.Distance(game.player.Chest, center) <= game.data.interactRange + 0.7f, "the diver is within reach of the crate");
        Hold(Key.E);
        yield return Seconds(1);
        Check(!box.Opened && box.Open > 0.1f && box.Open < 0.5f, $"1 s of E: lid {box.Open:F2} open, crate not opened yet");
        Check(Quaternion.Angle(box.transform.localRotation, rest) > 0.01f, "the crate rocks while it is worked on");
        yield return Until(() => box.Opened, "the crate opens while E is held", 4);
        Hold();
        yield return Seconds(0.2f);
        yield return Shot("crate_open");
        yield return Seconds(1);
        Check(box.Opened && box.Open >= 1 && box.Open < 1.2f, $"crate open: lid {box.Open:F2}, swung past fully open and settled");
        Check(Quaternion.Angle(box.transform.localRotation, rest) < 0.5f, "the crate is back at rest");
        int off = 0;
        for (int i = 0; i < box.Junk.Count; i++)
            if (Vector3.Distance(box.Junk[i].transform.position, box.Spots[i]) > 0.1f) off++;
        Check(box.Junk.Count > 0 && off == 0, $"{box.Junk.Count} pieces popped out, {off} not at their spot");

        yield return Seconds(1);
        Check(ui.Current == UIScreenId.Hud, "back on the Hud after the crate");
    }
}
