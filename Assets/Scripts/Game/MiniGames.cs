using System;
using System.Collections.Generic;
using DeepSeaDive.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Random = UnityEngine.Random;

namespace DeepSeaDive.Game
{
    // The five island games (GDD 18.2). They only run for Rowan on the island, pay no Credits and are not saved.
    public class MiniGames
    {
        public const float LeaveRange = 3, TargetHeight = 0.88f, TargetRadius = 0.5f, BoltRange = 40, ZoneHalf = 0.1f;
        // Which bin each piece of trash belongs in: Plastic, Metal, Glass, Special.
        public static readonly string[][] Bins =
        {
            new[] { "junk_botol_plastik", "junk_kantong_plastik", "junk_jaring" },
            new[] { "junk_kaleng", "junk_pipa_besi", "junk_jangkar" },
            new[] { "junk_botol_kaca" },
            new[] { "junk_aki_mobil", "junk_ban", "junk_tv", "junk_drum_minyak", "junk_mesin_perahu", "junk_kotak_hitam" }
        };

        class Plot { public int stage; public bool wet; public float left; }

        readonly GameDirector game;
        readonly Dictionary<MiniGameSpot, Plot> plots = new Dictionary<MiniGameSpot, Plot>();
        MiniGameSpot active;
        public bool Busy => active;
        public string Prompt { get; private set; } = "";
        public int Score { get; private set; }
        public int Best { get; private set; }
        public int Harvest { get; private set; }
        public int Planted { get; private set; }
        // Sorting: the piece on the table and its bin. Fishing: 0 lowering, 1 waiting, 2 bite, 3 reeling, 4 showing the catch.
        public string Item { get; private set; }
        public int Bin { get; private set; }
        public int Step { get; private set; }
        public float Left { get; private set; }
        // Reeling: the marker and the zone it must stay in (0 bottom .. 1 top), the catch meter and the line tension.
        public float Marker { get; private set; }
        public float Zone { get; private set; }
        public float Catch { get; private set; }
        public float Strain { get; private set; }

        float reload, wait;
        int round, right;
        // Range
        Vector3[] home, scale0;     // where the targets stand, read once per world
        Quaternion[] upright;
        float[] down, tilt, hitPop;
        float clock, flown, goldenTimer;
        int streak, goldenIndex = -1;
        bool flying, frenzyAnnounced;
        MaterialPropertyBlock targetTint;
        static readonly Color GoldTint = new Color(1f, 0.82f, 0.18f), SplashColor = new Color(0.75f, 0.95f, 1f, 0.85f);
        Vector3 bolt, aim;
        // Fishing
        Vector3 water;
        GameObject caught;
        float zoneSeed, zoneSpeed;
        Reel reel;

        public MiniGames(GameDirector game) { this.game = game; }

        GameData Data => game.data;
        float GrowSpeed => game.ui.View<UpgradeView>().Owns(UIStrings.Lounge) ? 2 : 1;     // GDD 6.5
        public int Stage(MiniGameSpot spot) => plots.TryGetValue(spot, out var p) ? p.stage : 0;

        // A new world: everything on the island starts over.
        public void ResetState()
        {
            Stop();
            home = null;
            plots.Clear();
            Harvest = Planted = 0;
        }

        // Plants grow while time runs, whichever game is being played.
        public void Grow(float dt)
        {
            foreach (var pair in plots)
            {
                var plot = pair.Value;
                if (!plot.wet || (plot.left -= dt * GrowSpeed) > 0) continue;
                plot.wet = false;
                plot.stage++;
                Show(pair.Key, plot.stage);
                game.sound.Play("sfx_ambil");
            }
        }

        // What E does at a spot while no game is running. A null action only shows the text.
        public string Offer(MiniGameSpot spot, out Action use)
        {
            use = () => Begin(spot);
            if (spot.kind == MiniGameKind.Range) return UIStrings.RangeStart;
            if (spot.kind == MiniGameKind.Fishing) return UIStrings.FishingStart;
            if (spot.kind == MiniGameKind.Sorting) return UIStrings.SortStart;
            bool nursery = spot.kind == MiniGameKind.Nursery;
            plots.TryGetValue(spot, out var plot);
            if (plot == null || plot.stage == 0) return nursery ? UIStrings.NurseryPlant : UIStrings.GardenPlant;
            if (plot.stage == 3) return nursery ? UIStrings.NurseryMove : UIStrings.GardenHarvest;
            if (!plot.wet) return UIStrings.Water;
            use = null;
            return UIStrings.Growing.Replace("{seconds}", Mathf.CeilToInt(plot.left / GrowSpeed).ToString());
        }

        void Begin(MiniGameSpot spot)
        {
            if (spot.kind == MiniGameKind.Garden || spot.kind == MiniGameKind.Nursery) { Tend(spot); return; }
            active = spot;
            Score = Step = round = right = 0;
            reload = 0;
            if (spot.kind == MiniGameKind.Range) StartRange();
            else if (spot.kind == MiniGameKind.Fishing) Cast();
            else NextPiece();
            Say();
        }

        void Tend(MiniGameSpot spot)
        {
            if (!plots.TryGetValue(spot, out var plot)) plots[spot] = plot = new Plot();
            if (plot.stage == 0)
            {
                plot.stage = 1;
                game.sound.Play("sfx_lepas");
            }
            else if (plot.stage < 3)
            {
                plot.wet = true;
                plot.left = Data.plantGrowSeconds;
                game.sound.Play("sfx_gelembung");
            }
            else
            {
                plot.stage = 0;
                if (spot.kind == MiniGameKind.Garden)
                    game.ui.ShowMessage(UIStrings.Harvested.Replace("{count}", (++Harvest).ToString()), 4);
                else if (Planted < spot.cove.Length)
                {
                    spot.cove[Planted++].SetActive(true);
                    game.ui.ShowMessage(UIStrings.CovePlanted.Replace("{count}", Planted.ToString()).Replace("{max}", spot.cove.Length.ToString()), 4);
                }
                else game.ui.ShowMessage(UIStrings.CoveFull, 4);
                game.sound.Play("sfx_simpan");
            }
            Show(spot, plot.stage);
        }

        static void Show(MiniGameSpot spot, int stage)
        {
            for (int i = 0; i < spot.models.Length; i++) spot.models[i].SetActive(stage > 0 && i == Mathf.Min(stage, spot.models.Length) - 1);
        }

        // One frame of the running game.
        public void Tick(float dt, Keyboard keys, Mouse mouse)
        {
            if (!active) return;
            var d = active.transform.position - game.player.transform.position;
            bool quit = keys != null && keys.eKey.wasPressedThisFrame;
            if (new Vector2(d.x, d.z).magnitude > LeaveRange) { Finish(); return; }
            if (active.kind == MiniGameKind.Range) Range(dt, mouse, quit);
            else if (active.kind == MiniGameKind.Fishing) Fish(dt, quit, mouse);
            else Sort(keys, quit);
            Say();
        }

        void Say()
        {
            Prompt = "";
            if (!active) return;
            if (active.kind == MiniGameKind.Range)
            {
                string baseLine = UIStrings.RangePlay.Replace("{time}", Mathf.CeilToInt(Left).ToString()).Replace("{score}", Score.ToString());
                int mult = StreakMultiplier;
                Prompt = streak >= 2 ? $"{baseLine}   Streak {streak}" + (mult > 1 ? $" (x{mult})" : "") : baseLine;
            }
            else if (active.kind == MiniGameKind.Fishing) Prompt = Step == 2 ? UIStrings.FishingBite : Step == 3 ? UIStrings.FishingReel : Step == 4 ? "" : UIStrings.FishingWait;
            else Prompt = UIStrings.SortAsk.Replace("{item}", Data.Item(Item).displayName);
        }

        // Ends the running game and shows its result.
        void Finish()
        {
            if (!active) return;
            if (active.kind == MiniGameKind.Range)
            {
                bool newBest = Score > 0 && Score > Best;
                Best = Mathf.Max(Best, Score);
                if (newBest) game.sound.Play("sfx_kuota_lolos");
                game.ui.ShowMessage(UIStrings.RangeEnd.Replace("{score}", Score.ToString()).Replace("{best}", Best.ToString()), 5);
            }
            else if (active.kind == MiniGameKind.Sorting && round > 0)
                game.ui.ShowMessage(UIStrings.SortEnd.Replace("{right}", right.ToString()).Replace("{total}", round.ToString()), 5);
            Stop();
        }

        // Puts every model back, without a message.
        void Stop()
        {
            var spot = active;
            active = null;
            Prompt = "";
            Item = null;
            if (game.hands) game.hands.Gun = null;
            if (!spot) return;
            if (spot.kind == MiniGameKind.Fishing) spot.tool.transform.position = water;   // the next cast starts from the authored point
            if (reel != null && reel.root != null) reel.root.SetActive(false);
            if (spot.tool) spot.tool.SetActive(false);
            if (spot.extra) spot.extra.SetActive(false);
            // the range targets go back to where they stand, then away
            if (spot.kind == MiniGameKind.Range)
            {
                ClearGolden();
                for (int i = 0; i < spot.models.Length; i++)
                {
                    spot.models[i].transform.SetPositionAndRotation(home[i], upright[i]);
                    spot.models[i].transform.localScale = scale0[i];
                }
            }
            foreach (var model in spot.models) model.SetActive(false);
        }

        // ---------------------------------------------------------------- shooting range

        int StreakMultiplier => streak >= 6 ? 3 : streak >= 3 ? 2 : 1;

        static float EaseOutBack(float t)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            float u = Mathf.Clamp01(t) - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }

        void SetTargetTint(int index, Color? tint)
        {
            if (active == null || index < 0 || index >= active.models.Length) return;
            targetTint ??= new MaterialPropertyBlock();
            foreach (var r in active.models[index].GetComponentsInChildren<Renderer>(true))
            {
                if (tint.HasValue)
                {
                    r.GetPropertyBlock(targetTint);
                    targetTint.SetColor("_BaseColor", tint.Value);
                    r.SetPropertyBlock(targetTint);
                }
                else r.SetPropertyBlock(null);
            }
        }

        void ClearGolden()
        {
            if (goldenIndex >= 0) SetTargetTint(goldenIndex, null);
            goldenIndex = -1;
            goldenTimer = 0;
        }

        void PickGolden()
        {
            ClearGolden();
            var standing = new List<int>();
            for (int i = 0; i < down.Length; i++) if (down[i] <= 0) standing.Add(i);
            if (standing.Count == 0) return;
            goldenIndex = standing[Random.Range(0, standing.Count)];
            goldenTimer = 6.5f;
            SetTargetTint(goldenIndex, GoldTint);
            var pos = active.models[goldenIndex].transform.TransformPoint(0, TargetHeight, 0);
            Enemy.Burst(pos, 10, 0.1f, GoldTint, 1.4f);
            game.sound.Play("sfx_radar_ping");
        }

        void StartRange()
        {
            Left = Data.rangeSeconds;
            clock = 0;
            flying = false;
            streak = 0;
            frenzyAnnounced = false;
            goldenIndex = -1;
            goldenTimer = 7.5f;     // first golden bonus target appears shortly into the round
            int n = active.models.Length;
            if (home == null)
            {
                home = new Vector3[n];
                upright = new Quaternion[n];
                scale0 = new Vector3[n];
                for (int i = 0; i < n; i++)
                {
                    home[i] = active.models[i].transform.position;
                    upright[i] = active.models[i].transform.rotation;
                    scale0[i] = active.models[i].transform.localScale;
                }
            }
            down = new float[n];
            tilt = new float[n];
            hitPop = new float[n];
            // The targets pop up one after another with spring overshoot.
            for (int i = 0; i < n; i++)
            {
                active.models[i].SetActive(true);
                active.models[i].transform.localScale = Vector3.zero;
                SetTargetTint(i, null);
            }
            active.tool.SetActive(true);
            game.hands.Gun = active.tool.transform;
        }

        void Range(float dt, Mouse mouse, bool quit)
        {
            Left -= dt;
            reload -= dt;
            clock += dt;
            if (quit || Left <= 0) { Finish(); return; }

            bool frenzy = Left <= 15f;
            if (frenzy && !frenzyAnnounced)
            {
                frenzyAnnounced = true;
                game.ui.ShowMessage("FINAL 15 SECONDS! Targets speed up!", 2.5f);
                game.sound.Play("sfx_waspada");
            }

            // Periodically highlight one standing target in gold for bonus points.
            goldenTimer -= dt;
            if (goldenIndex >= 0 && (goldenTimer <= 0 || down[goldenIndex] > 0))
            {
                ClearGolden();
                goldenTimer = frenzy ? 5.5f : 8.5f;
            }
            else if (goldenIndex < 0 && goldenTimer <= 0)
            {
                PickGolden();
            }

            float speedBoost = frenzy ? 1.35f : 1f;
            for (int i = 0; i < down.Length; i++)
            {
                bool wasDown = down[i] > 0;
                down[i] -= dt;
                hitPop[i] = Mathf.Max(0, hitPop[i] - dt);
                if (wasDown && down[i] <= 0) hitPop[i] = 0.22f;     // fresh pop-up bounce
                var t = active.models[i].transform;
                bool isGold = i == goldenIndex;
                float driftSpeed = (0.6f + 0.17f * i) * speedBoost * (isGold ? 1.25f : 1f);
                float driftAmp = isGold ? 1.65f : 1.2f;
                float bob = Mathf.Sin(clock * 2.4f + i * 1.3f) * 0.08f;
                t.position = home[i] + upright[i] * Vector3.right * (Mathf.Sin(clock * driftSpeed + i) - Mathf.Sin(i)) * driftAmp + Vector3.up * bob;

                // Smooth spring tilt instead of instant snap.
                float goalTilt = down[i] > 0 ? -85f : 0f;
                tilt[i] = Mathf.Lerp(tilt[i], goalTilt, 1f - Mathf.Exp(-14f * dt));
                float rollBob = Mathf.Cos(clock * 2.1f + i) * 3.5f;
                t.rotation = upright[i] * Quaternion.Euler(tilt[i], 0, rollBob);

                float intro = Mathf.Clamp01((clock - 0.15f * i) / 0.28f);
                float baseScale = intro < 1f ? EaseOutBack(intro) : 1f;
                float pulse = hitPop[i] > 0 ? 1f + Mathf.Sin((hitPop[i] / 0.22f) * Mathf.PI) * 0.18f : (isGold ? 1.08f + Mathf.Sin(clock * 8f) * 0.04f : 1f);
                t.localScale = scale0[i] * Mathf.Max(0.001f, baseScale * pulse);
            }

            var view = game.view.transform;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame && reload <= 0)
            {
                // Hot streaks shave a little off the reload so chains feel snappy.
                reload = Mathf.Max(0.55f, Data.rangeReload - (streak >= 3 ? 0.2f : 0f));
                bolt = view.position;
                aim = view.forward;
                flying = true;
                flown = 0;
                active.extra.SetActive(true);
                game.hands.Once("tembak");
                game.sound.Play("sfx_harpoon");
                game.vitals.AddTrauma(0.14f);
            }
            if (!flying) return;
            float step = Data.boltSpeed * dt;
            var next = bolt + aim * step;
            for (int i = 0; i < down.Length; i++)
            {
                if (down[i] > 0) continue;
                var center = active.models[i].transform.TransformPoint(0, TargetHeight, 0);
                // The closest point of this frame's flight to the middle of the target.
                var closest = bolt + aim * Mathf.Clamp(Vector3.Dot(center - bolt, aim), 0, step);
                float off = (center - closest).magnitude;
                if (off > TargetRadius) continue;

                bool isGold = i == goldenIndex;
                bool bullseye = off <= 0.18f;
                streak++;
                int mult = StreakMultiplier;
                int gained = (isGold ? 3 : bullseye ? 2 : 1) * mult;
                Score += gained;
                down[i] = frenzy ? 1.25f : 2f;
                hitPop[i] = 0.22f;
                flying = false;

                if (isGold)
                {
                    ClearGolden();
                    goldenTimer = frenzy ? 5f : 8f;
                    Enemy.Burst(closest, 18, 0.13f, GoldTint, 1.8f);
                    game.ui.Hud.HitMarker(true, true);
                    game.sound.Play("sfx_ambil");
                    game.ui.ShowMessage($"GOLDEN TARGET! +{gained}", 1.6f);
                }
                else if (bullseye)
                {
                    Enemy.Burst(closest, 14, 0.1f, GoldTint, 1.5f);
                    game.ui.Hud.HitMarker(true, true);
                    game.ui.ShowMessage($"BULLSEYE! +{gained}", 1.3f);
                }
                else
                {
                    Enemy.Burst(closest, 10, 0.08f, SplashColor, 1.2f);
                    game.ui.Hud.HitMarker(false, false);
                }
                game.vitals.AddTrauma(isGold || bullseye ? 0.24f : 0.16f);
                game.sound.Play("sfx_pukul_kena");
                break;
            }
            bolt = next;
            flown += step;
            if (flying && (flown > BoltRange || bolt.y < game.World.waterY))
            {
                if (bolt.y < game.World.waterY)
                {
                    Enemy.Burst(new Vector3(bolt.x, game.World.waterY + 0.05f, bolt.z), 10, 0.09f, SplashColor, 1.1f);
                    game.sound.Play("sfx_cebur");
                }
                streak = 0;
                flying = false;
            }
            active.extra.SetActive(flying);
            active.extra.transform.SetPositionAndRotation(bolt, Quaternion.LookRotation(aim));
        }

        // ---------------------------------------------------------------- magnet fishing

        void Cast()
        {
            water = active.tool.transform.position;
            wait = 0.8f;
            active.tool.SetActive(true);
            active.extra.SetActive(true);
            Hang(water + Vector3.up * 1.3f);
            game.sound.Play("sfx_lepas");
        }

        // Puts the magnet there and stretches the rope from the reel to its top, keeping the authored water point.
        void Hang(Vector3 at)
        {
            var magnet = active.tool.transform;
            magnet.position = at;
            var rope = active.extra.transform;
            var to = at + Vector3.up * 0.28f - rope.position;
            rope.rotation = Quaternion.LookRotation(to);
            rope.localScale = new Vector3(1, 1, to.magnitude);
        }

        void Fish(float dt, bool quit, Mouse mouse)
        {
            wait -= dt;
            var magnet = active.tool.transform;
            if (Step == 0)
            {
                Hang(water + Vector3.up * Mathf.Lerp(-0.1f, 1.3f, wait / 0.8f));
                if (wait > 0) return;
                Step = 1;
                wait = Random.Range(2f, 5f);
                game.sound.Play("sfx_cebur");
            }
            else if (Step == 1)
            {
                if (quit) { EndCast(UIStrings.FishingEarly); return; }
                if (wait > 0) return;
                Step = 2;
                wait = Data.biteWindow;
                game.sound.Play("sfx_radar_ping");
            }
            else if (Step == 2)
            {
                Hang(water + Vector3.up * (-0.1f + Mathf.Sin(wait * 30) * 0.08f));
                if (mouse != null && mouse.leftButton.wasPressedThisFrame) Hook();
                else if (wait <= 0) EndCast(UIStrings.FishingLost);
            }
            else if (Step == 3) Fight(dt, mouse != null && mouse.leftButton.isPressed);
            else
            {
                // The catch rises out of the water, hanging under the magnet.
                Carry(new Vector3(magnet.position.x, Mathf.MoveTowards(magnet.position.y, water.y + 1.7f, dt * 1.5f), magnet.position.z));
                if (wait <= 0) EndCast(null);
            }
        }

        // The bite: whatever is on the magnet is hooked, and the reel starts.
        void Hook()
        {
            int i = Random.Range(0, active.models.Length);
            Item = active.ids[i];
            caught = active.models[i];
            caught.SetActive(true);
            var data = Data.Item(Item);
            zoneSeed = Random.Range(0f, 100f);
            zoneSpeed = 0.6f + 0.15f * data.weight + 0.15f * data.rarity;     // heavier and rarer catches wriggle faster
            Marker = 0.5f; Catch = 0.3f; Strain = 0; clock = 0;
            Step = 3;
            Ui().root.SetActive(true);
            game.sound.Play("sfx_lepas");
        }

        // Hold LEFT MOUSE to reel up, let go to drop. The marker inside the zone fills the catch meter; outside it the
        // meter drains and the line tenses. The catch is lost when the meter is empty, the line snaps at full tension.
        void Fight(float dt, bool reeling)
        {
            clock += dt;
            Marker = Mathf.Clamp01(Marker + dt * (reeling ? 1.2f : -0.8f));
            // Perlin noise gives an erratic but smooth wriggle, never a jump.
            Zone = Mathf.Clamp(0.5f + 1.8f * (Mathf.PerlinNoise(zoneSeed, clock * zoneSpeed) - 0.5f), 0.1f, 0.9f);
            bool inside = Mathf.Abs(Marker - Zone) <= ZoneHalf;
            Catch = Mathf.Clamp01(Catch + dt * (inside ? 0.2f : -0.2f));
            Strain = Mathf.Clamp01(Strain + dt * (inside ? -0.3f : 0.4f));
            Carry(water + Vector3.up * Mathf.Lerp(-0.1f, 1.3f, Catch));     // the catch comes up with the meter
            ShowReel();
            if (Catch >= 1) Landed();
            else if (Catch <= 0) EndCast(UIStrings.FishingLost);
            else if (Strain >= 1) EndCast(UIStrings.FishingSnap);
        }

        void Landed()
        {
            Step = 4;
            wait = 3;
            Ui().root.SetActive(false);
            game.inventory.CountTrash();
            var name = Data.Item(Item).displayName;
            game.ui.ShowMessage(name + ": " + UIStrings.Fact(name), 5);
            game.sound.Play("sfx_ambil");
        }

        // Hangs the magnet at a point and carries the catch under it.
        void Carry(Vector3 at)
        {
            Hang(at);
            var renderers = caught.GetComponentsInChildren<Renderer>();
            var bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            caught.transform.position += new Vector3(at.x, at.y - bounds.extents.y, at.z) - bounds.center;
        }

        void EndCast(string message)
        {
            if (message != null) game.ui.ShowMessage(message, 4);
            Stop();
        }

        // ---------------------------------------------------------------- reel bar

        class Reel { public GameObject root; public RectTransform zone, marker, catchMeter, strain; }
        const float BarHeight = 420;
        static readonly Color PanelColor = new Color(0, 0, 0, 0.55f), ZoneColor = new Color32(0x7F, 0xE0, 0x9A, 150),
            MarkerColor = Color.white, CatchColor = new Color32(0x6F, 0xD0, 0x6A, 255), TenseColor = new Color32(0xD6, 0x4A, 0x3C, 255);

        // The reel bar beside the middle of the screen, built once: the panel, the zone, the marker, the catch meter (left)
        // and the line tension (right).
        Reel Ui()
        {
            if (reel != null && reel.root != null) return reel;
            var go = new GameObject("ReelBar", typeof(Canvas), typeof(CanvasScaler));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 5;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            reel = new Reel { root = go };
            Span(Part(go.transform, PanelColor, 0, 96), 0, 1);
            reel.strain = Part(go.transform, TenseColor, -26, 16);
            reel.catchMeter = Part(go.transform, CatchColor, 26, 16);
            reel.zone = Part(go.transform, ZoneColor, 0, 40);
            reel.marker = Part(go.transform, MarkerColor, 0, 64);
            go.SetActive(false);
            return reel;
        }

        static RectTransform Part(Transform parent, Color color, float x, float width)
        {
            var go = new GameObject("Part", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = color;
            var r = (RectTransform)go.transform;
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
            r.pivot = new Vector2(0.5f, 0);
            r.anchoredPosition = new Vector2(x, 0);
            r.sizeDelta = new Vector2(width, 0);
            return r;
        }

        // Stretches a part from one height to another, 0 at the bottom of the bar and 1 at the top.
        static void Span(RectTransform r, float from, float to)
        {
            r.anchoredPosition = new Vector2(r.anchoredPosition.x, -BarHeight / 2 + from * BarHeight);
            r.sizeDelta = new Vector2(r.sizeDelta.x, (to - from) * BarHeight);
        }

        void ShowReel()
        {
            var r = Ui();
            Span(r.zone, Zone - ZoneHalf, Zone + ZoneHalf);
            Span(r.marker, Marker - 0.01f, Marker + 0.01f);
            Span(r.catchMeter, 0, Catch);
            Span(r.strain, 0, Strain);
        }

        // ---------------------------------------------------------------- trash sorting

        void NextPiece()
        {
            // The bin first, so the single glass item turns up as often as the others.
            Bin = Random.Range(0, Bins.Length);
            Item = Bins[Bin][Random.Range(0, Bins[Bin].Length)];
            for (int i = 0; i < active.models.Length; i++) active.models[i].SetActive(active.ids[i] == Item);
        }

        void Sort(Keyboard keys, bool quit)
        {
            if (quit) { Finish(); return; }
            if (keys == null) return;
            for (int choice = 0; choice < Bins.Length; choice++)
            {
                if (!keys[Key.Digit1 + choice].wasPressedThisFrame) continue;
                bool ok = choice == Bin;
                if (ok) right++;
                round++;
                var name = Data.Item(Item).displayName;
                game.sound.Play(ok ? "sfx_simpan" : "sfx_ui_gagal");
                if (round >= Data.sortRounds) { Finish(); return; }
                game.ui.ShowMessage(ok ? UIStrings.SortRight + " " + UIStrings.Fact(name)
                    : UIStrings.SortWrong.Replace("{item}", name).Replace("{bin}", UIStrings.SortBins[Bin]), 4);
                NextPiece();
                return;
            }
        }
    }
}
