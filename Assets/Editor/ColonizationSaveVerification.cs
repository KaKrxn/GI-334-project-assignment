using System;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class ColonizationSaveVerification
{
    private const string Request = "Temp/ColonizationSaveTest.request";
    private const string Result = "Temp/ColonizationSaveTest.result.txt";
    private const string Session = "Colonization.SaveTest";
    private static string PathToSave => Path.Combine(SessionState.GetString(Session + ".Path", ""), "campaign-v1.json");
    private static int step;
    private static double deadline;
    private static int tileX, tileY, townX, townY;
    private static HexType terrain;
    private static int[] rosters;
    private static Keyboard testKeyboard;

    static ColonizationSaveVerification()
    {
        EditorApplication.update += Tick;
        EditorApplication.playModeStateChanged += state =>
        {
            if (!SessionState.GetBool(Session, false)) return;
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                Application.runInBackground = true;
                step = 0;
                deadline = EditorApplication.timeSinceStartup + 90;
            }
            if (state == PlayModeStateChange.EnteredEditMode)
            {
                Application.runInBackground = SessionState.GetBool(Session + ".Background", false);
                SessionState.EraseBool(Session);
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
            SessionState.SetString(Session + ".Path", Path.GetFullPath(Path.Combine("Temp", "CampaignSaveTest-" + Guid.NewGuid().ToString("N"))));
            SessionState.SetBool(Session + ".Background", Application.runInBackground);
            SessionState.SetBool(Session, true);
            File.WriteAllText(Result, "RUNNING");
            EditorApplication.isPlaying = true;
            return;
        }

        if (!EditorApplication.isPlaying || EditorApplication.isPaused || !SessionState.GetBool(Session, false)) return;
        try
        {
            Require(EditorApplication.timeSinceStartup < deadline, $"Timed out at step {step}.");
            Advance();
        }
        catch (Exception error)
        {
            File.WriteAllText(Result, "FAILED\n" + error);
            Debug.LogException(error);
            Finish();
        }
    }

    private static void Advance()
    {
        GameManager game = GameManager.instance;
        switch (step)
        {
            case 0:
                SetDirectory(Path.GetDirectoryName(PathToSave));
                SceneManager.LoadScene("MainMenu");
                step++;
                return;
            case 1:
                if (SceneManager.GetActiveScene().name != "MainMenu") return;
                Require(!LoadButton().interactable, "Load enabled without a save.");
                Settings.playerNationId = 2;
                SceneManager.LoadScene("Map01");
                step++;
                return;
            case 2:
                if (SceneManager.GetActiveScene().name != "Map01" || game == null || game.PlayerFaction == null) return;
                Require(DialogManager.instance.IsOpen, "New games must still open the first King dialog.");
                game.SaveGame();
                Require(!File.Exists(PathToSave), "A save was created while the King dialog was open.");
                DialogManager.instance.AcknowledgeActive();
                ArrangeCampaign(game);
                step++;
                return;
            case 3:
                if (DialogManager.instance.IsOpen)
                {
                    DialogManager.instance.AcknowledgeActive();
                    return;
                }
                ClickMapButton("Save Game (F5)");
                Require(File.Exists(PathToSave), "The map button did not create a save.");
                game.PlayerFaction.Money += 111;
                ClickMapButton("Save & Main Menu");
                Require(File.Exists(PathToSave + ".bak"), "Replacing the save did not create a backup.");
                step++;
                return;
            case 4:
                if (SceneManager.GetActiveScene().name != "MainMenu") return;
                Require(LoadButton().interactable, "The main menu did not detect the current save.");
                LoadButton().onClick.Invoke();
                step++;
                return;
            case 5:
                if (SceneManager.GetActiveScene().name != "Map01" || game == null || game.PlayerFaction == null) return;
                CheckCampaign(game, 13345);
                game.SetupCurrentTown(game.AllHexes[townX, townY].Town);
                Require(UIManager.instance.IsTownPanelOpen, "The restored town does not open.");
                game.SaveGame();
                UIManager.instance.ToggleTownPanel(false);
                SceneManager.LoadScene("MainMenu");
                step++;
                return;
            case 6:
                if (SceneManager.GetActiveScene().name != "MainMenu") return;
                LoadButton().onClick.Invoke();
                step++;
                return;
            case 7:
                if (SceneManager.GetActiveScene().name != "Map01" || game == null || game.PlayerFaction == null) return;
                CheckCampaign(game, 13345);
                Require(UIManager.instance.IsTownPanelOpen, "The saved Town Panel did not reopen.");
                File.WriteAllText(PathToSave, "{ truncated");
                SceneManager.LoadScene("MainMenu");
                step++;
                return;
            case 8:
                if (SceneManager.GetActiveScene().name != "MainMenu") return;
                MainMenu menu = Object.FindAnyObjectByType<MainMenu>();
                Require(LoadButton().interactable && menu.transform.Find("FramePanel/LoadAvailability")
                    .GetComponent<TMP_Text>().text.StartsWith("Backup save"), "A damaged primary prevented backup recovery.");
                LoadButton().onClick.Invoke();
                step++;
                return;
            case 9:
                if (SceneManager.GetActiveScene().name != "Map01" || game == null || game.PlayerFaction == null) return;
                CheckCampaign(game, 13345);
                Require(!UIManager.instance.IsTownPanelOpen, "Backup did not restore the previous snapshot.");
                game.SaveGame();
                Require(File.ReadAllText(PathToSave + ".bak").StartsWith("{\"version\""), "Recovery overwrote the good backup.");
                UIManager.instance.ToggleEuropePanel(true);
                UIManager.instance.SelectShipInEurope(EuropeManager.instance.ShipsInEurope.Last());
                game.PlayerFaction.Money = 14000;
                testKeyboard = InputSystem.AddDevice<Keyboard>();
                InputSystem.QueueStateEvent(testKeyboard, new KeyboardState(Key.F5));
                step++;
                return;
            case 10:
                if (!File.ReadAllText(PathToSave).Contains("14000")) return;
                InputSystem.RemoveDevice(testKeyboard);
                testKeyboard = null;
                SceneManager.LoadScene("MainMenu");
                step++;
                return;
            case 11:
                if (SceneManager.GetActiveScene().name != "MainMenu") return;
                LoadButton().onClick.Invoke();
                step++;
                return;
            case 12:
                if (SceneManager.GetActiveScene().name != "Map01" || game == null || game.PlayerFaction == null) return;
                CheckCampaign(game, 14000);
                Require(UIManager.instance.InEurope && UIManager.instance.SelectedEuropeShip == EuropeManager.instance.ShipsInEurope.Last() &&
                    UIManager.instance.SelectedEuropeShip.NavalUnitType == NavalUnitType.Galleon, "F5 did not preserve the European port and selected ship.");
                File.WriteAllText(Result, "PASSED: map save, Save & Main Menu, Load Saved Game, town UI restore, corrupt-primary backup recovery and repair, plus F5 and European port restore.");
                Finish();
                return;
        }
    }

    private static void ArrangeCampaign(GameManager game)
    {
        Faction player = game.PlayerFaction;
        player.Money = 13234;
        game.GameTurn = 7;
        Faction neighbor = game.Factions[5];
        neighbor.MetByPlayer = true;
        neighbor.AtPeaceWithPlayer = false;
        NavalUnit ship = player.Units.OfType<NavalUnit>().First();
        game.SelectPlayerUnit(ship);
        ship.MovePoint = 2;
        ship.AddCargo(1, new Cargo(2, 37));
        Hex seen = game.AllHexes[25, 25];
        seen.ClearForest();
        seen.SeenHex();
        tileX = seen.X;
        tileY = seen.Y;
        terrain = seen.HexType;
        Hex center = game.AllHexes.Cast<Hex>().First(hex => !hex.HasTown && hex.HexType != HexType.Ocean &&
            hex.HexType != HexType.Mountains && HexCalculator.GetHexAround(game.AllHexes, hex).Exists(adjacent => !adjacent.HasTown));
        townX = center.X;
        townY = center.Y;
        game.GenerateTown(player, center);
        Town town = center.Town;
        town.Warehouse[6] = 91;
        town.CrossNum = 3;
        town.BellNum = 4;
        LandUnit worker = game.GenerateHiddenLandUnit(0);
        worker.SetupPosition(center);
        town.AssignBuildingWorker(TownBuilding.Blacksmith, worker);
        LandUnit farmer = game.GenerateHiddenLandUnit(0);
        farmer.SetupPosition(center);
        farmer.UnitStatus = UnitStatus.WorkInField;
        Hex field = HexCalculator.GetHexAround(game.AllHexes, center).First(hex => !hex.HasTown);
        field.Labor = farmer;
        field.YieldID = 0;
        NavalUnit sailing = game.GenerateHiddenShip(1);
        EuropeManager.instance.ShipsToEurope.Add(new ShipInTransit(sailing, 2));
        EuropeManager.instance.ShipsInEurope.Add(game.GenerateHiddenShip(0));
        EuropeManager.instance.ShipsInEurope.Add(game.GenerateHiddenShip(2));
        EuropeManager.instance.EuropeStocks[2].Quantity = 321;
        EuropeManager.instance.AddImmigrant();
        rosters = game.Factions.Select(side => side.Units.Count).ToArray();
    }

    private static void CheckCampaign(GameManager game, int money)
    {
        Require(game.PlayerTurn && game.GameTurn == 7 && game.PlayerFaction.Nation == Nation.Spain &&
            game.PlayerFaction.Money == money && !DialogManager.instance.IsOpen, "Turn, nation, treasury, or startup state changed.");
        Require(game.Factions.Select(side => side.Units.Count).SequenceEqual(rosters) &&
            game.Factions[5].MetByPlayer && !game.Factions[5].AtPeaceWithPlayer, "Faction state or unit roster changed.");
        Hex seen = game.AllHexes[tileX, tileY];
        Require(seen.HexType == terrain && !seen.HasForest && !seen.Visible, "Terrain or fog was regenerated.");
        var ship = game.CurUnit as NavalUnit;
        Require(ship != null && ship.MovePoint == 2 && ship.Passengers.Count > 0 &&
            ship.Passengers.All(land => land.TransportShip == ship && land.CurHex == ship.CurHex) &&
            ship.CargoList[0] == null && ship.CargoList[1].Quantity == 37, "Selection, cargo, movement or passengers changed.");
        Town town = game.AllHexes[townX, townY].Town;
        Require(town != null && town.Warehouse[6] == 91 && town.CrossNum == 3 && town.BellNum == 4 &&
            town.BuildingWorker(TownBuilding.Blacksmith) != null &&
            HexCalculator.GetHexAround(game.AllHexes, town.CurHex).Any(hex =>
                hex.Labor != null && hex.Labor.UnitStatus == UnitStatus.WorkInField && hex.Labor.CurHex == town.CurHex),
            "Town stock or labor assignments changed.");
        EuropeManager europe = EuropeManager.instance;
        Require(europe.EuropeStocks[2].Quantity == 321 && europe.LandUnitsInEurope.Count == 1 &&
            europe.ShipsToEurope.Count == 1 && europe.ShipsToEurope[0].TurnLeft == 2 && europe.ShipsToEurope[0].Ship.CurHex == null,
            "European stock, immigrants, or transit changed.");
    }

    private static Button LoadButton() => Object.FindAnyObjectByType<MainMenu>().transform
        .Find("FramePanel/MenuPanel/LoadGameButton").GetComponent<Button>();

    private static void ClickMapButton(string name)
    {
        Button button = Object.FindObjectsByType<Button>(FindObjectsSortMode.None).Single(item => item.name == name);
        Require(button.interactable && button.isActiveAndEnabled, name + " is unavailable.");
        button.onClick.Invoke();
    }

    private static void SetDirectory(string path)
    {
        Type storage = typeof(GameManager).Assembly.GetType("CampaignStorage", true);
        storage.GetProperty("DirectoryOverride", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, path);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void Finish()
    {
        if (testKeyboard != null)
        {
            InputSystem.RemoveDevice(testKeyboard);
            testKeyboard = null;
        }
        SetDirectory(null);
        EditorApplication.isPlaying = false;
    }
}
