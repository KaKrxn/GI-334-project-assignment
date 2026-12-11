using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[InitializeOnLoad]
public static class ColonizationKingQuestVerification
{
    private const string Request = "Temp/ColonizationKingQuestTest.request";
    private const string Result = "Temp/ColonizationKingQuestTest.result.txt";
    private const string Active = "Colonization.KingQuestVerification";
    private static string saveDirectory;
    private static double deadline;
    private static int step, captureUntilFrame, completionNotices;

    static ColonizationKingQuestVerification()
    {
        EditorApplication.update += Tick;
        EditorApplication.playModeStateChanged += state =>
        {
            if (!SessionState.GetBool(Active, false)) return;
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                Application.runInBackground = true;
                step = completionNotices = 0;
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
        EuropeManager europe = EuropeManager.instance;
        UIManager ui = UIManager.instance;
        if (step == 0)
        {
            saveDirectory = Path.GetFullPath(Path.Combine("Temp", "KingQuestTest-" + Guid.NewGuid().ToString("N")));
            SetSaveDirectory(saveDirectory);
            Settings.playerNationId = 0;
            SceneManager.LoadScene("Map01");
            step++;
            return;
        }

        if (step == 6 || step == 10)
        {
            if (SceneManager.GetActiveScene().name != "MainMenu") return;
            MainMenu menu = UnityEngine.Object.FindAnyObjectByType<MainMenu>();
            Button load = menu.transform.Find("FramePanel/MenuPanel/LoadGameButton").GetComponent<Button>();
            Click(load);
            step++;
            return;
        }

        if (SceneManager.GetActiveScene().name != "Map01" || game == null || game.PlayerFaction == null || !game.PlayerTurn) return;
        DialogManager dialogs = DialogManager.instance;
        if (step == 1)
        {
            Require(dialogs.IsOpen && dialogs.ActiveDialog == dialogs.Dialogs[5], "New games did not receive the King’s orders.");
            CheckProgress(dialogs, 0, 0, 0, 0);
            dialogs.AcknowledgeActive();
            step++;
            return;
        }

        if (step == 9 && Time.frameCount < captureUntilFrame) return;

        if (dialogs.IsOpen)
        {
            if (step != 9 && dialogs.ActiveDialog == dialogs.Dialogs[5] &&
                dialogs.ActiveDialog.NotiText.text.Contains("Royal commission fulfilled"))
            {
                Require(step == 8 && ++completionNotices == 1 && ui.InEurope,
                    "The completion notice repeated or closed the harbor.");
                CheckProgress(dialogs, 3, 50, 50, 50, completed: true);
                ScreenCapture.CaptureScreenshot("Temp/KingQuest_Completed_PlayMode.png");
                captureUntilFrame = Time.frameCount + 5;
                step++;
                return;
            }
            dialogs.AcknowledgeActive();
            return;
        }

        switch (step)
        {
            case 2:
                FoundColony(game, checkPending: true);
                step++;
                break;
            case 3:
                FoundColony(game);
                CheckTownTransfer(game, ui);
                Canvas shell = ui.GetComponentInParent<Canvas>();
                Click(shell.transform.Find("CampaignSaveControls/Actions/King's Orders").GetComponent<Button>());
                CheckProgress(dialogs, 2, 0, 0, 0);
                dialogs.AcknowledgeActive();
                ui.ToggleEuropePanel(true);
                NavalUnit docked = game.GenerateHiddenShip((int)NavalUnitType.Caravel);
                europe.ShipsInEurope.Add(docked);
                ui.RefreshEuropeShips();
                BuySugar(ui, docked);
                step++;
                break;
            case 4:
                OpenPortOrders(ui);
                CheckProgress(dialogs, 2, 0, 0, 0);
                dialogs.AcknowledgeActive();
                NavalUnit ship = europe.ShipsInEurope.Single();
                Sell(ui, ship, 1, 50, rejectWrongStock: true);
                Sell(ui, ship, 2, 50);
                Sell(ui, ship, 3, 49);
                Sell(ui, ship, 0, 10);
                step++;
                break;
            case 5:
                OpenPortOrders(ui);
                CheckProgress(dialogs, 2, 50, 50, 49);
                dialogs.AcknowledgeActive();
                SaveAndOpenMenu(game);
                step++;
                break;
            case 7:
                Require(ui.InEurope, "The saved harbor view was not restored.");
                OpenPortOrders(ui);
                CheckProgress(dialogs, 2, 50, 50, 49);
                dialogs.AcknowledgeActive();
                ui.ToggleEuropePanel(false);
                FoundColony(game);
                ui.ToggleEuropePanel(true);
                OpenPortOrders(ui);
                CheckProgress(dialogs, 3, 50, 50, 49);
                dialogs.AcknowledgeActive();
                Sell(ui, europe.ShipsInEurope.Single(), 3, 1);
                step++;
                break;
            case 8:
                dialogs.PresentTurnNotices();
                break;
            case 9:
                Require(completionNotices == 1, "The completion notice was never shown.");
                SaveAndOpenMenu(game);
                step++;
                break;
            case 11:
                Require(ui.InEurope && completionNotices == 1, "Loading the completed quest changed the saved state.");
                OpenPortOrders(ui);
                CheckProgress(dialogs, 3, 50, 50, 50, completed: true);
                Require(!dialogs.ActiveDialog.NotiText.text.Contains("Royal commission fulfilled"), "Reopening Orders replayed the completion notice.");
                dialogs.AcknowledgeActive();
                Sell(ui, europe.ShipsInEurope.Single(), 3, 2);
                step++;
                break;
            case 12:
                OpenPortOrders(ui);
                CheckProgress(dialogs, 3, 50, 50, 52, completed: true);
                Require(completionNotices == 1, "Trading after completion replayed the notice.");
                File.WriteAllText(Result, "PASSED: live King’s Orders on map and at port; foundations count only after building; " +
                    "purchases, town transfers, unrelated products and rejected drops do not advance sales; actual sales and repeat drops; " +
                    "partial and complete campaigns load via Main Menu without duplicate progress or notices; later sales still count.");
                Finish();
                break;
        }
    }

    private static void FoundColony(GameManager game, bool checkPending = false)
    {
        Hex site = game.AllHexes.Cast<Hex>().First(tile => tile.X > 5 && tile.Y > 5 &&
            tile.HexType != HexType.Ocean && tile.HexType != HexType.Mountains && !tile.HasTown &&
            !game.CheckIfAroundHexHasTown(tile));
        site.ClearForest();
        LandUnit pioneer = game.GenerateHiddenLandUnit((int)LandUnitType.HardyPioneers);
        pioneer.SetupPosition(site);
        pioneer.UnitStatus = UnitStatus.None;
        pioneer.gameObject.SetActive(true);
        int before = game.PlayerFaction.Towns.Count;
        pioneer.BuildSettlement();
        Require(pioneer.UnitStatus == UnitStatus.Building && game.PlayerFaction.Towns.Count == before,
            "Queuing a settlement already counted it as founded.");
        if (checkPending)
        {
            Canvas shell = UIManager.instance.GetComponentInParent<Canvas>();
            Click(shell.transform.Find("CampaignSaveControls/Actions/King's Orders").GetComponent<Button>());
            CheckProgress(DialogManager.instance, 0, 0, 0, 0);
            DialogManager.instance.AcknowledgeActive();
        }
        game.CheckUnitBuildingSettlement(game.PlayerFaction, pioneer);
        game.CheckUnitBuildingSettlement(game.PlayerFaction, pioneer);
        Require(site.HasTown && game.PlayerFaction.Towns.Count == before + 1, "The founding action did not settle exactly once.");
    }

    private static void CheckTownTransfer(GameManager game, UIManager ui)
    {
        Town town = game.PlayerFaction.Towns[0];
        NavalUnit ship = game.GenerateHiddenShip((int)NavalUnitType.Caravel);
        ship.SetupPosition(town.CurHex);
        ship.AddCargo(0, new Cargo(2, 8));
        game.SetupCurrentTown(town);
        Require(ui.IsTownPanelOpen, "The Town Panel did not open for cargo transfer.");
        Drop(ui.CargoSlots[0].CargoDrag, ui.StockSlots[2]);
        Require(town.Warehouse[2] == 8 && ship.CargoList[0].Quantity == 0, "The test cargo was not transferred to the town.");
        ui.ToggleTownPanel(false);
    }

    private static void BuySugar(UIManager ui, NavalUnit ship)
    {
        ui.SelectShipInEurope(ship);
        StockDrag drag = ui.StockSlotsEurope[1].StockDrag;
        PointerEventData pointer = Pointer(drag.gameObject);
        drag.OnBeginDrag(pointer);
        ui.CargoSlotsEurope[1].OnDrop(pointer);
        drag.OnEndDrag(pointer);
        Require(ship.CargoList[1].Quantity > 0, "The test purchase did not settle.");
    }

    private static void Sell(UIManager ui, NavalUnit ship, int product, int amount, bool rejectWrongStock = false)
    {
        Require(ship.AddCargo(0, new Cargo(product, amount)) == 0, "The test hold could not receive the cargo.");
        ui.SelectShipInEurope(ship);
        CargoDrag cargo = ui.CargoSlotsEurope[0].CargoDrag;
        if (rejectWrongStock)
        {
            Drop(cargo, ui.StockSlotsEurope[2]);
            Require(ship.CargoList[0].Quantity == amount, "A rejected drop consumed its cargo.");
            ui.SelectShipInEurope(ship);
            cargo = ui.CargoSlotsEurope[0].CargoDrag;
        }
        Drop(cargo, ui.StockSlotsEurope[product]);
        Require(ship.CargoList[0].Quantity == 0, "The European sale did not settle.");
    }

    private static void Drop(CargoDrag drag, StockSlot target)
    {
        PointerEventData pointer = Pointer(drag.gameObject);
        drag.OnBeginDrag(pointer);
        Require(drag.IsDragging, "The cargo drag did not begin.");
        target.OnDrop(pointer);
        target.OnDrop(pointer);
        drag.OnEndDrag(pointer);
    }

    private static PointerEventData Pointer(GameObject dragged) => new PointerEventData(EventSystem.current)
    {
        pointerDrag = dragged,
        button = PointerEventData.InputButton.Left
    };

    private static void OpenPortOrders(UIManager ui)
    {
        Require(ui.InEurope, "The European harbor is not open.");
        Click(ui.EuropePanel.transform.Find("KingOrders").GetComponent<Button>());
    }

    private static void Click(Button button)
    {
        Require(button.IsActive() && button.IsInteractable(), $"Unavailable button: {button.name}");
        button.onClick.Invoke();
    }

    private static void CheckProgress(DialogManager dialogs, int colonies, int sugar, int tobacco, int cotton, bool completed = false)
    {
        Require(dialogs.IsOpen && dialogs.ActiveDialog == dialogs.Dialogs[5], "The King Dialog did not open.");
        string text = dialogs.ActiveDialog.NotiText.text;
        Require(text.Contains($"Colonies founded   {colonies} / 3") && text.Contains($"Sugar sold   {sugar} / 50") &&
            text.Contains($"Tobacco sold   {tobacco} / 50") && text.Contains($"Cotton sold   {cotton} / 50") &&
            (text.Contains("Your commission is complete.") || text.Contains("Royal commission fulfilled")) == completed,
            "Unexpected King’s Orders progress:\n" + text);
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
