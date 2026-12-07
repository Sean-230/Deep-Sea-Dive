using System.Collections.Generic;
using UnityEngine;

namespace DeepSeaDive.Game
{
    // The mutant fish swarm (GDD 7.7). Tutorial: ever more fish, 10 damage every 1.5 s wherever the diver is, until death.
    // Rowan: five fish of 10 HP, 5 damage a bite; beaten fish swim off, and the ferry safe zone sends them all away.
    public class Swarm : MonoBehaviour
    {
        const float FishHp = 10, BiteReach = 2.5f, FleeSeconds = 2.5f;
        public GameDirector game;
        public bool Active { get; private set; }
        public bool Small { get; private set; }
        public int Count => fish.Count;
        public int Left { get { int n = 0; foreach (var h in health) if (h > 0) n++; return n; } }
        readonly List<Transform> fish = new List<Transform>();
        public IEnumerable<Vector3> Alive { get { for (int i = 0; i < fish.Count; i++) if (health[i] > 0) yield return fish[i].position; } }
        readonly List<Animator> animators = new List<Animator>();
        readonly List<float> health = new List<float>(), fled = new List<float>();
        readonly List<string[]> clips = new List<string[]>();      // each fish's swim and bite clip names
        float spawn, bite;

        public void Begin(bool small = false)
        {
            ResetState();
            Active = true;
            Small = small;
            bite = game.data.swarmInterval;
            for (int i = 0; i < game.data.swarmStart; i++) Add();
        }

        public void ResetState()
        {
            foreach (var f in fish) if (f) Destroy(f.gameObject);
            fish.Clear();
            animators.Clear();
            health.Clear();
            fled.Clear();
            clips.Clear();
            Active = Small = false;
        }

        // Every fish swims off (Rowan reached the ferry, or the Fragment is safe).
        public void Scatter()
        {
            for (int i = 0; i < health.Count; i++) health[i] = Mathf.Min(health[i], 0);
            Active = false;
        }

        // A weapon swing at the nearest fish in reach and in front. True if one was hit.
        public bool Strike(Vector3 origin, Vector3 forward, float reach, float damage)
        {
            if (!Active || !Small) return false;
            int best = -1;
            float near = float.MaxValue;
            for (int i = 0; i < fish.Count; i++)
            {
                if (health[i] <= 0) continue;
                var to = fish[i].position - origin;
                if (to.sqrMagnitude >= near || !Interaction.InMeleeSweep(origin, forward, fish[i].position, 0.3f, reach)) continue;
                near = to.sqrMagnitude;
                best = i;
            }
            if (best < 0) return false;
            health[best] -= damage;
            if (Left == 0) Active = false;
            return true;
        }

        // A thick cloud at once, close to the diver (the Tutorial's death shot).
        public void Burst(int count) { for (int i = 0; i < count; i++) Add(2.5f, 5); }

        void Add(float near = 6, float far = 10)
        {
            var from = game.player.Chest + Quaternion.Euler(Random.Range(-25f, 35f), Random.Range(0f, 360f), 0) * Vector3.forward * Random.Range(near, far);
            // The Tutorial's swarm is a mix: every second fish is another creature of the sea (the small ones that swim).
            var kinds = Small || fish.Count % 2 == 0 ? null : System.Array.FindAll(game.data.enemies, e => e.prefab && !e.floor && e.radius <= 1);
            var kind = kinds != null && kinds.Length > 0 ? kinds[Random.Range(0, kinds.Length)] : null;
            var go = Instantiate(kind ? kind.prefab : game.data.mutantFish, from, Quaternion.identity, game.World.transform);
            if (!Small && game.tutorial.Dying) go.transform.localScale *= 0.58f;
            clips.Add(kind ? new[] { kind.swimClip, kind.attackClip } : new[] { "renang", "gigit" });
            fish.Add(go.transform);
            animators.Add(go.GetComponentInChildren<Animator>());
            health.Add(FishHp);
            fled.Add(0);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (fish.Count == 0 || dt <= 0 || !game.World) return;
            if (Small && Active && game.InSafeZone(game.player.Chest)) Scatter();
            if (Active && !Small && fish.Count < game.data.swarmMax && (spawn -= dt) <= 0) { spawn = game.data.swarmGrowth; Add(); }
            var center = game.tutorial.Cinematic ? game.tutorial.SwarmCenter : game.player.EyePosition + Vector3.down * 0.2f;
            float speed = game.data.swimSpeed * (Small ? 0.9f : game.data.swarmSpeedFactor);
            for (int i = fish.Count - 1; i >= 0; i--)
            {
                if (health[i] <= 0)
                {
                    // beaten: away from the diver, then gone
                    var away = fish[i].position - center;
                    away = away.sqrMagnitude > 0.01f ? away.normalized : Vector3.forward;
                    fish[i].position += away * speed * 1.5f * dt;
                    fish[i].rotation = Quaternion.Slerp(fish[i].rotation, Quaternion.LookRotation(away), dt * 8);
                    if ((fled[i] += dt) < FleeSeconds) continue;
                    Destroy(fish[i].gameObject);
                    fish.RemoveAt(i); animators.RemoveAt(i); health.RemoveAt(i); fled.RemoveAt(i); clips.RemoveAt(i);
                    continue;
                }
                // Each fish circles on its own ring and darts in to bite.
                float a = Time.time * (1.2f + i % 5 * 0.25f) + i * 2.4f, ring = 0.7f + 1.3f * Mathf.Abs(Mathf.Sin(a * 0.7f));
                var goal = center + new Vector3(Mathf.Cos(a) * ring, Mathf.Sin(a * 1.7f + i) * 0.6f, Mathf.Sin(a) * ring);
                if (i % 3 == 0 && !game.tutorial.Cinematic)     // some stay in front of the mask, so the swarm is seen wherever the diver looks
                {
                    var view = game.view.transform;
                    goal = view.position + view.forward * (1.3f + 0.4f * Mathf.Sin(a * 0.9f)) + view.right * (Mathf.Cos(a) * 0.9f)
                        + view.up * (Mathf.Sin(a * 1.7f + i) * 0.45f);
                }
                var before = fish[i].position;
                fish[i].position = Vector3.MoveTowards(before, goal, speed * dt);
                var heading = ring < 1.1f ? center - fish[i].position : fish[i].position - before;
                if (heading.sqrMagnitude > 1e-5f) fish[i].rotation = Quaternion.Slerp(fish[i].rotation, Quaternion.LookRotation(heading), dt * 8);
                if (animators[i])
                {
                    var clip = Animator.StringToHash(clips[i][Vector3.Distance(fish[i].position, center) < 1.2f ? 1 : 0]);
                    if (animators[i].GetCurrentAnimatorStateInfo(0).shortNameHash != clip && !animators[i].IsInTransition(0) && animators[i].HasState(0, clip))
                        animators[i].CrossFadeInFixedTime(clip, 0.1f);
                }
            }
            if (!Active || game.vitals.hp <= 0 || (bite -= dt) > 0) return;
            bite += game.data.swarmInterval;
            if (Small)
            {
                bool close = false;
                for (int i = 0; i < fish.Count; i++) close |= health[i] > 0 && Vector3.Distance(fish[i].position, center) < BiteReach;
                if (close) game.vitals.Hit(GameDirector.SwarmBite);
                return;
            }
            // The last bite waits for the water.
            bool spare = !game.player.Swimming && !game.player.Climbing && game.vitals.hp <= game.data.swarmDamage;
            if (!spare) game.vitals.Bite(game.data.swarmDamage);
        }
    }
}
