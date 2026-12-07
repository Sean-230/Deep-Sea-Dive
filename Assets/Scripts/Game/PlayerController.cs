using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DeepSeaDive.Game
{
    // First person: walking without a jump, swimming in six directions (GDD 4.1, 17.1).
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        public const float EyeHeight = 1.55f, StepSeconds = 0.45f;
        const float SwimTop = 1.35f;        // feet stay this far under water, so the eyes just reach the surface
        const float BaseSwimDepth = 0.3f;
        const float BaseSwimHeight = 1.1f, BaseSwimEye = 1.05f, BaseSwimTop = 0.85f;
        const float ScooterFactor = 2, HookReach = 15, HookSpeed = 10, HookStop = 1.5f, HookCooldown = 6;     // GDD 6.4, 17.5

        public GameDirector game;
        public float yaw, pitch;
        public bool Swimming { get; private set; }
        public bool Moving { get; private set; }
        public bool Fast { get; private set; }
        public bool Climbing { get; private set; }
        public bool Hooked { get; private set; }     // the grappling hook is pulling the diver in
        public float Slow = 1;      // swim speed factor set by the map's hazards (plastic clumps, GDD 8)
        public bool Held;           // a ghost net holds the diver until it frees them (GDD 8)
        public bool Scooting { get; private set; }
        public Vector3 SwimVelocity => swim;
        public float Roll { get; private set; }                 // camera roll in degrees: leans into strafes and fast turns
        public Vector2 SwimSway { get; private set; }           // x: side lean, y: stroke bob, both -1..1 and zero on land
        public bool Airborne => !Swimming && !Climbing && fall > -1.9f && !Body.isGrounded;
        CharacterController body;
        float standingHeight, standingStep;
        Vector3 standingCenter;
        bool tucked;
        float fall, step, climbed, hookReady;
        Vector3 swim, landed;       // swim: the swim velocity in m/s; landed: the walk's horizontal speed, carried into the water
        float stroke, strokeOn, bobWeight, bobT, bobLast, swimOn, side, spin;
        const float RollStrafe = 3, RollTurn = 2, TurnFast = 180;     // degrees; turning at 180 deg/s counts as fast
        const float FastStroke = 1.4f, FastBob = 1.5f;     // Shift: the arm strokes 40% quicker and the view bobs 50% more
        Vector3 hookAt;
        const float KnockSeconds = 0.5f;     // a sting's push fades over this; 6 m/s then covers 1.5 m
        Vector3 knock;
        float knockLeft;

        CharacterController Body => body ? body : body = GetComponent<CharacterController>();
        public Vector3 EyePosition => transform.position + Vector3.up * (tucked ? BaseSwimEye : EyeHeight);
        public Vector3 Chest => transform.position + Vector3.up * (tucked ? 0.65f : 1.1f);

        void Awake()
        {
            standingHeight = Body.height;
            standingStep = Body.stepOffset;
            standingCenter = Body.center;
        }

        void TuckForSwimming(bool tuck)
        {
            if (tucked == tuck) return;
            tucked = tuck;
            Body.height = tuck ? BaseSwimHeight : standingHeight;
            Body.center = standingCenter + Vector3.up * ((Body.height - standingHeight) * 0.5f);
            Body.stepOffset = tuck ? 0 : standingStep;
        }
        int lastStep;
        // Sand and grass on the island, never the same clip twice in a row; metal on the ferry deck.
        void PlayStep()
        {
            lastStep = (lastStep + Random.Range(1, 4)) % 4;
            game.sound.Play(game.Diving ? "sfx_langkah" : "sfx_langkah_darat_" + (lastStep + 1));
        }
        public float StepTime => Fast && !Swimming ? StepSeconds / 1.5f : StepSeconds;     // between footsteps

        public void Place(Vector3 position, float heading)
        {
            Body.enabled = false;       // a CharacterController overrides a direct move
            TuckForSwimming(false);
            transform.position = position;
            Body.enabled = true;
            Climbing = false;
            yaw = heading;
            pitch = 0;
            fall = 0;
            Swimming = Moving = Fast = Scooting = false;
            swim = Vector3.zero;
            knockLeft = 0;     // a placed diver is not still being pushed
        }

        public void LookAt(Vector3 point)
        {
            var d = point - EyePosition;
            if (d.sqrMagnitude < 1e-6f) return;
            yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            pitch = Mathf.Clamp(-Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg, -85, 85);
        }

        public void Tick(float dt, bool input)
        {
            var keys = input ? Keyboard.current : null;
            var mouse = input ? Mouse.current : null;
            float turnRate = 0;     // degrees per second of mouse turning
            if (mouse != null)
            {
                // Settings: 0..1 maps to degrees per mouse count.
                float degrees = Mathf.Lerp(0.02f, 0.3f, PlayerPrefs.GetFloat(UI.SettingsView.Keys[2], UI.SettingsView.Defaults[2]));
                var delta = mouse.delta.ReadValue() * degrees;
                turnRate = delta.x / Mathf.Max(dt, 1e-4f);
                yaw = Mathf.Repeat(yaw + delta.x, 360);
                pitch = Mathf.Clamp(pitch - delta.y, -85, 85);
            }
            transform.rotation = Quaternion.Euler(0, yaw, 0);

            float Axis(Key plus, Key minus) => keys == null ? 0 : (keys[plus].isPressed ? 1 : 0) - (keys[minus].isPressed ? 1 : 0);
            var move = new Vector3(Axis(Key.D, Key.A), 0, Axis(Key.W, Key.S));
            var data = game.data;
            float load = game.inventory.SpeedFactor;
            var world = game.World;
            hookReady -= dt;
            Sway(dt, move.x, turnRate);

            if (Climbing) { Climb(dt, keys); return; }
            bool atBase = game.AtBase;
            bool divingDown = keys != null && (keys.leftCtrlKey.isPressed || keys.rightCtrlKey.isPressed);
            if (Swimming && atBase && !Held && !divingDown && move.sqrMagnitude > 0
                && transform.position.y > world.waterY - BaseSwimTop - 1.15f
                && TryLeaveWater(transform.rotation * move.normalized, world.waterY)) return;

            float swimDepth = atBase ? BaseSwimDepth : 0.9f;
            if (!Swimming && (game.Diving || atBase) && transform.position.y < world.waterY - swimDepth)
            {
                Swimming = true;
                TuckForSwimming(atBase);
                fall = Mathf.Max(fall, -4);
                swim = landed;      // a jump keeps its horizontal speed into the water
                landed = Vector3.zero;
                game.sound.Play("sfx_cebur");
            }

            if (!Swimming && Hooked) Release();     // the hook only works in the water
            Vector3 velocity, extra = Vector3.zero;     // extra: the push from outside the swim (splash, bob, sting)
            if (Swimming)
            {
                float up = (keys != null && keys.spaceKey.isPressed ? 1 : 0) - (divingDown ? 1 : 0);
                float swimPitch = atBase ? Mathf.Clamp(pitch, -62, 62) : pitch;
                var wish = Vector3.ClampMagnitude(Quaternion.Euler(swimPitch, yaw, 0) * move + Vector3.up * up, 1);
                Fast = keys != null && keys.leftShiftKey.isPressed && wish.sqrMagnitude > 0.01f;
                // GDD 17.5: the scooter doubles the swim while the button is held and its battery lasts.
                bool scooting = mouse != null && mouse.leftButton.isPressed && !Held && wish.sqrMagnitude > 0.01f &&
                    !game.ui.Hud.RadarOpen && game.Holding("util_scooter") && game.battery > 0;
                if (scooting) game.battery = Mathf.Max(0, game.battery - dt);
                Scooting = scooting;
                float speed = data.swimSpeed * load * (Fast ? data.fastFactor : 1) * (game.fins ? data.finFactor : 1) * (scooting ? ScooterFactor : 1) * (Held ? 0 : Slow);

                // The arm stroke swings the top speed while the diver swims under its own power; a push from rest starts a new stroke.
                bool own = wish.sqrMagnitude > 0.01f && !scooting && !Held && !Hooked;
                if (own && swim.sqrMagnitude < 0.01f) stroke = 0;
                if (own) stroke += dt * (Fast ? FastStroke : 1);
                strokeOn = Mathf.Lerp(strokeOn, own ? 1 : 0, 1 - Mathf.Exp(-4 * dt));
                var wanted = wish * speed * (1 + data.strokeSwing * strokeOn * Mathf.Sin(2 * Mathf.PI * stroke / data.strokeSeconds));
                if (Held) swim = Vector3.MoveTowards(swim, Vector3.zero, data.swimHeldStop * dt);     // a net stops the diver at once
                else
                {
                    // Speeding up, gliding and turning round each have their own rate (GameData, Swimming feel).
                    bool turning = wanted.sqrMagnitude > 0.01f && Vector3.Dot(swim, wanted) < 0;
                    float k = turning ? data.swimTurnK : wanted.sqrMagnitude > swim.sqrMagnitude ? data.swimUpK : data.swimGlideK;
                    swim = Vector3.Lerp(swim, wanted, 1 - Mathf.Exp(-k * dt));
                }

                bool still = wish.sqrMagnitude <= 0.01f && !Held && !Hooked && knockLeft <= 0;
                velocity = swim;
                fall = Mathf.MoveTowards(fall, 0, 5 * dt);     // the plunge: about 1.6 m under from the deck
                velocity.y += fall;
                if (knockLeft > 0) { velocity += knock * (knockLeft / KnockSeconds); knockLeft -= dt; }
                // Buoyancy: at rest the diver keeps its depth, and near the surface it bobs. The surface limit below still holds.
                float limit = world.waterY - (atBase ? BaseSwimTop : SwimTop), y = transform.position.y;
                bobWeight = Mathf.Lerp(bobWeight, still ? Mathf.Clamp01(1 - (limit - y) / 0.5f) : 0, 1 - Mathf.Exp(-4 * dt));
                bobT += dt;
                float bob = bobWeight * data.bobHeight * Mathf.Sin(2 * Mathf.PI * bobT / data.bobSeconds);
                velocity.y += (bob - bobLast) / Mathf.Max(dt, 1e-4f);
                bobLast = bob;
                if (Hooked)
                {
                    // A diver cannot rise above the surface, so a hook point over the water pulls it to the surface beneath it.
                    var goal = HookGoal;
                    var pull = goal - transform.position;
                    if (pull.magnitude <= HookStop) Release();
                    velocity = pull.normalized * HookSpeed;
                    swim = Vector3.zero;
                }
                if (y + velocity.y * dt > limit) velocity.y = (Mathf.Max(limit, y - 2 * dt) - y) / Mathf.Max(dt, 1e-4f);
                extra = velocity - swim;
                Moving = wish.sqrMagnitude > 0.01f;
            }
            else
            {
                Moving = move.sqrMagnitude > 0.01f;
                Fast = Moving && !game.Diving && keys != null && keys.leftShiftKey.isPressed;     // running is for the island only
                velocity = transform.rotation * Vector3.ClampMagnitude(move, 1) * (data.walkSpeed * load * (Fast ? data.runFactor : 1));
                if (Body.isGrounded && keys != null && keys.spaceKey.wasPressedThisFrame)     // a hop, on the island and on deck
                {
                    fall = Mathf.Sqrt(2 * 9.81f * data.jumpHeight);
                    PlayStep();
                }
                else fall = Body.isGrounded && fall < 0 ? -2 : fall - 9.81f * dt;
                velocity.y = fall;
                landed = new Vector3(velocity.x, 0, velocity.z);
                Scooting = false;
                step = Mathf.Min(step, StepTime);
                if (Moving && Body.isGrounded && (step -= dt) <= 0) { step = StepTime; PlayStep(); }
            }
            var before = transform.position;
            var touched = Body.enabled ? Body.Move(velocity * dt) : CollisionFlags.None;
            if (Swimming && touched != CollisionFlags.None)
            {
                // A wall takes back what pointed into it, so the diver neither sticks nor keeps pushing.
                swim = Vector3.ClampMagnitude((transform.position - before) / Mathf.Max(dt, 1e-4f) - extra, swim.magnitude);
            }
            if ((touched & CollisionFlags.Above) != 0) fall = Mathf.Min(fall, 0);
            // Swim into the hull at the ladder and the hands take hold: no button needed. Passing by or under does nothing.
            // At the surface, or looking up the rungs: a diver heading down under the keel is left alone.
            bool reaching = transform.position.y > world.waterY - SwimTop - 0.3f || pitch < -15;
            if (Swimming && reaching && (touched & CollisionFlags.Sides) != 0 && keys != null && keys.wKey.isPressed && AtLadder)
            {
                Grab();
                return;
            }

            var p = transform.position;
            var inside = game.Clamp(p, 0.5f);
            if (inside != p)
            {
                if (p.x != inside.x) swim.x = 0;
                if (p.z != inside.z) swim.z = 0;
                Body.enabled = false;
                transform.position = inside;
                Body.enabled = true;
            }
            // Safety net: never left falling under the world, or standing in the sea at the island.
            float floor = world.seabedY - 3;
            if (transform.position.y < floor) game.Respawn();
        }

        // Step onto a beach or a low dock only when the landing and the route over the lip fit the diver.
        bool TryLeaveWater(Vector3 direction, float waterY)
        {
            var feet = transform.position;
            float radius = Body.radius - Body.skinWidth;
            var lower = standingCenter + Vector3.up * (-standingHeight * 0.5f + radius);
            var upper = standingCenter + Vector3.up * (standingHeight * 0.5f - radius);
            var swimUpper = upper - Vector3.up * (standingHeight - Body.height);
            int solids = Physics.DefaultRaycastLayers;
            for (float distance = Body.radius + 0.35f; distance <= 2.6f; distance += 0.35f)
            for (int ray = 0; ray < 3; ray++)
            {
                // A shoreline may follow the edge of a steep triangle instead of facing the swimmer squarely.
                float angle = ray == 0 ? 0 : ray == 1 ? 20 : -20;
                var approach = Quaternion.AngleAxis(angle, Vector3.up) * direction;
                var probe = feet + approach * distance;
                probe.y = waterY + 2.65f;
                if (!Physics.Raycast(probe, Vector3.down, out var shore, 2.7f, solids, QueryTriggerInteraction.Ignore)
                    || shore.normal.y < 0.65f) continue;
                // Swim across the dock footprint by default. Look up at the deck edge to climb onto it.
                if (shore.collider.name == "struct_dermaga" && pitch > -25) continue;
                var landing = shore.point + Vector3.up * 0.12f;
                if (game.Clamp(landing, 0.5f) != landing) continue;
                var rise = Vector3.up * Mathf.Max(0, landing.y - feet.y);
                if (rise.y > 2.4f || Physics.CapsuleCast(feet + lower, feet + swimUpper, radius, Vector3.up,
                    rise.y, solids, QueryTriggerInteraction.Ignore)) continue;
                var raised = feet + rise;
                if (Physics.CapsuleCast(raised + lower, raised + swimUpper, radius, approach, distance, solids, QueryTriggerInteraction.Ignore)
                    || Physics.OverlapCapsule(landing + lower, landing + upper, radius, solids, QueryTriggerInteraction.Ignore)
                        .Any(collider => !collider.transform.IsChildOf(transform))) continue;
                float look = pitch;
                Place(landing, yaw);
                pitch = look;
                game.sound.Play("sfx_tangga");
                return true;
            }
            return false;
        }

        // Camera lean: into A/D strafes and fast mouse turns, plus the stroke bob. It fades out on land and when not swimming.
        void Sway(float dt, float strafe, float turnRate)
        {
            swimOn = Mathf.Lerp(swimOn, Swimming ? 1 : 0, 1 - Mathf.Exp(-6 * dt));
            float ease = 1 - Mathf.Exp(-8 * dt);
            side = Mathf.Lerp(side, strafe, ease);
            spin = Mathf.Lerp(spin, Mathf.Clamp(turnRate / TurnFast, -1, 1), ease);
            Roll = -(RollStrafe * side + RollTurn * spin) * swimOn;     // a lean into the move: the right side dips for a turn to the right
            SwimSway = new Vector2(side * swimOn, strokeOn * Mathf.Sin(2 * Mathf.PI * stroke / game.data.strokeSeconds) * swimOn * (Fast ? FastBob : 1));
        }

        // Q: hooks the solid thing the diver looks at (not an enemy, a fish or the player), or lets go. Only while swimming.
        public void ToggleHook(Transform view)
        {
            if (Hooked) { Release(); return; }
            if (!game.grappling || !Swimming || hookReady > 0) return;
            var hit = Physics.RaycastAll(view.position, view.forward, HookReach, ~0, QueryTriggerInteraction.Ignore)
                .Where(h => !h.collider.transform.IsChildOf(transform) && !h.collider.GetComponentInParent<Enemy>() && !h.collider.GetComponentInParent<WorldItem>())
                .OrderBy(h => h.distance).FirstOrDefault();
            if (!hit.collider) return;
            hookAt = hit.point;
            Hooked = true;
            game.sound.Play("sfx_grappling");
        }

        public Vector3 HookGoal
        {
            get
            {
                var goal = hookAt;
                goal.y = Mathf.Min(goal.y, game.World.waterY - SwimTop);
                return goal;
            }
        }

        // A creature's sting pushes the diver along 'velocity' while swimming; CharacterController still stops it at walls.
        public void Knock(Vector3 velocity)
        {
            knock = velocity;
            knockLeft = KnockSeconds;
        }

        // The cooldown starts when the hook lets go, by Q or on arrival.
        void Release()
        {
            Hooked = false;
            hookReady = HookCooldown;
        }

        // Over the side at the dive point, away from the middle of the ferry.
        public void Jump(Transform from, Vector3 deckMiddle)
        {
            var outward = from.position - deckMiddle;
            outward.y = 0;
            if (Vector3.Dot(from.forward, outward) > 0) outward = from.forward;
            var spot = from.position + outward.normalized * 1.8f;
            spot.y = game.World.waterY - 1.8f;
            Place(spot, Mathf.Atan2(outward.x, outward.z) * Mathf.Rad2Deg);
        }

        // Right at the ladder, near the surface and looking at it: a diver heading down past the hull does not catch hold.
        const float LadderReach = 1.4f, LadderAngle = 45, LadderLookDown = 25;
        public bool AtLadder
        {
            get
            {
                var foot = game.Point(PointId.LadderBottom);
                var top = game.Point(PointId.LadderTop);
                if (!Swimming || game.FerryLeft || !foot || !top) return false;
                var d = foot.position - transform.position;
                var up = top.position - transform.position;
                return new Vector2(d.x, d.z).magnitude <= LadderReach && EyePosition.y > game.World.waterY - 2.5f && pitch <= LadderLookDown
                    && Vector3.Angle(Quaternion.Euler(0, yaw, 0) * Vector3.forward, new Vector3(up.x, 0, up.z)) <= LadderAngle;
            }
        }

        void Grab()
        {
            Climbing = true;
            Swimming = Fast = Scooting = false;
            fall = step = 0;
            swim = Vector3.zero;
            Body.enabled = false;       // the ladder, not physics, decides where the body goes
            climbed = Mathf.Max(0, transform.position.y - (game.World.waterY - SwimTop));
            game.sound.Play("sfx_tangga");
        }

        public void LetGoOfLadder()
        {
            if (!Climbing) return;
            Climbing = false;
            Swimming = true;
            Body.enabled = true;
        }

        // W or Space goes up, S or Ctrl goes down: straight up the hull side, then over onto the deck.
        void Climb(float dt, Keyboard keys)
        {
            var foot = game.Point(PointId.LadderBottom).position;
            var top = game.Point(PointId.LadderTop);
            var low = Vector3.Lerp(foot, top.position, 0.2f);       // on the ladder, just outside the hull
            low.y = game.World.waterY - SwimTop;
            var high = new Vector3(low.x, top.position.y + 0.1f, low.z);
            float rise = high.y - low.y, over = Vector3.Distance(high, top.position);
            float way = keys == null ? 0 : (keys.wKey.isPressed || keys.spaceKey.isPressed ? 1 : 0)
                - (keys.sKey.isPressed || keys.leftCtrlKey.isPressed ? 1 : 0);
            Moving = way != 0;
            climbed += way * game.data.climbSpeed * dt;
            if (climbed >= rise + over)
            {
                float heading = yaw, look = pitch;
                Place(top.position + Vector3.up * 0.05f, heading);
                pitch = look;
                game.sound.Play("sfx_tangga");
                return;
            }
            if (climbed < 0)        // let go at the bottom: back into the water
            {
                Climbing = false;
                Swimming = true;
                Body.enabled = true;
                return;
            }
            var wanted = climbed <= rise ? low + Vector3.up * climbed : Vector3.MoveTowards(high, top.position, climbed - rise);
            transform.position = Vector3.MoveTowards(transform.position, wanted, 5 * dt);
            if (Moving && (step -= dt) <= 0) { step = StepSeconds; game.sound.Play("sfx_langkah"); }
        }
    }
}
