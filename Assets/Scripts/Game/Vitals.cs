using DeepSeaDive.UI;
using UnityEngine;

namespace DeepSeaDive.Game
{
    // Oxygen and HP of the Tutorial diver (GDD 4.2, 7.1, 15.6): nothing kills before the swarm.
    public class Vitals : MonoBehaviour
    {
        public GameDirector game;
        public float oxygen = 1, hp = 100, maxHp = 100;
        float immune, breath, beat;     // breath: seconds left without oxygen; only a refill or a fresh tank restores it
        Vector2 shaken;                 // the view offset the last shake added, taken off again before the next
        bool gasping;
        // Screen shake as "trauma" (0..1): the shake grows with its square and dies away on its own, so big hits shake much more than small ones.
        public float Trauma { get; private set; }
        public float RollShake { get; private set; }
        public Vector3 PosShake { get; private set; }
        public void AddTrauma(float amount) => Trauma = Mathf.Min(1, Trauma + amount);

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
            Trauma = RollShake = 0;
            PosShake = Vector3.zero;
        }

        public void Tick(float dt)
        {
            immune -= dt;
            Shake(dt);
            // Low health: a heartbeat and a small shudder with every beat, like a pounding pulse.
            if (game.Diving && hp > 0 && hp < maxHp * 0.3f && (beat -= dt) <= 0)
            {
                beat = 0.95f;
                game.sound.Play("sfx_heart");
                AddTrauma(0.1f);
            }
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
        public bool Hit(float damage, Vector3? from = null)
        {
            if (immune > 0) return false;
            immune = game.data.hitImmunity;
            hp = Mathf.Max(game.CurrentMode == GameDirector.Mode.Rowan ? 0 : 1, hp - damage);     // nothing kills in the Tutorial before the swarm
            game.sound.Play("sfx_terkena");
            game.ui.Hud.Hurt();
            AddTrauma(0.45f + Mathf.Clamp01(damage / 40f) * 0.4f);
            if (from.HasValue)
            {
                // A red arrow at the screen edge points at whatever struck: the angle from where the diver faces, clockwise.
                var d = from.Value - game.player.transform.position;
                d.y = 0;
                if (d.sqrMagnitude > 0.01f) game.ui.Hud.HurtFrom(Vector3.SignedAngle(Quaternion.Euler(0, game.player.yaw, 0) * Vector3.forward, d, Vector3.up));
            }
            return true;
        }

        // The view shakes with noise: yaw and pitch up to 7 degrees, a roll and a small camera jolt. The offset is taken off before the
        // next one is added, so the mouse still steers.
        void Shake(float dt)
        {
            var p = game.player;
            p.yaw -= shaken.x;
            p.pitch -= shaken.y;
            Trauma = Mathf.Max(0, Trauma - dt * 1.3f);
            float power = Trauma * Trauma, t = Time.unscaledTime * 28;
            float Noise(float seed) => (Mathf.PerlinNoise(t, seed) - 0.5f) * 2;
            shaken = new Vector2(Noise(1), Noise(7)) * 7 * power;
            RollShake = Noise(13) * 9 * power;
            PosShake = new Vector3(Noise(19), Noise(23), Noise(29)) * 0.08f * power;
            p.yaw += shaken.x;
            p.pitch += shaken.y;
        }

        // The swarm ignores immunity and kills.
        public void Bite(float damage)
        {
            hp = Mathf.Max(0, hp - damage);
            game.sound.Play("sfx_terkena");
            AddTrauma(0.3f);
        }
    }
}
