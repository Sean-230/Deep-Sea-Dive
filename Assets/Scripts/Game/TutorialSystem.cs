using System.Collections.Generic;
using System.Linq;
using DeepSeaDive.UI;
using UnityEngine;

namespace DeepSeaDive.Game
{
    // The Tutorial, T1 to T21 (GDD 15.6, 15.9): two in-game days that teach the whole loop, then the diver dies and the story starts.
    // Every step waits for a state, not for a one-time event, so doing things early, late or in another order never blocks it.
    public class TutorialSystem : MonoBehaviour
    {
        public enum Step { Off, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21 }
        const int Move = 0, Swim = 1, NearJunk = 2, Bag = 3, LowOxygen = 4, Alerted = 5;    // UIStrings.Tutorial
        // The death is filmed from outside the diver: the swarm tears at it for 3.8 s, then the shark lunges (bite 2 s into T20), then dark red and black.
        const float HintSeconds = 5, SwarmSeconds = 3.8f, DeathSeconds = 4.4f, BiteAt = 2, SharkScale = 4;

        public GameDirector game;
        public Step Current { get; private set; }
        public WorldItem Fragment { get; private set; }
        public bool MapChosen { get; private set; }
        public bool FightDone { get; private set; }
        public bool DayTwo { get; private set; }            // from T15 on: the second day's ferry trip and its dive site
        public Vector3 SteerTarget { get; private set; }     // where the ferry has to be taken in T16
        public bool Dead => Current >= Step.T20;
        // From the first swarm bite on the diver has no control: no walking back to the ferry.
        public bool Dying => Current == Step.T19 || Current == Step.T20;
        // Seconds since the swarm took hold; the darkening and the roll run over the whole death (about 2 s).
        float DeathClock => Current == Step.T19 ? time : SwarmSeconds + time;
        // A red wash while the swarm bites; dark red and then black once the shark has closed its jaws (BiteAt seconds into T20).
        public float DeathFade => Dying
            ? Mathf.Max(Mathf.Clamp01((DeathClock - SwarmSeconds - BiteAt) / (DeathSeconds - BiteAt)), 0.2f * Mathf.Clamp01(DeathClock / SwarmSeconds)) : 0;
        // The death shot (T19, T20): third person. The camera starts just behind the diver where the view was, circles round to the front while
        // the swarm tears at it, then pulls back for the shark, far bigger than the diver, to swim in and swallow it.
        Transform shark;
        GameObject prey;
        Vector3 preyAt, axis, side, shotLook;
        Vector3 preyChest;
        readonly Dictionary<string, (Transform bone, Quaternion rest)> preyBones = new();
        float sharkLength, floorY;
        bool shotReady;
        public bool Cinematic => Dying && shotReady;
        public Vector3 ShotEye { get; private set; }
        public Vector3 ShotLook => shotLook;
        public Vector3 SwarmCenter => prey ? preyChest : preyAt;
        public bool AwaitingMap => (Current == Step.T4 || Current == Step.T15) && !MapChosen;   // the Map terminal's first card is highlighted
        // The new signal is announced until the player raises the radar or moves on.
        public bool RadarHintDue => Current == Step.T17 && !radarSeen;
        public bool RadarHintFirst => Current == Step.T17 && time < 6;

        float time, swimTime, startDistance, hintLeft;
        bool upgradeBought, radarSeen, cutHeard, mapSeen, boardSeen, sailing, bagHinted, dayTwoSaid;
        readonly Queue<int> hints = new Queue<int>();
        readonly HashSet<int> given = new HashSet<int>();

        public void Begin()
        {
            ResetState();
            Enter(Step.T1);
        }

        internal void BeginSignalLost()
        {
            ResetState();
            Enter(Step.T19);
        }

        public void ResetState()
        {
            Current = Step.Off;
            Fragment = null;
            MapChosen = FightDone = DayTwo = upgradeBought = radarSeen = cutHeard = false;
            mapSeen = boardSeen = sailing = bagHinted = dayTwoSaid = false;
            shark = null;
            prey = null;
            preyBones.Clear();
            shotReady = bitten = false;
            time = swimTime = hintLeft = 0;
            hints.Clear();
            given.Clear();
        }

        // T3 ends once the Oxygen Compressor is bought and its reveal shot is over (GameDirector.Filming).
        public void UpgradeBought() => upgradeBought = true;

        public bool ReadyToSail => (Current == Step.T4 || Current == Step.T15) && MapChosen;

        public void SetSail()
        {
            if (!ReadyToSail || sailing) return;
            if (Current == Step.T4) { Enter(Step.T5); return; }
            // Day two: the same trip, started from the ferry at the island; T15 ends when the diver arrives.
            sailing = true;
            time = 0;
            StartTrip();
        }

        // Plastic Cove counts in T4 and again in T15 (the second day's trip).
        public bool ChooseMap(int index)
        {
            if (!(Current == Step.T4 || Current == Step.T15) || index != 0) return false;
            MapChosen = true;
            return true;
        }

        public void EnemyAlerted() => HintNow(Alerted);

        // The Tutorial is a script: each place works only in its own step, so the diver cannot wander off the course.
        public bool Allows(PointId id)
        {
            if (Current == Step.Off) return true;
            switch (id)
            {
                case PointId.TerminalShop: return Current == Step.T2;
                case PointId.TerminalUpgrade: return Current == Step.T3;
                case PointId.TerminalMap: return Current == Step.T4 || Current == Step.T15;
                case PointId.TerminalSell: return Current == Step.T14;
                case PointId.GearRack: return Current >= Step.T6;
                default: return true;
            }
        }

        float nudge;
        // Not following the arrow for a while: the radio line comes back (the arrow itself is always on).
        void Nudge(float dt)
        {
            if ((nudge -= dt) > 0 || Current >= Step.T18 || game.Filming || game.Travelling) return;
            nudge = 25;
            var arrows = new List<Vector3>();
            Targets(arrows);
            if (time > 15 && arrows.Count > 0) game.ui.ShowMessage(UIStrings.FollowArrow, 4);
        }

        void Hint(int index)
        {
            if (Current != Step.Off && given.Add(index)) hints.Enqueue(index);
        }

        void HintNow(int index)
        {
            if (Current == Step.Off || !given.Add(index)) return;
            Show(index);
        }

        void Show(int index)
        {
            game.ui.ShowMessage(UIStrings.Tutorial[index], HintSeconds);
            hintLeft = HintSeconds;
        }

        void Say(string line, bool incoming = false)
        {
            game.ui.ShowRadio(UIStrings.Voss, line);
            if (incoming) game.sound.Play("sfx_radio_masuk");
        }

        // The ferry sails off from the island; Sailed() moves it along and lands the diver.
        void StartTrip()
        {
            game.ui.Radio.Hide();
            game.ui.ShowMessage(UIStrings.Heading.Replace("{map}", UIStrings.Maps[0]), game.data.travelSeconds);
            game.BeginTravel();
        }

        bool Sailed(float dt)
        {
            if (game.Revealing)
            {
                game.RevealArrival(dt);
                return !game.Revealing;
            }
            game.Travel(time / game.data.travelSeconds);
            if (time < game.data.travelSeconds) return false;
            game.Arrive(film: true);
            return false;
        }

        void Enter(Step step)
        {
            Current = step;
            time = 0;
            nudge = 20;
            sailing = false;
            switch (step)
            {
                case Step.T2: Say(UIStrings.RadioSupply, true); break;
                case Step.T3: Say(UIStrings.RadioUpgradeBuy); break;
                case Step.T4:
                    game.sound.PlayUI("sfx_ui_klik");
                    Say(UIStrings.RadioPickSite);
                    break;
                case Step.T5: StartTrip(); break;
                case Step.T6:
                    Say(UIStrings.RadioArrive);
                    HintNow(Move);
                    break;
                case Step.T7: Say(UIStrings.RadioChartTable); break;
                case Step.T8: swimTime = 0; break;
                case Step.T11:
                    Say(UIStrings.RadioCreature);
                    if (game.enemy)
                    {
                        startDistance = Vector3.Distance(game.enemy.Center, game.player.Chest);
                        game.enemy.Approach(true);
                    }
                    break;
                case Step.T12: Say(UIStrings.RadioCargoQuota); break;
                case Step.T13: Say(UIStrings.RadioHeadBack); game.OfferHeadBack(); break;
                case Step.T14: Say(UIStrings.RadioSellJunk); break;
                case Step.T15:
                    Say(UIStrings.RadioSell);
                    MapChosen = false;
                    DayTwo = true;
                    break;
                case Step.T16:
                    Fragment = game.SpawnFragment();
                    game.ui.ShowRadarWarning();
                    game.sound.Play("sfx_radar_peringatan");
                    Say(UIStrings.RadioHelm);
                    hintLeft = HintSeconds;     // keeps other hints off the warning
                    SteerTarget = SteerPoint();
                    break;
                case Step.T17:
                    Say(UIStrings.RadioChart);
                    game.sound.Play("sfx_radar_ping");
                    game.sound.Play("sfx_heart");
                    break;
                case Step.T18:
                    game.ui.ShowRadio(UIStrings.Diver, UIStrings.DiverGlow, game.data.fragmentSeconds);
                    game.sound.Play("sfx_heart");
                    break;
                case Step.T19:
                    game.swarm.Begin();
                    game.swarm.Burst(14);      // a thick cloud at once, not a few fish
                    Say(UIStrings.RadioFlee);
                    game.sound.Play("sfx_heart");
                    BeginShot();
                    break;
                case Step.T20: Lunge(); break;
            }
        }

        // T19: the diver is shown from outside (the model takes the place of the player's body) and the shark waits out of sight.
        void BeginShot()
        {
            bitten = false;
            var view = game.view.transform;
            Vector3 Flat(Vector3 v, Vector3 fallback) { v = Vector3.ProjectOnPlane(v, Vector3.up); return v.sqrMagnitude > 0.01f ? v.normalized : fallback; }
            axis = Flat(view.right, Vector3.right);
            side = Flat(view.forward, Vector3.forward);
            preyAt = game.player.Chest;
            preyChest = preyAt;
            floorY = game.Ground(preyAt + Vector3.up, preyAt.y - 3);
            sharkLength = 6;
            var stats = game.data.Enemy("enemy_hiu");
            if (stats && stats.prefab)
            {
                shark = Object.Instantiate(stats.prefab, preyAt - axis * 90, Quaternion.LookRotation(axis), game.World.transform).transform;
                shark.localScale *= SharkScale;
                var size = new Bounds(shark.position, Vector3.zero);
                foreach (var r in shark.GetComponentsInChildren<Renderer>()) size.Encapsulate(r.bounds);
                sharkLength = Mathf.Max(size.size.x, size.size.z, 6);
            }
            if (game.data.diver)
            {
                prey = Object.Instantiate(game.data.diver, preyAt + Vector3.down * 0.9f, Quaternion.LookRotation(side), game.World.transform);
                foreach (var body in prey.GetComponentsInChildren<Collider>()) body.enabled = false;
                var animator = prey.GetComponentInChildren<Animator>();
                if (animator)
                {
                    var idle = animator.runtimeAnimatorController.animationClips.FirstOrDefault(c => c.name == "idle");
                    animator.enabled = false;
                    if (idle) idle.SampleAnimation(animator.gameObject, 0);
                }
                preyBones.Clear();
                foreach (var bone in prey.GetComponentsInChildren<Transform>())
                    preyBones.TryAdd(bone.name, (bone, bone.localRotation));
            }
            shotReady = true;
            Shoot();
        }

        // T20: the small fish scatter and the shark comes out of the murk.
        void Lunge()
        {
            game.swarm.Scatter();
            game.sound.Play("sfx_heart");
            if (!shark) { bitten = true; game.vitals.hp = 0; game.sound.Play("sfx_mati"); return; }
            var stats = game.data.Enemy("enemy_hiu");
            var animator = shark.GetComponentInChildren<Animator>();
            if (animator && animator.HasState(0, Animator.StringToHash(stats.attackClip))) animator.CrossFadeInFixedTime(stats.attackClip, 0.4f);
            SharkTick();
        }

        // The camera: from just behind the diver, round to its front in the swarm's time, then back and up to take in the shark.
        void Shoot()
        {
            float d = DeathClock;
            float turn = Mathf.SmoothStep(0, 1, d / (SwarmSeconds + 0.6f));
            float away = Mathf.SmoothStep(0, 1, (d - (SwarmSeconds - 0.6f)) / 1.8f);
            var dir = Quaternion.AngleAxis(-180 * turn, Vector3.up) * -side;
            var eye = preyAt + dir * Mathf.Lerp(4.0f, sharkLength * 1.05f, away) + Vector3.up * Mathf.Lerp(1.5f, 2.5f, away);
            eye.y = Mathf.Max(eye.y, floorY + 0.6f);
            ShotEye = eye + (d < SwarmSeconds ? Random.insideUnitSphere * 0.04f : Vector3.zero);
            if (Current == Step.T19) shotLook = Vector3.Lerp(preyAt, preyChest, 0.6f) + Vector3.up * 0.12f;
        }

        // Alternate between shielding the mask, reaching out, and kicking. The movements weaken as the shark closes in.
        void Thrash()
        {
            if (!prey) return;
            float d = DeathClock;
            float panic = Current == Step.T19 ? 1 : Mathf.Lerp(1, 0.45f, time / BiteAt);
            float kick = Mathf.Sin(d * 12), guard = Mathf.Sin(d * 5.4f), flail = Mathf.Sin(d * 8.5f);
            var turn = Quaternion.LookRotation(side) * Quaternion.Euler(22 + guard * 20, guard * 17, flail * 15 * panic);
            preyChest = preyAt + side * (Mathf.Sin(d * 2.6f) * 0.38f * panic)
                + axis * (Mathf.Sin(d * 4.7f) * 0.18f) + Vector3.up * (0.22f * Mathf.Abs(kick));
            prey.transform.rotation = turn;
            prey.transform.position = preyChest + turn * (Vector3.down * 0.9f);

            void Bend(string name, float pitch, float yaw, float roll)
            {
                if (!preyBones.TryGetValue(name, out var pose)) return;
                pose.bone.localRotation = pose.rest;
                pose.bone.rotation = turn * Quaternion.Euler(pitch, yaw, roll) * Quaternion.Inverse(turn) * pose.bone.rotation;
            }
            Bend("Spine", 12 + flail * 11, guard * 18, -guard * 12);
            Bend("Head", -15 - kick * 9, -guard * 25, 0);
            Bend("LeftUpperArm", -36 - guard * 47 * panic, -12, -20 - flail * 26);
            Bend("RightUpperArm", -36 + guard * 47 * panic, 12, 20 - flail * 26);
            Bend("LeftLowerArm", -55 + guard * 30 * panic, 0, 0);
            Bend("RightLowerArm", -55 - guard * 30 * panic, 0, 0);
            Bend("LeftUpperLeg", -14 + kick * 35 * panic, 0, -7);
            Bend("RightUpperLeg", -14 - kick * 35 * panic, 0, 7);
            Bend("LeftLowerLeg", 30 - kick * 26 * panic, 0, 0);
            Bend("RightLowerLeg", 30 + kick * 26 * panic, 0, 0);
            Bend("LeftFoot", -kick * 18 * panic, 0, 0);
            Bend("RightFoot", kick * 18 * panic, 0, 0);
        }

        // The Fragment sinks out of the diver's hands.
        void SinkFragment(float dt)
        {
            if (Fragment && game.inventory.twoHanded == Fragment) Fragment.transform.position += Vector3.down * (0.2f * dt);
        }

        bool bitten;
        void SharkTick()
        {
            if (!shark) { bitten = true; return; }
            float k = Mathf.Clamp01(time / BiteAt);
            // Out of the murk slowly, then the lunge; after the bite it swims on through where the diver was.
            float head = time < BiteAt ? -sharkLength * 2.5f * (1 - Mathf.Pow(k, 2.4f)) : (time - BiteAt) * 6;
            shark.position = preyAt + axis * (head - sharkLength * 0.42f) + Vector3.up * (0.4f * Mathf.Sin(time * 1.6f));
            shark.rotation = Quaternion.LookRotation(axis);
            var wobble = time > BiteAt ? Random.insideUnitSphere * Mathf.Max(0, 0.5f - (time - BiteAt) * 0.25f) : Vector3.zero;
            var follow = preyAt + axis * Mathf.Clamp(head * 0.55f, -sharkLength, sharkLength * 0.5f) + Vector3.up * 0.5f + wobble;
            shotLook = Vector3.Lerp(preyAt + Vector3.up * 0.2f, follow, Mathf.SmoothStep(0, 1, time / 0.8f));     // the glance swings over to the shark
            if (time >= BiteAt && !bitten)
            {
                bitten = true;
                if (prey) Object.Destroy(prey);
                game.vitals.hp = 0;
                game.sound.Play("sfx_mati");
            }
        }

        // Short of the Fragment by 10 m, at most 20 m on, kept inside the map so the ferry never has to leave it.
        Vector3 SteerPoint()
        {
            var ship = game.World.ferry.position;
            var offset = Fragment.transform.position - ship;
            offset.y = 0;
            var target = ship + offset.normalized * Mathf.Min(55, Mathf.Max(0, offset.magnitude - 10));
            target = game.Clamp(target, 12);
            target.y = ship.y;
            return target;
        }

        // dt is 0 while a window is open.
        public void Tick(float dt)
        {
            var ui = game.ui;
            if (Current == Step.T4 && ui.Current == UIScreenId.Map && !mapSeen)
            {
                mapSeen = true;
                Say(UIStrings.RadioBoard);
            }
            if (Current == Step.T7 && ui.Current == UIScreenId.FerryBoard) boardSeen = true;
            if (dt <= 0 || ui.Current != UIScreenId.Hud || !game.World) return;
            time += dt;
            var player = game.player;
            var inventory = game.inventory;
            if (ui.Hud.RadarOpen && Current >= Step.T16) radarSeen = true;
            if (player.Swimming) swimTime += dt;
            Nudge(dt);
            Hints(dt);

            switch (Current)
            {
                case Step.T1: if (time > 4.5f) Enter(Step.T2); break;
                case Step.T2:
                    if (!game.HasKit && ui.money < game.KitCost) ui.SetMoney(game.KitCost);     // spent elsewhere: never stuck
                    if (game.HasKit && time > 7) Enter(Step.T3);     // the welcome can be read first
                    break;
                case Step.T3:
                    // Credits already spent in the Shop never leave the diver stuck here.
                    if (!upgradeBought && ui.money < 150) ui.SetMoney(150);
                    if (upgradeBought && !game.Filming) Enter(Step.T4); break;
                case Step.T5: if (Sailed(dt)) Enter(Step.T6); break;
                case Step.T6: if (!game.rack.Any(i => i.id == "weapon_pisau")) Enter(Step.T7); break;     // the knife has to be taken
                case Step.T7: if (boardSeen && ui.Current == UIScreenId.Hud) Enter(Step.T8); break;
                case Step.T8:
                    if (player.Swimming) HintNow(Swim);
                    if (swimTime > 3) Enter(Step.T9);
                    break;
                case Step.T9:
                    if (!bagHinted && inventory.bag.Count >= 1)
                    {
                        bagHinted = true;
                        ui.ShowMessage(UIStrings.HintBag, 6);
                    }
                    if (inventory.bag.Count >= 2) Enter(Step.T10);
                    break;
                case Step.T10: if (game.TutorialBox && game.TutorialBox.Opened) Enter(Step.T11); break;
                case Step.T11:
                    var enemy = game.enemy;
                    if (!FightDone)
                    {
                        float distance = enemy ? Vector3.Distance(enemy.Center, player.Chest) : 0;
                        FightDone = !enemy || enemy.Stunned || !player.Swimming || distance > startDistance + 8
                            || enemy.HasAlerted && distance > 12;
                        if (FightDone && enemy) enemy.Approach(false);
                    }
                    if (FightDone) Enter(Step.T12);
                    break;
                case Step.T12:
                    if (inventory.CargoJunk >= 1 && !inventory.CarriesJunk && !player.Swimming && !player.Climbing) Enter(Step.T13);
                    break;
                case Step.T13: if (!game.Diving) Enter(Step.T14); break;     // Head Back, the Day Summary, Continue
                case Step.T14: if (ui.sold > 0 && game.hold.Count == 0) Enter(Step.T15); break;
                case Step.T15:
                    if (sailing)
                    {
                        if (Sailed(dt)) Enter(Step.T16);
                        break;
                    }
                    if (!dayTwoSaid && time > 9)
                    {
                        dayTwoSaid = true;
                        Say(UIStrings.RadioDayTwo);
                    }
                    break;
                case Step.T16:
                    var offset = game.World.ferry.position - SteerTarget;
                    offset.y = 0;
                    if (offset.magnitude < 8) { game.LeaveHelm(); Enter(Step.T17); }   // arriving lets go of the wheel itself
                    break;
                case Step.T17: if (Fragment && inventory.twoHanded == Fragment) Enter(Step.T18); break;
                case Step.T18: if (time >= game.data.fragmentSeconds) Enter(Step.T19); break;
                // From here on nothing the player does matters: the diver has no control and the swarm finishes the dive.
                case Step.T19:
                    Thrash();
                    SinkFragment(dt);
                    if (time >= SwarmSeconds) Enter(Step.T20); else Shoot();
                    break;
                case Step.T20:
                    SinkFragment(dt);
                    SharkTick();
                    if (!bitten) Thrash();
                    Shoot();
                    if (time >= DeathSeconds) ui.Show(UIScreenId.SignalLost);
                    break;
            }
        }

        void Hints(float dt)
        {
            if (!game.Diving || Current >= Step.T18) return;
            var player = game.player;
            if (game.vitals.oxygen > 0.5f) given.Remove(LowOxygen);
            else if (game.vitals.oxygen < 0.3f && player.Swimming) HintNow(LowOxygen);
            if (player.Swimming && game.World.GetComponentsInChildren<WorldItem>().Any(i => i.data.junk
                    && Vector3.Distance(i.transform.position, player.Chest) < 3.5f)) Hint(NearJunk);
            if (game.inventory.CarriesJunk) Hint(Bag);
            if ((hintLeft -= dt) <= 0 && hints.Count > 0) Show(hints.Dequeue());
        }

        // Signal lost (T20 text, then T21): the screen advances by itself, this only adds the sound and the step.
        public void Ending()
        {
            var view = game.ui.View<SignalLostView>();
            if (!cutHeard && view.lines[1].activeSelf)
            {
                cutHeard = true;
                game.sound.Play("sfx_radio_putus");
            }
            if (view.lines[2].activeSelf) Current = Step.T21;
        }

        // Where the arrows point right now.
        public void Targets(List<Vector3> into)
        {
            switch (Current)
            {
                case Step.T2: At(into, PointId.TerminalShop, 2.05f, Interaction.ThingAhead); break;
                case Step.T3: At(into, PointId.TerminalUpgrade, 2.05f, Interaction.ThingAhead); break;
                case Step.T4:
                case Step.T15:
                    if (MapChosen) At(into, PointId.BoardFerry);
                    else At(into, PointId.TerminalMap, 2.05f, Interaction.ThingAhead);
                    break;
                case Step.T6:
                    if (game.rack.Count > 0) At(into, PointId.GearRack, 1.7f, Interaction.ThingAhead * 0.8f);
                    break;
                case Step.T7: At(into, PointId.ChartTable, 1.7f, Interaction.ThingAhead); break;
                case Step.T8:
                    if (!game.player.Swimming) At(into, PointId.DivePoint);
                    break;
                case Step.T9:
                    if (game.player.Swimming) NearestJunk(into);
                    else At(into, PointId.DivePoint);
                    break;
                case Step.T10:
                    if (game.TutorialBox && !game.TutorialBox.Opened) into.Add(game.TutorialBox.Center + Vector3.up * 0.8f);
                    break;
                case Step.T12:
                    if (game.player.Swimming)
                    {
                        if (game.inventory.CarriesJunk) At(into, PointId.LadderBottom, 1.5f);
                        else NearestJunk(into);
                    }
                    else if (game.inventory.CarriesJunk) At(into, PointId.CargoArea);
                    else At(into, PointId.DivePoint);
                    break;
                case Step.T13:
                    if (game.Diving) At(into, PointId.ChartTable, 1.7f, Interaction.ThingAhead);
                    break;
                case Step.T14: At(into, PointId.TerminalSell, 2.05f, Interaction.ThingAhead); break;
                case Step.T16:
                    if (game.Steering) into.Add(SteerTarget + Vector3.up * 3);
                    else At(into, PointId.Helm, 1.7f, Interaction.ThingAhead);
                    break;
            }
            if (into.Count == 0 && game.Diving && game.player.Swimming && game.vitals.oxygen < 0.3f && Current < Step.T18)
                At(into, PointId.LadderBottom, 1.5f);
        }

        // Just above the thing itself: a terminal screen or rack is ahead of the point where it is used from.
        void At(List<Vector3> into, PointId id, float above = 1.7f, float ahead = 0)
        {
            var p = game.Point(id);
            if (p) into.Add(p.position + p.forward * ahead + Vector3.up * above);
        }

        void NearestJunk(List<Vector3> into)
        {
            var junk = game.World.GetComponentsInChildren<WorldItem>().Where(i => i.data.junk)
                .OrderBy(i => Vector3.Distance(i.transform.position, game.player.Chest)).FirstOrDefault();
            if (junk) into.Add(junk.Bounds.center + Vector3.up * 0.7f);
        }
    }
}
