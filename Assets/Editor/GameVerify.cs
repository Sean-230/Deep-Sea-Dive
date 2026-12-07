using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DeepSeaDive.Game;
using DeepSeaDive.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.UI;
using Step = DeepSeaDive.Game.TutorialSystem.Step;
using Mode = DeepSeaDive.Game.GameDirector.Mode;

// Plays the whole Tutorial in the Game scene with a virtual keyboard and mouse and checks every step.
// It only looks, presses keys, clicks buttons and (where noted) places the player or sets the oxygen/HP meters.
// Headless (no -quit, no -nographics): -executeMethod GameVerify.Run -gameOut <folder> [-gameFps 30]
[InitializeOnLoad]
public static partial class GameVerify
{
    const string Flag = "GameVerify.out";
    static readonly Stack<IEnumerator> work = new Stack<IEnumerator>();
    static readonly List<string> report = new List<string>(), errors = new List<string>();
    static readonly List<string> heard = new List<string>();
    static readonly HashSet<string> messages = new HashSet<string>(), prompts = new HashSet<string>(), radios = new HashSet<string>();
    static readonly HashSet<Key> held = new HashSet<Key>();
    static string folder;
    static int failed, frame, teleports;
    static GameDirector game;
    static UIManager ui;
    static Keyboard keys;
    static Mouse mouse;
    static RenderTexture target;
    static float[] prefs;

    static GameVerify()
    {
        if (string.IsNullOrEmpty(SessionState.GetString(Flag, ""))) return;
        EditorApplication.update += Tick;
    }

    public static void Run()
    {
        var args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, "-gameOut");
        SessionState.SetString(Flag, i >= 0 ? args[i + 1] : Path.GetFullPath("Temp/GameVerify"));
        int f = Array.IndexOf(args, "-gameFps");
        SessionState.SetInt(Flag + ".fps", f >= 0 ? int.Parse(args[f + 1]) : 30);
        EditorSceneManager.OpenScene(EditorBuildSettings.scenes[0].path);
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
                    if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errors.Add(message + "\n" + stack);
                };
                work.Push(SessionState.GetBool(Flag + ".life", false) ? LifeChecks()
                    : SessionState.GetBool(Flag + ".save", false) ? SaveChecks()
                    : SessionState.GetBool(Flag + ".developer", false) ? DeveloperChecks()
                    : SessionState.GetBool(Flag + ".map", false) ? MapChecks()
                    : SessionState.GetBool(Flag + ".guide", false) ? GuideChecks()
                    : SessionState.GetBool(Flag + ".cycle", false) ? CycleChecks()
                    : SessionState.GetBool(Flag + ".qol", false) ? QolChecks()
                    : SessionState.GetBool(Flag + ".moods", false) ? MoodChecks()
                    : SessionState.GetBool(Flag + ".hazards", false) ? HazardChecks()
                    : SessionState.GetBool(Flag + ".enemies", false) ? EnemyChecks()
                    : SessionState.GetBool(Flag + ".ferry", false) ? FerryChecks()
                    : SessionState.GetBool(Flag + ".items", false) ? ItemChecks()
                    : SessionState.GetBool(Flag + ".base", false) ? BaseChecks()
                    : SessionState.GetBool(Flag + ".mini", false) ? MiniChecks()
                    : SessionState.GetBool(Flag + ".swim", false) ? SwimChecks()
                    : SessionState.GetBool(Flag + ".home", false) ? HomeChecks()
                    : SessionState.GetBool(Flag + ".combat", false) ? CombatChecks() : Checks());
            }
            Observe();
            // The day is 7 minutes of game time and a long check can outlast it: keep the evening (the attack) away unless a check owns the clock.
            if (keepClock && game && game.CurrentMode == Mode.Rowan && game.Diving && !game.Mission && game.Clock < 90) game.Clock = 300;
            if (work.Count == 0) return;
            var step = work.Peek();
            if (!step.MoveNext()) work.Pop();
            else if (step.Current is IEnumerator inner) work.Push(inner);
            if (work.Count == 0) Finish();
        }
        catch (Exception e)
        {
            Check(false, "exception in the check: " + e);
            Finish();
        }
    }

    static bool keepClock = true;       // false in the checks that test the end of the day

    static void Finish()
    {
        EditorApplication.update -= Tick;
        SessionState.EraseString(Flag);
        SessionState.EraseBool(Flag + ".mini");
        SessionState.EraseBool(Flag + ".life");
        SessionState.EraseBool(Flag + ".save");
        SessionState.EraseBool(Flag + ".moods");
        SessionState.EraseBool(Flag + ".qol");
        SessionState.EraseBool(Flag + ".cycle");
        SessionState.EraseBool(Flag + ".guide");
        SessionState.EraseBool(Flag + ".enemies");
        SessionState.EraseBool(Flag + ".base");
        SessionState.EraseBool(Flag + ".ferry");
        SessionState.EraseBool(Flag + ".items");
        SessionState.EraseBool(Flag + ".hazards");
        SessionState.EraseBool(Flag + ".combat");
        SessionState.EraseBool(Flag + ".swim");
        SessionState.EraseBool(Flag + ".map");
        SessionState.EraseBool(Flag + ".home");
        if (prefs != null)
            for (int i = 0; i < prefs.Length; i++) PlayerPrefs.SetFloat(SettingsView.Keys[i], prefs[i]);
        PlayerPrefs.Save();
        Check(errors.Count == 0, "no errors or exceptions in the log" + (errors.Count > 0 ? ": " + string.Join(" | ", errors.Distinct().Take(8)) : ""));
        Check(teleports == 0, "every walk and swim was done with keys and mouse (finished by placing the player: " + teleports + ")");
        report.Add(failed == 0 ? "RESULT: PASS" : "RESULT: " + failed + " FAILED");
        File.WriteAllLines(Path.Combine(folder, "report.txt"), report);
        EditorApplication.Exit(failed == 0 ? 0 : 1);
    }

    static void Check(bool ok, string what)
    {
        if (!ok) failed++;
        report.Add((ok ? "ok    " : "FAIL  ") + what);
        if (!ok) Debug.Log("GameVerify FAIL " + what);
        if (folder != null) File.WriteAllLines(Path.Combine(folder, "report.txt"), report);
    }

    static void Note(string what) => report.Add("info  " + what);

    static void Observe()
    {
        if (!ui) return;
        // Save and Developer Mode checks need the real Continue state.
        if (!SessionState.GetBool(Flag + ".save", false) && !SessionState.GetBool(Flag + ".developer", false) && ui.HasSave)
            ui.SetHasSave(false);
        if (keepAlive && game.vitals.hp > 0) game.vitals.hp = 100;
        var hud = ui.Hud;
        if (hud.message.gameObject.activeInHierarchy) messages.Add(hud.message.Value);
        if (hud.prompt.gameObject.activeInHierarchy && !string.IsNullOrEmpty(hud.prompt.Value)) prompts.Add(hud.prompt.Value);
        if (ui.Radio.Playing) radios.Add(ui.Radio.text.text);
    }

    static void Mark()
    {
        heard.Clear();
        messages.Clear();
        prompts.Clear();
        radios.Clear();
    }

    // ---------------------------------------------------------------- driving

    static IEnumerator Wait(int frames)
    {
        for (int i = 0; i < frames; i++) yield return null;
    }

    static IEnumerator Seconds(float seconds)
    {
        float until = Time.time + seconds;
        int guard = 0;
        while (Time.time < until && guard++ < 100000) yield return null;
    }

    static IEnumerator Until(Func<bool> done, string what, float gameSeconds = 20, bool quiet = false)
    {
        // Waits until both game time and real time (screens that run unscaled) have had their chance.
        float until = Time.time + gameSeconds, start = Time.realtimeSinceStartup;
        while (!done() && Time.realtimeSinceStartup < start + gameSeconds * 3 + 10
               && (Time.time < until || Time.realtimeSinceStartup < start + gameSeconds)) yield return null;
        if (!quiet || !done()) Check(done(), what);
    }

    static void Send()
    {
        InputSystem.QueueStateEvent(keys, new KeyboardState(held.ToArray()));
    }

    static void Hold(params Key[] down)
    {
        held.Clear();
        foreach (var k in down) held.Add(k);
        Send();
    }

    static IEnumerator Press(Key key)
    {
        held.Add(key);
        Send();
        yield return Wait(2);
        held.Remove(key);
        Send();
        yield return Wait(2);
    }

    static IEnumerator Click()
    {
        InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
        yield return Wait(2);
        InputSystem.QueueStateEvent(mouse, new MouseState());
        yield return Wait(2);
    }

    static Button Find(string name) => ui.Screen(ui.Current).GetComponentsInChildren<Button>().FirstOrDefault(b => b.name == name);

    static IEnumerator Button(string name)
    {
        var b = Find(name);
        Check(b && b.IsInteractable(), $"  click '{name}' on {ui.Current}");
        if (b && b.IsInteractable()) b.onClick.Invoke();
        yield return Wait(2);
    }

    static IEnumerator Buy(string item)
    {
        var entry = ui.View<ShopView>().entries.First(e => e.name == item);
        Check(entry.card.button.IsInteractable(), "  Buy is available for " + item);
        entry.card.button.onClick.Invoke();
        yield return Wait(2);
    }

    static Transform Point(PointId id) => game.Point(id);

    static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

    static WorldItem[] Loose() => game.World.GetComponentsInChildren<WorldItem>();

    static WorldItem Nearest(Func<WorldItem, bool> filter) =>
        Loose().Where(filter).OrderBy(i => Vector3.Distance(i.transform.position, game.player.Chest)).FirstOrDefault();

    static string Voss(string line) => "<color=#E0A82E>Voss:</color> \"" + line + "\"";

    static bool Radio(string text) => ui.Radio.Playing && ui.Radio.text.text == text;

    static IEnumerator AtStep(Step step, float seconds = 20) => Until(() => game.tutorial.Current == step, "step " + step, seconds);

    static int landed;

    // Closes in and clicks until the puffer is stunned, counting the hits that took HP.
    static IEnumerator Fight(Enemy puffer, float reach)
    {
        landed = 0;
        float limit = Time.time + 40;
        while (!puffer.Stunned && Time.time < limit)
        {
            if (!puffer.Chasing && puffer.Current != Enemy.State.Alert && Vector3.Distance(puffer.Center, game.player.Chest) > 1.2f)
                yield return Swim(puffer.Center, 1.1f);
            game.player.LookAt(puffer.Center);
            yield return Wait(1);
            float before = puffer.Hp;
            if (Vector3.Distance(puffer.Center, game.player.EyePosition) - 0.4f <= reach)
            {
                yield return Click();
                yield return Seconds(game.inventory.Held.data.cooldown);
                if (puffer.Hp < before) landed++;
            }
            else if (puffer.Chasing && Vector3.Distance(puffer.Center, game.player.EyePosition) > 1.4f)
            {
                Hold(Key.W);
                yield return Wait(3);
                Hold();
            }
        }
    }

    // ---------------------------------------------------------------- pictures

    static IEnumerator Shot(string name)
    {
        yield return Wait(2);
        Canvas.ForceUpdateCanvases();
        var request = new RenderPipeline.StandardRequest { destination = target };
        RenderPipeline.SubmitRenderRequest(game.view, request);
        var previous = RenderTexture.active;
        RenderTexture.active = target;
        var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
        image.Apply();
        RenderTexture.active = previous;
        File.WriteAllBytes(Path.Combine(folder, name + ".png"), image.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(image);
    }

    // ---------------------------------------------------------------- the run

    static IEnumerator Checks()
    {
        yield return Setup();

        Check(EditorBuildSettings.scenes[0].path == "Assets/Scenes/Game.unity", "Game is the first build scene");
        Check(!UnityEngine.Object.FindAnyObjectByType<UIDemo>(FindObjectsInactive.Include), "no UIDemo in the Game scene");
        Check(ui.Current == UIScreenId.MainMenu && !game.World, "starts on the main menu with no world");
        Check(game.sound.MusicName == "mus_menu", "main menu music");
        Check(Find("Continue") == null, "no Continue without a save");

        yield return Settings();
        yield return FullTutorial();
        yield return Restarts();
        yield return Audits();
        yield return Fixes();
    }

    // Virtual keyboard and mouse, an offscreen 1080p view and the settings to restore afterwards.
    static IEnumerator Setup()
    {
        ShaderUtil.allowAsyncCompilation = false;
        Application.runInBackground = true;
        Time.captureDeltaTime = 1f / SessionState.GetInt(Flag + ".fps", 30);     // fixed game time per frame
        game = UnityEngine.Object.FindAnyObjectByType<GameDirector>();
        ui = game.ui;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        keys = InputSystem.AddDevice<Keyboard>("GameVerifyKeyboard");
        mouse = InputSystem.AddDevice<Mouse>("GameVerifyMouse");
        keys.MakeCurrent();
        mouse.MakeCurrent();
        target = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        target.Create();
        game.view.targetTexture = target;
        foreach (var canvas in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include).Where(c => c.isRootCanvas))
        {
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = game.view;
            canvas.planeDistance = 0.1f;
            // A camera canvas is sorted with the transparent water; keep it on top, as the real overlay canvas is.
            canvas.sortingOrder += 1000;
        }
        game.sound.Started += name => heard.Add(name);
        prefs = new float[3];
        for (int i = 0; i < 3; i++) prefs[i] = PlayerPrefs.GetFloat(SettingsView.Keys[i], SettingsView.Defaults[i]);
        yield return Wait(10);
    }

    static IEnumerator Settings()
    {
        Note("settings");
        yield return Button("Settings");
        var view = ui.View<SettingsView>();
        view.sliders[0].value = 0.25f;
        view.sliders[1].value = 0.4f;
        view.sliders[2].value = 1;
        yield return Wait(3);
        Check(Mathf.Approximately(game.sound.MusicSource.volume, 0.25f) && Mathf.Approximately(game.sound.EffectsSource.volume, 0.4f),
            "volume sliders change music and effects volume");
        bool full = view.fullscreen.isOn;
        view.fullscreen.isOn = !full;
        view.fullscreen.isOn = full;
        yield return Press(Key.Escape);
        Check(ui.Current == UIScreenId.MainMenu, "Esc closes Settings");
        view.sliders[0].value = 0.8f;
        view.sliders[1].value = 0.8f;
        view.sliders[2].value = 0.5f;
    }

    static IEnumerator FullTutorial()
    {
        Note("full tutorial");
        Mark();
        yield return Button("Tutorial");
        Check(game.CurrentMode == Mode.Tutorial && ui.Current == UIScreenId.Hud, "Tutorial runs on the HUD");
        Check(game.tutorial.Current == Step.T1 && Radio("Meridian Station. Before Rowan Hale."), "T1 caption");
        Check(game.fade.alpha > 0.95f, "T1 starts black");
        Check(ui.money == 500, "500 Credits");
        yield return Shot("T01_black");
        yield return Seconds(1);
        Check(game.sound.AmbienceName == "amb_pulau" && heard.Contains("amb_pulau"), "T1 amb_pulau");
        yield return Seconds(2);
        Check(game.fade.alpha < 0.01f, "the island has faded in");
        Check(!ui.Hud.diveOnly[0].activeInHierarchy && !ui.Hud.slots[0].gameObject.activeInHierarchy, "no HP, oxygen or slots on the island");
        Check(Cursor.lockState == CursorLockMode.Locked || Application.isBatchMode, "cursor locked while walking");
        Check(game.Goal.Text == UIStrings.GoalShop, "goal line on the island (is '" + game.Goal.Text + "')");
        yield return Shot("T01_island");

        // Look: mouse movement times sensitivity.
        float yaw = game.player.yaw;
        InputSystem.QueueStateEvent(mouse, new MouseState { delta = new Vector2(100, 0) });
        yield return Wait(2);
        float turned = Mathf.DeltaAngle(yaw, game.player.yaw);
        Check(turned > 10 && turned < 25, $"mouse turns the view ({turned:0.0} degrees for 100 counts)");
        PlayerPrefs.SetFloat(SettingsView.Keys[2], 1);
        yaw = game.player.yaw;
        InputSystem.QueueStateEvent(mouse, new MouseState { delta = new Vector2(50, 0) });
        yield return Wait(2);
        Check(Mathf.DeltaAngle(yaw, game.player.yaw) > turned * 0.6f, "higher sensitivity turns further");
        PlayerPrefs.SetFloat(SettingsView.Keys[2], 0.5f);

        // Walking speed 3 m/s, Space hops.
        var start = game.player.transform.position;
        game.player.yaw = Point(PointId.PlayerSpawn).eulerAngles.y;
        Hold(Key.W);
        yield return Wait(3);
        start = game.player.transform.position;
        float t0 = Time.time;
        yield return Seconds(1);
        float walked = Flat(start, game.player.transform.position) / (Time.time - t0);
        Hold();
        Check(walked > 2.8f && walked < 3.2f, $"walks 3 m/s ({walked:0.00})");
        yield return Seconds(0.5f);
        yield return Hop();
        Check(highest > 0.55f && highest < 1.1f, $"Space hops ({highest:0.00} m)");

        // Things done early: map before the Shop, upgrade before its turn, Shop closed without buying.
        yield return AtStep(Step.T2);
        Check(Radio(Voss("Welcome, diver. Here are your supply Credits. Spend them well.")), "T2 Voss line");
        Check(heard.Contains("sfx_radio_masuk"), "T2 sfx_radio_masuk");
        yield return Wait(3);
        Check(game.sound.Looping("sfx_radio_bicara"), "T2 sfx_radio_bicara");
        yield return Shot("T02_marker_shop");
        // The scripted Tutorial locks these terminals until their step: the prompt says to follow the arrow and E opens nothing.
        foreach (var id in new[] { PointId.TerminalMap, PointId.TerminalUpgrade, PointId.TerminalSell })
        {
            yield return Walk(Point(id).position, 0.8f);
            yield return Aim(Thing(id) + Vector3.up * 0.1f);
            yield return Press(Key.E);
            Check(ui.Current == UIScreenId.Hud && game.tutorial.Current == Step.T2 && !game.tutorial.MapChosen && !game.Travelling, $"{id} stays locked in T2");
        }
        yield return Use(PointId.TerminalShop, "[E] Shop");
        yield return Shot("T02_at_shop");
        yield return Press(Key.E);
        Check(ui.Current == UIScreenId.Shop && Time.timeScale == 0, "the game waits while the Shop is open");
        yield return Press(Key.Escape);
        yield return Wait(5);
        Check(game.tutorial.Current == Step.T2 && ui.Current == UIScreenId.Hud, "closing the Shop without buying stays on T2");

        // Pause freezes the radio.
        ui.ShowRadio(UIStrings.Voss, UIStrings.RadioSupply, 1.5f);
        yield return Press(Key.Escape);
        Check(ui.Current == UIScreenId.Pause && Time.timeScale == 0 && AudioListener.pause, "Esc pauses game and sound");
        Check(Find("Skip Tutorial") != null, "Pause offers Skip Tutorial");
        yield return Shot("T02_pause");
        var where = game.player.transform.position;
        Hold(Key.W);
        float real = Time.realtimeSinceStartup;
        while (Time.realtimeSinceStartup < real + 2.5f) yield return null;
        Hold();
        Check(game.player.transform.position == where && ui.Radio.Playing, "while paused nothing moves and the radio line waits");
        yield return Button("Settings");
        Check(ui.Current == UIScreenId.Settings && Time.timeScale == 0, "Settings keeps the game paused");
        yield return Press(Key.Escape);
        yield return Button("Resume");
        Check(ui.Current == UIScreenId.Hud && Time.timeScale == 1 && !AudioListener.pause, "Resume continues");
        yield return Wait(2);

        yield return Press(Key.E);
        Check(ui.Current == UIScreenId.Shop, "back at the Shop");
        Mark();
        yield return Buy("Dive Knife");
        yield return Buy("Spare Tank");
        yield return Buy("Flare");
        Check(ui.money == 300 && heard.Contains("sfx_beli") && game.rack.Count == 3, "bought knife, tank and flare (money " + ui.money + ")");
        yield return Shot("T02_shop_bought");
        Check(game.PointerTarget, "an arrow marks what to buy next");
        yield return Buy("Basic Diving Gear");
        yield return Buy("Swift Fins");
        Check(game.tutorial.Current == Step.T2, "T2 waits until the Shop closes");
        yield return Button("Close");
        yield return AtStep(Step.T3, 3);
        // The swim and oxygen numbers below are measured without the fins T2 now makes the diver buy.
        game.fins = game.basicGear = false;
        Check(Radio(Voss(UIStrings.RadioUpgradeBuy)), "T3 Voss line");
        yield return Wait(3);
        Check(heard.Contains("sfx_beli") && game.sound.Looping("sfx_radio_bicara"), "T3 sfx_beli and sfx_radio_bicara");
        yield return Seconds(0.5f);
        Check(game.tutorial.Current == Step.T3, "the early Upgrade visit does not finish T3");
        yield return Shot("T03_marker_upgrade");
        yield return PauseResume("T3");
        yield return Use(PointId.TerminalUpgrade, "[E] Upgrades");
        yield return Shot("T03_at_upgrade");
        yield return Press(Key.E);
        int money = ui.money;
        var upgrades = ui.View<UpgradeView>().entries;
        var compressor = upgrades.First(e => e.name == "Oxygen Compressor");
        Check(upgrades.Where(e => e != compressor).All(e => !e.card.button.interactable), "only the Oxygen Compressor can be bought in the Tutorial");
        Check(compressor.card.button.interactable, "Buy is available for the Oxygen Compressor");
        ui.Do(UIAction.BuyUpgrade, Array.IndexOf(upgrades, compressor));
        yield return Wait(2);
        Check(compressor.owned && ui.money == money - 150 && game.tutorial.Current == Step.T3, "bought the Oxygen Compressor for 150 (money " + ui.money + ")");
        yield return Shot("T03_upgrades");
        Mark();
        yield return Press(Key.Escape);
        // closing the terminal shows the compressor rising; T3 ends after its shot
        yield return Seconds(1);
        Check(game.Filming && game.World.GetComponent<BaseUpgrades>().Revealing, "closing the terminal plays the reveal shot");
        yield return Shot("T03_reveal");
        yield return AtStep(Step.T4, 6);
        Check(!game.Filming, "control is back after the reveal");
        Check(Radio(Voss(UIStrings.RadioPickSite)), "T4 Voss line");
        yield return Wait(3);
        Check(heard.Contains("sfx_ui_klik") && game.sound.Looping("sfx_radio_bicara"), "T4 sfx_ui_klik and sfx_radio_bicara");
        yield return Shot("T04_marker_map");
        // The ferry before choosing a map does nothing.
        yield return Walk(Point(PointId.BoardFerry).position);
        Check(game.tutorial.Current == Step.T4, "boarding before choosing the map does not sail");
        yield return Walk(Point(PointId.PlayerSpawn).position);
        yield return Use(PointId.TerminalMap, "[E] Map & Progress");
        yield return Shot("T04_at_map");
        yield return Press(Key.E);
        Check(radios.Contains(Voss(UIStrings.RadioBoard)), "opening the map: the board line");
        yield return Shot("T04_map");
        yield return Button("Go");
        Check(ui.Current == UIScreenId.Hud && game.tutorial.MapChosen && game.tutorial.Current == Step.T4, "Plastic Cove chosen, marker to the ferry");
        yield return Shot("T04_marker_ferry");
        Mark();
        yield return Walk(Point(PointId.PlayerSpawn).position);
        yield return PauseResume("T4");
        yield return Walk(Point(PointId.BoardFerry).position);
        game.player.yaw = Point(PointId.BoardFerry).eulerAngles.y;
        yield return Seconds(1);
        Check(game.tutorial.Current == Step.T4 && ui.Hud.prompt.Value == "[E] Set sail to Plastic Cove", "at the ferry: asked, not taken (is '" + ui.Hud.prompt.Value + "')");
        yield return Shot("T04_set_sail");
        yield return Press(Key.E);
        yield return AtStep(Step.T5, 3);
        yield return Wait(3);
        yield return Shot("T05_sail_start");
        Check(ui.Hud.message.Value == "Heading to Plastic Cove...", "T5 text (is '" + ui.Hud.message.Value + "')");
        Check(game.Travelling && game.sound.Looping("sfx_feri_mesin"), "T5 sfx_feri_mesin while the ferry sails");
        var ferry = game.World.ferry;
        var from = ferry.position;
        yield return Seconds(2.5f);
        Check(Vector3.Distance(from, ferry.position) > 1, "the ferry moves away");
        yield return Shot("T05_sailing");
        yield return Press(Key.Escape);
        var frozen = ferry.position;
        real = Time.realtimeSinceStartup;
        while (Time.realtimeSinceStartup < real + 1.5f) yield return null;
        Check(ui.Current == UIScreenId.Pause && ferry.position == frozen && game.tutorial.Current == Step.T5, "pausing freezes the ferry shot");
        yield return Press(Key.Escape);
        yield return Seconds(2.6f);
        yield return Shot("T05_sail_end");
        yield return AtStep(Step.T6, 12);
        yield return Wait(3);
        Check(game.Diving && !game.player.Swimming && Radio(Voss("Collect the trash and bring it to the cargo area. Watch your oxygen.")), "T6 on the ferry with Voss line");
        Check(game.sound.AmbienceName == "amb_teluk_atas" && game.sound.MusicName == "mus_teluk" && game.sound.Looping("sfx_radio_bicara"),
            "T6 Plastic Cove surface sound and song, sfx_radio_bicara");
        Check(ui.Hud.message.Value == "[W][A][S][D] to move. Take your gear from the rack.", "move hint (is '" + ui.Hud.message.Value + "')");
        Check(game.markers.arrows.Count(a => a.gameObject.activeSelf) == 1, "the gear rack is marked");
        Check(ui.Hud.diveOnly[0].activeInHierarchy && ui.Hud.slots[0].gameObject.activeInHierarchy, "dive HUD shown");
        Check(Loose().Count(i => i.data.junk) >= 10 && game.enemy && !game.tutorial.Fragment, "junk and one puffer are in; no Fragment yet");
        yield return Seconds(1.5f);
        yield return Shot("T06_ferry");
        game.player.LookAt(Point(PointId.CargoArea).position);
        yield return Shot("T06_ferry_aft");

        // T6: the gear from the rack, on deck. The rack empty is what moves the Tutorial on.
        Mark();
        yield return Beside(PointId.GearRack);
        Check(ui.Hud.prompt.Value == "Press [E] to open the ship storage", "rack prompt (is '" + ui.Hud.prompt.Value + "')");
        yield return Shot("T06_at_rack");
        yield return Press(Key.E);
        Check(ui.Current == UIScreenId.Storage, "E at the rack opens the ship storage");
        yield return Shot("T06_storage");
        for (int i = 0; i < 3; i++) { game.Ship.TakeOut(0); yield return null; }     // the same call a click makes
        yield return Press(Key.Escape);
        var inv = game.inventory;
        Check(inv.slots.Count(s => s) == 3 && game.rack.Count == 0 && heard.Contains("sfx_ambil"), "knife, tank and flare in the slots");
        yield return Shot("T06_gear");
        yield return Press(Key.Digit1);
        yield return Seconds(0.9f);
        yield return Shot("T06_knife_in_hand");
        Check(game.hands.Clip == "serang_pisau rest", "the knife rests in the closed hand (" + game.hands.Clip + ")");
        Check(inv.Held && inv.Held.data.id == "weapon_pisau" && heard.Contains("sfx_ganti_slot"), "key 1 selects the knife");
        var fist = game.view.GetComponentsInChildren<Transform>().First(t => t.name == "RightHand");
        var rest = game.view.transform.InverseTransformPoint(fist.position);
        yield return Click();
        Check(heard.Contains("sfx_pisau") && game.hands.Clip == "serang_pisau", "knife swing");
        float swung = 0, until = Time.time + 1.2f;
        for (int i = 0; Time.time < until; i++)
        {
            swung = Mathf.Max(swung, Vector3.Distance(rest, game.view.transform.InverseTransformPoint(fist.position)));
            if (i == 4) yield return Shot("T06_knife_swing"); else yield return null;
        }
        Check(swung > 0.04f && game.hands.Clip == "serang_pisau rest", $"the swing moves the fist ({swung:0.00} m) and it comes back to rest");
        yield return Click();
        swung = 0;
        for (until = Time.time + 1.2f; Time.time < until;)
        {
            swung = Mathf.Max(swung, Vector3.Distance(rest, game.view.transform.InverseTransformPoint(fist.position)));
            yield return null;
        }
        Check(swung > 0.04f, $"a second swing moves it too ({swung:0.00} m)");
        yield return Beside(PointId.FerrySpawn);
        game.player.yaw = 0;
        yield return Press(Key.G);
        var knife = Nearest(i => i.data.id == "weapon_pisau");
        Check(!inv.slots[0] && knife && heard.Contains("sfx_lepas"), "G drops the knife on deck");
        yield return PickUp(knife);
        Check(inv.Held && inv.Held.data.id == "weapon_pisau", "picked up again");
        // T7: the chart table shows the site and the time left; Escape goes back to the deck.
        Mark();
        yield return Use(PointId.ChartTable, UIStrings.ChartTable);
        yield return Press(Key.E);
        Check(ui.Current == UIScreenId.FerryBoard, "E at the chart table opens the ferry board");
        Check(game.Chart.Shown, "the chart is drawn on the ferry board during the Tutorial");
        yield return Shot("T07_chart");
        yield return Press(Key.Escape);
        yield return AtStep(Step.T8, 3);

        // T8: into the water. Swim speed, sinking, oxygen and Shift are taught here.
        Mark();
        yield return DiveIn();
        yield return AtStep(Step.T8, 3);
        Check(!game.enemy.HasAlerted, "inside the ferry safe zone nothing comes yet");
        Check(messages.Contains("[SPACE] swim up, [CTRL] swim down. Watch your oxygen tank."), "T8 hint");
        Check(heard.Contains("sfx_cebur") && game.sound.Looping("sfx_napas"), "T8 sfx_cebur and sfx_napas");
        float air = game.vitals.oxygen;
        Hold(Key.Space);
        yield return Seconds(1.5f);
        Hold();
        Check(game.player.EyePosition.y < game.World.waterY + 0.35f, "cannot swim out above the surface");
        Hold(Key.LeftCtrl);
        yield return Seconds(1);        // the swim builds up speed first
        var p = game.player.transform.position;
        float since = Time.time;
        yield return Seconds(0.5f);
        float down = (p.y - game.player.transform.position.y) / (Time.time - since);
        Hold();
        Check(down > 2.6f && down < 3.4f, $"Ctrl swims down at 3 m/s ({down:0.00})");
        air = game.vitals.oxygen;
        yield return Seconds(2);
        float calm = air - game.vitals.oxygen;
        Check(Mathf.Abs(calm - 2f / 300) < 0.0006f, $"tank lasts 300 s ({calm * 300:0.00} s used in 2 s)");
        air = game.vitals.oxygen;
        p = game.player.transform.position;
        Hold(Key.LeftCtrl);
        yield return Seconds(1.2f);
        Hold(Key.LeftShift, Key.Space);
        yield return Seconds(0.7f);     // turning round from the swim down
        air = game.vitals.oxygen;
        p = game.player.transform.position;
        float began = Time.time;
        yield return Seconds(0.5f);
        float took = Time.time - began;
        float rate = (air - game.vitals.oxygen) / (took / 300), speed = (game.player.transform.position.y - p.y) / took;
        Hold();
        Check(rate > 1.45f && rate < 1.55f && speed > 4.1f && speed < 4.9f, $"Shift swims {speed:0.0} m/s and uses {rate:0.00}x oxygen");
        Hold(Key.LeftCtrl);
        yield return Seconds(1);
        Hold();
        game.player.LookAt(game.enemy.Center);
        yield return Shot("T08_underwater");
        yield return PauseResume("T8");
        Check(game.tutorial.Current == Step.T9 || game.tutorial.Current == Step.T10, "T8 ends after a few seconds in the water");

        // T9: two loose pieces into the bag. The Iron Pipe stays for the fight.
        Mark();
        var tire = Nearest(i => i.data.id == "junk_ban");
        yield return SwimTo(tire);
        yield return PickUp(tire);
        Check(inv.bag.Contains(tire) && !inv.twoHanded && inv.Load == 1, $"junk goes into the bag (load {inv.Load})");
        Check(messages.Contains("Press [E] to pick it up."), "the junk hint shows near a piece in the water");
        Check(ui.Hud.itemStatusText.text == $"Bag {inv.Load}/{game.BagCapacity}", "bag shown on the HUD: " + ui.Hud.itemStatusText.text);
        yield return Seconds(0.8f);
        game.player.pitch = 10;
        yield return Wait(2);
        yield return Shot("T09_bag");
        var other = Nearest(i => i != tire && i.data.junk && i.data.id != "junk_pipa_besi");
        yield return SwimTo(other);
        yield return PickUp(other);
        Check(inv.bag.Contains(other) && inv.bag.Contains(tire), "a second piece in the bag");
        Check(messages.Contains(UIStrings.HintBag) && inv.bag.Count == 2, "the bag hint shows with two pieces (" + inv.bag.Count + " in the bag)");
        yield return AtStep(Step.T10, 3);

        // T10: the flare goes back to the rack, junk dropped in the water sinks and is taken again.
        bool cargoHint = messages.Contains("Take it to the ferry cargo area and press [G].");     // it may already have shown in T9
        Mark();
        yield return Press(Key.Digit3);
        yield return Press(Key.G);        // the flare has no model: it goes back to the rack
        Check(!inv.slots[2] && game.rack.Count == 1, "dropped flare returns to the rack");
        yield return Press(Key.Digit3);    // an empty hand: G now drops the last thing put in the bag
        yield return Press(Key.G);
        float dropped = other.transform.position.y;
        yield return Seconds(1.5f);
        Check(!inv.bag.Contains(other) && (other.transform.position.y < dropped - 0.5f || other.transform.position.y < game.World.seabedY + 1.5f), "dropped junk sinks");
        yield return SwimTo(other);
        yield return PickUp(other);
        Check(inv.bag.Contains(other), "dropped in the water and picked up again");
        yield return Seconds(8);
        Check(cargoHint || messages.Contains("Take it to the ferry cargo area and press [G]."), "junk hint shown: " + string.Join(" / ", messages));

        // The container on the seabed: swim up to it and hold E until the lid opens.
        var box = game.TutorialBox;
        var away = Vector3.ProjectOnPlane(game.World.ferry.position - box.Center, Vector3.up).normalized;
        var boxBounds = new Bounds(box.Center, Vector3.zero);
        foreach (var r in box.GetComponentsInChildren<Renderer>()) boxBounds.Encapsulate(r.bounds);
        yield return SwimUntil(p => Reach(p, boxBounds) <= game.data.interactRange - 0.3f && Flat(p, boxBounds.center) >= 0.3f,
            boxBounds.center - Vector3.up * 0.4f, "the container");
        yield return Aim(box.Center);
        Check(ui.Hud.prompt.Value == UIStrings.OpenLoot.Replace("{item}", box.title), "container prompt (is '" + ui.Hud.prompt.Value + "')");
        Hold(Key.E);
        yield return Seconds(LootBox.OpenSeconds + 0.4f);
        Hold();
        yield return Seconds(1.5f);
        Check(box.Opened && heard.Contains("sfx_loot_buka"), "the container opens after 2 s of holding E");
        yield return Shot("T10_container");
        yield return AtStep(Step.T11, 3);

        // T11: the first enemy. The knife back in hand, out of the safe zone; strike the puffer until it floats.
        yield return Press(Key.Digit1);
        Check(inv.Held && inv.Held.data.id == "weapon_pisau", "the knife is in hand for the first fight");
        Check(radios.Contains(Voss(UIStrings.RadioCreature)), "T11 Voss line");
        yield return LeaveSafeZone();
        var puffer = game.enemy;
        yield return Until(() => puffer.HasAlerted, "the puffer comes and turns alert", 30);
        Check(heard.Contains("sfx_waspada") && heard.Contains("sfx_buntal_kembang"), "T11 sfx_waspada");
        yield return Until(() => messages.Contains("Keep away, distract it, or strike it."), "alert hint", 8);
        yield return Wait(8);
        game.player.LookAt(puffer.Center);
        yield return Shot("T11_puffer");
        yield return PauseResume("T11");
        float hp = game.vitals.hp;
        yield return Until(() => game.vitals.hp < hp, "the puffer attacks", 25);
        Check(game.vitals.hp == hp - 15 && heard.Contains("sfx_terkena"), "15 damage (HP " + game.vitals.hp + ")");
        Check(game.sound.MusicName == "mus_kejar", "chase music");
        game.vitals.hp = 5;
        yield return Seconds(2);
        game.vitals.Hit(50);
        Check(game.vitals.hp == 1, "an enemy cannot take the last point of HP");
        game.vitals.hp = 100;
        yield return Fight(puffer, 1);
        Check(puffer.Stunned && landed == 5, $"the knife stuns the puffer in 5 hits ({landed})");
        Check(heard.Contains("sfx_musuh_pingsan") && heard.Contains("sfx_pukul_kena"), "T11 sfx_musuh_pingsan");
        yield return Seconds(0.8f);
        game.player.LookAt(puffer.Center);
        yield return Wait(2);
        yield return Shot("T11_puffer_stunned");
        var stars = puffer.transform.Find("Dizzy");
        Check(puffer.gameObject.activeSelf && puffer.transform.up.y < -0.8f && stars && stars.gameObject.activeSelf
            && stars.position.y > puffer.Center.y + 0.4f, "the stunned fish floats belly up with stars over it");
        Check(game.tutorial.FightDone && game.tutorial.Current == Step.T12, "T11 fight done, the Tutorial moves on to the trash on the ferry");

        // T12: back up the ladder, the bag goes into the cargo area with G.
        Mark();
        yield return Climb();
        yield return Shot("T12_marker_cargo");
        yield return Beside(PointId.CargoArea);
        Check(ui.Hud.prompt.Value == "Press [G] to drop" || prompts.Contains("Press [G] to drop"), "cargo prompt (is '" + ui.Hud.prompt.Value + "')");
        yield return Press(Key.G);
        Check(inv.CargoJunk == 2 && ui.totalTrash == 2 && inv.bag.Count == 0 && heard.Contains("sfx_simpan"), "G empties the bag into the cargo");
        yield return AtStep(Step.T13, 3);

        // T13: Head Back from the chart table; the Day Summary, then Continue into day two.
        Mark();
        yield return Use(PointId.ChartTable, UIStrings.ChartTable);
        yield return Press(Key.E);
        yield return Button(UIStrings.HeadBack);
        yield return AnswerHeadBack();
        yield return Until(() => ui.Current == UIScreenId.DaySummary, "the ferry sails home, then the day summary", 40);     // the return shot plays first
        Check(ui.Current == UIScreenId.DaySummary && heard.Contains("sfx_tombol_pulang"), $"Head Back: the day summary (screen {ui.Current}, diving {game.Diving}, travelling {game.Travelling}, heard {heard.Contains("sfx_tombol_pulang")}, world {game.World?.name})");
        yield return Shot("T13_summary");
        yield return Button("Continue");
        yield return AtStep(Step.T14, 5);
        Check(ui.day == 2, "day two starts (day " + ui.day + ")");

        // T14: sell the trash at the Sell terminal.
        Mark();
        yield return Use(PointId.TerminalSell, "[E] Sell");
        int before = ui.money;
        yield return Press(Key.E);
        ui.Do(UIAction.SellAll);
        yield return Wait(2);
        Check(ui.money > before && ui.sold > 0 && ui.View<SellView>().factBox.activeSelf, "the trash is sold (money " + before + " to " + ui.money + ")");
        yield return Shot("T14_sell");
        yield return Press(Key.Escape);
        yield return AtStep(Step.T15, 3);
        Check(game.Goal.Text == UIStrings.GoalPickMap, "goal line with the numbers (is '" + game.Goal.Text + "')");

        // T15: day two. The radio asks for a site; the Map terminal, then the ferry.
        Check(radios.Contains(Voss(UIStrings.RadioSell)), "T15 Voss line about the quota");
        yield return Until(() => radios.Contains(Voss(UIStrings.RadioDayTwo)), "day two line", 12);
        yield return Use(PointId.TerminalMap, "[E] Map & Progress");
        yield return Press(Key.E);
        var cards = ui.View<MapView>().cards;
        yield return Seconds(0.5f);
        Check(cards[0].Highlighted && !cards[1].Highlighted, "day two: Plastic Cove is highlighted while choosing");
        yield return Shot("T15_map_highlight");
        yield return Button("Go");
        Check(game.tutorial.MapChosen && !cards[0].Highlighted, "day two: Plastic Cove chosen, highlight off");
        var board = Point(PointId.BoardFerry);
        yield return Walk(board.position);
        game.player.yaw = board.eulerAngles.y;
        yield return Seconds(1);
        yield return Press(Key.E);
        yield return AtStep(Step.T16, 25);

        // T16: the signal. Take the helm and steer the ferry to the Fragment's bearing.
        yield return Wait(3);
        Check(ui.Hud.message.Value == UIStrings.UnknownSignal, "T16 text (is '" + ui.Hud.message.Value + "')");
        Check(radios.Contains(Voss(UIStrings.RadioHelm)) && game.tutorial.Fragment != null, "T16 Voss line and the Fragment is out there");
        yield return Use(PointId.Helm, UIStrings.TakeHelm);
        yield return Press(Key.E);
        Check(game.Steering, "at the helm");
        var ship = game.World.ferry;
        Mark();     // arriving lets go of the wheel by itself: T17 starts inside the loop below
        float steerLimit = Time.time + 60, shotAt = Time.time + 4;
        bool shotDone = false;
        while (Time.time < steerLimit)
        {
            var to = game.tutorial.SteerTarget - ship.position;
            to.y = 0;
            if (game.tutorial.Current != Step.T16) break;
            float turn = Vector3.SignedAngle(ship.forward, to, Vector3.up);
            Hold(Key.W, turn > 8 ? Key.D : turn < -8 ? Key.A : Key.W);
            if (!shotDone && Time.time > shotAt) { shotDone = true; yield return Shot("T16_steering"); }
            else yield return null;
        }
        Hold();
        var left = game.tutorial.SteerTarget - ship.position;
        Check(Flat(ship.position, game.tutorial.SteerTarget) < 8.5f, $"the ferry is brought close to the signal ({left.magnitude:0.0} m short)");
        yield return AtStep(Step.T17, 4);
        Check(!game.Steering && game.Goal.Text == UIStrings.GoalFragment, "leaving the helm: goal line to find the signal (is '" + game.Goal.Text + "')");

        // T17: the radar (M) shows the signal; the arm raises, then lowers.
        Hold(Key.M);
        yield return Wait(2);
        Check(ui.Hud.RadarOpen && heard.Contains("sfx_radar_buka"), "M raises the radar");
        Check(game.hands.Clip == "lihat_radar", "arm raise clip (" + game.hands.Clip + ")");
        Hold();
        yield return Wait(3);
        Check(radios.Contains(Voss(UIStrings.RadioChart)), "T17 Voss line");
        Check(heard.Contains("sfx_radar_ping") && heard.Contains("sfx_heart"), "T17 sfx_radar_ping and sfx_heart");
        yield return Seconds(1.2f);
        Check(game.hands.Clip == "radar_tahan" && ui.Hud.radar.fragment.gameObject.activeSelf, "arm holds the radar, signal shown");
        yield return Shot("T17_radar");
        yield return PauseResume("T17");
        yield return Press(Key.M);
        yield return Seconds(1);
        Check(!ui.Hud.RadarOpen && game.hands.Clip == "idle", "M lowers the arm (" + game.hands.Clip + ")");

        // Out of oxygen while diving: back to the ferry, alive.
        yield return DiveIn();
        Mark();
        game.vitals.oxygen = 0.28f;
        yield return Seconds(0.5f);
        Check(messages.Contains("Return to the ferry to refill.") && game.sound.Looping("sfx_napas_cepat"), "low oxygen hint and fast breathing");
        game.vitals.oxygen = 0.12f;
        yield return Seconds(0.7f);
        Check(game.sound.Looping("sfx_oksigen_tipis"), "critical oxygen sound");
        yield return Shot("T17_low_oxygen");
        game.vitals.oxygen = 0.001f;
        yield return Until(() => messages.Contains("Out of oxygen! Reach the ferry!"), "no oxygen message", 3);
        yield return Seconds(6);
        Check(heard.Contains("sfx_oksigen_habis") && game.fade.alpha > 0.4f && game.player.Swimming, "the screen darkens");
        yield return Shot("T17_no_oxygen");
        yield return Until(() => !game.player.Swimming, "returned to the ferry", 8);
        yield return Wait(3);
        Check(ui.Hud.message.Value == "You blacked out" && game.vitals.hp >= 1, "returned alive with a message");
        yield return Beside(PointId.RefillRack);
        yield return Press(Key.E);
        Check(game.vitals.oxygen == 1, "refilled");

        // Spare tank swap. The day's end put the gear back on the rack, so the tank is taken again.
        yield return TakeAllFromRack();
        int tankSlot = Array.FindIndex(inv.slots, s => s && s.data.id == "util_tabung");
        Check(tankSlot >= 0, "the spare tank is back in a slot after the rack");
        yield return Press(tankSlot == 2 ? Key.Digit3 : tankSlot == 1 ? Key.Digit2 : Key.Digit1);
        game.vitals.oxygen = 0.4f;
        yield return Beside(PointId.FerrySpawn);
        yield return Click();
        yield return Seconds(2.3f);
        Check(game.vitals.oxygen == 1 && tankSlot >= 0 && inv.slots[tankSlot] && Mathf.Abs(inv.slots[tankSlot].charge - 0.4f) < 0.01f, $"spare tank swapped after 2 s (oxygen {game.vitals.oxygen:0.00}, held {inv.Held?.data.id})");

        // To the Fragment.
        yield return DiveIn();
        var fragment = game.tutorial.Fragment;
        var to2 = fragment.Bounds.center - game.player.EyePosition;
        var far = fragment.Bounds.center - new Vector3(to2.x, 0, to2.z).normalized * 12 + Vector3.up * 2.5f;
        yield return Swim(far, 1);
        yield return Aim(fragment.Bounds.center);
        yield return Wait(5);
        Check(game.sound.Looping("sfx_heart"), "sfx_heart near the Fragment");
        yield return Shot("T18_glow");
        yield return SwimTo(fragment);
        yield return Shot("T18_fragment");
        Mark();
        yield return PickUp(fragment);
        yield return AtStep(Step.T18, 3);
        Check(Radio("<color=#E0A82E>Diver:</color> \"It's glowing... and it's beating.\""), "T18 Diver line: " + ui.Radio.text.text);
        Check(heard.Contains("sfx_ambil") && heard.Contains("sfx_heart"), "T18 sfx_ambil and sfx_heart");
        yield return Wait(10);
        game.player.pitch = 5;
        yield return Shot("T18_holding_fragment");
        yield return PauseResume("T18");
        yield return Press(Key.G);          // dropping it changes nothing
        Check(!inv.twoHanded, "Fragment dropped");
        Mark();
        yield return AtStep(Step.T19, 6);
        Check(Radio(Voss("Diver, get out of there!")), "T19 Voss line");
        Check(game.sound.MusicName == "mus_kejar" && game.sound.Looping("sfx_ikan_kroyok") && game.tutorial.Dying, "T19 mus_kejar, sfx_ikan_kroyok and no control");
        Check(game.tutorial.Cinematic && game.Filming && game.swarm.Count >= 15, $"T19 is third person with a thick swarm ({game.swarm.Count} fish)");
        var deathStart = game.player.transform.position;
        float dying = Time.time;
        Hold(Key.W, Key.D);                 // trying to walk back to the ferry
        yield return Seconds(0.3f);
        yield return Shot("T19_dying");
        yield return AtStep(Step.T20, 12);
        Check(game.tutorial.Cinematic, "T20: the death is filmed from outside, third person");
        yield return Shot("T20_shark_approach");
        yield return Until(() => game.vitals.hp == 0, "the shark bites", 6);     // the bite lands 2 s into T20
        Hold();
        float moved = Vector3.Distance(game.player.transform.position, deathStart);
        Check(moved < 1, $"the diver cannot walk more than 1 m during the death ({moved:F2} m)");
        Check(game.vitals.hp == 0 && heard.Contains("sfx_mati"), "T20 sfx_mati");
        yield return Shot("T20_dying");
        yield return Signal();
        yield return Story("");
        yield return Rowan("after the Tutorial");
        yield return Shot("C7_rowan");

        // Rowan can walk and open terminals; nothing is sold or bought, no radar.
        yield return Press(Key.M);
        Check(!ui.Hud.RadarOpen, "no radar on the island");
        yield return Walk(Point(PointId.TerminalShop).position);
        yield return Press(Key.E);
        Check(ui.Current == UIScreenId.Shop && ui.money == 100, "Rowan has 100 Credits");
        var flare = ui.View<ShopView>().entries.First(e => e.name == "Flare");
        flare.card.button.onClick.Invoke();
        yield return Wait(2);
        Check(ui.money == 80 && game.rack.Count == 1, "Rowan buys a Flare for 20 Credits");
        yield return Press(Key.Escape);
        yield return Press(Key.Escape);
        Check(ui.Current == UIScreenId.Pause && Find("Skip Tutorial") == null, "no Skip Tutorial for Rowan");
        yield return Button("Quit to Menu");
        Check(ui.Current == UIScreenId.MainMenu, "quitting on the island needs no confirm: no day is lost (GDD 15.2)");
        yield return Wait(2);
        yield return Menu("from Rowan");
    }

    static IEnumerator Signal()
    {
        var view = ui.View<SignalLostView>();
        yield return Until(() => ui.Current == UIScreenId.SignalLost, "SignalLost screen", 8);
        yield return Press(Key.Space);
        Check(ui.Current == UIScreenId.SignalLost, "a Space still pressed from swimming does not skip the screen at once");
        yield return Wait(3);
        Check(!game.World && game.sound.MusicName == null, "the dive is gone and silent");
        string[] lines = { "Voss: \"Do you copy? Diver?\"", "Signal lost.", "Meridian Station needs a new diver." };
        yield return Until(() => view.lines[1].activeSelf, "second line", 8);
        yield return Wait(2);
        Check(heard.Contains("sfx_radio_putus"), "T13 sfx_radio_putus");
        yield return Until(() => view.lines[2].activeSelf, "third line", 8);
        yield return Wait(2);
        Check(view.lines.Select(l => l.GetComponent<TMPro.TMP_Text>().text).SequenceEqual(lines), "T13 and T14 texts");
        Check(game.tutorial.Current == Step.T21, "step T14");
        yield return Shot("T14_signal_lost");
    }

    static readonly string[] Pages =
    {
        "For decades the world buried itself in its own waste. Then came the Collapse.",
        "Rivers carried plastic, oil and chemicals into the sea. The water turned toxic, and the creatures in it changed.",
        "The Earth is only beginning to recover. Dr. Elara Voss, a leading scientist, believes the waters can still be saved.",
        "The answer is Project Tidewater: crews that dive from stations like Meridian and clean the sea piece by piece.",
        "You are Rowan Hale, arrested for a crime. Your way out: replace a Meridian Station diver who never came back, and earn a new life.",
        "Meet the quota every 3 days. Project Tidewater shuts down any station that misses it. With explosives."
    };

    static IEnumerator Story(string shot)
    {
        yield return Until(() => ui.Current == UIScreenId.Intro, "the opening story starts", 10);
        yield return Wait(3);
        Check(game.CurrentMode == Mode.Story && !game.World && game.sound.MusicName == "mus_menu" && Time.timeScale == 1, "story with mus_menu");
        for (int i = 0; i < Pages.Length; i++)
        {
            Check(ui.View<IntroView>().body.text == Pages[i], "C" + (i + 1) + " text");
            if (shot != null) yield return Shot("C" + (i + 1) + shot);
            yield return Button("Continue");
        }
    }

    static IEnumerator Rowan(string when)
    {
        yield return Wait(5);
        Check(game.CurrentMode == Mode.Rowan && ui.Current == UIScreenId.Hud && game.World && !game.Diving, "Rowan on the island " + when);
        Check(Radio(Voss("Welcome to Meridian Station, Hale. Meet the quota, and we will talk about your sentence.")), "C7 radio line " + when);
        Check(game.sound.AmbienceName == "amb_pulau" && heard.Contains("sfx_radio_masuk") && game.sound.Looping("sfx_radio_bicara"),
            "C7 amb_pulau, sfx_radio_masuk, sfx_radio_bicara " + when);
        Check(game.sound.MusicName == null && !game.swarm.Active && ui.money == 100, "no leftovers from the Tutorial " + when);
        yield return Seconds(2);
    }

    static IEnumerator Menu(string when)
    {
        yield return Wait(5);
        Check(ui.Current == UIScreenId.MainMenu && game.CurrentMode == Mode.Menu, "main menu " + when);
        Check(!game.World && UnityEngine.Object.FindObjectsByType<WorldRoot>(FindObjectsInactive.Include).Length == 0, "world removed " + when);
        Check(Time.timeScale == 1 && !AudioListener.pause && Cursor.lockState == CursorLockMode.None, "time, sound and cursor free " + when);
        Check(game.sound.MusicName == "mus_menu" && game.sound.AmbienceName == null && !game.sound.Looping("sfx_ikan_kroyok")
            && !game.sound.Looping("sfx_feri_mesin") && !game.sound.Looping("sfx_napas") && !game.sound.Looping("sfx_heart"), "only menu music " + when);
    }

    static IEnumerator Fresh()
    {
        Mark();
        yield return Button("Tutorial");
        yield return Wait(3);
        var shop = ui.View<ShopView>();
        Check(game.tutorial.Current == Step.T1 && ui.money == 500 && shop.entries.All(e => !e.owned) && game.rack.Count == 0
            && game.inventory.slots.All(s => !s) && !game.inventory.twoHanded && game.inventory.CargoJunk == 0 && ui.totalTrash == 0
            && game.vitals.hp == 100 && game.vitals.oxygen == 1 && !game.tutorial.MapChosen && !ui.Hud.RadarOpen
            && Radio("Meridian Station. Before Rowan Hale."), "a restarted Tutorial is fresh");
        Check(UnityEngine.Object.FindObjectsByType<WorldRoot>(FindObjectsInactive.Include).Length == 1, "exactly one world");
    }

    // To the ferry shot with the player placed at each terminal.
    static IEnumerator ToTravel(params string[] purchases)
    {
        yield return AtStep(Step.T2, 8);     // the Shop is locked until T2
        game.player.Place(Point(PointId.TerminalShop).position, Point(PointId.TerminalShop).eulerAngles.y);
        yield return Wait(3);
        yield return Press(Key.E);
        foreach (var item in purchases.Union(new[] { "Dive Knife", "Basic Diving Gear", "Swift Fins" })) yield return Buy(item);
        yield return Press(Key.Escape);
        yield return AtStep(Step.T3, 8);
        game.player.Place(Point(PointId.TerminalUpgrade).position, Point(PointId.TerminalUpgrade).eulerAngles.y);
        yield return Wait(3);
        yield return Press(Key.E);
        var upgrades = ui.View<UpgradeView>().entries;
        ui.Do(UIAction.BuyUpgrade, Array.IndexOf(upgrades, upgrades.First(e => e.name == "Oxygen Compressor")));
        yield return Press(Key.Escape);
        yield return AtStep(Step.T4, 8);
        game.player.Place(Point(PointId.TerminalMap).position, Point(PointId.TerminalMap).eulerAngles.y);
        yield return Wait(3);
        yield return Press(Key.E);
        yield return Button("Go");
        game.player.Place(Point(PointId.BoardFerry).position, Point(PointId.BoardFerry).eulerAngles.y);
        yield return Wait(3);
        yield return Press(Key.E);
        yield return AtStep(Step.T5, 3);
    }

    static IEnumerator Pause(string button)
    {
        yield return Press(Key.Escape);
        Check(ui.Current == UIScreenId.Pause, "paused");
        yield return Button(button);
        // Rowan's run asks before it is thrown away (GDD 15.2).
        if (button == "Quit to Menu" && ui.Current == UIScreenId.Confirm)
        {
            ui.Do(UIAction.ConfirmYes);
            yield return Wait(2);
        }
    }

    static IEnumerator Restarts()
    {
        Note("quit and restart at every stage, Skip Tutorial, Play");
        yield return Fresh();
        yield return Pause("Quit to Menu");
        yield return Menu("during T1");

        yield return Fresh();
        Mark();
        yield return Pause("Skip Tutorial");
        yield return Wait(3);
        Check(ui.Current == UIScreenId.Intro && !game.World, "Skip Tutorial during T1 goes to the story");
        yield return Seconds(0.2f);
        float real = Time.realtimeSinceStartup;
        while (Time.realtimeSinceStartup < real + 1.2f) yield return null;
        Mark();
        yield return Press(Key.Space);
        yield return Rowan("after Skip and Space");
        yield return Pause("Quit to Menu");
        yield return Menu("after skipping");

        // Quit and skip during the ferry shot.
        yield return Fresh();
        yield return ToTravel("Basic Diving Gear", "Swift Fins");
        Check(game.vitals.maxHp == 125 && game.fins, "Basic gear gives 125 HP, fins bought");
        yield return Seconds(1);
        yield return Pause("Quit to Menu");
        yield return Menu("during the ferry shot");
        yield return Fresh();
        yield return ToTravel("Flare");
        yield return Pause("Skip Tutorial");
        yield return Wait(3);
        Check(ui.Current == UIScreenId.Intro && !game.World && !game.sound.Looping("sfx_feri_mesin"), "Skip during the ferry shot");
        real = Time.realtimeSinceStartup;
        Mark();
        yield return Story(null);
        yield return Rowan("after skipping during travel");
        yield return Pause("Quit to Menu");
        yield return Menu("again");

        // Day one dive: junk in hand and the radar up, then Quit to Menu.
        yield return Fresh();
        yield return ToTravel("Flare");
        yield return AtStep(Step.T6, 12);
        yield return DiveIn();
        var junk = Nearest(i => i.data.junk && i.data.id != "junk_pipa_besi");
        yield return SwimTo(junk);
        yield return Press(Key.E);
        Check(game.inventory.CarriesJunk, "carrying before quitting");
        yield return Press(Key.M);
        yield return Pause("Quit to Menu");
        yield return Menu("mid-dive with junk in hand and radar up");
        Check(game.view.transform.GetComponentsInChildren<WorldItem>(true).Length == 0, "no carried item left on the camera");

        // The dive point has no keycap: walking out through the rail gap is the dive (no E), the puffer is left alone.
        yield return Fresh();
        yield return ToTravel("Flare");
        yield return AtStep(Step.T6, 12);
        var way = Point(PointId.DivePoint);
        game.player.Place(way.position - way.forward * 1.5f + Vector3.up * 0.05f, way.eulerAngles.y);     // walking closer would dive
        yield return Wait(4);
        Check(ui.Hud.prompt.Value == "", "dive point shows no keycap (is '" + ui.Hud.prompt.Value + "')");
        game.player.yaw += 180;
        yield return Wait(3);
        Check(ui.Hud.prompt.Value == "", "no keycap with the back turned to the dive point (is '" + ui.Hud.prompt.Value + "')");
        yield return DiveIn();
        yield return Seconds(1);
        Check(game.player.Swimming && !game.enemy.Stunned, "walking out through the rail gap dives, the puffer left alone");
        yield return Pause("Quit to Menu");
        yield return Menu("after the dive point");

        // The Iron Pipe, at the Tutorial's pipe spawn, stuns the puffer in 4 hits (GDD 7.3), where the knife takes 5.
        yield return Fresh();
        yield return ToTravel("Flare");
        yield return AtStep(Step.T6, 12);
        yield return ToGearAndChart();
        yield return DiveIn();
        yield return AtStep(Step.T9, 6);
        yield return ToFirstFight();
        yield return LeaveSafeZone();
        var pipe = Nearest(i => i.data.id == "junk_pipa_besi");
        yield return SwimTo(pipe);
        yield return PickUp(pipe);
        Mark();
        yield return Fight(game.enemy, 1.5f);
        Check(game.enemy.Stunned && landed == 4 && heard.Contains("sfx_pipa"), $"the Iron Pipe stuns the puffer in 4 hits ({landed})");
        yield return Climb();
        yield return Beside(PointId.FerrySpawn);
        yield return Aim(game.player.EyePosition + new Vector3(0, -1, -6));
        yield return Seconds(1);
        yield return Shot("T11_pipe_in_hand");
        yield return Beside(PointId.CargoArea);
        yield return Press(Key.G);
        yield return AtStep(Step.T13, 3);
        yield return Pause("Quit to Menu");
        yield return Menu("after the Iron Pipe fight");

        // Skip in the middle of the first fight (T11). The gear and the chart are walked, the bag and the
        // container are placed (the full walk-through is in FullTutorial).
        yield return Fresh();
        yield return ToTravel("Flare");
        yield return AtStep(Step.T6, 12);
        yield return ToGearAndChart();
        yield return DiveIn();
        yield return AtStep(Step.T9, 6);
        yield return ToFirstFight();
        yield return LeaveSafeZone();
        yield return Until(() => game.enemy.HasAlerted, "the puffer is on the diver", 30);
        Mark();
        yield return Pause("Skip Tutorial");
        yield return Wait(3);
        Check(ui.Current == UIScreenId.Intro && !game.World && !game.swarm.Active && Time.timeScale == 1, "Skip during the first fight");
        yield return Story(null);
        yield return Rowan("after skipping during the fight");
        yield return Pause("Quit to Menu");
        yield return Menu("after skipping during the fight");

        // Skip while the swarm is on, with the Fragment in hand. Day one and day two are placed, not walked.
        yield return Fresh();
        yield return ToLateFragment();
        yield return Pause("Skip Tutorial");
        yield return Wait(3);
        Check(ui.Current == UIScreenId.Intro && !game.World && !game.swarm.Active && Time.timeScale == 1
            && !game.sound.Looping("sfx_ikan_kroyok"), "Skip during the swarm");
        Mark();
        yield return Story(null);
        yield return Rowan("after skipping during the swarm");
        yield return Pause("Quit to Menu");
        yield return Menu("after that");

        // Quit while dying, with the Fragment in hand.
        yield return Fresh();
        yield return ToLateFragment();
        game.vitals.hp = 10;
        yield return AtStep(Step.T20, 12);
        yield return Seconds(0.5f);
        yield return Pause("Quit to Menu");
        yield return Menu("while dying");

        // Skip Tutorial while dying, with the Fragment in hand.
        yield return Fresh();
        yield return ToLateFragment();
        game.vitals.hp = 10;
        yield return AtStep(Step.T20, 12);
        Mark();
        yield return Pause("Skip Tutorial");
        yield return Wait(3);
        Check(ui.Current == UIScreenId.Intro && !game.World && !game.swarm.Active && Time.timeScale == 1, "Skip while dying");
        yield return Story(null);
        yield return Rowan("after skipping while dying");
        yield return Pause("Quit to Menu");
        yield return Menu("after skipping while dying");

        // Play goes straight to the story.
        Mark();
        yield return Button("Play");
        yield return Story(null);
        yield return Rowan("from Play");
        yield return Pause("Quit to Menu");
        yield return Menu("from Play");
        yield return Fresh();
        yield return Pause("Quit to Menu");
        yield return Menu("at the end");
    }

    // E at the rack opens the ship storage; a click on a slot is Ship.TakeOut, so the test calls that.
    static IEnumerator TakeAllFromRack()
    {
        yield return Beside(PointId.GearRack);
        yield return Press(Key.E);
        Check(ui.Current == UIScreenId.Storage, "E at the rack opens the ship storage");
        while (game.rack.Count > 0) { game.Ship.TakeOut(0); yield return null; }
        yield return Press(Key.Escape);
    }

    // Restarts only: the gear from the rack and the chart table, walked as in FullTutorial.
    static IEnumerator ToGearAndChart()
    {
        yield return TakeAllFromRack();
        yield return AtStep(Step.T7, 3);
        yield return Use(PointId.ChartTable, UIStrings.ChartTable);
        yield return Press(Key.E);
        yield return Press(Key.Escape);
        yield return AtStep(Step.T8, 3);
    }

    // Restarts only: two pieces of junk in the bag and the container opened, placed so the first fight starts.
    static IEnumerator ToFirstFight()
    {
        for (int n = 0; n < 2; n++)
        {
            var piece = Nearest(i => i.data.junk && !i.data.twoHanded && i.data.id != "junk_pipa_besi" && !game.inventory.bag.Contains(i));
            game.inventory.PickUp(piece);
        }
        yield return AtStep(Step.T10, 3);
        game.TutorialBox.Work(10);
        game.OpenContainer(game.TutorialBox);
        yield return AtStep(Step.T11, 3);
    }

    // Restarts only: the walk from the flare to the Fragment, which is taken late (T17) and held through T19.
    // Caller starts with Fresh(). Pause Resume is checked while the Fragment is in hand (T18), as in the old run.
    static IEnumerator ToLateFragment()
    {
        yield return ToTravel("Flare");
        yield return AtStep(Step.T6, 12);
        yield return ToGearAndChart();
        yield return DiveIn();
        yield return AtStep(Step.T9, 6);
        yield return ToFirstFight();
        yield return Climb();
        yield return AtStep(Step.T12, 3);
        yield return Beside(PointId.CargoArea);
        yield return Press(Key.G);
        yield return AtStep(Step.T13, 3);
        ui.Do(UIAction.HeadBack);
        yield return AnswerHeadBack();
        ui.Do(UIAction.SummaryContinue);
        yield return AtStep(Step.T14, 5);
        ui.Do(UIAction.SellAll);
        yield return AtStep(Step.T15, 3);
        ui.Do(UIAction.SelectMap, 0);
        game.SetSail();
        yield return AtStep(Step.T16, 25);
        game.World.ferry.position = game.tutorial.SteerTarget;
        Physics.SyncTransforms();
        yield return AtStep(Step.T17, 5);
        game.inventory.PickUp(game.tutorial.Fragment);
        yield return AtStep(Step.T18, 3);
        yield return Pause("Resume");
        yield return AtStep(Step.T19, 15);
    }
}
