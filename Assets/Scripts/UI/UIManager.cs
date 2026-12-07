using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DeepSeaDive.UI
{
    // Switches screens and holds the values the screens show. Game code calls the Set methods
    // and listens to ActionRequested; money, prices and rules are decided by the game, not here.
    public class UIManager : MonoBehaviour
    {
        public event Action<UIAction, int> ActionRequested;

        public UIScreenId startScreen = UIScreenId.MainMenu;
        public bool thirdPersonReady;   // tick when the third-person camera exists (M6, GDD 23)

        [NonSerialized] public int money = 100, sold, quota = 450, day = 1, cycle = 1, totalTrash;
        [NonSerialized] public int fragments;       // Ocean Fragments stored on the ferry (GDD 15.8)
        public const int AllFragments = 4;
        [NonSerialized] public bool quotaDue;       // day 3 is over: maps close, Submit Quota opens
        public const float DaySeconds = 420;      // 12:00 to 7:00 PM, a minute per hour
        [NonSerialized] public float secondsLeft = DaySeconds;
        // Set by game code. The Game scene walks the base in 3D, so its "base" is the HUD.
        [NonSerialized] public UIScreenId baseScreen = UIScreenId.Base;
        [NonSerialized] public bool confirmQuit = true;    // false while no day can be lost
        [NonSerialized] public bool tutorial;              // shows Skip Tutorial in Pause
        [NonSerialized] public bool radarBlocked;          // set by the game while steering: M goes to the sea chart
        public bool HasSave { get; private set; }
        internal bool DeveloperSession { get; set; }
        bool eraseAgreed;       // Play was confirmed, so the end of the story does not ask again
        float shownAt;

        readonly List<UIScreenId> stack = new List<UIScreenId>();
        Dictionary<UIScreenId, GameObject> screens;

        public UIScreenId Current => stack.Count > 0 ? stack[stack.Count - 1] : startScreen;
        public UIScreenId Root => stack.Count > 0 ? stack[0] : startScreen;
        public bool LoadingVisible => coverUntil > 0 || Root == UIScreenId.Loading;

        public T View<T>() where T : Component => GetComponentInChildren<T>(true);
        public HudView Hud => View<HudView>();
        public RadioView Radio => View<RadioView>();
        public GameObject Screen(UIScreenId id) { Find(); return screens[id]; }

        void Start()
        {
            Refresh();
            Show(startScreen);
        }

        void Find() => screens ??= GetComponentsInChildren<UIScreen>(true).ToDictionary(s => s.id, s => s.gameObject);

        // ---- navigation ----

        public void Show(UIScreenId id)
        {
            stack.Clear();
            shownAt = Time.unscaledTime;
            // Story screens carry their own text, so a radio line does not follow the player there.
            if (id == UIScreenId.MainMenu || id == UIScreenId.Intro || id == UIScreenId.SignalLost || id == UIScreenId.GameOver
                || id == UIScreenId.EndingRestoration || id == UIScreenId.EndingEarly || id == UIScreenId.DaySummary) Radio.Hide();
            Open(id);
        }

        public void Open(UIScreenId id)
        {
            if (stack.Count > 0 && Current == id) return;
            stack.Add(id);
            if (id == UIScreenId.Sell) View<SellView>().ShowFact(null);
            Apply();
        }

        public void Back()
        {
            if (stack.Count < 2) return;
            stack.RemoveAt(stack.Count - 1);
            Apply();
        }

        // Visible: the root screen and the top overlay; a confirmation also keeps what it asks about.
        void Apply()
        {
            Find();
            var visible = new List<UIScreenId> { Root };
            if (Current == UIScreenId.Confirm && stack.Count > 2) visible.Add(stack[stack.Count - 2]);
            if (stack.Count > 1) visible.Add(Current);
            if (coverUntil > 0) visible.Add(UIScreenId.Loading);     // the loading cover is drawn over everything
            foreach (var pair in screens) pair.Value.SetActive(visible.Contains(pair.Key));
            for (int i = 0; i < visible.Count; i++) screens[visible[i]].transform.SetSiblingIndex(i);
            Radio.Place(Root == UIScreenId.Hud, stack.Count <= 1 && !LoadingVisible);

            // Keyboard focus on menus; not where Space or E are used as game keys.
            if (!EventSystem.current) return;
            bool focus = Current != UIScreenId.Hud && Current != UIScreenId.Intro && Current != UIScreenId.SignalLost;
            var first = focus ? screens[Current].GetComponentsInChildren<Selectable>().FirstOrDefault(s => s.IsInteractable()) : null;
            EventSystem.current.SetSelectedGameObject(first ? first.gameObject : null);
        }

        // ---- keys ----

        void Update()
        {
            if (coverUntil > 0 && Time.unscaledTime >= coverUntil)
            {
                coverUntil = 0;
                Apply();
            }
            var keys = Keyboard.current;
            if (keys == null) return;
            if (keys.escapeKey.wasPressedThisFrame) PressEscape();
            // A Space still being pressed to swim up must not skip the screen that just appeared.
            else if (keys.spaceKey.wasPressedThisFrame) { if (Time.unscaledTime - shownAt > 1) PressSpace(); }
            else if (keys.vKey.wasPressedThisFrame) PressCamera();
            else if (keys.mKey.wasPressedThisFrame) PressRadar();
        }

        public void PressEscape()
        {
            if (stack.Count > 1) Back();
            else if (Root == UIScreenId.Hud || Root == UIScreenId.Base) Open(UIScreenId.Pause);
        }

        // V switches the camera during an expedition; menus use the button in Settings.
        public void PressCamera()
        {
            if (!thirdPersonReady || Current != UIScreenId.Hud) return;
            Do(UIAction.ToggleCamera);
            ShowMessage(UIStrings.Camera + ": " + SettingsView.CameraName, 2);
        }

        public void PressSpace()
        {
            if (Current == UIScreenId.Intro) EndStory();
            else if (Current == UIScreenId.SignalLost) StartStory();
        }

        // M raises and lowers the arm radar during an expedition (GDD 17.6).
        public void PressRadar()
        {
            if (Current != UIScreenId.Hud) return;
            // At the helm the game decides (the sea chart); the arm radar stays down.
            if (radarBlocked) ActionRequested?.Invoke(UIAction.ToggleRadar, 0);
            else Do(UIAction.ToggleRadar);
        }

        public void StartStory()
        {
            if (DeveloperSession)
            {
                Do(UIAction.DeveloperStart, 1);
                return;
            }
            eraseAgreed = false;
            View<IntroView>().Restart();
            Show(UIScreenId.Intro);
        }

        // After the Tutorial a saved game may still be there; No or Esc leaves the player on the Main Menu (GDD 15.5).
        void EndStory()
        {
            if (!HasSave || eraseAgreed) { EnterBase(); return; }
            Show(UIScreenId.MainMenu);
            Ask(UIStrings.NewGameConfirm, UIStrings.Play, "X", EnterBase);
        }

        void EnterBase()
        {
            Show(baseScreen);
            Radio.Say(UIStrings.Voss, UIStrings.RadioWelcome);
        }

        // ---- buttons ----

        public void Do(UIAction action, int arg = 0)
        {
            switch (action)
            {
                case UIAction.NewGame when HasSave:
                    Ask(UIStrings.NewGameConfirm, UIStrings.Play, "X", () =>
                    {
                        StartStory();
                        eraseAgreed = true;
                        ActionRequested?.Invoke(UIAction.NewGame, 0);
                    });
                    return;
                case UIAction.NewGame:
                case UIAction.TryAgain:
                    StartStory();
                    break;
                case UIAction.Tutorial:
                    Show(baseScreen);           // the Tutorial itself is driven by game code (GDD 15.6)
                    Radio.Say("", UIStrings.TutorialCaption);
                    break;
                case UIAction.ToggleRadar:
                    Hud.SetRadarOpen(!Hud.RadarOpen);
                    break;
                case UIAction.Continue:
                case UIAction.SummaryContinue:
                    Show(baseScreen);
                    break;
                case UIAction.SkipTutorial: StartStory(); break;
                case UIAction.OpenScreen: Open((UIScreenId)arg); break;
                case UIAction.ShowScreen: Show((UIScreenId)arg); break;
                case UIAction.Back: Back(); break;
                case UIAction.ToggleCamera:
                    SettingsView.ThirdPerson = !SettingsView.ThirdPerson;
                    View<SettingsView>().ShowCamera();
                    break;
                case UIAction.QuitGame:
#if UNITY_EDITOR
                    Debug.Log("Quit pressed (ignored in the Editor).");
#else
                    Application.Quit();
#endif
                    break;
                case UIAction.IntroNext:
                    if (!View<IntroView>().Next()) EndStory();
                    break;
                case UIAction.QuitToMenu:
                    // On an expedition quitting costs the day, so ask first (GDD 15.2).
                    if (Root == UIScreenId.Hud && confirmQuit && !DeveloperSession)
                    {
                        Ask(UIStrings.QuitConfirm, UIStrings.QuitToMenu, UIStrings.Resume, () =>
                        {
                            Show(UIScreenId.MainMenu);
                            ActionRequested?.Invoke(UIAction.QuitToMenu, 0);
                        });
                        return;
                    }
                    Show(UIScreenId.MainMenu);
                    break;
                case UIAction.ConfirmYes:
                    Back();
                    View<ConfirmView>().Accept();
                    break;
                case UIAction.SelectMap: Travel(UIStrings.Maps[arg]); break;
                case UIAction.SubmitQuota:
                    Ask(UIStrings.SubmitConfirm, UIStrings.SubmitQuota, "X",
                        () => ActionRequested?.Invoke(UIAction.SubmitQuota, 0));
                    return;
                case UIAction.SpecialMission:
                    Ask(UIStrings.SpecialConfirm, UIStrings.SpecialMission, "X", () =>
                    {
                        Travel(UIStrings.HeartDestination);
                        ActionRequested?.Invoke(UIAction.SpecialMission, 0);
                    });
                    return;
                case UIAction.MainMenu: Show(UIScreenId.MainMenu); break;
                case UIAction.SellOne:
                case UIAction.SellAll:
                case UIAction.Buy:
                case UIAction.BuyUpgrade:
                case UIAction.UnlockMap:
                case UIAction.HeadBack:     // the game opens the Day Summary only when the day really ends (GDD 15.6)
                case UIAction.PreviewToggle:
                case UIAction.PreviewHud:
                case UIAction.PreviewRadio:
                case UIAction.DeveloperStart:
                case UIAction.DeveloperTool:
                    break;      // decided by the listener
                default:
                    Debug.LogError("UI button without a handler: " + action);
                    return;
            }
            ActionRequested?.Invoke(action, arg);
        }

        void Travel(string destination)
        {
            View<LoadingView>().Begin(destination);
            Show(UIScreenId.Loading);
        }

        // A world is loading: the loading screen goes over the game for a moment and freezes it (see Update).
        public const float CoverSeconds = 2;
        float coverUntil;

        public void Cover(string destination)
        {
            View<LoadingView>().Begin(destination, CoverSeconds);
            coverUntil = Time.unscaledTime + CoverSeconds;
            Apply();
        }

        public void DismissCover()
        {
            if (coverUntil <= 0) return;
            coverUntil = 0;
            Apply();
        }

        public void Ask(string message, string yes, string no, Action confirmed)
        {
            View<ConfirmView>().Set(message, yes, no, confirmed);
            Open(UIScreenId.Confirm);
        }

        // ---- data ----

        public void SetMoney(int credits) { money = credits; Hud.SetCredits(credits); Refresh(); }
        public void SetQuota(int soldValue, int target) { sold = soldValue; quota = target; Refresh(); }
        public void SetDay(int dayNumber, int cycleNumber, bool submitQuotaDue = false) { day = dayNumber; cycle = cycleNumber; quotaDue = submitQuotaDue; Refresh(); }
        public void SetTime(float seconds) { secondsLeft = seconds; Hud.SetClock(Mathf.Ceil(seconds)); Refresh(); }
        public void SetTotalTrash(int count) { totalTrash = count; Refresh(); }
        public void SetHasSave(bool hasSave)
        {
            HasSave = hasSave;
            View<MainMenuView>().continueButton.SetActive(hasSave);
        }

        public void SetOxygen(float fraction) => Hud.SetOxygen(fraction);
        public void SetHp(float hp, float max) => Hud.SetHp(hp, max);
        public void SetSlots(IList<HudView.Slot> slots, int selected) => Hud.SetSlots(slots, selected);
        public void ShowPrompt(string text, bool showMoney = false) => Hud.SetPrompt(text, showMoney);
        public void ShowMessage(string text, float seconds = 4) => Hud.ShowMessage(text, seconds);
        public void ShowRefillPrompt() => ShowPrompt(UIStrings.Refill.Replace("{price}", View<UpgradeView>().RefillPrice.ToString()), true);

        public void SetFragments(int collected) { fragments = Mathf.Clamp(collected, 0, AllFragments); Refresh(); }
        public void ShowRadio(string speaker, string line, float seconds = 0) => Radio.Say(speaker, line, seconds);

        public void ShowRadarWarning()
        {
            ShowMessage(fragments == 0 ? UIStrings.UnknownSignal : UIStrings.RadarSignal, 5);
            ShowPrompt(UIStrings.RadarHint);
        }

        // Metres from the player, x east and y north. Rare trash needs the Radar Upgrade (GDD 6.5).
        public void SetRadar(float heading, Vector2 toFerry, Vector2? toFragment, Vector2? toRare) =>
            Hud.radar.Set(heading, toFerry, toFragment, View<UpgradeView>().Owns(UIStrings.RadarUpgrade) ? toRare : null);

        public void Refresh()
        {
            foreach (var label in GetComponentsInChildren<UIValueLabel>(true)) label.Apply(this);
            View<ShopView>().Refresh(money);
            View<UpgradeView>().Refresh(money, tutorial);
            View<MapView>().Refresh(this);
            foreach (var meter in GetComponentsInChildren<FragmentMeter>(true)) meter.Set(fragments);
        }
    }
}
