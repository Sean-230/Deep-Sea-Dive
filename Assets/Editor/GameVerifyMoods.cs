using System.Collections;
using System.Linq;
using DeepSeaDive.Game;
using DeepSeaDive.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Rowan visits all four maps from the Map terminal: mood, sounds, arrival, flashlight and the way home.
// Headless: -executeMethod GameVerify.RunMoods -gameOut <folder>
public static partial class GameVerify
{
    public static void RunMoods()
    {
        SessionState.SetBool(Flag + ".moods", true);
        Run();
    }

    // Looks at a thing under water from a distance.
    static IEnumerator Under(string shot, Vector3 from, Vector3 to)
    {
        game.player.Place(from - Vector3.up * PlayerController.EyeHeight, 0);
        game.vitals.oxygen = 1;
        LookAt(to);
        yield return Wait(8);
        game.player.Place(from - Vector3.up * PlayerController.EyeHeight, 0);
        LookAt(to);
        yield return Wait(3);
        yield return Shot(shot);
    }

    static IEnumerator MoodChecks()
    {
        yield return Setup();
        yield return Button("Tutorial");
        yield return Pause("Skip Tutorial");
        yield return Story(null);
        yield return Rowan("after Skip Tutorial");
        yield return Seconds(7);
        yield return Shot("island");

        var keys4 = new[] { "teluk", "karang", "kapal", "palung" };
        for (int i = 0; i < 4; i++)
        {
            string name = UIStrings.Maps[i], key = keys4[i];
            Note(name);
            // Every map open and a fresh day, so the four visits fit in one cycle.
            foreach (var c in ui.View<MapView>().cards) c.unlocked = true;
            ui.SetDay(1, 1);
            game.player.Place(Point(PointId.TerminalMap).position + Vector3.up * 0.05f, Point(PointId.TerminalMap).eulerAngles.y);
            yield return Wait(4);
            yield return Press(Key.E);
            var card = ui.View<MapView>().cards[i];
            var go = card.GetComponentsInChildren<Button>().FirstOrDefault(b => b.gameObject.activeInHierarchy && b.IsInteractable());
            Check(ui.Current == UIScreenId.Map && go, "map card " + i + " can be chosen");
            if (i == 0) yield return Shot("map_screen");
            Mark();
            go.onClick.Invoke();
            yield return Wait(4);
            Check(game.Visit == i && ui.Current == UIScreenId.Hud && messages.Contains(UIStrings.BoardFor.Replace("{map}", name)), "asked to board: " + string.Join(" / ", messages));
            game.player.Place(Point(PointId.BoardFerry).position + Vector3.up * 0.05f, Point(PointId.BoardFerry).eulerAngles.y);
            yield return Seconds(1.5f);
            Check(!game.Travelling && Prompt == UIStrings.SetSail.Replace("{map}", name), "waits for E at the ferry: " + Prompt);
            yield return Press(Key.E);
            yield return Until(() => game.Travelling, "sailing", 3);
            yield return Until(() => game.Diving, "arrived", data_travel() + 3);
            yield return Seconds(1.8f);
            var mood = game.Mood;
            Check(mood && mood.title == name && game.Card.Title == name, "arrival title " + (mood ? mood.title : "none"));
            Check(Radio(Voss(UIStrings.MapLines[i])), "Voss line: " + ui.Radio.text.text);
            Check(game.sound.MusicName == "mus_" + key && game.sound.AmbienceName == "amb_" + key + "_atas",
                $"song and surface sound: {game.sound.MusicName}, {game.sound.AmbienceName}");
            Check(RenderSettings.skybox == mood.Sky && game.view.clearFlags == CameraClearFlags.Skybox, "its own sky");
            Check(game.Revealing && !game.player.gameObject.activeSelf && game.view.transform.position.y > 3, "the arrival shot runs");
            yield return Shot($"m{i + 1}_arrive");
            yield return Seconds(2.5f);
            yield return Shot($"m{i + 1}_arrive_late");
            yield return Until(() => !game.Revealing, "the diver takes over", GameDirector.RevealSeconds);
            yield return Wait(3);
            Check(game.player.gameObject.activeSelf && (!mood.dark || messages.Contains(UIStrings.TorchHint)), "control back, flashlight hint on dark maps");
            yield return Seconds(1.5f);
            game.player.pitch = -4;
            yield return Wait(3);
            yield return Shot($"m{i + 1}_deck");
            if (mood.storm)
            {
                heard.Clear();
                yield return Until(() => mood.Flash > 0.7f, "lightning", 16);
                yield return Shot($"m{i + 1}_flash");
                yield return Until(() => heard.Contains("sfx_petir"), "thunder", 3);
            }

            var dive = Point(PointId.DivePoint);
            game.player.Place(dive.position + Vector3.up * 0.05f, dive.eulerAngles.y);
            yield return Wait(4);
            yield return DiveIn();
            yield return Seconds(2);
            Check(game.player.Swimming && game.sound.AmbienceName == "amb_" + key + "_bawah" && !RenderSettings.skybox,
                "under water: " + game.sound.AmbienceName);
            game.player.pitch = 18;
            yield return Wait(3);
            yield return Shot($"m{i + 1}_dive");

            var world = game.World;
            Vector3 focus = i == 3 ? mood.pulsing.OrderBy(l => l.transform.position.magnitude).Skip(1).First().transform.position + Vector3.down * 2
                : world.GetComponentsInChildren<Renderer>().Where(r => r.name.StartsWith(i == 0 ? "map_gumpalan" : i == 1 ? "map_karang_lengkung" : "struct_kapal")
                        || r.transform.parent && r.transform.parent.name.StartsWith(i == 0 ? "landmark_gunung" : i == 1 ? "map_karang_lengkung" : "struct_kapal"))
                    .Where(r => r.bounds.center.y < -2).OrderByDescending(r => r.bounds.size.sqrMagnitude).Select(r => r.bounds.center).DefaultIfEmpty(new Vector3(0, world.seabedY + 3, 20)).First();
            var away = new Vector3(-focus.x, 0, -focus.z);
            away = away.sqrMagnitude < 1 ? Vector3.back : away.normalized;
            float far = new[] { 17f, 13f, 12f, 9f }[i];
            yield return Under($"m{i + 1}_view", focus + away * far + Vector3.up * 3, focus);
            var ground = i == 3 ? mood.pulsing[0].transform.position + Vector3.down * 2 : new Vector3(-18, world.seabedY + 1.5f, 16);
            yield return Under($"m{i + 1}_floor", ground + new Vector3(7, 3.5f, -8), ground);
            if (mood.dark)
            {
                yield return Press(Key.F);
                Check(game.TorchOn && game.Torch.enabled && heard.Contains("sfx_senter"), "flashlight on");
                yield return Wait(4);
                yield return Shot($"m{i + 1}_torch");
                yield return Under($"m{i + 1}_torch_view", focus + away * (far * 0.8f) + Vector3.up * 2.5f, focus);
                yield return Press(Key.F);
                Check(!game.Torch.enabled, "flashlight off");
            }

            var top = Point(PointId.LadderTop);
            game.player.Place(top.position + Vector3.up * 0.05f, top.eulerAngles.y);
            var table = Point(PointId.ChartTable);
            game.player.Place(table.position + Vector3.up * 0.05f, table.eulerAngles.y);
            yield return Wait(5);
            Check(Prompt == UIStrings.ChartTable, "chart table prompt: " + Prompt);
            if (i == 0) yield return Shot("helm");
            yield return Press(Key.E);
            Check(ui.Current == UIScreenId.FerryBoard, "the ferry board opens");
            if (i == 0) yield return Shot("ferry_board");
            yield return Button(UIStrings.HeadBack);
            yield return AnswerHeadBack();
            Check(ui.Current == UIScreenId.DaySummary, "day summary");
            yield return Button("Continue");
            yield return Seconds(1.5f);
            Check(!game.Diving && game.Visit == -1 && !game.Travelling && game.sound.AmbienceName == "amb_pulau" && game.sound.MusicName == null,
                $"back on the island: {game.sound.AmbienceName}, {game.sound.MusicName}");
            yield return Seconds(3);
            Check(!game.Travelling && !game.Diving, "standing at the ferry does not sail again");
            if (i == 0) yield return Shot("back");
        }
        yield return Pause("Quit to Menu");
        yield return Menu("after the visits");
        yield return Shot("menu");
    }

    static float data_travel() => game.data.travelSeconds;
}
