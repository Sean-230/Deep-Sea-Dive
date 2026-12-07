using System.Collections.Generic;
using System.Linq;
using DeepSeaDive.UI;
using UnityEngine;

namespace DeepSeaDive.Game
{
    // The goal line, one-time hints and Rowan's first-day arrows (GDD 15.6 v2, part 2).
    public partial class GameDirector
    {
        public GoalLine Goal { get; private set; }
        public const string EventDied = "died", EventBagFull = "bagfull", EventQuotaDue = "quotadue";

        // A hint waits its turn; 'wait' holds back the bag hint so the "bag is full" message shows first.
        sealed class Hint { public string text; public bool radio; public float wait; }
        readonly List<Hint> hints = new List<Hint>();
        readonly HashSet<string> shown = new HashSet<string>();      // keys of the hints queued this run
        bool cargoChartHint;
        float hintDelay;                                             // gap after each hint so they never overlap

        void CreateGuide() => Goal = GoalLine.Create(ui.Radio.text.font);

        // A new Tutorial or a new run: every one-time hint may show again.
        void ResetGuide()
        {
            shown.Clear();
            hints.Clear();
            hintDelay = 0;
        }

        // Every frame while a world or a screen is up. 'frozen' is true while a window is open over the game.
        void GuideTick(float dt, bool frozen)
        {
            bool playing = World && !Filming && (CurrentMode == Mode.Tutorial || CurrentMode == Mode.Rowan);
            if (playing && !frozen) Goal.Show(GoalText()); else Goal.Hide();     // a window covers the top right corner
            if (!playing || frozen || CurrentMode != Mode.Rowan) return;

            // Hints count down only while time runs, so a window over the game pauses them.
            hintDelay -= dt;
            if (hints.Count > 0)
            {
                hints[0].wait -= dt;
                // A radio hint waits for the line on screen, so Voss is never cut off mid-sentence.
                if (hints[0].wait <= 0 && hintDelay <= 0 && !(hints[0].radio && ui.Radio.Playing))
                {
                    var hint = hints[0];
                    hints.RemoveAt(0);
                    if (hint.radio)
                    {
                        sound.Play("sfx_radio_masuk");
                        ui.ShowRadio(UIStrings.Voss, hint.text);
                        hintDelay = 8;
                    }
                    else
                    {
                        ui.ShowMessage(hint.text, 6);
                        hintDelay = 6;
                    }
                }
            }

            if (Diving) ControlHints();

            // Unlock hints: on the island, once a map is affordable.
            if (Diving || Filming) return;
            var cards = ui.View<MapView>().cards;
            for (int i = 0; i < cards.Length; i++)
                if (!cards[i].unlocked && ui.money >= cards[i].unlockCost)
                    Queue("unlock" + i, UIStrings.HintUnlock.Replace("{map}", UIStrings.Maps[i]));
        }

        string GoalText()
        {
            if (CurrentMode == Mode.Tutorial) return TutorialGoal();
            if (Mission) return UIStrings.GoalHeart.Replace("{n}", Planted.ToString());
            if (ui.quotaDue) return UIStrings.GoalSubmit;
            return Fragments >= UIManager.AllFragments && !Diving ? UIStrings.GoalMission : RunGoal();
        }

        string RunGoal() => UIStrings.GoalRun.Replace("{sold}", ui.sold.ToString()).Replace("{quota}", ui.quota.ToString());

        // Something happened that may deserve a one-time hint.
        public void GuideEvent(string what)
        {
            if (CurrentMode != Mode.Rowan) return;
            switch (what)
            {
                case EventDied: Queue("died", UIStrings.HintDeath, 4); break;      // after the "blacked out" message (4 s)
                case EventBagFull: Queue("bag", UIStrings.HintStoreBag, 3); break;
                case EventQuotaDue: Queue("submit", UIStrings.RadioSubmit, 0, true); break;
            }
        }

        // GDD 15.6: the Tutorial's control lines come once in Play too, the first time each situation happens.
        void ControlHints()
        {
            if (!shown.Contains("swim") && player.Swimming) Queue("swim", UIStrings.Tutorial[1]);
            if (!shown.Contains("junk") && player.Swimming && World.GetComponentsInChildren<WorldItem>()
                    .Any(i => i.data.junk && Vector3.Distance(i.transform.position, player.Chest) < 3.5f)) Queue("junk", UIStrings.Tutorial[2]);
            if (inventory.CarriesJunk) Queue("carry", UIStrings.Tutorial[3]);
            if (vitals.oxygen < 0.3f && player.Swimming) Queue("oxygen", UIStrings.Tutorial[4]);
            if (enemies.Any(e => e.HasAlerted)) Queue("alert", UIStrings.Tutorial[5]);
        }

        // Each key shows at most once per run.
        void Queue(string key, string text, float wait = 0, bool radio = false)
        {
            if (!shown.Add(key)) return;
            hints.Add(new Hint { text = text, radio = radio, wait = wait });
        }

        public void GuideToChartTable()
        {
            if (CurrentMode != Mode.Rowan || !Diving || Mission || FerryLeft) return;
            cargoChartHint = true;
            ui.ShowMessage(UIStrings.TrashStoredChart, 6);
        }

        // Rowan's directions for the island, the first dive and a freshly stowed haul.
        void GuideTargets(List<Vector3> into)
        {
            if (CurrentMode != Mode.Rowan) return;
            if (!Diving)
            {
                // Once a map is chosen, the ferry arrow in GameDirector already points the way. Every day, not only the first.
                if (destination < 0 && ui.Current != UIScreenId.Map)
                    into.Add(Point(PointId.TerminalMap).position + Point(PointId.TerminalMap).forward * Interaction.ThingAhead + Vector3.up * 2.05f);
                return;
            }
            if (player.Swimming || player.Climbing || FerryLeft || ui.Current == UIScreenId.FerryBoard) return;
            if (cargoChartHint && inventory.CargoJunk > 0)
            {
                var table = Point(PointId.ChartTable);
                into.Add(table.position + table.forward + Vector3.up * 1.7f);
            }
            else if (ui.cycle == 1 && ui.day == 1 && inventory.CarriesJunk)
                into.Add(Point(PointId.CargoArea).position + Vector3.up * 1.7f);
        }
    }
}
