using System;
using System.Collections;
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
        // The forward stroke begins near these points in the authored knife and baton clips.
        const float KnifeContact = 0.28f, BatonContact = 0.38f;
        float cooldown, cooldownFull, swap, swingTime;
        WorldItem swinging;
        WorldItem swapping, litFlare;
        Light heldFlareLight;
        float flareExpires, flareReadyAt, flareThrowAt;
        public bool FlareLit => litFlare && litFlare == game.inventory.Held;
        public bool IsLitFlare(WorldItem item) => litFlare && litFlare == item;
        LootBox holdBox, opening;      // the container looked at, and the one whose lid E is working on

        public void ResetState()
        {
            Target = null;
            Prompt = "";
            use = null;
            cooldown = swap = 0;
            swapping = swinging = null;
        }

        public void Tick(float dt)
        {
            cooldown -= dt;
            TickFlare();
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
                if (keys.gKey.wasPressedThisFrame)
                {
                    swapping = null;
                    if (FlareLit) ReleaseFlare(false);
                    else inventory.Drop();
                }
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
            float scroll = mouse == null ? 0 : mouse.scroll.ReadValue().y;
            if (scroll != 0) inventory.Select(inventory.selected - (int)Mathf.Sign(scroll));
            TickSwing(dt);
            if (mouse != null && mouse.leftButton.wasPressedThisFrame && !swapping) UseHeld();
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
                string prompt = item.data.junk
                    ? UIStrings.PickUpJunk.Replace("{value}", game.Worth(item).ToString("N0"))
                    : UIStrings.PickUp;
                Prompt = prompt.Replace("{item}", item.data.displayName);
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
                if (player.Swimming) return;     // deck terminals and games require the diver to be out of the water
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
            if (data.damage <= 0 || cooldown > 0 || game.inventory.twoHanded || game.player.Climbing || game.ui.Hud.RadarOpen) return;
            bool harpoon = data.id == "weapon_harpoon", baton = data.id == "weapon_stunbaton";
            if (harpoon && game.spears <= 0 || baton && game.batonUses <= 0) { game.sound.Play("sfx_ui_gagal"); return; }
            cooldown = cooldownFull = data.cooldown;
            bool heavySwing = data.handClip == "pukul";
            game.hands.Once(data.handClip, heavySwing ? 0.8f : 0.67f, blend: 0.055f);
            game.sound.Play(data.swingSound);
            if (harpoon)
            {
                game.spears--;      // a spear is spent on a miss too (GDD 17.5)
                FireSpear(item, game.view.transform);
                return;
            }
            swinging = item;
            swingTime = heavySwing ? BatonContact : KnifeContact;
        }

        void TickSwing(float dt)
        {
            if (!swinging) return;
            if (swinging != game.inventory.Held || game.inventory.twoHanded || game.player.Climbing || game.ui.Hud.RadarOpen)
            {
                swinging = null;
                game.hands.CancelAction();
                return;
            }
            if ((swingTime -= dt) > 0) return;

            var item = swinging;
            swinging = null;
            var data = item.data;
            var player = game.player;
            var origin = player.EyePosition;
            var forward = Quaternion.Euler(player.pitch, player.yaw, 0) * Vector3.forward;
            var enemy = game.Enemies.Append(game.enemy)
                .Where(e => e && !e.Stunned && InMeleeSweep(origin, forward, e.Center, e.data.radius, data.range))
                .OrderBy(e => Vector3.Distance(origin, e.Center) - e.data.radius).FirstOrDefault();

            bool baton = data.id == "weapon_stunbaton";
            if (baton) WeaponEffects.Discharge(game.World.transform, item, enemy);
            else WeaponEffects.Slash(game.World.transform, item);

            if (enemy)
            {
                if (enemy.data.immune)
                {
                    game.sound.Play("sfx_pukul_kena");
                    return;
                }
                bool sneak = enemy.Unaware;
                enemy.Damage(data.damage * (sneak ? 1.5f : 1), data.stagger, (enemy.Center - origin).normalized * data.push);
                if (sneak) Enemy.Burst(enemy.Center, 10, 0.12f, new Color(1, 0.85f, 0.25f), 1.2f);
                Impact(enemy.Stunned, sneak);
            }
            else
            {
                if (!game.swarm.Strike(origin, forward, data.range, data.damage)) return;
                Impact();
            }

            if (baton) game.batonUses--;        // a miss costs no charge (GDD 17.5)
            game.sound.Play("sfx_pukul_kena");
        }

        internal static bool InMeleeSweep(Vector3 origin, Vector3 forward, Vector3 center, float radius, float range)
        {
            var toward = center - origin;
            return toward.magnitude <= range + radius && Vector3.Angle(forward, toward) <= 28 &&
                ClearAttackLine(origin, center);
        }

        internal static bool ClearAttackLine(Vector3 origin, Vector3 target)
        {
            var toward = target - origin;
            return !Physics.RaycastAll(origin, toward.normalized, toward.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                .Any(hit => !hit.collider.GetComponentInParent<Enemy>());
        }

        void FireSpear(WorldItem gun, Transform view)
        {
            var data = gun.data;
            var muzzle = gun.WeaponTip;
            var target = Aimed(view, data.range);
            var end = target ? target.Center : view.position + view.forward * data.range;
            var line = end - muzzle;
            var stop = Physics.RaycastAll(muzzle, line.normalized, line.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                .Where(hit => !hit.transform.IsChildOf(game.player.transform) && !hit.collider.GetComponentInParent<Enemy>())
                .OrderBy(hit => hit.distance).FirstOrDefault();
            WeaponEffects.Spear(game.World.transform, muzzle, stop.collider ? stop.point : end, stop.collider || target, at =>
            {
                if (!stop.collider && target && !target.Stunned && Vector3.Distance(target.Center, at) <= target.data.radius + 0.6f)
                {
                    target.Damage(data.damage, data.stagger, Vector3.zero);
                    Impact(target.Stunned);
                }
                else if (!stop.collider) return;
                Enemy.Burst(at, 9, 0.055f, new Color(0.67f, 0.91f, 1), 1.2f);
                game.sound.Play("sfx_pukul_kena");
            });
        }

        // 0..1 while the equipped weapon recovers from a swing, 1 when it is ready.
        public float Charge => cooldown > 0 && cooldownFull > 0 && game.inventory.Held && game.inventory.Held.data.damage > 0 ? 1 - cooldown / cooldownFull : 1;

        void Impact(bool stunned = false, bool sneak = false)
        {
            game.ui.Hud.HitMarker(stunned, sneak);
            game.vitals.AddTrauma(stunned ? 0.35f : 0.18f);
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
                if (!ClearAttackLine(view.position, e.Center)) continue;
                best = e;
                bestAlong = along;
            }
            return best;
        }

        const float FlareBurn = 8;
        static readonly Color FlareColor = new Color(1, 0.36f, 0.11f);

        void Flare(WorldItem item)
        {
            if (FlareLit)
            {
                if (flareThrowAt > 0 || Time.time < flareReadyAt) return;
                flareThrowAt = Time.time + 0.18f;
                game.hands.Once("lempar_flare");
                return;
            }
            if (litFlare) SpendFlare();
            litFlare = item;
            flareReadyAt = Time.time + 0.35f;
            flareThrowAt = 0;
            flareExpires = Time.time + 12;
            heldFlareLight = LightFlare(item.transform, 1.5f, 4);
            game.hands.Once("ambil", 0.4f);
            game.sound.Play("sfx_flare");
        }

        void TickFlare()
        {
            if (!litFlare) return;
            if (flareThrowAt > 0 && Time.time >= flareThrowAt && FlareLit) ReleaseFlare(true);
            else if (!FlareLit || Time.time >= flareExpires) SpendFlare();
        }

        void SpendFlare()
        {
            var item = litFlare;
            litFlare = null;
            flareThrowAt = 0;
            if (heldFlareLight) Destroy(heldFlareLight.gameObject);
            SetFlareEmission(item.transform, null);
            if (--item.count <= 0) game.inventory.Consume(item);
        }

        static void SetFlareEmission(Transform root, MaterialPropertyBlock glow)
        {
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
                renderer.SetPropertyBlock(glow);
        }

        Light LightFlare(Transform flare, float intensity, float range)
        {
            var tip = new GameObject("Flare Light");
            tip.transform.SetParent(flare, false);
            var mesh = flare.GetComponentInChildren<MeshFilter>(true);
            if (mesh && mesh.sharedMesh)
                tip.transform.position = mesh.transform.TransformPoint(mesh.sharedMesh.bounds.center) + flare.up * 0.11f;
            var lamp = tip.AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.color = FlareColor;
            lamp.intensity = intensity;
            lamp.range = range;
            var glow = new MaterialPropertyBlock();
            glow.SetColor("_EmissionColor", FlareColor * 1.8f);
            SetFlareEmission(flare, glow);
            return lamp;
        }

        void ReleaseFlare(bool thrown)
        {
            var item = litFlare;
            var view = game.view.transform;
            var start = item.Bounds.center;
            var direction = thrown ? view.forward : Vector3.ProjectOnPlane(view.forward, Vector3.up).normalized;
            var end = view.position + direction * (thrown ? 8 : 1);
            if (Physics.Raycast(view.position, direction, out var wall, thrown ? 8 : 1, ~0, QueryTriggerInteraction.Ignore)
                && !wall.collider.transform.IsChildOf(game.player.transform))
                end = wall.point - direction * 0.15f;
            if (!game.player.Swimming || !thrown)
                end.y = game.Ground(end + Vector3.up * 0.2f, game.World.waterY) + 0.07f;
            var model = Instantiate(item.data.prefab, start, item.transform.rotation, game.World.transform);
            model.name = "Flare";
            foreach (var collider in model.GetComponentsInChildren<Collider>()) collider.enabled = false;
            foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>())
            {
                var material = renderer.material;
                material.EnableKeyword("_EMISSION");
                Destroy(material, FlareBurn + 1);
            }
            LightFlare(model.transform, 3, 6);
            SpendFlare();
            StartCoroutine(FlareFlight(model.transform, start, end, thrown));
        }

        IEnumerator FlareFlight(Transform model, Vector3 start, Vector3 end, bool thrown)
        {
            float flight = thrown ? 0.5f : 0.24f;
            var rotation = model.rotation;
            for (float elapsed = 0; model && elapsed < flight; elapsed += Time.deltaTime)
            {
                float t = elapsed / flight;
                var next = Vector3.Lerp(start, end, t) + Vector3.up * ((thrown ? 0.5f : 0.12f) * 4 * t * (1 - t));
                if (Physics.Linecast(model.position, next, out var hit, ~0, QueryTriggerInteraction.Ignore)
                    && !hit.collider.transform.IsChildOf(game.player.transform))
                {
                    end = hit.point + hit.normal * 0.06f;
                    break;
                }
                model.SetPositionAndRotation(next, rotation * Quaternion.Euler(0, 0, 270 * t));
                yield return null;
            }
            if (!model) yield break;
            model.SetPositionAndRotation(end, Quaternion.Euler(0, 0, 90));
            foreach (var e in game.Enemies.Append(game.enemy))
                if (e && (e.Current == Enemy.State.Alert || e.Chasing) && Vector3.Distance(e.Center, end) <= 15)
                    e.Distract(end, FlareBurn);
            Destroy(model.gameObject, FlareBurn);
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
