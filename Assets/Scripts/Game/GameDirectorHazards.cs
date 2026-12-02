using System.Collections.Generic;
using DeepSeaDive.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DeepSeaDive.Game
{
    // The dive map's hazards act on a swimming diver (GDD 7.1, 8, 18): plastic clumps slow, a ghost net holds,
    // toxic water hurts, and a sunken wreck is where a shark gives up the chase (GDD 7.2).
    public partial class GameDirector
    {
        public const float NetHold = 2, NetRest = 4, PoisonEvery = 2, PoisonDamage = 5, ClumpSlow = 0.5f;

        Hazard[] hazards = new Hazard[0];
        WorldRoot hazardWorld;
        readonly Dictionary<Hazard, float> netFreeAt = new Dictionary<Hazard, float>();     // when a released net may catch again
        Hazard trapping, poisonFrom;
        float holdLeft, poisonIn;

        // The hazards of the loaded world, looked up again whenever the world changes.
        Hazard[] Hazards
        {
            get
            {
                if (hazardWorld != World)
                {
                    hazardWorld = World;
                    hazards = World ? World.GetComponentsInChildren<Hazard>() : new Hazard[0];
                    netFreeAt.Clear();
                }
                return hazards;
            }
        }

        public bool InWreck(Vector3 p)
        {
            foreach (var h in Hazards) if (h.type == "lorong" && h.Holds(p)) return true;
            return false;
        }

        // Runs before the diver moves. Only a diver swimming on a dive counts: not on deck, not while filming.
        void HazardsTick(float dt)
        {
            if (!(Diving && World && player.Swimming && !Filming && !tutorial.Dead))
            {
                Release(false);
                player.Slow = 1;
                player.Held = false;
                poisonFrom = null;
                return;
            }

            var chest = player.Chest;
            bool clump = false;
            Hazard net = null, poison = null;
            foreach (var h in Hazards)
            {
                if (!h.Holds(chest)) continue;
                if (h.type == "plastik") clump = true;
                else if (h.type == "jaring") net ??= h;
                else if (h.type == "racun") poison = h;
            }
            player.Slow = clump ? ClumpSlow : 1;

            if (trapping)
            {
                // Freed when the hold runs out, or at once by a click with the Dive Knife held (GDD 8).
                holdLeft -= dt;
                bool cut = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame
                    && inventory.Held && inventory.Held.data.id == "weapon_pisau";
                if (holdLeft <= 0 || cut) Release(true);
            }
            else if (net && Time.time >= (netFreeAt.TryGetValue(net, out var free) ? free : 0))
            {
                trapping = net;
                holdLeft = NetHold;
                ui.Hud.SetTangled(true);
            }

            // Toxic water: the warning once per entry, then damage every few seconds while inside.
            if (poison != poisonFrom)
            {
                poisonFrom = poison;
                poisonIn = PoisonEvery;
                if (poison) ui.ShowMessage(UIStrings.Poison, 4);
            }
            if (poison && (poisonIn -= dt) <= 0)
            {
                poisonIn = PoisonEvery;
                vitals.Bite(PoisonDamage);      // toxic water ignores the hit immunity
            }
            player.Held = trapping != null;
        }

        void Release(bool rested)
        {
            if (!trapping) return;
            if (rested) netFreeAt[trapping] = Time.time + NetRest;
            trapping = null;
            ui.Hud.SetTangled(false);
        }
    }
}
