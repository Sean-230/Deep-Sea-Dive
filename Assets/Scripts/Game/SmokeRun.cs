#if DSD_SMOKE
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DeepSeaDive.UI;
using UnityEngine;

namespace DeepSeaDive.Game
{
    // Smoke run of a player build, only compiled with DSD_SMOKE (MacBuild -smokeBuild) and only started by
    // "-smoke <folder>". It moves the player itself: it looks at loading, drawing, sound and frame time, not at controls.
    public class SmokeRun : MonoBehaviour
    {
        string folder;
        GameDirector game;
        UIManager ui;
        readonly List<string> report = new List<string>(), errors = new List<string>();
        int failed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-smoke");
            if (i < 0 || i + 1 >= args.Length) return;
            var run = new GameObject("SmokeRun").AddComponent<SmokeRun>();
            run.folder = args[i + 1];
            DontDestroyOnLoad(run.gameObject);
        }

        void Check(bool ok, string what)
        {
            if (!ok) failed++;
            report.Add((ok ? "ok    " : "FAIL  ") + what);
            Debug.Log("SMOKE " + report[report.Count - 1]);
            File.WriteAllLines(Path.Combine(folder, "smoke.txt"), report);
        }

        void Note(string what)
        {
            report.Add("info  " + what);
            Debug.Log("SMOKE " + what);
        }

        IEnumerator Start()
        {
            Directory.CreateDirectory(folder);
            Application.logMessageReceived += (message, stack, type) =>
            {
                if (type != LogType.Log && type != LogType.Warning) errors.Add(message);
            };
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            game = FindAnyObjectByType<GameDirector>();
            ui = game.ui;
            yield return Wait(2);
            Note($"{SystemInfo.graphicsDeviceName}, {Screen.width}x{Screen.height}, quality {QualitySettings.names[QualitySettings.GetQualityLevel()]}");
            Check(game.sound.clips.Length > 60 && game.sound.clips.All(c => c), $"{game.sound.clips.Length} audio clips in the build");
            Check(game.sound.MusicSource.isPlaying && game.sound.MusicName == "mus_menu", "menu music plays");
            Check(game.data && game.data.items.All(i => i && i.icon) && game.data.baseIsland && game.data.diveSite, "ScriptableObjects and prefabs loaded");
            yield return Shot("01_menu");

            ui.Do(UIAction.Tutorial);
            yield return Wait(0.3f);
            yield return Shot("02_black");
            yield return Wait(4);
            Check(RenderSettings.fog && game.World, "island loaded with fog");
            Shaders("island");
            yield return Shot("03_island");
            yield return Turn("island (spawn, turning)", 6);

            var shop = ui.View<ShopView>();
            yield return Stand(PointId.TerminalShop);
            yield return Shot("04_shop_terminal");
            ui.Open(UIScreenId.Shop);
            yield return Wait(0.5f);
            foreach (var name in new[] { "Dive Knife", "Spare Tank" }) ui.Do(UIAction.Buy, Array.FindIndex(shop.entries, e => e.name == name));
            yield return Shot("05_shop");
            ui.PressEscape();
            yield return Until(TutorialSystem.Step.T3);
            ui.Open(UIScreenId.Upgrades);
            yield return Wait(0.5f);
            ui.PressEscape();
            yield return Until(TutorialSystem.Step.T4);
            yield return Stand(PointId.TerminalMap);
            ui.Open(UIScreenId.Map);
            yield return Wait(0.5f);
            ui.Do(UIAction.SelectMap, 0);
            game.player.Place(game.Point(PointId.BoardFerry).position, game.player.yaw);
            game.SetSail();
            yield return Until(TutorialSystem.Step.T5);
            yield return Wait(2.5f);
            yield return Shot("06_sailing");
            yield return Until(TutorialSystem.Step.T6);
            yield return Wait(2);
            Check(game.sound.AmbienceName == "amb_laut", "sea ambience");
            yield return Shot("07_deck");
            game.player.pitch = 8;
            yield return Turn("open sea (deck, turning)", 5);
            game.player.yaw = 180;
            yield return Wait(0.3f);
            yield return Shot("08_deck_aft");

            game.player.Jump(game.Point(PointId.DivePoint), game.SafeCenter);
            yield return Wait(2);
            game.player.Place(new Vector3(8, -8, -6), 45);
            game.player.pitch = 8;
            yield return Wait(1);
            Check(game.player.Swimming && RenderSettings.fogColor == game.World.water.fogColor, "under water with water fog");
            Shaders("dive site");
            yield return Shot("09_underwater");
            yield return Turn("under water (turning)", 8);
            game.player.pitch = -50;
            yield return Wait(0.3f);
            yield return Shot("10_surface_from_below");

            if (game.enemy)
            {
                game.player.Place(game.enemy.Center + new Vector3(2.5f, -1, -1), 0);
                game.player.LookAt(game.enemy.Center);
                yield return Wait(0.5f);
                yield return Shot("11_puffer");
                game.enemy.Damage(999, 0, Vector3.zero);
            }
            yield return Until(TutorialSystem.Step.T11);
            yield return Wait(0.5f);
            var junk = game.World.GetComponentsInChildren<WorldItem>().First(i => i.data.junk && !i.data.twoHanded);
            game.inventory.PickUp(junk);
            var cargo = game.Point(PointId.CargoArea);
            game.player.Place(cargo.position + Vector3.up * 0.05f, cargo.eulerAngles.y);
            yield return Wait(0.5f);
            game.inventory.Drop();
            yield return Until(TutorialSystem.Step.T16);
            yield return Wait(1);
            ui.PressRadar();
            yield return Wait(1.5f);
            yield return Shot("12_radar");
            ui.PressRadar();

            var fragment = game.tutorial.Fragment;
            var c = fragment.Bounds.center;
            var back = new Vector3(-c.x, 0, -c.z).normalized;
            game.player.Place(c + back * 12 + Vector3.up * 1, 0);
            game.player.LookAt(c);
            yield return Wait(0.7f);
            yield return Shot("13_fragment_far");
            game.player.Place(c + back * 1.2f + Vector3.down * 0.4f, 0);
            game.player.LookAt(c);
            yield return Wait(0.7f);
            yield return Shot("14_fragment_near");
            game.inventory.PickUp(fragment);
            game.player.pitch = 0;
            yield return Wait(1.5f);
            yield return Shot("15_fragment_held");
            yield return Until(TutorialSystem.Step.T19);
            yield return Wait(6);
            Check(game.sound.MusicName == "mus_kejar" && game.sound.Looping("sfx_ikan_kroyok"), "swarm sound");
            yield return Shot("16_swarm");
            yield return Turn("swarm (turning)", 4);
            yield return Until(TutorialSystem.Step.T20);
            yield return Wait(0.8f);
            yield return Shot("17_dying");
            float limit = Time.realtimeSinceStartup + 20;
            while (ui.Current != UIScreenId.SignalLost && Time.realtimeSinceStartup < limit) yield return null;
            yield return Wait(5);
            yield return Shot("18_signal_lost");
            ui.PressSpace();
            yield return Wait(1);
            Check(ui.Current == UIScreenId.Intro, "story starts");
            for (int i = 0; i < 6; i++)
            {
                yield return Shot("19_story_" + (i + 1));
                ui.Do(UIAction.IntroNext);
                yield return Wait(0.4f);
            }
            yield return Wait(3);
            Check(game.CurrentMode == GameDirector.Mode.Rowan && game.World, "Rowan on the island");
            yield return Shot("20_rowan");
            ui.Do(UIAction.QuitToMenu);
            yield return Wait(1.5f);
            Check(ui.Current == UIScreenId.MainMenu && !game.World, "back on the menu");
            ui.Do(UIAction.Tutorial);       // a second world in the same session
            yield return Wait(3);
            Check(game.World && game.tutorial.Current >= TutorialSystem.Step.T1, "Tutorial starts again");

            Check(errors.Count == 0, "no errors or exceptions" + (errors.Count > 0 ? ": " + string.Join(" | ", errors.Distinct().Take(8)) : ""));
            report.Add(failed == 0 ? "RESULT: PASS" : "RESULT: " + failed + " FAILED");
            File.WriteAllLines(Path.Combine(folder, "smoke.txt"), report);
            Application.Quit(failed == 0 ? 0 : 1);
        }

        void Shaders(string where)
        {
            var bad = game.World.GetComponentsInChildren<Renderer>().SelectMany(r => r.sharedMaterials)
                .Where(m => !m || !m.shader || !m.shader.isSupported || m.shader.name.Contains("InternalError")).Count();
            Check(bad == 0, $"{where}: every material has a working shader ({bad} bad)");
        }

        IEnumerator Stand(PointId id)
        {
            var p = game.Point(id);
            game.player.Place(p.position + Vector3.up * 0.05f, p.eulerAngles.y);
            game.player.pitch = 20;
            yield return Wait(0.7f);
        }

        static IEnumerator Wait(float seconds)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < until) yield return null;
        }

        IEnumerator Until(TutorialSystem.Step step)
        {
            float limit = Time.realtimeSinceStartup + 20;
            while (game.tutorial.Current != step && Time.realtimeSinceStartup < limit) yield return null;
            Check(game.tutorial.Current == step, "step " + step + " (is " + game.tutorial.Current + ")");
        }

        // One slow turn on the spot, timing every frame.
        IEnumerator Turn(string label, float seconds)
        {
            var times = new List<float>();
            float until = Time.realtimeSinceStartup + seconds;
            yield return null;
            while (Time.realtimeSinceStartup < until)
            {
                game.player.yaw += 360 / seconds * Time.unscaledDeltaTime;
                yield return null;
                times.Add(Time.unscaledDeltaTime * 1000);
            }
            times.Sort();
            Note($"frame time {label}: average {times.Average():F2} ms, 99th percentile {times[(int)(times.Count * 0.99f)]:F2} ms, "
                + $"worst {times[times.Count - 1]:F2} ms over {times.Count} frames");
        }

        IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            var image = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), image.EncodeToPNG());
            Destroy(image);
        }
    }
}
#endif
