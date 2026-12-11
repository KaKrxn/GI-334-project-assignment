using System;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[InitializeOnLoad]
public static class ColonizationIndependenceVerification
{
    private const string Request = "Temp/ColonizationIndependenceTest.request";
    private const string Result = "Temp/ColonizationIndependenceTest.result.txt";
    private const string Active = "Colonization.IndependenceVerification";
    private static string saveDirectory;
    private static double deadline;
    private static int step, captureUntilFrame, expectedTurn, victoryYear;

    static ColonizationIndependenceVerification()
    {
        EditorApplication.update += Tick;
        EditorApplication.playModeStateChanged += state =>
        {
            if (!SessionState.GetBool(Active, false)) return;
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                Application.runInBackground = true;
                step = 0;
                deadline = EditorApplication.timeSinceStartup + 100;
            }
            else if (state == PlayModeStateChange.EnteredEditMode)
            {
                Application.runInBackground = SessionState.GetBool(Active + ".Background", false);
                SessionState.EraseBool(Active);
            }
        };
    }

    private static void Tick()
    {
        if (File.Exists(Request) && !File.Exists("Temp/ColonizationEditorRefresh.request") &&
            !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling && !EditorApplication.isUpdating)
        {
            File.Delete(Request);
            if (SceneManager.GetActiveScene().isDirty || SceneManager.sceneCount != 1)
            {
                File.WriteAllText(Result, "FAILED: open one saved scene.");
                return;
            }
            SessionState.SetBool(Active + ".Background", Application.runInBackground);
            SessionState.SetBool(Active, true);
            File.WriteAllText(Result, "RUNNING");
            EditorApplication.isPlaying = true;
            return;
        }

        if (!EditorApplication.isPlaying || EditorApplication.isPaused || !SessionState.GetBool(Active, false)) return;
        try
        {
            Require(deadline > 0 && EditorApplication.timeSinceStartup < deadline, $"Timed out at step {step}.");
            Advance();
        }
        catch (Exception error)
        {
            File.WriteAllText(Result, $"FAILED at step {step}\n{error}");
            Debug.LogException(error);
            Finish();
        }
    }

    private static void Advance()
    {
        GameManager game = GameManager.instance;
        if (step == 0)
        {
            saveDirectory = Path.GetFullPath(Path.Combine("Temp", "IndependenceTest-" + Guid.NewGuid().ToString("N")));
            SetSaveDirectory(saveDirectory);
            Settings.playerNationId = 0;
            SceneManager.LoadScene("Map01");
            step++;
            return;
        }

        if (step == 3 || step == 6 || step == 10)
        {
            if (SceneManager.GetActiveScene().name != "MainMenu") return;
            var menu = UnityEngine.Object.FindAnyObjectByType<MainMenu>();
            Click(menu.transform.Find("FramePanel/MenuPanel/LoadGameButton").GetComponent<Button>());
            step++;
            return;
        }

        if (SceneManager.GetActiveScene().name != "Map01" || game == null || game.PlayerFaction == null || !game.PlayerTurn) return;
        if (DialogManager.instance.IsOpen)
        {
            DialogManager.instance.AcknowledgeActive();
            return;
        }

        UIManager ui = UIManager.instance;
        Transform canvas = ui.GetComponentInParent<Canvas>().transform;
        Transform panel = canvas.Find("IndependenceOverlay/IndependencePanel");
        Button entry = canvas.Find("CampaignSaveControls/Actions/Independence").GetComponent<Button>();
        Button confirm = panel.Find("Confirmation/ConfirmButton").GetComponent<Button>();
        Button cancel = panel.Find("Confirmation/CancelButton").GetComponent<Button>();
        Button save = panel.Find("Result/SaveButton").GetComponent<Button>();
        Button saveAndMenu = panel.Find("Result/SaveAndMenuButton").GetComponent<Button>();

        switch (step)
        {
            case 1:
                ArrangeTowns(game);
                game.SetupCurrentTown(game.PlayerFaction.Towns[0]);
                Require(ui.SpecialProduction.text.Contains("Independence: 96/100"), "The Town Panel did not show pooled Bells.");
                ui.ToggleTownPanel(false);
                step++;
                break;
            case 2:
                Click(entry);
                Require(Label(panel, "Progress") == "96 / 100 Bells" && !confirm.IsInteractable(),
                    "Independence did not show the below-threshold state.");
                confirm.onClick.Invoke();
                Require(!save.IsActive(), "A below-threshold confirmation triggered victory.");
                Click(cancel);
                SaveAndOpenMenu(game);
                step++;
                break;
            case 4:
                Require(!panel.gameObject.activeInHierarchy && Label(entry.transform, "Label").Contains("96/100 Bells") &&
                    game.PlayerFaction.Towns.All(town => town.BellNum == 48),
                    "Loading an in-progress campaign changed its Bells or opened the end screen.");
                expectedTurn = game.GameTurn + 1;
                game.Endturn();
                step++;
                break;
            case 5:
                Require(game.GameTurn == expectedTurn && game.PlayerFaction.Towns.All(town => town.BellNum == 50),
                    "Staffed Town Halls and Printing Presses did not yield exactly four combined Bells.");
                Require(Label(entry.transform, "Label") == "Independence · Ready" && !panel.gameObject.activeInHierarchy,
                    "Reaching the threshold failed to indicate readiness or declared automatically.");
                SaveAndOpenMenu(game);
                step++;
                break;
            case 7:
                Require(Label(entry.transform, "Label") == "Independence · Ready" && !panel.gameObject.activeInHierarchy,
                    "Loading a ready campaign reopened the confirmation or changed readiness.");
                Click(entry);
                Require(confirm.IsInteractable() && Label(panel, "Progress") == "100 / 100 Bells",
                    "Confirmation was blocked at the exact threshold.");
                Click(cancel);
                Require(!panel.gameObject.activeInHierarchy, "Cancel did not return to the map.");
                step++;
                break;
            case 8:
                Click(entry);
                Click(confirm);
                victoryYear = game.Year;
                CheckVictory(game, ui, panel, confirm);
                ScreenCapture.CaptureScreenshot("Temp/Independence_Victory_PlayMode.png");
                captureUntilFrame = Time.frameCount + 5;
                step++;
                break;
            case 9:
                if (Time.frameCount < captureUntilFrame) return;
                Click(save);
                Require(Label(panel, "SaveStatus").StartsWith("Game saved"), "The result screen could not save victory.");
                Click(saveAndMenu);
                step = 10;
                break;
            case 11:
                CheckVictory(game, ui, panel, confirm);
                Require(Label(panel, "SaveStatus") == "", "A completed load replayed the old save feedback.");
                File.WriteAllText(Result, "PASSED: pooled player Bells and live Town Hall / Printing Press production, below-threshold guard, " +
                    "ready state at exactly 100 Bells, cancellation, explicit victory, blocked game actions, and three Main Menu loads " +
                    "preserving progress or victory without repeating the declaration.");
                Finish();
                break;
        }
    }

    private static void ArrangeTowns(GameManager game)
    {
        foreach (Faction side in game.Factions)
        {
            if (side == game.PlayerFaction) continue;
            foreach (Unit unit in side.Units) unit.UnitStatus = UnitStatus.Hidden;
        }
        game.Factions.First(side => side != game.PlayerFaction && side.Towns.Count > 0).Towns[0].BellNum = 200;
        foreach (Hex site in game.AllHexes.Cast<Hex>().Where(hex => !hex.HasTown && hex.HexType != HexType.Ocean &&
                     hex.HexType != HexType.Mountains).Take(2))
        {
            game.GenerateTown(game.PlayerFaction, site);
            Town town = site.Town;
            LandUnit worker = game.GenerateHiddenLandUnit((int)LandUnitType.FreeColonists);
            worker.SetupPosition(site);
            town.AssignBuildingWorker(TownBuilding.TownHall, worker);
            town.BellNum = 48;
        }
        Require(game.PlayerFaction.Towns.Count == 2, "The Town Hall fixtures were not created.");
    }

    private static void CheckVictory(GameManager game, UIManager ui, Transform panel, Button previousConfirm)
    {
        Require(panel.gameObject.activeInHierarchy && Label(panel, "Heading") == "Independence Declared" &&
            Label(panel, "Progress") == $"Victory · Year {victoryYear}" &&
            Label(panel, "Details").Contains("2 colonies gained independence with 100 Bells.") && !previousConfirm.IsActive(),
            "The saved campaign did not show its victory and results.");
        previousConfirm.onClick.Invoke();
        game.Endturn();
        game.EuropePanel();
        game.SetupCurrentTown(game.PlayerFaction.Towns[0]);
        Require(game.GameTurn == expectedTurn && game.Year == victoryYear && !ui.InEurope && !ui.IsTownPanelOpen &&
            game.PlayerFaction.Towns.Sum(town => town.BellNum) == 100,
            "Victory allowed another game action or changed the declaration totals.");
    }

    private static string Label(Transform root, string path) => root.Find(path).GetComponent<TMP_Text>().text;

    private static void Click(Button button)
    {
        Require(button.IsActive() && button.IsInteractable(), $"Unavailable button: {button.name}");
        button.onClick.Invoke();
    }

    private static void SaveAndOpenMenu(GameManager game)
    {
        string path = Path.Combine(saveDirectory, "campaign-v1.json");
        string before = File.Exists(path) ? File.ReadAllText(path) : null;
        game.SaveGame();
        Require(File.Exists(path) && File.ReadAllText(path) != before, "The campaign save was not updated.");
        SceneManager.LoadScene("MainMenu");
    }

    private static void SetSaveDirectory(string path) => typeof(GameManager).Assembly.GetType("CampaignStorage", true)
        .GetProperty("DirectoryOverride", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, path);

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void Finish()
    {
        SetSaveDirectory(null);
        EditorApplication.isPlaying = false;
    }
}
