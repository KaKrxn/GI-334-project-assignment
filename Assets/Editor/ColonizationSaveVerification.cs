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
    private static int[] fogStates;
    private static int initialYear;
    private static LandUnit departingUnit, remainingUnit, hiddenWorker, waitingUnit;
    private static Hex departureTile, arrivalTile;
    private static LandUnit scout, normalObserver;
    private static Hex scoutStart, scoutFirstStop, scoutSecondStop, normalStop;
    private static Hex scoutOnlyOld, commonSight, scoutFirstReveal, scoutSecondReveal, beyondScout, normalOldSight;

    [Serializable] private sealed class SaveEnvelope
    {
        public int version;
        public string payload, checksum;
    }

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
                deadline = EditorApplication.timeSinceStartup + 120;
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
                WriteLegacySave();
                SceneManager.LoadScene("MainMenu");
                step++;
                return;
            case 13:
                if (SceneManager.GetActiveScene().name != "MainMenu") return;
                Require(LoadButton().interactable, "A version-one save was not recognized.");
                LoadButton().onClick.Invoke();
                step++;
                return;
            case 14:
                if (SceneManager.GetActiveScene().name != "Map01" || game == null || game.PlayerFaction == null) return;
                CheckCampaign(game, 14000, legacyFog: true);
                UIManager.instance.ToggleEuropePanel(false);
                BeginStackedMove(game);
                step++;
                return;
            case 15:
                if (departingUnit.IsMoving) return;
                Require(departingUnit.CurHex == arrivalTile && remainingUnit.CurHex == departureTile &&
                    remainingUnit.gameObject.activeSelf && !waitingUnit.gameObject.activeSelf && !hiddenWorker.gameObject.activeSelf,
                    "Departing unit changed the remaining stack after arrival.");
                game.Endturn();
                Require(game.Year == initialYear + 1 && !game.PlayerTurn, "End Turn did not advance the calendar once.");
                game.Endturn();
                Require(game.Year == initialYear + 1, "A second End Turn during AI advanced the year.");
                step++;
                return;
            case 16:
                if (!game.PlayerTurn) return;
                Require(game.GameTurn == 8 && game.Year == initialYear + 1, "AI completion changed the year or turn twice.");
                if (DialogManager.instance.IsOpen)
                {
                    DialogManager dialogs = DialogManager.instance;
                    if (dialogs.ActiveDialog == dialogs.Dialogs[3]) dialogs.MakePeaceWithNation(true);
                    else dialogs.AcknowledgeActive();
                    return;
                }
                ClickMapButton("Save & Main Menu");
                step++;
                return;
            case 17:
                if (SceneManager.GetActiveScene().name != "MainMenu") return;
                LoadButton().onClick.Invoke();
                step++;
                return;
            case 18:
                if (SceneManager.GetActiveScene().name != "Map01" || game == null || game.PlayerFaction == null) return;
                Require(game.GameTurn == 8 && game.Year == initialYear + 1, "The advanced calendar was not restored.");
                BeginScoutTest(game);
                step++;
                return;
            case 19:
                if (scout.IsMoving) return;
                Require(scout.CurHex == scoutFirstStop && FogState(scoutFirstReveal) == 4 &&
                    FogState(scoutSecondReveal) == 3 && FogState(scoutOnlyOld) == 1 && FogState(commonSight) == 4,
                    "Scout did not reveal its second ring, preserve shared sight, or leave explored fog at its old position.");
                game.HandleMapOrder(scoutSecondStop);
                Require(scout.IsMoving, "The Scout could not start a second real move.");
                step++;
                return;
            case 20:
                if (scout.IsMoving) return;
                Require(scout.CurHex == scoutSecondStop && FogState(scoutSecondReveal) == 4 && FogState(beyondScout) == 3,
                    "Scout did not reveal exactly two rings on the second move.");
                game.SelectPlayerUnit(normalObserver);
                game.HandleMapOrder(normalStop);
                Require(normalObserver.IsMoving, "The range-one unit could not start moving.");
                step++;
                return;
            case 21:
                if (normalObserver.IsMoving) return;
                Require(normalObserver.CurHex == normalStop && FogState(normalOldSight) == 1 &&
                    FogState(commonSight) == 4, "Range-one movement revealed too far or lost adjacent vision.");
                File.WriteAllText(Result, "PASSED: Scout reveals two rings on consecutive animated map moves, retains overlap, leaves explored fog, and keeps range-one units unchanged. Save/load, legacy compatibility, backup recovery, year, and unit stack regressions also passed.");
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
        Hex dark = game.AllHexes[25, 26];
        dark.SeenHex();
        dark.transform.Find("HexDark").gameObject.SetActive(true);
        Hex darkOnly = game.AllHexes[25, 27];
        darkOnly.transform.Find("HexFog").gameObject.SetActive(false);
        fogStates = game.AllHexes.Cast<Hex>().Select(FogState).ToArray();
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

    private static int FogState(Hex hex)
    {
        return (hex.transform.Find("HexFog").gameObject.activeSelf ? 1 : 0) |
            (hex.transform.Find("HexDark").gameObject.activeSelf ? 2 : 0) | (hex.Visible ? 4 : 0);
    }

    private static void WriteLegacySave()
    {
        SaveEnvelope envelope = JsonUtility.FromJson<SaveEnvelope>(File.ReadAllText(PathToSave));
        Require(envelope.version == 2, "The full fog state must be written in version two.");
        envelope.version = 1;
        envelope.payload = Regex.Replace(envelope.payload, "\"fog\":(\\d+)", match =>
        {
            int state = int.Parse(match.Groups[1].Value);
            int legacy = (state & 2) != 0 ? 2 : (state & 4) != 0 ? 0 : 1;
            return $"\"fog\":{legacy}";
        });
        using (SHA256 sha = SHA256.Create())
            envelope.checksum = Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(envelope.payload)));
        File.WriteAllText(PathToSave, JsonUtility.ToJson(envelope));
    }

    private static void BeginStackedMove(GameManager game)
    {
        departureTile = game.AllHexes.Cast<Hex>().First(hex => hex.HexType != HexType.Ocean &&
            !hex.HasTown && hex.UnitsInHex.Count == 0 && HexCalculator.GetHexAround(game.AllHexes, hex).Any(candidate =>
                candidate.HexType != HexType.Ocean && !candidate.HasTown && candidate.UnitsInHex.Count == 0 &&
                candidate.MoveCost <= game.LandUnitData[0].movePointMax &&
                HexCalculator.GetHexAround(game.AllHexes, candidate).All(neighbor => neighbor.UnitsInHex.Count == 0)));
        arrivalTile = HexCalculator.GetHexAround(game.AllHexes, departureTile).First(candidate =>
            candidate.HexType != HexType.Ocean && !candidate.HasTown && candidate.UnitsInHex.Count == 0 &&
            candidate.MoveCost <= game.LandUnitData[0].movePointMax &&
            HexCalculator.GetHexAround(game.AllHexes, candidate).All(neighbor => neighbor.UnitsInHex.Count == 0));

        hiddenWorker = game.GenerateHiddenLandUnit(0);
        hiddenWorker.SetupPosition(departureTile);
        hiddenWorker.UnitStatus = UnitStatus.WorkInTown;
        remainingUnit = game.GenerateHiddenLandUnit(0);
        remainingUnit.SetupPosition(departureTile);
        remainingUnit.UnitStatus = UnitStatus.None;
        waitingUnit = game.GenerateHiddenLandUnit(0);
        waitingUnit.SetupPosition(departureTile);
        waitingUnit.UnitStatus = UnitStatus.ToBoard;
        departingUnit = game.GenerateHiddenLandUnit(0);
        departingUnit.SetupPosition(departureTile);
        departingUnit.UnitStatus = UnitStatus.None;
        game.SelectPlayerUnit(departingUnit);
        initialYear = game.Year;

        game.HandleMapOrder(departureTile);
        Require(!departingUnit.IsMoving && !remainingUnit.gameObject.activeSelf,
            "A rejected departure revealed a stacked unit.");
        game.HandleMapOrder(arrivalTile);
        Require(departingUnit.IsMoving && remainingUnit.gameObject.activeSelf &&
            !waitingUnit.gameObject.activeSelf && !hiddenWorker.gameObject.activeSelf,
            "An accepted departure did not reveal exactly the first available land unit.");
        game.Endturn();
        Require(game.PlayerTurn && game.Year == initialYear, "A blocked End Turn advanced the year.");
    }

    private static void BeginScoutTest(GameManager game)
    {
        Hex[,] hexes = game.AllHexes;
        int scoutMoves = game.LandUnitData[(int)LandUnitType.SeasonedScouts].movePointMax;
        int normalMoves = game.LandUnitData[(int)LandUnitType.FreeColonists].movePointMax;

        scoutStart = hexes.Cast<Hex>().First(hex =>
        {
            if (hex.X < 6 || hex.X > 30 || hex.Y < 3 || hex.Y >= GameManager.HEIGHT - 3) return false;
            for (int offset = -2; offset <= 2; offset++)
            {
                Hex tile = hexes[hex.X + offset, hex.Y];
                if (tile.HexType == HexType.Ocean || tile.UnitsInHex.Count != 0 ||
                    HexCalculator.GetHexAround(hexes, tile).Any(neighbor => neighbor.UnitsInHex.Count != 0)) return false;
            }
            return hexes[hex.X + 1, hex.Y].MoveCost + hexes[hex.X + 2, hex.Y].MoveCost <= scoutMoves &&
                hexes[hex.X - 1, hex.Y].MoveCost <= normalMoves;
        });

        int x = scoutStart.X, y = scoutStart.Y;
        scoutFirstStop = hexes[x + 1, y];
        scoutSecondStop = hexes[x + 2, y];
        normalStop = hexes[x - 1, y];
        scoutFirstReveal = hexes[x + 3, y];
        scoutSecondReveal = hexes[x + 4, y];
        beyondScout = hexes[x + 5, y];
        commonSight = hexes[x - 2, y];
        normalOldSight = hexes[x - 3, y];
        scoutOnlyOld = hexes[x - 1, y + 2];

        scout = game.GenerateHiddenLandUnit((int)LandUnitType.SeasonedScouts);
        scout.SetupPosition(scoutStart);
        scout.UnitStatus = UnitStatus.None;
        normalObserver = game.GenerateHiddenLandUnit((int)LandUnitType.FreeColonists);
        normalObserver.SetupPosition(commonSight);
        normalObserver.UnitStatus = UnitStatus.None;
        normalObserver.gameObject.SetActive(true);
        Require(scout.VisualRange == 2 && normalObserver.VisualRange == 1, "Unit vision data differs from the manual.");

        game.ClearDarkFogAroundUnit(scout);
        game.ClearDarkFogAroundUnit(normalObserver);
        Require(FogState(scoutOnlyOld) == 4 && FogState(commonSight) == 4 && FogState(normalOldSight) == 4 &&
            FogState(scoutFirstReveal) == 3 && FogState(scoutSecondReveal) == 3 && FogState(beyondScout) == 3,
            "The initial Scout and normal-unit coverage is wrong.");
        game.SelectPlayerUnit(scout);
        game.HandleMapOrder(scoutFirstStop);
        Require(scout.IsMoving, "The Scout could not start a real map move.");
    }

    private static void CheckCampaign(GameManager game, int money, bool legacyFog = false)
    {
        Require(game.PlayerTurn && game.GameTurn == 7 && game.PlayerFaction.Nation == Nation.Spain &&
            game.PlayerFaction.Money == money && !DialogManager.instance.IsOpen, "Turn, nation, treasury, or startup state changed.");
        Require(game.Factions.Select(side => side.Units.Count).SequenceEqual(rosters) &&
            game.Factions[5].MetByPlayer && !game.Factions[5].AtPeaceWithPlayer, "Faction state or unit roster changed.");
        int[] expectedFog = legacyFog ? fogStates.Select(state => (state & 2) != 0 ? 3 : (state & 4) != 0 ? 4 : 1).ToArray() : fogStates;
        Require(game.AllHexes.Cast<Hex>().Select(FogState).SequenceEqual(expectedFog),
            "The map's fog, dark overlay, or logical visibility did not survive loading.");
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
