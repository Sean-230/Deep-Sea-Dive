using System.Linq;
using DeepSeaDive.UI;
using UnityEngine;
using UnityEngine.UI;

namespace DeepSeaDive.Game
{
    // The Tutorial's arrow inside windows: it bobs over the card or button that is wanted next.
    public partial class GameDirector
    {
        RectTransform pointer;
        public RectTransform PointerTarget { get; private set; }

        void PointerTick()
        {
            PointerTarget = CurrentMode == Mode.Tutorial ? WantedButton() : null;
            if (!PointerTarget)
            {
                if (pointer) pointer.gameObject.SetActive(false);
                return;
            }
            if (!pointer)
            {
                var image = new GameObject("TutorialArrow", typeof(RectTransform)).AddComponent<Image>();
                // A triangle pointing down.
                image.sprite = LoadingView.Paint(64, 64, (u, v) => new Color(1, 1, 1, Mathf.Clamp01((0.5f * v - Mathf.Abs(u - 0.5f)) * 14)));
                image.color = new Color(0.35f, 0.95f, 1);
                image.raycastTarget = false;
                image.gameObject.AddComponent<Outline>().effectDistance = new Vector2(3, -3);
                pointer = image.rectTransform;
                pointer.sizeDelta = new Vector2(80, 70);
            }
            var screen = ui.Screen(ui.Current).transform;
            if (pointer.parent != screen) pointer.SetParent(screen, false);
            pointer.SetAsLastSibling();
            pointer.gameObject.SetActive(true);
            var rect = PointerTarget.rect;
            pointer.position = PointerTarget.TransformPoint(new Vector3(rect.center.x, rect.yMax));
            pointer.anchoredPosition += new Vector2(0, 20 + 12 * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 4)));
        }

        RectTransform WantedButton()
        {
            var step = tutorial.Current;
            if (ui.Current == UIScreenId.Shop && step == TutorialSystem.Step.T2)
            {
                var next = ui.View<ShopView>().entries.FirstOrDefault(e => Needed(e.name));
                return next != null ? (RectTransform)next.card.transform : Button(UIAction.Back);
            }
            if (ui.Current == UIScreenId.Upgrades && step == TutorialSystem.Step.T3)
            {
                var compressor = ui.View<UpgradeView>().entries.First(e => e.name == "Oxygen Compressor");
                return compressor.owned ? null : (RectTransform)compressor.card.button.transform;
            }
            if (ui.Current == UIScreenId.Map && tutorial.AwaitingMap) return (RectTransform)ui.View<MapView>().cards[0].transform;
            if (ui.Current == UIScreenId.FerryBoard && step == TutorialSystem.Step.T7) return Button(UIAction.Back, "Close");
            if (ui.Current == UIScreenId.FerryBoard && step == TutorialSystem.Step.T13) return Button(UIAction.HeadBack);
            if (ui.Current == UIScreenId.Sell && step == TutorialSystem.Step.T14) return Button(UIAction.SellAll);
            return null;
        }

        RectTransform Button(UIAction action, string name = null) => ui.Screen(ui.Current).GetComponentsInChildren<UIButtonAction>()
            .Where(b => b.action == action && (name == null || b.name == name)).Select(b => (RectTransform)b.transform).FirstOrDefault();

        bool Needed(string item) => item == "Dive Knife" ? !rack.Any(i => i.id == "weapon_pisau") && !inventory.slots.Any(s => s && s.data.id == "weapon_pisau")
            : item == "Basic Diving Gear" ? !basicGear : item == "Swift Fins" && !fins;

        // The goal line says exactly what the current Tutorial step waits for.
        string TutorialGoal()
        {
            switch (tutorial.Current)
            {
                case TutorialSystem.Step.T1:
                case TutorialSystem.Step.T2: return UIStrings.GoalShop;
                case TutorialSystem.Step.T3: return UIStrings.GoalUpgrade;
                case TutorialSystem.Step.T4:
                case TutorialSystem.Step.T15: return tutorial.MapChosen ? UIStrings.GoalBoard : UIStrings.GoalPickMap;
                case TutorialSystem.Step.T5: return UIStrings.GoalSail;
                case TutorialSystem.Step.T6: return UIStrings.GoalKnife;
                case TutorialSystem.Step.T7: return UIStrings.GoalChart;
                case TutorialSystem.Step.T8: return UIStrings.GoalDive;
                case TutorialSystem.Step.T9: return UIStrings.GoalPickUp.Replace("{n}", Mathf.Min(2, inventory.bag.Count).ToString());
                case TutorialSystem.Step.T10: return UIStrings.GoalContainer;
                case TutorialSystem.Step.T11: return UIStrings.GoalCreature;
                case TutorialSystem.Step.T12: return UIStrings.GoalStore;
                case TutorialSystem.Step.T13: return Diving ? UIStrings.GoalHeadBack : UIStrings.GoalHome;
                case TutorialSystem.Step.T14: return UIStrings.GoalSell;
                case TutorialSystem.Step.T16: return Steering ? UIStrings.GoalSteer : UIStrings.GoalHelm;
                case TutorialSystem.Step.T17: return UIStrings.GoalFragment;
                default: return UIStrings.GoalSignal;
            }
        }
    }
}
