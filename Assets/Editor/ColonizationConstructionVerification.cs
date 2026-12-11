using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class ColonizationConstructionVerification
{
    private const string Request = "Temp/ColonizationConstructionTest.request";
    private const string Result = "Temp/ColonizationConstructionTest.result.txt";
    private const string Active = "Colonization.ConstructionVerification";
    private static string saveDirectory;
    private static int step, captureFrame, townX, townY, otherX, otherY, paidBalance, savedBalance;
    private static double deadline;

    [Serializable] private sealed class SaveEnvelope
    {
        public int version;
        public string payload, checksum;
    }

    static ColonizationConstructionVerification()
    {
        EditorApplication.update += Tick;
        EditorApplication.playModeStateChanged += change =>
        {
            if (!SessionState.GetBool(Active, false)) return;
            if (change == PlayModeStateChange.EnteredPlayMode)
            {
                Application.runInBackground = true;
                step = captureFrame = 0;
                deadline = EditorApplication.timeSinceStartup + 110;
            }
            else if (change == PlayModeStateChange.EnteredEditMode)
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
            saveDirectory = Path.GetFullPath(Path.Combine("Temp", "ConstructionTest-" + Guid.NewGuid().ToString("N")));
            SetSaveDirectory(saveDirectory);
            Settings.playerNationId = (int)Nation.England;
            SceneManager.LoadScene("Map01");
            step++;
            return;
        }

        if (step == 5 || step == 11 || step == 13)
        {
            if (SceneManager.GetActiveScene().name != "MainMenu") return;
            MainMenu menu = Object.FindAnyObjectByType<MainMenu>();
            Click(menu.transform, "FramePanel/MenuPanel/LoadGameButton");
            step++;
            return;
        }

        if (SceneManager.GetActiveScene().name != "Map01" || game == null || game.PlayerFaction == null) return;
        if (!game.PlayerTurn) return;
        if (DialogManager.instance.IsOpen)
        {
            DialogManager.instance.AcknowledgeActive();
            return;
        }

        UIManager ui = UIManager.instance;
        Town town = game.AllHexes[townX, townY].Town;
        switch (step)
        {
            case 1:
                town = PrepareTown(game);
                game.SetupCurrentTown(town);
                OpenConstruction(ui);
                Button action = Panel(ui).Find("StartProjectButton").GetComponent<Button>();
                Require(!action.interactable && Label(Panel(ui), "ProjectStatus").Contains("Need 8 more Hammers"),
                    "The Build button did not report an empty hammer balance.");
                action.onClick.Invoke();
                Require(town.ActiveConstruction == null && town.Hammers == 0, "An unaffordable project was accepted.");
                Click(Panel(ui), "DockProject");
                Require(!action.interactable && Label(Panel(ui), "ProjectStatus").Contains("coastal"), "An inland dock became available.");
                Click(Panel(ui), "BackButton");
                town.Warehouse[5] = 180;
                for (int i = 0; i < 14; i++)
                {
                    game.GameTurn++;
                    town.AccumulateToWarehouse();
                }
                ui.RefreshTownYield();
                OpenConstruction(ui);
                Click(Panel(ui), "GranaryProject");
                int before = town.Hammers;
                int foodCapacity = town.CapacityForProduct(0);
                Click(Panel(ui), "StartProjectButton");
                paidBalance = before - 8;
                Require(town.ActiveConstruction == TownBuilding.Granary && town.ConstructionTurns == 2 &&
                    town.Hammers == paidBalance && town.BuildingLevel(TownBuilding.Granary) == 0 &&
                    town.CapacityForProduct(0) == foodCapacity, "Granary was not queued and charged exactly once.");
                Click(Panel(ui), "WarehouseProject");
                action.onClick.Invoke();
                Require(town.ActiveConstruction == TownBuilding.Granary && town.Hammers == paidBalance,
                    "A second order replaced the active construction or deducted Hammers.");
                Click(Panel(ui), "GranaryProject");
                step++;
                return;
            case 2:
                if (captureFrame == 0)
                {
                    ScreenCapture.CaptureScreenshot("Temp/TownConstruction_PlayMode.png");
                    captureFrame = Time.frameCount + 4;
                    return;
                }
                if (Time.frameCount < captureFrame) return;
                game.Endturn();
                Require(!ui.IsTownPanelOpen && !Panel(ui).gameObject.activeInHierarchy,
                    "Ending the turn left the town construction menu open.");
                step++;
                return;
            case 3:
                Require(town.ActiveConstruction == TownBuilding.Granary && town.ConstructionTurns == 1, "One turn did not advance the order once.");
                town.AccumulateToWarehouse();
                Require(town.ConstructionTurns == 1, "Recalculating the same turn advanced construction twice.");
                Require(game.AllHexes[otherX, otherY].Town.ActiveConstruction == null, "Construction leaked into another town.");
                game.SetupCurrentTown(town);
                OpenConstruction(ui);
                savedBalance = town.Hammers;
                game.SaveGame();
                Require(File.Exists(Path.Combine(saveDirectory, "campaign-v1.json")), "Save while viewing construction did not write a file.");
                SceneManager.LoadScene("MainMenu");
                step = 5;
                return;
            case 6:
                Require(ui.IsTownPanelOpen && game.CurTown == town && town.ConstructionTurns == 1 &&
                    town.ActiveConstruction == TownBuilding.Granary && town.Hammers == savedBalance,
                    "An in-progress order, payment, or open town was lost on load.");
                game.Endturn();
                step++;
                return;
            case 7:
                Require(town.BuildingLevel(TownBuilding.Granary) == 1 && town.ActiveConstruction == null &&
                    town.CapacityForProduct(0) == 250 && town.CapacityForProduct(5) == 200,
                    "The completed Granary did not increase only Food capacity.");
                game.SetupCurrentTown(town);
                OpenConstruction(ui);
                Click(Panel(ui), "WarehouseProject");
                Require(Label(Panel(ui), "ProjectDetails").Contains("14 Hammers"), "Warehouse price was not shown.");
                int money = town.Hammers;
                Click(Panel(ui), "StartProjectButton");
                Require(town.BuildingLevel(TownBuilding.Warehouse) == 1 && town.ConstructionTurns == 3 &&
                    town.Hammers == money - 14, "Warehouse upgrade did not queue correctly.");
                game.Endturn();
                step++;
                return;
            case 8:
                if (town.ActiveConstruction != null)
                {
                    game.Endturn();
                    return;
                }
                Require(town.BuildingLevel(TownBuilding.Warehouse) == 2 && town.StorageCapacity == 250 &&
                    town.CapacityForProduct(0) == 300 && game.AllHexes[otherX, otherY].Town.StorageCapacity == 200,
                    "The completed Warehouse upgrade or combined storage capacity is incorrect.");
                game.SetupCurrentTown(town);
                OpenConstruction(ui);
                Click(Panel(ui), "WarehouseProject");
                Require(!Panel(ui).Find("StartProjectButton").GetComponent<Button>().interactable,
                    "A max-level building accepted another upgrade.");
                Click(Panel(ui), "CarpenterProject");
                Click(Panel(ui), "StartProjectButton");
                game.Endturn();
                step++;
                return;
            case 9:
                if (town.ActiveConstruction != null)
                {
                    game.Endturn();
                    return;
                }
                town.PreviewBuildingTurn();
                Require(town.BuildingLevel(TownBuilding.Carpenter) == 2 && town.ProjectedOutput(TownBuilding.Carpenter) == 4,
                    "The upgraded Carpenter did not add actual production capacity.");
                int previous = town.Hammers;
                game.Endturn();
                paidBalance = previous;
                step++;
                return;
            case 10:
                Require(town.Hammers == paidBalance + 4, "Upgraded production did not add Hammers to the town.");
                savedBalance = town.Hammers;
                game.SetupCurrentTown(town);
                game.SaveGame();
                SceneManager.LoadScene("MainMenu");
                step++;
                return;
            case 12:
                Require(town.Hammers == savedBalance && town.ActiveConstruction == null && town.CapacityForProduct(0) == 300 &&
                    town.BuildingLevel(TownBuilding.Warehouse) == 2 && town.BuildingLevel(TownBuilding.Carpenter) == 2,
                    "Completed buildings or their bonuses did not survive a reload.");
                ConvertToPreConstructionSave();
                SceneManager.LoadScene("MainMenu");
                step++;
                return;
            case 14:
                Require(town.Hammers == savedBalance && town.ActiveConstruction == null &&
                    town.BuildingLevel(TownBuilding.Granary) == 0 && town.BuildingLevel(TownBuilding.Warehouse) == 1 &&
                    town.CapacityForProduct(0) == 200, "A pre-construction save did not load with starter buildings and its existing Hammers.");
                File.WriteAllText(Result, "PASSED: Town Panel build/upgrade, affordability, single charge and one order per town, real turn progress, intermediate and completed Save / Load, older campaign compatibility, storage perks and upgraded Carpenter production.");
                Finish();
                return;
        }
    }

    private static Town PrepareTown(GameManager game)
    {
        foreach (Faction side in game.Factions)
            if (side != game.PlayerFaction)
                foreach (Unit unit in side.Units) unit.UnitStatus = UnitStatus.Hidden;
        Hex[] sites = game.AllHexes.Cast<Hex>().Where(hex => !hex.HasTown && hex.HexType != HexType.Ocean &&
            hex.HexType != HexType.Mountains && HexCalculator.GetHexAround(game.AllHexes, hex)
                .All(adjacent => adjacent.HexType != HexType.Ocean)).Take(2).ToArray();
        game.GenerateTown(game.PlayerFaction, sites[0]);
        game.GenerateTown(game.PlayerFaction, sites[1]);
        townX = sites[0].X; townY = sites[0].Y;
        otherX = sites[1].X; otherY = sites[1].Y;
        LandUnit carpenter = game.GenerateHiddenLandUnit((int)LandUnitType.Carpenters);
        carpenter.SetupPosition(sites[0]);
        sites[0].Town.AssignBuildingWorker(TownBuilding.Carpenter, carpenter);
        return sites[0].Town;
    }

    private static Transform Panel(UIManager ui) => ui.transform.Find("TownConstructionOverlay/ConstructionPanel");

    private static void OpenConstruction(UIManager ui) => Click(ui.TownPanel.transform, "ConstructionButton");

    private static string Label(Transform panel, string name) => panel.Find(name).GetComponent<TMP_Text>().text;

    private static void Click(Transform parent, string path)
    {
        Button button = parent.Find(path).GetComponent<Button>();
        Require(button.IsActive() && button.IsInteractable(), path + " is unavailable.");
        button.onClick.Invoke();
    }

    private static void ConvertToPreConstructionSave()
    {
        string path = Path.Combine(saveDirectory, "campaign-v1.json");
        SaveEnvelope envelope = JsonUtility.FromJson<SaveEnvelope>(File.ReadAllText(path));
        envelope.payload = Regex.Replace(envelope.payload, ",\"buildingLevels\":\\[[0-9,]*\\]", "");
        envelope.payload = Regex.Replace(envelope.payload, ",\"construction(Building|Turns)\":-?[0-9]+", "");
        using (SHA256 sha = SHA256.Create())
            envelope.checksum = Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(envelope.payload)));
        File.WriteAllText(path, JsonUtility.ToJson(envelope));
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
