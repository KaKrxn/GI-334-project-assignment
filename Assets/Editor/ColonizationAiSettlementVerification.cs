using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[InitializeOnLoad]
public static class ColonizationAiSettlementVerification
{
    private const string Request = "Temp/ColonizationAiSettlementTest.request";
    private const string Result = "Temp/ColonizationAiSettlementTest.result.txt";
    private const string Active = "Colonization.AiSettlementVerification";
    private static string saveDirectory;
    private static double deadline;
    private static int step, turns, captureUntilFrame;
    private static int blockedNation, lakeX, lakeY, colonyX, colonyY;
    private static bool savedWhileClearing;
    private static Faction[] normalFactions;

    static ColonizationAiSettlementVerification()
    {
        EditorApplication.update += Tick;
        EditorApplication.playModeStateChanged += state =>
        {
            if (!SessionState.GetBool(Active, false)) return;
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                Application.runInBackground = true;
                step = turns = 0;
                savedWhileClearing = false;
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
        if (step == 0)
        {
            saveDirectory = Path.GetFullPath(Path.Combine("Temp", "AiSettlementTest-" + Guid.NewGuid().ToString("N")));
            SetSaveDirectory(saveDirectory);
            Settings.playerNationId = 0;
            UnityEngine.Random.InitState(1206);
            Time.timeScale = 6f;
            SceneManager.LoadScene("Map01");
            step = 1;
            return;
        }
        if (step == 7)
        {
            if (SceneManager.GetActiveScene().name != "MainMenu") return;
            var menu = UnityEngine.Object.FindAnyObjectByType<MainMenu>();
            Button load = menu.transform.Find("FramePanel/MenuPanel/LoadGameButton").GetComponent<Button>();
            Require(load.IsActive() && load.IsInteractable(), "The pending AI expedition save was unavailable.");
            load.onClick.Invoke();
            step = 4;
            return;
        }

        GameManager game = GameManager.instance;
        if (SceneManager.GetActiveScene().name != "Map01" || game == null || game.PlayerFaction == null || !game.PlayerTurn) return;
        if (DialogManager.instance.IsOpen)
        {
            Dialog dialog = DialogManager.instance.ActiveDialog;
            if (dialog == DialogManager.instance.Dialogs[3] && dialog.YesButton.IsActive()) dialog.YesButton.onClick.Invoke();
            else DialogManager.instance.AcknowledgeActive();
            return;
        }

        if (step == 1)
        {
            Arrange(game);
            EndTurn(game);
            step = 2;
            return;
        }

        Faction trapped = game.Factions[blockedNation];
        NavalUnit ship = trapped.Units.OfType<NavalUnit>().Single();
        LandUnit founder = trapped.Units.OfType<LandUnit>().Single(unit => unit.LandUnitType == LandUnitType.HardyPioneers);
        Hex lake = game.AllHexes[lakeX, lakeY];
        if (step == 2)
        {
            Require(!AIManager.instance.IsRunning && !game.CombatInProgress && ship.CurHex == lake &&
                founder.TransportShip == ship && ship.Passengers.Count == 2 && trapped.Towns.Count == 0,
                "The AI did not wait safely at an impassable coast.");
            OpenCoast(game, lake);
            step = 3;
            EndTurn(game);
            return;
        }

        Hex colony = game.AllHexes[colonyX, colonyY];
        if (step == 4)
        {
            Require(founder.UnitStatus == UnitStatus.Clearing && founder.CurHex == colony && colony.HasForest &&
                founder.ToolsNum == 80 && ship.Passengers.Count == 0 && trapped.Towns.Count == 0,
                "Loading lost the inland pioneer, passengers, or the queued clearing order.");
            normalFactions = OtherExpeditions(game);
            savedWhileClearing = true;
            step = 3;
        }

        if (step == 3)
        {
            if (!savedWhileClearing && founder.UnitStatus == UnitStatus.Clearing)
            {
                Require(founder.CurHex == colony && colony.HasForest && founder.ToolsNum == 80 &&
                    founder.TransportShip == null && ship.Passengers.Count == 0 &&
                    founder.transform.parent == trapped.UnitParent && founder.gameObject.activeSelf,
                    "The crew did not disembark and reach the only valid inland forest site.");
                string path = Path.Combine(saveDirectory, "campaign-v1.json");
                game.SaveGame();
                Require(File.Exists(path), "Could not save the AI clearing order.");
                step = 7;
                SceneManager.LoadScene("MainMenu");
                return;
            }

            if (trapped.Towns.Count == 1 && normalFactions.All(side => side.Towns.Count == 1))
            {
                Require(savedWhileClearing && colony.Town == trapped.Towns[0] && !colony.HasForest && founder.ToolsNum == 60 &&
                    game.PlayerFaction.Towns.Count == 0, "The cleared settlement was lost, charged twice, or credited to the player.");
                foreach (Faction side in normalFactions.Append(trapped))
                {
                    Town town = side.Towns.Single();
                    Require(town.Faction == side && town.CurHex.Town == town && town.CurHex.HasTown &&
                        town.CurHex.HexType != HexType.Ocean && town.CurHex.HexType != HexType.Mountains &&
                        !game.CheckIfAroundHexHasTown(town.CurHex) && !town.CurHex.HasForest &&
                        side.Units.OfType<LandUnit>().Any(unit => unit.LandUnitType == LandUnitType.HardyPioneers &&
                            unit.TransportShip == null && unit.CurHex != null && unit.CurHex.HexType != HexType.Ocean),
                        $"{side.Nation} did not found a legal first colony with a real pioneer.");
                }

                foreach (Hex visible in HexCalculator.GetHexesWithinRange(game.AllHexes, colony, 2))
                    visible.DiscoverHex();
                Camera.main.orthographicSize = 5;
                Vector3 position = Camera.main.transform.position;
                Camera.main.transform.position = new Vector3(colony.Pos.x, colony.Pos.y, position.z);
                step = 5;
                captureUntilFrame = Time.frameCount + 8;
                return;
            }
            Require(turns < 12, "Not all expeditions founded by turn " + game.GameTurn + ". Towns: " +
                string.Join(", ", normalFactions.Append(trapped).Select(side => side.Nation + "=" + side.Towns.Count)));
            EndTurn(game);
            return;
        }

        if (step == 5 && Time.frameCount >= captureUntilFrame)
        {
            ScreenCapture.CaptureScreenshot("Temp/AiSettlement_Founded_PlayMode.png");
            captureUntilFrame = Time.frameCount + 6;
            step = 6;
        }
        else if (step == 6 && Time.frameCount >= captureUntilFrame)
        {
            File.WriteAllText(Result, $"PASSED: four European AI nations founded legal, distinct colonies in {turns} AI turns. " +
                "Three sailed on the generated map. The sealed coast advanced the turn with passengers aboard. " +
                "After access opened, the crew disembarked, bypassed a foreign town, and the pioneer reached the only valid site, " +
                "saved and loaded during forest clearing, spent 20 Tools each on clearing and building, then founded without duplicate work.");
            Finish();
        }
    }

    private static Faction[] OtherExpeditions(GameManager game) =>
        game.Factions.Where(side => side.IsEuropean && side != game.PlayerFaction && side != game.Factions[blockedNation]).ToArray();

    private static void Arrange(GameManager game)
    {
        foreach (Faction side in game.Factions.Where(side => !side.IsEuropean))
            foreach (Unit unit in side.Units) unit.UnitStatus = UnitStatus.Hidden;

        Faction trapped = game.Factions.Last(side => side.IsEuropean && side != game.PlayerFaction);
        blockedNation = Array.IndexOf(game.Factions, trapped);
        normalFactions = OtherExpeditions(game);
        Require(normalFactions.Length == 3, "Expected four European expeditions.");
        Hex lake = game.AllHexes.Cast<Hex>().First(tile => tile.X > 5 && tile.X < 24 && tile.Y > 5 && tile.Y < 54 &&
            HexCalculator.GetHexesWithinRange(game.AllHexes, tile, 4).All(neighbor => !neighbor.HasTown));
        lakeX = lake.X;
        lakeY = lake.Y;
        foreach (Hex tile in HexCalculator.GetHexesWithinRange(game.AllHexes, lake, 3))
            SetTile(game, tile, HexType.Mountains);
        SetTile(game, lake, HexType.Ocean);
        NavalUnit ship = trapped.Units.OfType<NavalUnit>().Single();
        ship.SetupPosition(lake);
        foreach (LandUnit passenger in ship.Passengers) passenger.SetupPosition(lake);
    }

    private static void OpenCoast(GameManager game, Hex lake)
    {
        Hex shore = HexCalculator.FindHexByDir(lake, HexDirection.Left, game.AllHexes);
        Hex site = HexCalculator.FindHexByDir(shore, HexDirection.Left, game.AllHexes);
        Hex outpost = HexCalculator.GetHexAround(game.AllHexes, shore).First(tile =>
            tile != lake && tile != site && !game.CheckIfHexIsAdjacent(tile, site));
        SetTile(game, shore, HexType.Plain);
        SetTile(game, outpost, HexType.Plain);
        game.GenerateTown(game.Factions.First(side => !side.IsEuropean), outpost);
        for (int attempt = 0; attempt < 20 && !site.HasForest; attempt++)
            site.HexInit(site.X, site.Y, site.Pos, game, (int)HexType.Grassland);
        Require(site.HasForest && !game.CheckIfAroundHexHasTown(site), "Could not prepare the only legal inland site.");
        colonyX = site.X;
        colonyY = site.Y;
    }

    private static void SetTile(GameManager game, Hex tile, HexType terrain)
    {
        tile.HexInit(tile.X, tile.Y, tile.Pos, game, (int)terrain);
        tile.ClearForest();
    }

    private static void EndTurn(GameManager game)
    {
        game.Endturn();
        Require(!game.PlayerTurn, "The player could not hand off the turn.");
        turns++;
    }

    private static void SetSaveDirectory(string path) => typeof(GameManager).Assembly.GetType("CampaignStorage", true)
        .GetProperty("DirectoryOverride", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, path);

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void Finish()
    {
        Time.timeScale = 1f;
        SetSaveDirectory(null);
        EditorApplication.isPlaying = false;
    }
}
