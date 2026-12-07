using System.Collections.Generic;
using System.Linq;
using DeepSeaDive.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DeepSeaDive.Game
{
    public partial class GameDirector
    {
        const int DeveloperCredits = 20000;
        const string DeveloperTools = "Developer Tools";

        enum DeveloperTool { RefillCredits, UnlockHeart, Restoration, Shutdown, SignalLost, Early, Reset }

        GameObject developerPauseButton;
        readonly List<GameObject> developerEndingButtons = new List<GameObject>();

        void SetDeveloperSession(bool active)
        {
            ui.DeveloperSession = active;
            if (developerPauseButton) developerPauseButton.SetActive(active);
            foreach (var button in developerEndingButtons) button.SetActive(active);
        }

        void CreateDeveloperMenu()
        {
            if (!Application.isEditor && !Debug.isDebugBuild) return;

            // Build before UIManager discovers its screens. The menu preview and release builds have no test controls.
            var screens = ui.GetComponentsInChildren<UIScreen>(true).ToDictionary(screen => screen.id);
            var menu = screens[UIScreenId.MainMenu];
            var style = menu.GetComponentsInChildren<UIButtonAction>(true).First(button => button.action == UIAction.Tutorial);
            var bottomRight = new Vector2(1, 0);
            var entry = DeveloperButton(style, menu.transform, "Developer Mode", UIAction.DeveloperStart);
            PlaceDeveloperRect(entry, bottomRight, new Vector2(-262, 78), new Vector2(420, 78));

            var pause = screens[UIScreenId.Pause].GetComponentsInChildren<UIButtonAction>(true)
                .First(button => button.action == UIAction.QuitToMenu);
            var tools = DeveloperButton(pause, pause.transform.parent, DeveloperTools, UIAction.OpenScreen, (int)UIScreenId.Developer);
            tools.SetSiblingIndex(pause.transform.GetSiblingIndex());
            developerPauseButton = tools.gameObject;

            foreach (var id in new[] { UIScreenId.GameOver, UIScreenId.EndingRestoration, UIScreenId.EndingEarly })
            {
                var button = DeveloperButton(style, screens[id].transform, DeveloperTools, UIAction.DeveloperStart, 1);
                PlaceDeveloperRect(button, Vector2.one, new Vector2(-262, -78), new Vector2(420, 74));
                developerEndingButtons.Add(button.gameObject);
            }
            SetDeveloperSession(false);

            var root = new GameObject(DeveloperTools, typeof(RectTransform), typeof(UIScreen), typeof(Image));
            root.SetActive(false);
            root.transform.SetParent(menu.transform.parent, false);
            root.GetComponent<UIScreen>().id = UIScreenId.Developer;
            var rect = (RectTransform)root.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            root.GetComponent<Image>().color = new Color32(2, 10, 14, 224);

            var panel = DeveloperRect(rect, "Panel", Vector2.zero, new Vector2(1080, 730));
            panel.gameObject.AddComponent<Image>().color = new Color32(15, 36, 45, 255);
            DeveloperLabel(panel, DeveloperTools, 48, 294, new Color32(234, 248, 251, 255));
            DeveloperLabel(panel, "Ending tests start a fresh sandbox. Story saves are kept separate.", 27, 231, new Color32(180, 212, 222, 255));
            DeveloperLabel(panel, "TEST AN ENDING", 26, 54, new Color32(255, 196, 76, 255));

            void AddTool(string label, DeveloperTool tool, float x, float y) =>
                PlaceDeveloperRect(DeveloperButton(style, panel, label, UIAction.DeveloperTool, (int)tool),
                    new Vector2(0.5f, 0.5f), new Vector2(x, y), new Vector2(460, 76));

            AddTool("Refill Credits", DeveloperTool.RefillCredits, -246, 142);
            AddTool("Unlock Heart Mission", DeveloperTool.UnlockHeart, 246, 142);
            AddTool("Restoration", DeveloperTool.Restoration, -246, -16);
            AddTool("Quota Failed", DeveloperTool.Shutdown, 246, -16);
            AddTool("Signal Lost", DeveloperTool.SignalLost, -246, -108);
            AddTool("Early Ending Preview", DeveloperTool.Early, 246, -108);
            AddTool("Reset Sandbox", DeveloperTool.Reset, -246, -262);
            PlaceDeveloperRect(DeveloperButton(style, panel, "Back", UIAction.Back),
                new Vector2(0.5f, 0.5f), new Vector2(246, -262), new Vector2(460, 76));
        }

        static RectTransform DeveloperButton(UIButtonAction template, Transform parent, string label, UIAction action, int arg = 0)
        {
            var button = Instantiate(template, parent, false);
            button.name = label;
            button.action = action;
            button.arg = arg;
            var caption = button.GetComponentInChildren<TMP_Text>(true);
            caption.text = label;
            caption.fontSize = 33;
            return (RectTransform)button.transform;
        }

        void DeveloperLabel(RectTransform parent, string caption, float size, float y, Color color)
        {
            var text = DeveloperRect(parent, caption, new Vector2(0, y), new Vector2(990, 64))
                .gameObject.AddComponent<TextMeshProUGUI>();
            text.font = ui.Radio.text.font;
            text.text = caption;
            text.fontSize = size;
            text.color = color;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
        }

        static RectTransform DeveloperRect(Transform parent, string name, Vector2 position, Vector2 size)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            PlaceDeveloperRect(rect, new Vector2(0.5f, 0.5f), position, size);
            return rect;
        }

        static void PlaceDeveloperRect(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        void StartDeveloper(bool openTools, bool cover = true)
        {
            if (!developerPauseButton) return;
            SetDeveloperSession(true);
            ui.DismissCover();
            ui.Radio.Hide();
            ui.Show(UIScreenId.Hud);
            StartRowanWorld(DeveloperCredits, cover && !openTools);
            foreach (var card in ui.View<MapView>().cards) card.unlocked = true;
            ui.Refresh();
            if (!openTools) return;
            ui.Open(UIScreenId.Pause);
            ui.Open(UIScreenId.Developer);
        }

        void UseDeveloperTool(DeveloperTool tool)
        {
            if (!ui.DeveloperSession || ui.Current != UIScreenId.Developer) return;
            switch (tool)
            {
                case DeveloperTool.RefillCredits:
                    ui.SetMoney(Mathf.Max(ui.money, DeveloperCredits));
                    ui.Show(UIScreenId.Hud);
                    ui.ShowMessage("Developer credits refilled", 3);
                    return;
                case DeveloperTool.UnlockHeart:
                    UnlockDeveloperHeart();
                    ui.Show(UIScreenId.Hud);
                    ui.ShowMessage("Four Ocean Fragments added. Choose the Heart mission at the map terminal.", 5);
                    return;
                case DeveloperTool.Reset:
                    ui.Ask("Start a fresh developer sandbox?", "Reset Sandbox", "Back", () => StartDeveloper(false));
                    return;
            }

            ui.Ask("Start this ending test in a fresh sandbox?", "Start Test", "Back", () => TestEnding(tool));
        }

        void UnlockDeveloperHeart()
        {
            Fragments = UIManager.AllFragments;
            FragmentDue = false;
            ui.SetFragments(Fragments);
        }

        void TestEnding(DeveloperTool ending)
        {
            StartDeveloper(false, false);
            black = 0;
            switch (ending)
            {
                case DeveloperTool.Shutdown:
                    ui.SetDay(3, 1, true);
                    SubmitQuota();
                    break;
                case DeveloperTool.Restoration:
                    UnlockDeveloperHeart();
                    destination = HeartSite;
                    Planted = UIManager.AllFragments - 1;
                    Load(data.mapSites[Mathf.Min(HeartSite, data.mapSites.Length - 1)], true, PointId.FerrySpawn, false);
                    Expedition();
                    var fragment = inventory.cargo.First(IsFragment);
                    inventory.cargo.Remove(fragment);
                    inventory.Consume(fragment);
                    var at = heartCenter + (SafeCenter - heartCenter).normalized * 6;
                    at.y = Mathf.Max(Ground(at + Vector3.up, World.seabedY) + 0.6f, heartCenter.y);
                    player.Place(at, 0);
                    player.LookAt(heartCenter);
                    PlaceHeartFragment();
                    break;
                case DeveloperTool.SignalLost:
                    CurrentMode = Mode.Tutorial;
                    Load(data.diveSite, true, PointId.FerrySpawn, false);
                    var shot = World.ferry.position + World.ferry.right * 14;
                    shot.y = World.waterY - 8;
                    player.Place(shot, World.ferry.eulerAngles.y);
                    tutorial.BeginSignalLost();
                    break;
                case DeveloperTool.Early:
                    Unload();
                    sound.Music("mus_menang");
                    ui.Show(UIScreenId.EndingEarly);
                    break;
            }
        }
    }
}
