using System;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

[InitializeOnLoad]
public static class ColonizationCrossesImmigrationVerification
{
    private const string Request = "Temp/ColonizationCrossesImmigrationTest.request";
    private const string Result = "Temp/ColonizationCrossesImmigrationTest.result.txt";
    private const string Active = "Colonization.CrossesImmigration";
    private static string saveDirectory;
    private static int step, turn, captureFrame, sponsoredNotices;
    private static double deadline;

    static ColonizationCrossesImmigrationVerification()
    {
        EditorApplication.update += Tick;
        EditorApplication.playModeStateChanged += state =>
        {
            if (!SessionState.GetBool(Active, false)) return;
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                Application.runInBackground = true;
                step = captureFrame = sponsoredNotices = 0;
                deadline = EditorApplication.timeSinceStartup + 110;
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
        EuropeManager europe = EuropeManager.instance;
        UIManager ui = UIManager.instance;
        if (step == 0)
        {
            saveDirectory = Path.GetFullPath(Path.Combine("Temp", "CrossesTest-" + Guid.NewGuid().ToString("N")));
            SetSaveDirectory(saveDirectory);
            Settings.playerNationId = 0;
            SceneManager.LoadScene("Map01");
            step++;
            return;
        }

        if (step == 3 || step == 6 || step == 9)
        {
            if (SceneManager.GetActiveScene().name != "MainMenu") return;
            MainMenu menu = Object.FindAnyObjectByType<MainMenu>();
            Click(menu.transform, "FramePanel/MenuPanel/LoadGameButton");
            step++;
            return;
        }

        if (SceneManager.GetActiveScene().name != "Map01" || game == null || game.PlayerFaction == null || !game.PlayerTurn) return;
        DialogManager dialogs = DialogManager.instance;
        if (dialogs.IsOpen)
        {
            if (dialogs.ActiveDialog == dialogs.Dialogs[8] && dialogs.ActiveDialog.NotiText.text.Contains("Crosses"))
                sponsoredNotices++;
            dialogs.AcknowledgeActive();
            return;
        }

        switch (step)
        {
            case 1:
                ArrangeChurches(game);
                game.SetupCurrentTown(game.PlayerFaction.Towns[0]);
                Require(ui.SpecialProduction.text.Contains("Immigration: 6/10"), "Town Panel did not show combined Crosses.");
                EndTurn(game, randomArrival: false);
                step++;
                return;
            case 2:
                Require(game.GameTurn == turn && europe.ImmigrationCrosses == 9 && europe.LandUnitsInEurope.Count == 0,
                    "Churches did not produce three Crosses or granted a migrant below the threshold.");
                SaveAndGoToMenu(game);
                step++;
                return;
            case 4:
                Require(europe.ImmigrationCrosses == 9 && europe.LandUnitsInEurope.Count == 0,
                    "Reloading the partial Crosses total created a migrant or dropped progress.");
                // Represent a banked contribution large enough for a second arrival on a later turn.
                game.PlayerFaction.Towns[1].CrossNum += 12;
                EndTurn(game, randomArrival: false);
                step++;
                return;
            case 5:
                Require(game.GameTurn == turn && europe.ImmigrationCrosses == 14 &&
                    game.PlayerFaction.Towns[0].CrossNum == 0 && game.PlayerFaction.Towns[1].CrossNum == 14,
                    "The completed turn did not spend exactly ten Crosses across towns and retain the rest.");
                LandUnit immigrant = europe.LandUnitsInEurope.Single();
                Require(immigrant.LandUnitType == LandUnitType.FreeColonists && immigrant.CurHex == null &&
                    immigrant.Faction == game.PlayerFaction && game.PlayerFaction.Money == 1150 && sponsoredNotices == 1,
                    "Crosses did not create exactly one free, player-owned port colonist and notice.");
                europe.AdvanceImmigration();
                Require(europe.ImmigrationCrosses == 14 && europe.LandUnitsInEurope.Count == 1,
                    "A second call in the same turn granted another colonist.");
                europe.ShipsInEurope.Add(game.GenerateHiddenShip((int)NavalUnitType.Caravel));
                ui.ToggleEuropePanel(true);
                SaveAndGoToMenu(game);
                step++;
                return;
            case 7:
                Require(ui.InEurope && ui.WaitingLandUnitsInEuropeIcons.Count == 1, "The waiting colonist did not return to the European UI.");
                europe.AdvanceImmigration();
                Require(europe.ImmigrationCrosses == 14 && europe.LandUnitsInEurope.Count == 1 && sponsoredNotices == 1,
                    "Loading a processed turn granted or announced a duplicate migrant.");
                Require(ui.EuropePanel.transform.Find("ImmigrationProgress").GetComponent<TMP_Text>().text.Contains("14 / 10"),
                    "The European market did not show saved migration progress.");
                UnitDrag unitIcon = ui.WaitingLandUnitsInEuropeIcons.Single().GetComponent<UnitDrag>();
                unitIcon.OnPointerClick(new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Right });
                Button board = ui.OrderPanel.GetComponentsInChildren<Button>().Single(button => button
                    .GetComponentInChildren<TMP_Text>().text.Equals("Board the next ship", StringComparison.OrdinalIgnoreCase));
                board.onClick.Invoke();
                Require(unitIcon.LandUnit.UnitStatus == UnitStatus.ToBoard &&
                    europe.LandUnitsInEurope.Count == 1, "The church immigrant did not receive the existing boarding order.");
                ScreenCapture.CaptureScreenshot("Temp/CrossesImmigration_PlayMode.png");
                captureFrame = Time.frameCount + 4;
                step++;
                return;
            case 8:
                if (Time.frameCount < captureFrame) return;
                Sail(ui);
                ShipInTransit departure = europe.ShipsFromEurope.Single();
                Require(europe.LandUnitsInEurope.Count == 0 && departure.Ship.Passengers.Count == 1 &&
                    departure.Ship.Passengers[0].UnitStatus == UnitStatus.OnBoard &&
                    departure.Ship.Passengers[0].TransportShip == departure.Ship, "The immigrant did not board at departure.");
                SaveAndGoToMenu(game);
                step++;
                return;
            case 10:
                ShipInTransit loaded = europe.ShipsFromEurope.Single();
                Require(loaded.TurnLeft == EuropeManager.EUROPE_DISTANCE && loaded.Ship.Passengers.Count == 1 &&
                    loaded.Ship.Passengers[0].LandUnitType == LandUnitType.FreeColonists && europe.LandUnitsInEurope.Count == 0,
                    "The passenger was duplicated or lost when loading the voyage.");
                europe.AdvanceImmigration();
                Require(europe.ImmigrationCrosses == 14 && europe.LandUnitsInEurope.Count == 0,
                    "Reloading the departing ship enabled a duplicate immigration roll.");
                EndTurn(game, randomArrival: true);
                step++;
                return;
            case 11:
                Require(game.GameTurn == turn && europe.ImmigrationCrosses == 7 && sponsoredNotices == 2 &&
                    europe.ShipsFromEurope.Single().Ship.Passengers.Count == 1 &&
                    europe.LandUnitsInEurope.Count == 2 && game.PlayerFaction.Money == 1150,
                    "The next turn did not award one Crosses arrival alongside the normal random immigrant.");
                File.WriteAllText(Result, "PASSED: church production across two towns, saved partial Crosses, exact threshold spending, one Crosses arrival per turn, no repeat on same-turn saves or loads, port UI, boarding and saved voyage, plus independent random immigration.");
                Finish();
                return;
        }
    }

    private static void ArrangeChurches(GameManager game)
    {
        foreach (Faction side in game.Factions)
            if (side != game.PlayerFaction)
                foreach (Unit unit in side.Units) unit.UnitStatus = UnitStatus.Hidden;

        Hex[] sites = game.AllHexes.Cast<Hex>().Where(hex => !hex.HasTown && hex.HexType != HexType.Ocean &&
            hex.HexType != HexType.Mountains).Take(2).ToArray();
        for (int i = 0; i < sites.Length; i++)
        {
            Hex site = sites[i];
            game.GenerateTown(game.PlayerFaction, site);
            LandUnit worker = game.GenerateHiddenLandUnit(i == 0 ? (int)LandUnitType.FirebrandPreachers : (int)LandUnitType.FreeColonists);
            worker.SetupPosition(site);
            site.Town.AssignBuildingWorker(TownBuilding.Church, worker);
            site.Town.CrossNum = i == 0 ? 4 : 2;
        }
    }

    private static void EndTurn(GameManager game, bool randomArrival)
    {
        // Quiet AI rosters make the market the only consumer of random values before the immigration roll.
        for (int seed = 1; seed < 1000; seed++)
        {
            Random.InitState(seed);
            foreach (ProductData _ in game.ProductData) Random.Range(1, 26);
            if ((Random.value < .10f) != randomArrival) continue;
            Random.InitState(seed);
            turn = game.GameTurn + 1;
            game.Endturn();
            return;
        }
        throw new InvalidOperationException("Could not select an immigration test seed.");
    }

    private static void Sail(UIManager ui)
    {
        ShipDrag shipDrag = ui.AllShipInEuropeIcons.Single().GetComponent<ShipInPort>().ShipDrag;
        var pointer = new PointerEventData(EventSystem.current)
        {
            button = PointerEventData.InputButton.Left,
            pointerDrag = shipDrag.gameObject
        };
        shipDrag.OnBeginDrag(pointer);
        ui.EuropePanel.GetComponentInChildren<ToNewWorldSlot>().OnDrop(pointer);
    }

    private static void SaveAndGoToMenu(GameManager game)
    {
        game.SaveGame();
        Require(File.Exists(Path.Combine(saveDirectory, "campaign-v1.json")), "Campaign save file was not created.");
        SceneManager.LoadScene("MainMenu");
    }

    private static void Click(Transform parent, string path)
    {
        Button button = parent.Find(path).GetComponent<Button>();
        Require(button.IsActive() && button.IsInteractable(), path + " is unavailable.");
        button.onClick.Invoke();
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
