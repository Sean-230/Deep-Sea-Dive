using DeepSeaDive.UI;
using UnityEngine;

namespace DeepSeaDive.Game
{
    // Oxygen and HP of the Tutorial diver (GDD 4.2, 7.1, 15.6): nothing kills before the swarm.
    public class Vitals : MonoBehaviour
    {
        public GameDirector game;
        public float oxygen = 1, hp = 100, maxHp = 100;
        const float HitShakeSeconds = 0.2f;
        float immune, breath, shake;    // breath: seconds left without oxygen; only a refill or a fresh tank restores it
        Vector2 shaken;                 // the view offset the last shake added, taken off again before the next
        bool gasping;

        public bool OutOfAir => gasping;
        // The screen darkens over the last seconds without oxygen.
        public float Darkness => gasping ? 0.95f * (1 - breath / game.data.noOxygenSeconds) : 0;

        public void ResetState()
        {
            oxygen = 1;
            hp = maxHp = game.data.hp;
            immune = 0;
            breath = game.data.noOxygenSeconds;
            gasping = false;
        }

        public void Tick(float dt)
        {
            immune -= dt;
            Shake(dt);
            if (oxygen > 0) breath = game.data.noOxygenSeconds;
            if (!game.player.Swimming || game.swarm.Active || !game.Diving)     // the sea around the island costs no air
            {
                if (gasping) game.ui.ShowMessage("", 0);     // made it: take the warning down
                gasping = false;
                return;
            }
            float use = dt / game.TankSeconds;
            oxygen = Mathf.Max(0, oxygen - use * (game.player.Fast ? game.data.fastOxygenFactor : 1));
            if (oxygen > 0) { gasping = false; return; }
            if (!gasping)
            {
                gasping = true;
                game.ui.ShowMessage(UIStrings.NoOxygen, breath);
                game.sound.Play("sfx_oksigen_habis");
            }
            breath -= dt;
            if (breath > 0) return;
            gasping = false;
            breath = game.data.noOxygenSeconds;     // brought round on deck
            game.ReturnToFerry();
        }

        // An enemy hit: immune for a moment, and never below 1. True when it landed, so the attacker can push the diver off.
        public bool Hit(float damage)
        {
            if (immune > 0) return false;
            immune = game.data.hitImmunity;
            hp = Mathf.Max(game.CurrentMode == GameDirector.Mode.Rowan ? 0 : 1, hp - damage);     // nothing kills in the Tutorial before the swarm
            game.sound.Play("sfx_terkena");
            game.ui.Hud.Hurt();
            shake = HitShakeSeconds;
            return true;
        }

        // A hit jolts the view for a fifth of a second; the offset is taken off before the next one is added, so the mouse still steers.
        void Shake(float dt)
        {
            var p = game.player;
            p.yaw -= shaken.x;
            p.pitch -= shaken.y;
            shake = Mathf.Max(0, shake - dt);
            shaken = shake > 0 ? Random.insideUnitCircle * 3 * (shake / HitShakeSeconds) : Vector2.zero;
            p.yaw += shaken.x;
            p.pitch += shaken.y;
        }

        // The swarm ignores immunity and kills.
        public void Bite(float damage)
        {
            hp = Mathf.Max(0, hp - damage);
            game.sound.Play("sfx_terkena");
        }
    }
}
