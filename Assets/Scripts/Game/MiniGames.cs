using System;
using System.Collections.Generic;
using DeepSeaDive.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using Random = UnityEngine.Random;

namespace DeepSeaDive.Game
{
    // The five island games (GDD 18.2). They only run for Rowan on the island, pay no Credits and are not saved.
    public class MiniGames
    {
        public const float LeaveRange = 3, TargetHeight = 0.88f, TargetRadius = 0.5f, BoltRange = 40;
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
        // Sorting: the piece on the table and its bin. Fishing: 0 lowering, 1 waiting, 2 pull, 3 showing the catch.
        public string Item { get; private set; }
        public int Bin { get; private set; }
        public int Step { get; private set; }
        public float Left { get; private set; }

        float reload, wait;
        int round, right;
        // Range
        Vector3[] home, scale0;     // where the targets stand, read once per world
        Quaternion[] upright;
        float[] down;
        float clock, flown;
        Vector3 bolt, aim;
        bool flying;
        // Fishing
        Vector3 water;
        GameObject caught;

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
            else if (active.kind == MiniGameKind.Fishing) Fish(dt, quit);
            else Sort(keys, quit);
            Say();
        }

        void Say()
        {
            Prompt = "";
            if (!active) return;
            if (active.kind == MiniGameKind.Range)
                Prompt = UIStrings.RangePlay.Replace("{time}", Mathf.CeilToInt(Left).ToString()).Replace("{score}", Score.ToString());
            else if (active.kind == MiniGameKind.Fishing) Prompt = Step == 2 ? UIStrings.FishingPull : Step == 3 ? "" : UIStrings.FishingWait;
            else Prompt = UIStrings.SortAsk.Replace("{item}", Data.Item(Item).displayName);
        }

        // Ends the running game and shows its result.
        void Finish()
        {
            if (!active) return;
            if (active.kind == MiniGameKind.Range)
            {
                Best = Mathf.Max(Best, Score);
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
            if (spot.tool) spot.tool.SetActive(false);
            if (spot.extra) spot.extra.SetActive(false);
            // the range targets go back to where they stand, then away
            if (spot.kind == MiniGameKind.Range)
                for (int i = 0; i < spot.models.Length; i++)
                {
                    spot.models[i].transform.SetPositionAndRotation(home[i], upright[i]);
                    spot.models[i].transform.localScale = scale0[i];
                }
            foreach (var model in spot.models) model.SetActive(false);
        }

        // ---------------------------------------------------------------- shooting range

        void StartRange()
        {
            Left = Data.rangeSeconds;
            clock = 0;
            flying = false;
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
            // The targets pop up one after another (GDD 18.2).
            for (int i = 0; i < n; i++)
            {
                active.models[i].SetActive(true);
                active.models[i].transform.localScale = Vector3.zero;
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
            for (int i = 0; i < down.Length; i++)
            {
                down[i] -= dt;
                var t = active.models[i].transform;
                // Floating targets drift sideways; a hit one lies flat for a moment.
                t.position = home[i] + upright[i] * Vector3.right * (Mathf.Sin(clock * (0.6f + 0.17f * i) + i) - Mathf.Sin(i)) * 1.2f;
                t.rotation = upright[i] * Quaternion.Euler(down[i] > 0 ? -85 : 0, 0, 0);
                float pop = Mathf.Clamp01((clock - 0.15f * i) / 0.25f);
                t.localScale = scale0[i] * Mathf.Max(0.001f, 1 - Mathf.Pow(1 - pop, 3));
            }
            var view = game.view.transform;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame && reload <= 0)
            {
                reload = Data.rangeReload;
                bolt = view.position;
                aim = view.forward;
                flying = true;
                flown = 0;
                active.extra.SetActive(true);
                game.hands.Once("tembak");
                game.sound.Play("sfx_harpoon");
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
                if ((center - closest).magnitude > TargetRadius) continue;
                down[i] = 2;
                Score++;
                flying = false;
                game.sound.Play("sfx_pukul_kena");
                break;
            }
            bolt = next;
            flown += step;
            if (flown > BoltRange || bolt.y < game.World.waterY) flying = false;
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

        void Fish(float dt, bool pull)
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
                if (pull) { EndCast(UIStrings.FishingEarly); return; }
                if (wait > 0) return;
                Step = 2;
                wait = Data.biteWindow;
                game.sound.Play("sfx_radar_ping");
            }
            else if (Step == 2)
            {
                Hang(water + Vector3.up * (-0.1f + Mathf.Sin(wait * 30) * 0.08f));
                if (pull)
                {
                    int i = Random.Range(0, active.models.Length);
                    Item = active.ids[i];
                    caught = active.models[i];
                    caught.SetActive(true);
                    Step = 3;
                    wait = 3;
                    game.inventory.CountTrash();
                    var name = Data.Item(Item).displayName;
                    game.ui.ShowMessage(name + ": " + UIStrings.Fact(name), 5);
                    game.sound.Play("sfx_ambil");
                }
                else if (wait <= 0) EndCast(UIStrings.FishingLost);
            }
            else
            {
                // The catch rises out of the water, hanging under the magnet.
                var at = new Vector3(magnet.position.x, Mathf.MoveTowards(magnet.position.y, water.y + 1.7f, dt * 1.5f), magnet.position.z);
                Hang(at);
                var renderers = caught.GetComponentsInChildren<Renderer>();
                var bounds = renderers[0].bounds;
                foreach (var r in renderers) bounds.Encapsulate(r.bounds);
                caught.transform.position += new Vector3(at.x, at.y - bounds.extents.y, at.z) - bounds.center;
                if (wait <= 0) EndCast(null);
            }
        }

        void EndCast(string message)
        {
            if (message != null) game.ui.ShowMessage(message, 4);
            Stop();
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
