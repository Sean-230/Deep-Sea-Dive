using System.Collections;
using System.IO;
using System.Linq;
using DeepSeaDive.Game;
using DeepSeaDive.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

public static partial class GameVerify
{
    public static void RunDeveloper()
    {
        if (!Application.isBatchMode) throw new System.InvalidOperationException("Run this check in batch mode.");
        var save = new GameDirector.SaveData { money = 777, cycle = 1, day = 1, shopLevel = 1 };
        File.WriteAllText(GameDirector.SavePath, JsonUtility.ToJson(save));
        SessionState.SetBool(Flag + ".developer", true);
        Run();
    }

    static IEnumerator ConfirmDeveloperAction(string label)
    {
        Check(ui.Current == UIScreenId.Confirm && ui.View<ConfirmView>().yesLabel.text == label, "confirmation offers " + label);
        yield return Button(UIStrings.QuitToMenu);
    }

    static IEnumerator DeveloperChecks()
    {
        yield return Setup();
        var saveBefore = File.ReadAllText(GameDirector.SavePath);
        Check(ui.HasSave, "the main menu offers Continue before starting the sandbox");
        yield return Shot("developer_entry");
        yield return Button("Developer Mode");
        yield return Until(() => !ui.LoadingVisible, "sandbox loads at Meridian Station", 4);
        Check(game.AtBase && ui.money == 20000 && !ui.tutorial, "developer credits and the normal upgrade terminal at the base");
        Check(ui.View<MapView>().cards.All(card => card.unlocked), "all standard dive sites are unlocked");
        Check(File.ReadAllText(GameDirector.SavePath) == saveBefore, "periodic sandbox autosave leaves the story file alone");

        yield return Stand(PointId.TerminalUpgrade);
        yield return Press(Key.E);
        var compressor = ui.View<UpgradeView>().entries.First(e => e.name == "Oxygen Compressor");
        Check(ui.Current == UIScreenId.Upgrades && compressor.card.button.IsInteractable(), "compressor can be bought from the base terminal");
        compressor.card.button.onClick.Invoke();
        yield return Press(Key.Escape);
        yield return Seconds(1);
        Check(compressor.owned && ui.money == 20000 - compressor.price && game.Filming, "purchase charges credits and plays the upgrade reveal");
        yield return Until(() => !game.Filming, "base upgrade reveal completes", 8);

        yield return Pause("Developer Tools");
        yield return Shot("developer_tools");
        yield return Button("Refill Credits");
        Check(ui.Current == UIScreenId.Hud && ui.money == 20000 && compressor.owned, "refilling credits preserves upgrades");
        yield return Pause("Developer Tools");
        yield return Button("Unlock Heart Mission");
        Check(game.Fragments == UIManager.AllFragments && ui.fragments == UIManager.AllFragments, "Heart mission prerequisites granted");
        yield return Sail(ui.View<MapView>().cards.Length - 1);
        Check(game.Diving, "a normally locked map loads through the ferry");

        yield return Pause("Developer Tools");
        yield return Button("Quota Failed");
        yield return ConfirmDeveloperAction("Start Test");
        Check(game.AtBase && game.Doom >= 0 && ui.quotaDue, "failed quota starts the shutdown sequence on the island");
        yield return Until(() => ui.Current == UIScreenId.GameOver, "shutdown reaches Game Over", 14);
        Check(File.Exists(GameDirector.SavePath) && File.ReadAllText(GameDirector.SavePath) == saveBefore,
            "failed quota does not delete or replace the story file");
        yield return Button("Developer Tools");

        yield return Button("Restoration");
        yield return ConfirmDeveloperAction("Start Test");
        Check(game.Mission && game.Finale && game.Planted == UIManager.AllFragments, "restoration starts the last-fragment sequence");
        yield return Until(() => ui.Current == UIScreenId.EndingRestoration, "restoration reaches the ending", 12);
        yield return Button("Developer Tools");

        yield return Button("Signal Lost");
        yield return ConfirmDeveloperAction("Start Test");
        Check(game.tutorial.Cinematic, "Signal Lost starts the diver cutscene");
        yield return Until(() => ui.Current == UIScreenId.SignalLost, "cutscene reaches Signal Lost", 15);
        yield return Until(() => ui.Current == UIScreenId.Developer, "Signal Lost returns to Developer Tools", 16);

        yield return Button("Early Ending Preview");
        yield return ConfirmDeveloperAction("Start Test");
        Check(ui.Current == UIScreenId.EndingEarly, "the existing early ending preview can be opened independently");
        yield return Button("Developer Tools");
        yield return Button("Reset Sandbox");
        yield return ConfirmDeveloperAction("Reset Sandbox");
        yield return Until(() => !ui.LoadingVisible, "reset returns to Meridian Station", 4);
        Check(ui.money == 20000 && !compressor.owned && game.Fragments == 0, "reset clears test purchases and fragments");
        yield return Pause("Quit to Menu");
        Check(ui.Current == UIScreenId.MainMenu && ui.HasSave && File.ReadAllText(GameDirector.SavePath) == saveBefore,
            "all ending tests and leaving the sandbox preserve the original save");
        yield return Button("Continue");
        Check(ui.money == 777 && !ui.View<MapView>().cards[1].unlocked && !compressor.owned,
            "Continue restores the original credits, maps and upgrades");
        yield return Press(Key.Escape);
        Check(ui.Current == UIScreenId.Pause && !Find("Developer Tools"), "Developer Tools are hidden in a story session");
    }
}
