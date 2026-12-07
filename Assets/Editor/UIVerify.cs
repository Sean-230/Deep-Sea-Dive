using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DeepSeaDive.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.UI;

// Play-mode check of the UI: button handlers, clickability, reachability, flows, text layout and screenshots.
// Headless (no -quit, no -nographics): -executeMethod UIVerify.Run -uiOut <folder> [-uiScene UI_Preview]
[InitializeOnLoad]
public static class UIVerify
{
    const string Flag = "UIVerify.out";
    static readonly Stack<IEnumerator> work = new Stack<IEnumerator>();
    static readonly List<string> report = new List<string>(), errors = new List<string>();
    static readonly SortedSet<string> texts = new SortedSet<string>();
    static string folder;
    static int failed, frame;
    static UIManager ui;
    static UIDemo demo;
    static Canvas canvas;
    static Camera cam;
    static RenderTexture target;

    static UIVerify()
    {
        if (string.IsNullOrEmpty(SessionState.GetString(Flag, ""))) return;
        EditorApplication.update += Tick;
    }

    public static void Run()
    {
        var args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, "-uiOut");
        SessionState.SetString(Flag, i >= 0 ? args[i + 1] : Path.GetFullPath("Temp/UIVerify"));
        int s = Array.IndexOf(args, "-uiScene");
        EditorSceneManager.OpenScene("Assets/Scenes/" + (s >= 0 ? args[s + 1] : "MainMenu") + ".unity");
        EditorApplication.update += Tick;
        EditorApplication.EnterPlaymode();
    }

    static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        EditorApplication.QueuePlayerLoopUpdate();
        if (Time.frameCount == frame) return;
        frame = Time.frameCount;
        if (frame < 5) return;
        try
        {
            if (folder == null)
            {
                folder = SessionState.GetString(Flag, "");
                Directory.CreateDirectory(folder);
                Application.logMessageReceived += (message, stack, type) =>
                {
                    if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errors.Add(message);
                };
                work.Push(Checks());
            }
            if (work.Count == 0) return;
            var step = work.Peek();
            if (!step.MoveNext()) work.Pop();
            else if (step.Current is IEnumerator inner) work.Push(inner);
            if (work.Count == 0) Finish();
        }
        catch (Exception e)
        {
            Check(false, "exception: " + e);
            Finish();
        }
    }

    static void Finish()
    {
        EditorApplication.update -= Tick;
        SessionState.EraseString(Flag);
        // Wording removed from the game (GDD 5.0) must not appear on any captured screen.
        string[] gone = { "Freedom Fee", "freedom fee", "Cleanliness", "Refuse", "Accept", "Sonar", "Final Dive", "cannot be killed", "New Game" };
        var stale = texts.Where(t => gone.Any(t.Contains)).ToList();
        Check(stale.Count == 0, "no removed wording on screen " + string.Join(" | ", stale));
        Check(errors.Count == 0, "no errors in the log" + (errors.Count > 0 ? ": " + string.Join(" | ", errors.Distinct().Take(8)) : ""));
        report.Add(failed == 0 ? "RESULT: PASS" : "RESULT: " + failed + " FAILED");
        File.WriteAllLines(Path.Combine(folder, "report.txt"), report);
        File.WriteAllLines(Path.Combine(folder, "texts.txt"), texts);
        EditorApplication.Exit(failed == 0 ? 0 : 1);
    }

    static void Check(bool ok, string what)
    {
        if (!ok) failed++;
        report.Add((ok ? "ok    " : "FAIL  ") + what);
    }

    static IEnumerator Wait(int frames)
    {
        for (int i = 0; i < frames; i++) yield return null;
    }

    static IEnumerator Checks()
    {
        ShaderUtil.allowAsyncCompilation = false;
        ui = UnityEngine.Object.FindFirstObjectByType<UIManager>();
        demo = UnityEngine.Object.FindFirstObjectByType<UIDemo>();
        canvas = ui.GetComponent<Canvas>();
        cam = Camera.main;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        demo.loadingSeconds = 0.05f;
        Resolution(1920, 1080);
        yield return Wait(5);
        Check(ui.Current == UIScreenId.MainMenu, UnityEngine.SceneManagement.SceneManager.GetActiveScene().name + " scene starts on the main menu");

        var buttons = ui.GetComponentsInChildren<Button>(true);
        var bare = buttons.Where(b => !b.TryGetComponent(out UIButtonAction a) || a.action == UIAction.None).Select(b => b.name).ToList();
        Check(bare.Count == 0, $"all {buttons.Length} buttons have a UIButtonAction with an action" + string.Join(",", bare));
        var authoredScreens = Enum.GetValues(typeof(UIScreenId)).Cast<UIScreenId>().Where(IsAuthoredScreen);
        var screenIds = ui.GetComponentsInChildren<UIScreen>(true).Select(s => s.id);
        Check(authoredScreens.All(screenIds.Contains), "every authored UIScreenId has a screen");

        yield return Reachability(false);
        yield return Reachability(true);
        yield return Flows();
        yield return Shots();
    }

    // ---------------------------------------------------------------- clicking

    static void Reset()
    {
        demo.StopAllCoroutines();
        demo.ResetData();
        demo.previewList.SetActive(false);
        ui.Show(UIScreenId.MainMenu);
    }

    // A step is either a key ("ESC", "SPACE") or "screen/index path" of a button.
    static bool Do(string step)
    {
        if (step == "ESC") ui.PressEscape();
        else if (step == "SPACE") ui.PressSpace();
        else
        {
            if (step.StartsWith("-")) demo.previewList.SetActive(true);
            var button = Resolve(step);
            if (!button || !button.isActiveAndEnabled || !button.IsInteractable()) return false;
            button.onClick.Invoke();
        }
        return true;
    }

    static string PathOf(Button b)
    {
        var screen = b.GetComponentInParent<UIScreen>(true);
        var stop = screen ? screen.transform : ui.transform;
        var parts = new List<int>();
        for (var t = b.transform; t != stop; t = t.parent) parts.Insert(0, t.GetSiblingIndex());
        return (screen ? screen.id.ToString() : "-") + ":" + string.Join(".", parts);
    }

    static Button Resolve(string path)
    {
        var halves = path.Split(':');
        Transform t = halves[0] == "-" ? ui.transform : ui.Screen((UIScreenId)Enum.Parse(typeof(UIScreenId), halves[0])).transform;
        foreach (var part in halves[1].Split('.'))
        {
            int i = int.Parse(part);
            if (i >= t.childCount) return null;
            t = t.GetChild(i);
        }
        return t.GetComponent<Button>();
    }

    // The topmost thing under the button's centre must be the button itself.
    static string Blocker(Button b)
    {
        var rect = (RectTransform)b.transform;
        var pointer = new PointerEventData(EventSystem.current)
        {
            position = RectTransformUtility.WorldToScreenPoint(cam, rect.TransformPoint(rect.rect.center))
        };
        var mask = b.GetComponentInParent<RectMask2D>();
        if (mask && !RectTransformUtility.RectangleContainsScreenPoint((RectTransform)mask.transform, pointer.position, cam)) return null; // scrolled out
        var hits = new List<RaycastResult>();
        EventSystem.current.RaycastAll(pointer, hits);
        if (hits.Count == 0) return "nothing hit";
        return hits[0].gameObject.transform.IsChildOf(b.transform) ? null : hits[0].gameObject.name;
    }

    static IEnumerator Settle()
    {
        yield return Wait(1);
        float until = Time.realtimeSinceStartup + 3;
        while (ui.Current == UIScreenId.Loading && demo.isActiveAndEnabled && Time.realtimeSinceStartup < until && waitLoading) yield return null;
    }

    static bool waitLoading;

    static IEnumerator Reachability(bool withPreview)
    {
        var start = (root: UIScreenId.MainMenu, top: UIScreenId.MainMenu);
        var paths = new Dictionary<(UIScreenId root, UIScreenId top), List<string>> { { start, new List<string>() } };
        var queue = new Queue<(UIScreenId root, UIScreenId top)>(paths.Keys);
        var blocked = new SortedSet<string>();
        var clicked = new HashSet<string>();
        while (queue.Count > 0)
        {
            var from = queue.Dequeue();
            List<string> candidates = null;
            for (int c = -1; candidates == null || c < candidates.Count; c++)
            {
                Reset();
                yield return Wait(1);
                foreach (var step in paths[from])
                {
                    Do(step);
                    waitLoading = from.top != UIScreenId.Loading;
                    yield return Settle();
                }
                if (from.top == UIScreenId.Loading) demo.StopAllCoroutines();
                if (c < 0)
                {
                    demo.previewList.SetActive(withPreview);
                    Render();
                    candidates = new List<string> { "ESC", "SPACE" };
                    foreach (var b in ui.GetComponentsInChildren<Button>(false).Where(b => b.IsInteractable()))
                    {
                        bool preview = !b.GetComponentInParent<UIScreen>();
                        if (preview && (!withPreview || from != start)) continue;   // jumps are explored once
                        var screen = b.GetComponentInParent<UIScreen>();
                        if (screen && screen.id != ui.Current) continue;    // only the top screen takes clicks
                        candidates.Add(PathOf(b));
                        if (!withPreview)
                        {
                            var blocker = Blocker(b);
                            if (blocker != null) blocked.Add(ui.Current + "/" + b.name + " covered by " + blocker);
                            clicked.Add(ui.Current + "/" + PathOf(b));
                        }
                    }
                    continue;
                }
                yield return Wait(1);
                if (!Do(candidates[c])) continue;
                waitLoading = false;
                yield return Wait(1);
                var seen = new List<(UIScreenId root, UIScreenId top)> { (ui.Root, ui.Current) };
                if (ui.Current == UIScreenId.Loading) { waitLoading = true; yield return Settle(); seen.Add((ui.Root, ui.Current)); }
                foreach (var id in seen)
                    if (!paths.ContainsKey(id))
                    {
                        paths[id] = new List<string>(paths[from]) { candidates[c] };
                        queue.Enqueue(id);
                    }
            }
        }
        var reached = new HashSet<UIScreenId>(paths.Keys.Select(k => k.top));
        var missing = Enum.GetValues(typeof(UIScreenId)).Cast<UIScreenId>().Where(id => IsAuthoredScreen(id) && !reached.Contains(id)).ToList();
        if (withPreview)
            Check(missing.Count == 0, $"with the preview list: {reached.Count} screens reachable from the main menu; missing: {string.Join(", ", missing)}");
        else
        {
            report.Add($"info  game buttons and keys only, sample data: {reached.Count} screens reachable; needs gameplay (preview list): {string.Join(", ", missing)}");
            Check(blocked.Count == 0, $"{clicked.Count} visible buttons are the top raycast hit at their centre " + string.Join("; ", blocked));
        }
    }

    // ---------------------------------------------------------------- flows that depend on data

    static Button Find(string name) => ui.Screen(ui.Current).GetComponentsInChildren<Button>().FirstOrDefault(b => b.name == name);

    static IEnumerator Click(string name)
    {
        var b = Find(name);
        Check(b && b.IsInteractable(), $"  click '{name}' on {ui.Current}");
        if (b && b.IsInteractable()) b.onClick.Invoke();
        yield return Wait(1);
    }

    static void At(UIScreenId id) => Check(ui.Current == id, $"  now on {id} (is {ui.Current})");

    static bool IsAuthoredScreen(UIScreenId id) => id != UIScreenId.Storage && id != UIScreenId.Developer;

    static IEnumerator Flows()
    {
        report.Add("info  flow: play, six story pages, a day, sell, quota, game over");
        Reset();
        yield return Wait(1);
        yield return Click(UIStrings.Play); At(UIScreenId.Confirm);     // the preview has a save
        ui.PressEscape(); At(UIScreenId.MainMenu);
        ui.SetHasSave(false);
        yield return Click(UIStrings.Play); At(UIScreenId.Intro);
        for (int i = 0; i < 5; i++) yield return Click(UIStrings.Continue);
        Check(ui.Current == UIScreenId.Intro && ui.View<IntroView>().body.text == UIStrings.Opening[5], "  sixth page is the last story page");
        yield return Click(UIStrings.Continue); At(UIScreenId.Base);
        Check(ui.Radio.Playing && ui.Radio.text.text.Contains(UIStrings.RadioWelcome) && ui.Radio.group.alpha == 1, "  Voss welcomes on the radio at the base");
        ui.Open(UIScreenId.Pause);
        Check(ui.Radio.group.alpha == 0, "  the radio is hidden behind a window");
        ui.PressEscape();
        Check(ui.Radio.group.alpha == 1, "  and shown again after it closes");
        yield return Click(UIStrings.Sell); At(UIScreenId.Sell);
        int money = ui.money;
        yield return Click(UIStrings.SellAll);
        Check(ui.money > money && ui.View<SellView>().factBox.activeSelf, "  Sell All adds money and shows a fact");
        ui.PressEscape(); At(UIScreenId.Base);
        for (int day = 0; day < 2; day++)
        {
            yield return Click(UIStrings.Map);
            yield return Click("Go"); At(UIScreenId.Loading);
            waitLoading = true;
            yield return Settle(); At(UIScreenId.Hud);
            ui.Open(UIScreenId.FerryBoard);
            yield return Wait(1);
            yield return Click(UIStrings.HeadBack); At(UIScreenId.DaySummary);
            yield return Click(UIStrings.Continue); At(UIScreenId.Base);
        }
        ui.SetQuota(100, 450);
        yield return Click(UIStrings.Map);
        Check(!Find("Go").IsInteractable(), "  maps are closed after day 3");
        yield return Click(UIStrings.SubmitQuota); At(UIScreenId.Confirm);
        ui.PressEscape(); At(UIScreenId.Map);
        yield return Click(UIStrings.SubmitQuota);
        yield return Click(UIStrings.QuitToMenu); At(UIScreenId.GameOver);     // the confirm button keeps its object name
        yield return Click(UIStrings.TryAgain); At(UIScreenId.Intro);
        ui.PressSpace(); At(UIScreenId.Base);

        report.Add("info  flow: tutorial, signal lost, special mission, quit on expedition, keyboard");
        Reset();
        yield return Wait(1);
        yield return Click(UIStrings.PlayTutorial); At(UIScreenId.Base);
        Check(ui.Radio.Playing && ui.Radio.text.text == UIStrings.TutorialCaption, "  Tutorial opens at the base with its caption");
        ui.Show(UIScreenId.SignalLost);
        Check(!ui.Radio.Playing, "  story screens silence the radio");
        ui.PressSpace(); At(UIScreenId.Intro);
        var lost = ui.View<SignalLostView>();
        float step = lost.step;
        lost.step = 0.05f;
        ui.Show(UIScreenId.SignalLost);
        float until = Time.realtimeSinceStartup + 3;
        while (ui.Current == UIScreenId.SignalLost && Time.realtimeSinceStartup < until) yield return null;
        At(UIScreenId.Intro);
        lost.step = step;

        Reset();
        ui.Show(UIScreenId.Base);
        yield return Wait(1);
        yield return Click(UIStrings.Map);
        var map = ui.View<MapView>();
        Check(!map.missionCard.activeSelf && Find(UIStrings.SpecialMission) == null, "  no special mission with 1 fragment");
        ui.SetFragments(3);
        Check(!map.missionCard.activeSelf, "  nor with 3");
        ui.SetFragments(4);
        Check(map.missionCard.activeSelf && ui.GetComponentsInChildren<FragmentMeter>(true).All(m => m.count.text == "Ocean Fragment 4/4" && m.marks.All(k => k.activeSelf)),
            "  4 fragments show the card, and every meter reads 4/4");
        ui.SetDay(3, 1, true);
        Check(!Find(UIStrings.SpecialMission).IsInteractable(), "  special mission closes after day 3");
        ui.SetDay(2, 1);
        yield return Click(UIStrings.SpecialMission); At(UIScreenId.Confirm);
        yield return Click(UIStrings.QuitToMenu); At(UIScreenId.Loading);
        Check(ui.View<LoadingView>().heading.text == "Heading to the Heart...", "  loading names the Heart");
        waitLoading = true;
        yield return Settle(); At(UIScreenId.Hud);

        ui.Show(UIScreenId.Hud);
        // A virtual keyboard proves the real Input System path; batch mode never has window focus.
        Application.runInBackground = true;
        var keyboard = InputSystem.AddDevice<Keyboard>("UIVerifyKeyboard");
        InputSystem.EnableDevice(keyboard);
        keyboard.MakeCurrent();
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
        yield return Wait(3);
        At(UIScreenId.Pause);
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        yield return Wait(2);
        ui.Show(UIScreenId.Hud);
        bool third = SettingsView.ThirdPerson;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.V));
        yield return Wait(3);
        ui.Open(UIScreenId.Settings);
        yield return Wait(1);
        Check(SettingsView.ThirdPerson == third && !ui.View<SettingsView>().cameraRow.activeSelf, "  camera row hidden and V ignored until third person is ready");
        ui.Back();
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        yield return Wait(2);
        ui.thirdPersonReady = true;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.V));
        yield return Wait(3);
        Check(SettingsView.ThirdPerson != third, "  V switches the camera on the HUD");
        ui.Open(UIScreenId.Settings);
        yield return Wait(1);
        Check(ui.View<SettingsView>().cameraLabel.text == SettingsView.CameraName, "  Settings shows the current camera");
        yield return Click(UIStrings.Camera);
        Check(SettingsView.ThirdPerson == third && ui.View<SettingsView>().cameraLabel.text == SettingsView.CameraName, "  the Settings button switches it back");
        ui.Back();
        ui.thirdPersonReady = false;
        ui.Show(UIScreenId.Hud);
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        yield return Wait(2);
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.M));
        yield return Wait(3);
        Check(ui.Hud.RadarOpen, "  M raises the radar on the HUD");
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        yield return Wait(2);
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.M));
        yield return Wait(3);
        Check(!ui.Hud.RadarOpen, "  M lowers it again");
        var radar = ui.Hud.radar;
        var sonar = System.Array.Find(ui.View<UpgradeView>().entries, e => e.name == UIStrings.RadarUpgrade);
        ui.SetRadar(90, new Vector2(10, 0), null, new Vector2(0, 200));
        Check(radar.ferry.gameObject.activeSelf && Mathf.Abs(radar.ferry.anchoredPosition.x) < 1 && radar.ferry.anchoredPosition.y > 20, "  facing east, a ferry to the east is straight ahead");
        Check(!radar.fragment.gameObject.activeSelf && !radar.rare.gameObject.activeSelf, "  no fragment blip without a signal, no rare blip without the upgrade");
        sonar.owned = true;
        ui.SetRadar(0, Vector2.zero, new Vector2(0, 500), new Vector2(0, 200));
        Check(radar.rare.gameObject.activeSelf && Mathf.Abs(radar.fragment.anchoredPosition.magnitude - radar.radius) < 0.1f, "  the upgrade shows rare trash; far signals sit on the rim");
        sonar.owned = false;
        ui.ShowRadarWarning();
        Check(ui.Hud.message.Value == UIStrings.RadarSignal && ui.Hud.prompt.Value == UIStrings.RadarHint, "  radar warning shows both lines");
        ui.Hud.SetRadarOpen(true);
        ui.Show(UIScreenId.Base);
        Check(!ui.Hud.RadarOpen, "  leaving the expedition lowers the radar");
        ui.PressRadar();
        Check(!ui.Hud.RadarOpen, "  M does nothing at the base");
        ui.Show(UIScreenId.Hud);
        var entries = ui.View<ShopView>().entries;
        var expert = System.Array.Find(entries, e => e.name == "Expert Diving Gear");
        Check(!System.Array.Exists(entries, e => e.name == "Oxygen Refill") && entries[expert.requires].name == "Basic Diving Gear",
            "  Shop sells no refill; Expert gear still requires Basic");
        var compressor = System.Array.Find(ui.View<UpgradeView>().entries, e => e.name == "Oxygen Compressor");
        bool had = compressor.owned;
        compressor.owned = false;
        int before = ui.View<UpgradeView>().RefillPrice;
        compressor.owned = true;
        ui.ShowRefillPrompt();
        Check(ui.View<UpgradeView>().entries.Sum(e => e.price) == 4050, "  all upgrades together cost 4050 Credits (GDD 6.5)");
        Check(before == 25 && ui.View<UpgradeView>().RefillPrice == 10 && ui.Hud.GetComponentsInChildren<KeycapText>(true).Any(k => k.Value != null && k.Value.Contains("(10 Credits)")),
            "  refill price is 25, then 10 with the compressor");
        compressor.owned = had;
        ui.Open(UIScreenId.Pause);
        InputSystem.RemoveDevice(keyboard);
        yield return Wait(2);
        yield return Click(UIStrings.QuitToMenu); At(UIScreenId.Confirm);
        yield return Click(UIStrings.QuitToMenu); At(UIScreenId.MainMenu);

        ui.SetHasSave(false);
        Check(Find(UIStrings.Continue) == null, "  Continue hidden without a save");
    }

    // ---------------------------------------------------------------- screenshots and layout

    static void Resolution(int w, int h)
    {
        if (target) target.Release();
        target = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        target.Create();
        cam.targetTexture = target;
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = cam;
        canvas.planeDistance = 10;
    }

    static void Render()
    {
        Canvas.ForceUpdateCanvases();
        var request = new RenderPipeline.StandardRequest { destination = target };
        RenderPipeline.SubmitRenderRequest(cam, request);
    }

    static IEnumerator Shot(string name, Action setup, bool preview = false)
    {
        Reset();
        yield return Wait(1);
        setup();
        yield return Wait(2);
        demo.previewList.SetActive(preview);
        var bar = demo.previewList.transform.parent.gameObject;
        bar.SetActive(preview);
        Render();
        yield return Wait(2);
        Save(name);
        if (!preview) Layout(name);      // the developer list covers the screen on purpose
        bar.SetActive(true);
    }

    static void Save(string name)
    {
        Render();
        var previous = RenderTexture.active;
        RenderTexture.active = target;
        var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
        image.Apply();
        RenderTexture.active = previous;
        File.WriteAllBytes(Path.Combine(folder, name + ".png"), image.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(image);
    }

    static IEnumerator Seconds(float s)
    {
        float until = Time.unscaledTime + s;
        while (Time.unscaledTime < until) yield return null;
    }

    static Rect Bounds(TMP_Text t)
    {
        var b = t.textBounds;
        var root = (RectTransform)canvas.transform;
        Vector2 min = root.InverseTransformPoint(t.transform.TransformPoint(b.min));
        Vector2 max = root.InverseTransformPoint(t.transform.TransformPoint(b.max));
        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
    }

    static void Layout(string name)
    {
        var problems = new List<string>();
        var screens = ui.GetComponentsInChildren<UIScreen>(false);
        var canvasRect = ((RectTransform)canvas.transform).rect;
        var radio = ui.Radio.Playing && ui.Radio.group.alpha > 0 ? ui.Radio.text : null;
        foreach (var screen in screens)
        {
            var shown = new List<(TMP_Text text, Rect box)>();
            var all = screen.GetComponentsInChildren<TMP_Text>(false).ToList();
            if (radio && screen == screens[screens.Length - 1]) all.Add(radio);
            foreach (var t in all)
            {
                if (string.IsNullOrWhiteSpace(t.text)) continue;
                texts.Add(t.text);
                t.ForceMeshUpdate();
                if (t.fontSize < 18) problems.Add($"'{t.text}' is {t.fontSize} px");
                if (t.textInfo.characterCount == 0) { problems.Add($"'{t.text}' draws nothing"); continue; }
                if (t.GetComponentInParent<RectMask2D>()) continue;     // scrolling list
                var size = t.textBounds.size;
                var rect = t.rectTransform.rect;
                // 5 px slack: the 3 px outline widens the bounds of a tightly fitted line.
                if (size.x > rect.width + 5 || size.y > rect.height + 5)
                    problems.Add($"'{t.text}' overflows {rect.width:0}x{rect.height:0} (needs {size.x:0}x{size.y:0})");
                var box = Bounds(t);
                if (box.xMin < canvasRect.xMin || box.xMax > canvasRect.xMax || box.yMin < canvasRect.yMin || box.yMax > canvasRect.yMax)
                    problems.Add($"'{t.text}' leaves the screen");
                foreach (var other in shown)
                {
                    float x = Mathf.Min(box.xMax, other.box.xMax) - Mathf.Max(box.xMin, other.box.xMin);
                    float y = Mathf.Min(box.yMax, other.box.yMax) - Mathf.Max(box.yMin, other.box.yMin);
                    if (x > 2 && y > 2) problems.Add($"'{t.text}' overlaps '{other.text.text}'");
                }
                shown.Add((t, box));
            }
        }
        Check(problems.Count == 0, $"layout {name} " + string.Join("; ", problems.Distinct()));
    }

    static SellView.Item[] Everything() => UIStrings.Junk
        .Select((n, i) => new SellView.Item
        {
            name = n, price = 100 + i,
            icon = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/ui_ikon_junk_" + JunkFiles[i] + ".png")
        }).ToArray();

    static readonly string[] JunkFiles =
    {
        "kantong_plastik", "botol_plastik", "kaleng", "botol_kaca", "pipa_besi", "aki_mobil", "ban",
        "jaring", "drum_minyak", "tv", "jangkar", "mesin_perahu", "kotak_hitam"
    };

    static IEnumerator Shots()
    {
        IEnumerator S(string n, UIScreenId root, params UIScreenId[] over) => Shot(n, () =>
        {
            ui.Show(root);
            foreach (var id in over) ui.Open(id);
        });
        yield return S("01_main_menu", UIScreenId.MainMenu);
        yield return S("02_settings", UIScreenId.MainMenu, UIScreenId.Settings);
        yield return Shot("02_settings_fullscreen_on", () => { ui.Show(UIScreenId.MainMenu); ui.Open(UIScreenId.Settings); ui.View<SettingsView>().fullscreen.SetIsOnWithoutNotify(true); });
        yield return Shot("00_preview_list", () => ui.Show(UIScreenId.MainMenu), true);
        for (int page = 0; page < UIStrings.Opening.Length; page++)
        {
            int n = page;
            yield return Shot("03_intro_" + (n + 1), () => { ui.SetHasSave(false); ui.Do(UIAction.NewGame); for (int i = 0; i < n; i++) ui.Do(UIAction.IntroNext); });
        }
        yield return S("04_base", UIScreenId.Base);
        yield return S("05_pause", UIScreenId.Hud, UIScreenId.Pause);
        yield return Shot("06_confirm_quit", () => { ui.Show(UIScreenId.Hud); ui.Open(UIScreenId.Pause); ui.Do(UIAction.QuitToMenu); });
        yield return Shot("06_confirm_submit", () => { ui.Show(UIScreenId.Base); ui.Open(UIScreenId.Map); ui.Do(UIAction.SubmitQuota); });
        yield return Shot("06_confirm_mission", () => { ui.SetFragments(4); ui.Show(UIScreenId.Base); ui.Open(UIScreenId.Map); ui.Do(UIAction.SpecialMission); });
        // The loading screen is animated: bubbles rise and sway, the bar fills (two moments are saved).
        demo.StopAllCoroutines();
        var loading = ui.View<LoadingView>();
        ui.Show(UIScreenId.Loading);
        loading.Begin(UIStrings.Maps[1], 6);
        yield return Seconds(1.5f);
        var first = loading.Bubbles.Select(b => b.anchoredPosition).ToArray();
        float barFirst = loading.Progress;
        Save("07_loading_moment_1");
        yield return Seconds(2.5f);
        var later = loading.Bubbles.Select(b => b.anchoredPosition).ToArray();
        float barLater = loading.Progress;
        Save("07_loading_moment_2");
        int moved = Enumerable.Range(0, first.Length).Count(i => (first[i] - later[i]).magnitude > 1);
        Check(moved > first.Length / 2 && barLater > barFirst && barLater < 1,
            $"loading screen animates: {moved} of {first.Length} bubbles move, bar fills {barFirst:0.00} to {barLater:0.00}");
        yield return Shot("07_loading_tip", () => { ui.Do(UIAction.SelectMap, 2); demo.StopAllCoroutines(); ui.View<LoadingView>().Begin(UIStrings.Maps[2]); });
        // Walk the tip rotation so the widest tutorial line and a fact are both checked.
        for (int i = 0; i < UIStrings.Tutorial.Length + UIStrings.Facts.Length; i++)
        {
            yield return Shot("07_loading_cycle", () => { ui.Show(UIScreenId.Loading); ui.View<LoadingView>().Begin(UIStrings.Maps[1]); });
        }
        string[] huds = { "dive", "danger", "tangled", "refill", "oil", "radar" };
        for (int i = 0; i < huds.Length; i++)
        {
            int state = i;
            yield return Shot($"08_hud_{state}_{huds[state]}", () => { ui.Show(UIScreenId.Hud); demo.SetHud(state); });
        }
        yield return S("09_day_summary", UIScreenId.DaySummary);
        yield return Shot("09_day_summary_full", () => { ui.Show(UIScreenId.DaySummary); ui.View<SummaryView>().Set(Everything(), Everything()); ui.SetFragments(4); });
        yield return S("10_sell", UIScreenId.Base, UIScreenId.Sell);
        yield return Shot("10_sell_fact", () => { ui.Show(UIScreenId.Base); ui.Open(UIScreenId.Sell); ui.Do(UIAction.SellOne, 7); });
        yield return Shot("10_sell_empty_longest_fact", () => { ui.Show(UIScreenId.Base); ui.Open(UIScreenId.Sell); ui.Do(UIAction.SellAll); ui.View<SellView>().ShowFact(Everything()[12]); });
        yield return S("11_shop", UIScreenId.Base, UIScreenId.Shop);
        yield return Shot("11_shop_level3", () =>
        {
            var shop = ui.View<ShopView>();
            shop.shopLevel = 3;
            System.Array.Find(shop.entries, e => e.name == "Swift Fins").owned = true;
            ui.SetMoney(320);
            ui.Show(UIScreenId.Base); ui.Open(UIScreenId.Shop);
        });
        yield return Shot("12_upgrades", () => { ui.SetMoney(400); ui.Show(UIScreenId.Base); ui.Open(UIScreenId.Upgrades); });
        yield return Shot("12_upgrades_owned", () => { ui.View<UpgradeView>().entries[0].owned = true; ui.View<UpgradeView>().entries[4].owned = true; ui.SetMoney(900); ui.Show(UIScreenId.Base); ui.Open(UIScreenId.Upgrades); });
        yield return S("13_map", UIScreenId.Base, UIScreenId.Map);
        yield return Shot("13_map_day3_done", () =>
        {
            ui.SetDay(3, 12, true); ui.SetMoney(1800); ui.SetFragments(4);
            ui.View<MapView>().cards[1].unlocked = true;
            ui.Show(UIScreenId.Base); ui.Open(UIScreenId.Map);
        });
        yield return Shot("13_map_special_mission", () =>
        {
            foreach (var card in ui.View<MapView>().cards) card.unlocked = true;
            ui.SetFragments(4);
            ui.Show(UIScreenId.Base); ui.Open(UIScreenId.Map);
        });
        yield return S("14_ferry_board", UIScreenId.Hud, UIScreenId.FerryBoard);
        yield return Shot("15_radio_base", () => { ui.Show(UIScreenId.Base); ui.ShowRadio(UIStrings.Voss, UIStrings.RadioWelcome, 999); });
        yield return Shot("15_radio_longest_hud", () => { ui.Show(UIScreenId.Hud); demo.SetHud(1); ui.ShowRadio(UIStrings.Voss, UIStrings.RadioSignal, 999); });
        yield return Shot("15_radio_tutorial", () => ui.Do(UIAction.Tutorial));
        // All three lines at once, and no automatic jump to the story while the picture is taken.
        var ending = ui.View<SignalLostView>();
        float wait = ending.step;
        yield return Shot("15_signal_lost", () => { ending.step = 0; ui.Show(UIScreenId.SignalLost); ending.enabled = false; });
        Check(ui.Current == UIScreenId.SignalLost && ending.lines.All(l => l.activeSelf), "  signal lost picture shows its three lines");
        ending.enabled = true;
        ending.step = wait;
        yield return S("16_game_over", UIScreenId.GameOver);
        yield return S("17_ending_restoration", UIScreenId.EndingRestoration);
        yield return S("17_ending_early", UIScreenId.EndingEarly);

        // Scaling: smaller 16:9 and a 16:10 laptop.
        Resolution(1280, 720);
        yield return Wait(3);
        yield return Shot("720p_hud_danger", () => { ui.Show(UIScreenId.Hud); demo.SetHud(1); });
        yield return S("720p_shop", UIScreenId.Base, UIScreenId.Shop);
        yield return S("720p_map", UIScreenId.Base, UIScreenId.Map);
        Resolution(1440, 900);
        yield return Wait(3);
        yield return S("1440x900_map", UIScreenId.Base, UIScreenId.Map);
        yield return Shot("1440x900_hud_danger", () => { ui.Show(UIScreenId.Hud); demo.SetHud(1); });
    }
}
