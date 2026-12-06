using System;
using System.Linq;
using DeepSeaDive.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DeepSeaDive.Game
{
    // What E, G, the slot keys and the left mouse button do right now, and the prompt that says so (GDD 16, 17).
    public class Interaction : MonoBehaviour
    {
        public const float ThingAhead = 1, FacingAngle = 70;
        public GameDirector game;
        public WorldItem Target { get; private set; }
        public string Prompt { get; private set; } = "";
        public bool PromptShowsMoney { get; private set; }
        Action use;
        float cooldown, cooldownFull, swap;
        WorldItem swapping;
        LootBox holdBox, opening;      // the container looked at, and the one whose lid E is working on
        const float KickSeconds = 0.15f, HitStopSeconds = 0.05f;
        float kick, kicked, hitStop;   // the view dip of a landed hit, the part of it applied to the pitch, time left at 5% speed

        public void ResetState()
        {
            Target = null;
            Prompt = "";
            use = null;
            cooldown = swap = 0;
            swapping = null;
            if (kicked != 0) game.player.pitch -= kicked;
            kick = kicked = 0;
        }

        public void Tick(float dt)
        {
            cooldown -= dt;
            Kick(dt);
            if (swapping && (swap -= dt) <= 0) FinishSwap();
            if (game.Mini.Busy)     // a running mini game has the keys and the prompt to itself
            {
                game.Mini.Tick(dt, Keyboard.current, Mouse.current);
                Target = null;
                use = null;
                PromptShowsMoney = false;
                Prompt = game.Mini.Prompt;
                return;
            }
            Find();
            var keys = Keyboard.current;
            var mouse = Mouse.current;
            var inventory = game.inventory;
            if (keys != null)
            {
                for (int i = 0; i < inventory.slots.Length; i++)
                    if (keys[Key.Digit1 + i].wasPressedThisFrame) inventory.Select(i);
                if (keys.gKey.wasPressedThisFrame) { swapping = null; inventory.Drop(); }
                else if (keys.eKey.wasPressedThisFrame) use?.Invoke();
                if (keys.tabKey.wasPressedThisFrame && game.Diving && !game.player.Swimming && !game.player.Climbing) game.Ship.Open();
                if (keys.qKey.wasPressedThisFrame) game.player.ToggleHook(game.view.transform);
            }
            // Containers open while E is held (GDD 5); letting go or looking away closes the lid again.
            var working = holdBox && keys != null && keys.eKey.isPressed ? holdBox : null;
            if (opening && opening != working) opening.Release();
            if (working && working != opening && working.Progress == 0) game.sound.Play("sfx_pipa");     // the creak as the lid starts to lift
            opening = working;
            if (opening && opening.Work(dt))
            {
                // The junk is whatever the crate just spilled; it pops out of the mouth of the crate (LootBox.Pop).
                var before = game.World.GetComponentsInChildren<WorldItem>();
                game.OpenContainer(opening);
                opening.Pop(game.World.GetComponentsInChildren<WorldItem>().Except(before).ToList());
                opening = null;
            }
            if (mouse == null) return;
            float scroll = mouse.scroll.ReadValue().y;
            if (scroll != 0) inventory.Select(inventory.selected - (int)Mathf.Sign(scroll));
            if (mouse.leftButton.wasPressedThisFrame && !swapping) UseHeld();
        }

        void Find()
        {
            if (Target) Target.Focused = false;     // the halo of what was looked at last frame settles back
            if (holdBox) holdBox.Focused = false;
            Target = null;
            holdBox = null;
            use = null;
            PromptShowsMoney = false;
            Prompt = "";
            var player = game.player;

            // Items: within reach of the body, the one closest to where the player looks.
            float best = 60;
            foreach (var item in game.World.GetComponentsInChildren<WorldItem>())
            {
                if (player.Swimming && game.inventory.cargo.Contains(item)) continue;     // not through the hull
                if (!game.Mission && GameDirector.IsFragment(item) && game.inventory.cargo.Contains(item)) continue;     // safe in the cargo (GDD 15.8)
                var b = item.Bounds;
                var axis = player.transform.position;
                axis.y = Mathf.Clamp(b.center.y, axis.y, axis.y + PlayerController.EyeHeight);
                if (Vector3.Distance(axis, b.ClosestPoint(axis)) > game.data.interactRange) continue;
                float angle = Vector3.Angle(game.view.transform.forward, b.center - player.EyePosition);
                if (angle >= best) continue;
                best = angle;
                Target = item;
            }
            if (Target)
            {
                var item = Target;
                item.Focused = true;
                Prompt = UIStrings.PickUp.Replace("{item}", item.data.displayName);
                use = () => game.inventory.PickUp(item);
                return;
            }
            if (game.CanPlant)
            {
                Prompt = UIStrings.PlaceFragment + (game.PlantProgress > 0 ? " " + Mathf.RoundToInt(game.PlantProgress * 100) + "%" : "");
                return;
            }
            holdBox = null;
            float closest = float.MaxValue;
            foreach (var box in game.Containers)
            {
                if (!box || box.Opened) continue;
                var c = box.Center;
                float reach = Vector3.Distance(player.Chest, c);
                if (reach > game.data.interactRange + 0.7f || Vector3.Angle(game.view.transform.forward, c - player.EyePosition) > 55 || reach >= closest) continue;
                closest = reach;
                holdBox = box;
            }
            if (holdBox)
            {
                holdBox.Focused = true;
                Prompt = UIStrings.OpenLoot.Replace("{item}", holdBox.title);
                return;
            }

            // Places: the nearest one in reach that the player is turned towards.
            float near = float.MaxValue;
            void Place(PointId id, string prompt, Action action, bool money = false)
            {
                if (game.tutorial.Allows(id)) Near(game.Point(id), prompt, action, money);
                else Near(game.Point(id), UIStrings.FollowArrow, null);      // not yet, in the Tutorial's script
            }
            void Near(Transform point, string prompt, Action action, bool money = false)
            {
                if (!point) return;
                var d = point.position - player.transform.position;
                float flat = new Vector2(d.x, d.z).magnitude;
                if (flat > game.data.interactRange || Mathf.Abs(d.y) > 2.5f) return;
                // The point is where the user stands; the thing itself (screen, rack, rail gap) is ahead of it.
                var to = d + point.forward * ThingAhead;
                to.y = 0;
                float turn = Vector3.Angle(Quaternion.Euler(0, player.yaw, 0) * Vector3.forward, to);
                if (turn > FacingAngle) return;
                float score = flat + turn / 90;
                if (score >= near) return;
                near = score;
                Prompt = prompt;
                use = action;
                PromptShowsMoney = money;
            }
            void Terminal(PointId id, UIScreenId screen, string name) => Place(id, UIStrings.UseKey + " " + name, () =>
            {
                game.sound.PlayUI("sfx_ui_klik");
                game.ui.Open(screen);
            });

            if (!game.Diving)
            {
                Terminal(PointId.TerminalShop, UIScreenId.Shop, UIStrings.Shop);
                Terminal(PointId.TerminalUpgrade, UIScreenId.Upgrades, UIStrings.Upgrades);
                Terminal(PointId.TerminalMap, UIScreenId.Map, UIStrings.Map);
                Terminal(PointId.TerminalSell, UIScreenId.Sell, UIStrings.Sell);
                if (game.CanSetSail)
                {
                    // At the gangplank facing the ferry, or anywhere on its deck.
                    var go = UIStrings.SetSail.Replace("{map}", game.Destination);
                    Place(PointId.BoardFerry, go, game.SetSail);
                    if (use == null && game.Near(PointId.FerrySpawn, 4)) { Prompt = go; use = game.SetSail; }
                }
                if (game.CurrentMode != GameDirector.Mode.Rowan) return;     // mini games stay out of the Tutorial
                foreach (var spot in game.World.GetComponentsInChildren<MiniGameSpot>())
                {
                    var text = game.Mini.Offer(spot, out var action);
                    Near(spot.transform, text, action);
                }
                return;
            }
            if (player.Climbing) return;
            if (player.Swimming)
            {
                if (player.AtLadder) Prompt = UIStrings.ClimbHint;     // no button: swimming up the ladder climbs it
                return;
            }
            Place(PointId.GearRack, UIStrings.OpenStorage, game.Ship.Open);      // the shop's items sit on the rack: a chest
            if (game.NeedsRefill)
            {
                bool paid = game.RefillPrice > 0;     // free in the Tutorial (GDD 6.4, 15.6)
                Place(PointId.RefillRack, paid ? UIStrings.Refill.Replace("{price}", game.RefillPrice.ToString()) : UIStrings.RefillFree, game.Refill, paid);
            }
            // The helm steers the ferry; the chart table shows the map and the ferry board with Head Back (GDD 9, 18.1).
            bool rowan = game.CurrentMode == GameDirector.Mode.Rowan;
            if (rowan || game.CurrentMode == GameDirector.Mode.Tutorial && game.tutorial.Current >= TutorialSystem.Step.T7)
                Place(PointId.ChartTable, UIStrings.ChartTable, () =>
                {
                    game.sound.PlayUI("sfx_ui_klik");
                    game.ui.Open(UIScreenId.FerryBoard);
                });
            if (rowan || game.CurrentMode == GameDirector.Mode.Tutorial && game.tutorial.Current == TutorialSystem.Step.T16)
                Place(PointId.Helm, UIStrings.TakeHelm, game.TakeHelm);
            if (use != null) return;
            // No button at the rail gap: stepping off the deck there just drops the diver into the water.
            if (game.AtCargo(player.transform.position) && (game.inventory.Held || game.inventory.CarriesJunk)) Prompt = UIStrings.Drop;
        }

        void UseHeld()
        {
            var item = game.inventory.Held;
            if (!item) return;
            if (item.data.id == "util_tabung")
            {
                if (item.charge <= 0) { game.sound.Play("sfx_ui_gagal"); return; }
                swapping = item;
                swap = game.data.tankSwapSeconds;
                game.hands.Once("ganti_tabung", swap);
                game.sound.Play("sfx_ganti_tabung");
                return;
            }
            if (item.data.id == "util_flare") { Flare(item); return; }
            var data = item.data;
            if (data.damage <= 0 || cooldown > 0 || game.inventory.twoHanded) return;
            bool harpoon = data.id == "weapon_harpoon", baton = data.id == "weapon_stunbaton";
            if (harpoon && game.spears <= 0 || baton && game.batonUses <= 0) { game.sound.Play("sfx_ui_gagal"); return; }
            cooldown = cooldownFull = data.cooldown;
            game.hands.Once(data.handClip);
            game.sound.Play(data.swingSound);
            var view = game.view.transform;
            if (harpoon)
            {
                game.spears--;      // a spear is spent on a miss too (GDD 17.5)
                var target = Aimed(view, data.range);
                if (target) { target.Damage(data.damage, data.stagger, Vector3.zero); Impact(target.Stunned); }
                return;
            }
            // The closest creature in reach and in front: a puffer, or a fish of the swarm.
            sneak = killed = false;
            var enemy = game.Enemies.Append(game.enemy).Where(e => e && !e.Stunned)
                .Where(e => (e.Center - view.position).magnitude - e.data.radius <= data.range && Vector3.Angle(view.forward, e.Center - view.position) <= 50)
                .OrderBy(e => (e.Center - view.position).sqrMagnitude).FirstOrDefault();
            if (enemy)
            {
                var to = enemy.Center - view.position;
                // A sneak attack on a creature that has not noticed the diver hits half as hard again.
                sneak = enemy.Unaware;
                enemy.Damage(data.damage * (sneak ? 1.5f : 1), data.stagger, to.normalized * data.push);
                if (sneak) Enemy.Burst(enemy.Center, 10, 0.12f, new Color(1, 0.85f, 0.25f), 1.2f);
                killed = enemy.Stunned;
            }
            else if (!game.swarm.Strike(view, data.range, data.damage)) return;
            if (baton) game.batonUses--;        // a miss costs no charge (GDD 17.5)
            Impact(killed);
            game.sound.Play("sfx_pukul_kena");
        }

        // A landed hit: the view dips and time holds for a moment. Not over a screen, which owns the time scale.
        bool sneak, killed;

        // The sword's charge, as in Minecraft: 0..1 while the weapon in hand recovers from a swing, 1 when it is ready.
        public float Charge => cooldown > 0 && cooldownFull > 0 && game.inventory.Held && game.inventory.Held.data.damage > 0 ? 1 - cooldown / cooldownFull : 1;

        void Impact(bool kill = false)
        {
            game.ui.Hud.HitMarker(kill, sneak);
            game.vitals.AddTrauma(kill ? 0.35f : 0.18f);
            kick = KickSeconds;
            if (game.ui.Current == UIScreenId.Hud) hitStop = HitStopSeconds;
        }

        // The view dips 1.5 degrees and comes back over KickSeconds. The pitch is only nudged, so the mouse still steers.
        void Kick(float dt)
        {
            kick = Mathf.Max(0, kick - dt);
            float want = -1.5f * kick / KickSeconds;
            game.player.pitch += want - kicked;
            kicked = want;
        }

        // Hit-stop: time runs at a twentieth for the hit's 0.05 s. Set after the director sets its own time scale each frame.
        void LateUpdate()
        {
            if (hitStop <= 0) return;
            hitStop -= Time.unscaledDeltaTime;
            if (game.ui.Current != UIScreenId.Hud) { hitStop = 0; return; }
            Time.timeScale = hitStop > 0 ? 0.05f : 1;
        }

        // The first creature on the aim line within reach that nothing solid hides (GDD 6.3: a ray 0.6 m wide plus its radius).
        Enemy Aimed(Transform view, float range)
        {
            Enemy best = null;
            float bestAlong = range;
            foreach (var e in game.Enemies.Append(game.enemy))
            {
                if (!e || e.Stunned) continue;
                var to = e.Center - view.position;
                float along = Vector3.Dot(to, view.forward);
                if (along <= 0 || along > bestAlong || Vector3.Cross(view.forward, to).magnitude > 0.6f + e.data.radius) continue;
                var line = to.normalized;
                if (Physics.RaycastAll(view.position, line, to.magnitude, ~0, QueryTriggerInteraction.Ignore)
                    .Any(h => !h.collider.transform.IsChildOf(game.player.transform) && !h.collider.GetComponentInParent<Enemy>())) continue;
                best = e;
                bestAlong = along;
            }
            return best;
        }

        // GDD 6.4, 17.5: the flare lands up to 8 m ahead and burns 8 s; creatures that are alert or chasing within 15 m come to it.
        void Flare(WorldItem item)
        {
            var view = game.view.transform;
            var spot = view.position + view.forward * 8;
            if (Physics.Raycast(view.position, view.forward, out var wall, 8, ~0, QueryTriggerInteraction.Ignore)
                && !wall.collider.transform.IsChildOf(game.player.transform)) spot = wall.point - view.forward * 0.3f;
            var lure = new GameObject("Flare");
            lure.transform.SetParent(game.World.transform, true);
            lure.transform.position = spot;
            var glow = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(1, 0.5f, 0.15f) };
            glow.EnableKeyword("_EMISSION");
            glow.SetColor("_EmissionColor", new Color(1, 0.45f, 0.1f) * 2);
            var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ball.transform.SetParent(lure.transform, false);
            ball.transform.localScale = Vector3.one * 0.25f;
            Destroy(ball.GetComponent<Collider>());
            ball.GetComponent<Renderer>().sharedMaterial = glow;
            var lamp = lure.AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.color = new Color(1, 0.5f, 0.15f);
            lamp.intensity = 3;
            lamp.range = 6;
            Destroy(lure, 8);
            foreach (var e in game.Enemies.Append(game.enemy))
                if (e && (e.Current == Enemy.State.Alert || e.Current == Enemy.State.Chase) && Vector3.Distance(e.Center, spot) <= 15)
                    e.Distract(spot, 8);
            game.sound.Play("sfx_flare");
            if (--item.count <= 0) game.inventory.Consume(item);     // the stack holds up to three
        }

        // The old tank goes into the slot with what is left in it; an empty found tank is thrown away (GDD 17.2).
        void FinishSwap()
        {
            var tank = swapping;
            swapping = null;
            if (!game.inventory.Carried.Contains(tank)) return;
            (game.vitals.oxygen, tank.charge) = (tank.charge, game.vitals.oxygen);
            if (tank.found && tank.charge <= 0) game.inventory.Consume(tank);
        }
    }
}
