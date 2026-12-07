using UnityEngine;

namespace DeepSeaDive.Game
{
    // The Plastic Puffer: patrol, alert, chase, attack, return (GDD 7.5), HP and stun (7.3).
    // shortcut: steers around one obstacle at a time; a maze of wreck corridors would need real path finding.
    public class Enemy : MonoBehaviour
    {
        public enum State { Patrol, Alert, Chase, Attack, Return, Stunned }

        public GameDirector game;
        public EnemyData data;
        public State Current { get; private set; }
        public float Hp { get; private set; }
        public bool HasAlerted { get; private set; }
        public bool Stunned => Current == State.Stunned;
        public bool Unaware => Current == State.Patrol;       // has not noticed the diver: a sneak attack
        public bool Chasing => Current == State.Chase || Current == State.Attack;
        public Vector3 Center => transform.position;
        string ChaseClip => data.chaseClip != "" ? data.chaseClip : data.swimClip;
        Animator animator;
        Vector3 home;
        const float AimLockSeconds = 0.2f, WindupSeconds = 0.45f, LungeSeconds = 0.22f, AttackRecovery = 0.38f;
        float time, stagger, nextAttack, calm, retreat;
        Vector3 lungeDirection;
        float lungeRemaining;
        bool aimLocked;
        Transform dizzy;        // the cartoon stars, part of the prefab
        bool approaching, struck;
        float lure;             // seconds left of a flare's pull (GDD 17.5)
        Vector3 lureAt;
        // Hit feel: a red tint, a scale punch and a short knock-back that stops at a wall (the Minecraft-style hit).
        const float TintSeconds = 0.15f, PunchSeconds = 0.2f, KnockSeconds = 0.25f, KnockMeters = 2.5f;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly Color HitTint = new Color(1, 0.25f, 0.2f), WarnTint = new Color(1, 0.65f, 0.15f), BubbleColor = new Color(0.9f, 0.97f, 1, 0.8f);
        static Material puffMaterial;
        Renderer[] looks;
        MaterialPropertyBlock tint;
        Vector3 baseScale, knockDir;
        float flash, punch, knockU = 1;     // knockU 1 = not knocked back
        // Ids a flare does not pull (GDD 17.5): the urchin is immune anyway, the others never chase.
        static readonly string[] Unmoved = { "enemy_bulu_babi", "enemy_cacing_drum", "enemy_pari_oli" };

        public void Init(GameDirector director, EnemyData stats)
        {
            game = director;
            data = stats;
            Hp = data.hp;
            animator = GetComponentInChildren<Animator>();
            dizzy = transform.Find("Dizzy");
            if (dizzy) dizzy.gameObject.SetActive(false);
            looks = GetComponentsInChildren<Renderer>();
            tint = new MaterialPropertyBlock();
            baseScale = transform.localScale;
            // Hovers above whatever is under the spawn point; floor creatures sit on the seabed.
            var at = transform.position;
            float ground = game.Ground(at + Vector3.up * 2, at.y);
            at.y = data.floor ? ground + 0.05f : Mathf.Max(at.y, ground + 1.2f);
            home = transform.position = Keep(at);
            Set(State.Patrol, data.swimClip);
        }

        // Tutorial T8: swim up to the diver even from outside detection range.
        public void Approach(bool on) => approaching = on;

        // A flare pulls this creature to 'at' for 'seconds'; it swims round the flare and does not attack meanwhile.
        public void Distract(Vector3 at, float seconds)
        {
            if (data.immune || System.Array.IndexOf(Unmoved, data.id) >= 0) return;
            lure = seconds;
            lureAt = at;
            approaching = false;
            Set(State.Return, data.swimClip);
        }

        void Set(State state, string clip)
        {
            Current = state;
            time = 0;
            if (animator) animator.CrossFadeInFixedTime(clip, 0.15f, 0, 0);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0 || !game) return;
            time += dt;
            Feel(dt);
            if (Stunned) { Reel(dt); return; }
            if (knockU < 1) return;     // knocked back: no swimming or striking until it lands
            if (lure > 0)
            {
                // An eel stays within its leash even when the flare lies beyond it.
                lure -= dt;
                var goal = lureAt + new Vector3(Mathf.Cos(time), 0, Mathf.Sin(time)) * 2;
                if (Vector3.Distance(goal, home) > data.leash) goal = home + (goal - home).normalized * data.leash;
                Swim(goal, data.chaseSpeed, dt);
                if (lure <= 0) Set(State.Return, data.swimClip);
                return;
            }
            var target = game.player.Chest;
            float distance = Vector3.Distance(target, transform.position);
            // Only a diver in the water outside the ferry safe zone is prey.
            // A shark hides in a sunken wreck: a diver inside one is no longer prey (GDD 7.2).
            bool prey = game.player.Swimming && !game.InSafeZone(target) && !game.swarm.Active && !(data.id == "enemy_hiu" && game.InWreck(target));
            nextAttack -= dt;
            if (Chasing || Current == State.Alert) calm = 0;
            else if ((calm += dt) >= data.healAfter) Hp = data.hp;
            if ((stagger -= dt) > 0) return;
            if (retreat > 0)
            {
                // Hit and run: after a strike it backs off for a moment before it comes again.
                retreat -= dt;
                Swim(transform.position + (transform.position - target).normalized * 2, data.chaseSpeed, dt);
                return;
            }

            switch (Current)
            {
                case State.Patrol:
                    if (data.chases && prey && distance <= data.detectRange) Alert();
                    else if (!data.chases && prey && distance <= Reach && nextAttack <= 0 && HighEnough(target) && HasAttackOpening(target)) Strike();
                    else if (approaching && game.player.Swimming) Swim(target, data.chaseSpeed, dt);   // waits at the zone edge
                    else
                    {
                        float a = Time.time * 0.35f;
                        var wander = new Vector3(Mathf.Sin(a), Mathf.Sin(a * 2) * 0.2f, Mathf.Cos(a));
                        if (data.patrolRadius > 0) Swim(home + wander * data.patrolRadius, data.patrolSpeed, dt);
                        else Face(transform.position + wander, dt);     // a stationary creature only turns
                    }
                    break;
                case State.Alert:
                    Face(target, dt);
                    if (!prey) Set(State.Return, data.swimClip);
                    else if (time >= data.alertSeconds) Set(State.Chase, ChaseClip);
                    break;
                case State.Chase:
                    if (!prey || distance > data.giveUpRange || Vector3.Distance(transform.position, home) > data.leash) Set(State.Return, data.swimClip);
                    else if (distance <= data.attackRange && nextAttack <= 0 && HasAttackOpening(target)) Strike();
                    else if (distance > data.attackRange * 0.8f) Swim(target, distance <= data.lungeRange && data.lungeSpeed > 0 ? data.lungeSpeed : data.chaseSpeed, dt);
                    else Face(target, dt);
                    break;
                case State.Attack:
                    AttackTick(dt, target, prey);
                    break;
                case State.Return:
                    // A diver past the leash is out of reach: going after it again would only turn back at once.
                    if (data.chases && prey && distance <= data.detectRange && Vector3.Distance(target, home) <= data.leash) Alert();
                    else
                    {
                        Swim(home, data.chaseSpeed, dt);
                        if (Vector3.Distance(transform.position, home) < 0.3f) Set(State.Patrol, data.swimClip);
                    }
                    break;
            }
        }

        // How far it reacts: a spitter has its own reach (GDD 17.5).
        float Reach => data.strikeRange > 0 ? data.strikeRange : data.attackRange;

        // The Pari Oli spits only at a diver more than 2 m above the seabed (GDD 17.5).
        bool HighEnough(Vector3 target) =>
            data.strikeRange <= 0 || game.player.transform.position.y - game.Ground(target, game.World.seabedY) > 2;

        void Alert()
        {
            HasAlerted = true;
            approaching = false;
            Set(State.Alert, data.alertClip);
            game.sound.Play("sfx_waspada");
            if (data.alertSound != "") game.sound.Play(data.alertSound);
            game.tutorial.EnemyAlerted();
        }

        bool HasAttackOpening(Vector3 target)
        {
            int attacking = 0;
            foreach (var creature in game.Enemies)
                if (creature && creature.Current == State.Attack && (creature.Center - target).sqrMagnitude < 100 && ++attacking >= 2)
                    return false;
            return Interaction.ClearAttackLine(Center, target);
        }

        void Strike()
        {
            nextAttack = data.attackInterval;
            struck = aimLocked = false;
            Set(State.Attack, data.attackClip);
            Flash(WarnTint, WindupSeconds);
        }

        void AttackTick(float dt, Vector3 target, bool prey)
        {
            if (!prey) { Set(State.Return, data.swimClip); return; }
            bool lunges = data.chases && !data.floor;
            if (!aimLocked) Face(target, dt);
            if (lunges && !aimLocked && time >= AimLockSeconds)
            {
                // Lock partway through the tell so the diver has time to move before the lunge arrives.
                aimLocked = true;
                var toward = target - Center;
                lungeDirection = toward.normalized;
                lungeRemaining = Mathf.Max(0, toward.magnitude - Mathf.Max(0.3f, data.radius * 0.35f));
            }
            if (time < WindupSeconds) return;
            float contact = WindupSeconds + (lunges ? LungeSeconds : 0);
            if (lunges && !struck)
            {
                float lungeTime = Mathf.Max(0, Mathf.Min(time, contact) - Mathf.Max(time - dt, WindupSeconds));
                float step = Mathf.Min(lungeRemaining, lungeTime * 9);
                if (step > 0 && !Obstructed(lungeDirection, step))
                {
                    transform.position = Keep(Center + lungeDirection * step);
                    lungeRemaining -= step;
                }
            }
            if (!struck && time >= contact)
            {
                struck = true;
                var toward = target - Center;
                float hitReach = lunges ? data.radius + 0.6f : Reach + 0.25f;
                if (toward.magnitude <= hitReach && Interaction.ClearAttackLine(Center, target))
                {
                    if (game.vitals.Hit(data.damage, Center))
                        game.player.Knock(new Vector3(toward.x, 0, toward.z).normalized * 5);
                    if (data.strikeRange > 0) game.ui.Hud.ShowOil(4);
                }
            }
            if (time < contact + AttackRecovery) return;
            Set(data.chases ? State.Chase : State.Patrol, data.chases ? ChaseClip : data.swimClip);
            if (data.chases) retreat = 0.5f;
        }

        void Face(Vector3 point, float dt)
        {
            var d = point - transform.position;
            if (d.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d), dt * 6);
        }

        // Knocked out: belly up, slowly spinning, stars circling above, until it comes round with full HP.
        void Reel(float dt)
        {
            var flipped = Quaternion.Euler(0, time * 110, 180);
            transform.rotation = Quaternion.Slerp(transform.rotation, flipped, dt * 6);
            transform.position = Keep(transform.position + Vector3.up * (Mathf.Cos(time * 2.2f) * 0.12f * dt));
            PlaceStars();
            if (time < data.stunSeconds) return;
            if (dizzy) dizzy.gameObject.SetActive(false);
            Hp = data.hp;
            Set(State.Return, data.swimClip);
        }

        void PlaceStars()
        {
            if (!dizzy) return;
            // Upright above the fish however the fish itself is turned.
            dizzy.SetPositionAndRotation(transform.position + Vector3.up * (data.radius + 0.2f), Quaternion.Euler(0, time * 260, 0));
        }

        void Swim(Vector3 point, float speed, float dt)
        {
            if (data.floor) point.y = game.Ground(point + Vector3.up * 2, point.y) + 0.05f;
            Face(point, dt);
            var to = point - transform.position;
            float far = to.magnitude, step = Mathf.Min(speed * dt, far);
            if (far < 1e-4f) return;
            var ahead = to / far;
            var side = Vector3.Cross(Vector3.up, ahead).normalized;
            if (side == Vector3.zero) side = Vector3.right;
            // Straight at the goal unless something solid is in the way; then over it, or past one side.
            foreach (var way in new[] { ahead, Turn(ahead, Vector3.up, 45), Turn(ahead, Vector3.up, 80), Turn(ahead, side, 50),
                                        Turn(ahead, -side, 50), side, -side })
            {
                var next = Keep(transform.position + way * step);
                if ((next - transform.position).magnitude < step * 0.3f || Obstructed(way, Mathf.Min(far, 1.2f))) continue;
                if (data.floor) next.y = Mathf.Min(next.y, game.Ground(next + Vector3.up * 2, next.y) + 0.05f);     // back down after climbing over something
                transform.position = next;
                return;
            }
        }

        static Vector3 Turn(Vector3 from, Vector3 to, float degrees) => Vector3.RotateTowards(from, to, degrees * Mathf.Deg2Rad, 0);

        bool Obstructed(Vector3 way, float length)
        {
            // A hit at distance 0 is something already touching: ignored, so the fish can always get out again.
            foreach (var hit in Physics.SphereCastAll(transform.position, data.radius * 0.8f, way, length, ~0, QueryTriggerInteraction.Ignore))
                if (hit.distance > 0 && hit.collider.transform != game.player.transform && !hit.collider.GetComponentInParent<WorldItem>()
                    && !hit.collider.GetComponentInParent<Enemy>()
                    && !(data.floor && hit.normal.y > 0.5f))     // a floor creature slides over the sand, not into it
                    return true;
            return false;
        }

        // Stays in the water, on the map and out of the ferry safe zone.
        Vector3 Keep(Vector3 p)
        {
            var world = game.World;
            p = game.Clamp(p, 1);
            var from = p - game.SafeCenter;
            from.y = 0;
            if (from.magnitude < game.data.safeZone)
            {
                var edge = (from.sqrMagnitude > 0.01f ? from.normalized : Vector3.forward) * game.data.safeZone;
                p = new Vector3(game.SafeCenter.x + edge.x, p.y, game.SafeCenter.z + edge.z);
            }
            p.y = Mathf.Clamp(p.y, world.seabedY + (data.floor ? 0.02f : data.radius + 0.1f), world.waterY - data.radius - 0.3f);
            return p;
        }

        public void Damage(float amount, float stun, Vector3 push)
        {
            if (Stunned || data.immune) return;
            Hp -= amount;
            // A heal (the tests top creatures up with a negative amount) gets no tint, push or bubbles.
            var at = transform.position + (game.player.Chest - transform.position).normalized * data.radius;
            if (amount > 0)
            {
                Flash();
                Shove(push.sqrMagnitude > 0 ? push : transform.position - game.player.Chest);
                Burst(at, Hp <= 0 ? 24 : 8, Hp <= 0 ? 0.18f : 0.1f, BubbleColor);
            }
            if (Hp <= 0)
            {
                Hp = 0;
                approaching = false;
                Set(State.Stunned, data.stunClip);
                if (dizzy) dizzy.gameObject.SetActive(true);
                PlaceStars();
                game.sound.Play("sfx_musuh_pingsan");
                return;
            }
            stagger = Mathf.Max(stagger, stun);
            if (amount > 0 && Current == State.Attack)
            {
                // A clean hit interrupts the tell or lunge and leaves time to swim away.
                nextAttack = Mathf.Max(nextAttack, 0.85f);
                Set(data.chases ? State.Chase : State.Patrol, data.chases ? ChaseClip : data.swimClip);
                return;
            }
            if (!data.chases) return;
            // Hit it and it fights back at once: no alert pause, no backing off, the next strike comes soon.
            retreat = 0;
            nextAttack = Mathf.Min(nextAttack, 0.4f);
            if (Current == State.Patrol || Current == State.Return || Current == State.Alert)
            {
                HasAlerted = true;
                approaching = false;
                Set(State.Chase, ChaseClip);
                game.sound.Play("sfx_waspada");
                game.tutorial.EnemyAlerted();
            }
        }

        // The red tint and the scale punch, put back when they run out (the stars keep their own look).
        void Flash() => Flash(HitTint, TintSeconds);

        void Flash(Color color, float seconds)
        {
            flash = seconds;
            punch = PunchSeconds;
            tint.SetColor(BaseColor, color);
            foreach (var r in looks) if (r && !(dizzy && r.transform.IsChildOf(dizzy))) r.SetPropertyBlock(tint);
        }

        // Pushed 2.5 m over a quarter second. Stationary and floor creatures only flinch.
        void Shove(Vector3 away)
        {
            if (data.floor || data.immune || data.patrolRadius <= 0 || away.sqrMagnitude < 1e-4f) return;
            knockDir = away.normalized;
            knockU = 0;
        }

        // Runs every frame: the tint ends, the punch swells and settles, and the knock-back slides, stopping at a wall.
        void Feel(float dt)
        {
            if (flash > 0 && (flash -= dt) <= 0) foreach (var r in looks) if (r) r.SetPropertyBlock(null);
            punch = Mathf.Max(0, punch - dt);
            transform.localScale = baseScale * (punch > 0 ? 1 + 0.15f * Mathf.Sin(Mathf.PI * (1 - punch / PunchSeconds)) : 1);
            if (knockU >= 1) return;
            float before = Ease(knockU);
            knockU = Mathf.Min(1, knockU + dt / KnockSeconds);
            float step = (Ease(knockU) - before) * KnockMeters;
            if (Obstructed(knockDir, step + 0.2f)) { knockU = 1; return; }
            transform.position = Keep(transform.position + knockDir * step);
        }

        static float Ease(float u) => 1 - (1 - u) * (1 - u);

        // A small puff of bubbles (or sand) that pops and drifts up. Uses the bubble material the world's mood already has.
        public static void Burst(Vector3 at, int count, float size, Color color, float speed = 0.5f)
        {
            var go = new GameObject("Burst");
            go.transform.position = at;
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.loop = false;
            main.startLifetime = 0.9f;
            main.startSpeed = speed;
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.4f, size);
            main.startColor = color;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = count;
            var emission = system.emission;
            emission.enabled = false;
            system.GetComponent<ParticleSystemRenderer>().sharedMaterial = PuffMaterial;
            var fade = system.colorOverLifetime;
            fade.enabled = true;
            fade.color = new ParticleSystem.MinMaxGradient(new Color(1, 1, 1, 0.7f), new Color(1, 1, 1, 0.4f));
            var shrink = system.sizeOverLifetime;
            shrink.enabled = true;
            shrink.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 1, 1, 0));
            system.Play();
            system.Emit(count);
            UnityEngine.Object.Destroy(go, 2);
        }

        // A soft round dot, for bubbles, sand and dust.
        public static Material PuffMaterial
        {
            get
            {
                if (puffMaterial) return puffMaterial;
                const int Size = 32;
                var dot = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < Size; y++)
                    for (int x = 0; x < Size; x++)
                    {
                        float r = new Vector2(x - 15.5f, y - 15.5f).magnitude / 15.5f;
                        dot.SetPixel(x, y, new Color(1, 1, 1, Mathf.SmoothStep(1, 0, Mathf.InverseLerp(0.55f, 1, r))));
                    }
                dot.Apply();
                return puffMaterial = new Material(Shader.Find("Sprites/Default")) { mainTexture = dot };
            }
        }
    }
}
