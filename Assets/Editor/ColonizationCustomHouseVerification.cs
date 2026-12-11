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

[InitializeOnLoad]
public static class ColonizationCustomHouseVerification
{
    private const string Request = "Temp/ColonizationCustomHouseTest.request";
    private const string Result = "Temp/ColonizationCustomHouseTest.result.txt";
    private const string Active = "Colonization.CustomHouseVerification";
    private const int Sugar = 1;
    private static string saveDirectory;
    private static double deadline;
    private static int step, captureUntilFrame, savedGold, savedStock;
    private static long savedTax;
    private static string firstReceipt, secondReceipt;

    static ColonizationCustomHouseVerification()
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
        EuropeManager europe = EuropeManager.instance;
        UIManager ui = UIManager.instance;
        if (step == 0)
        {
            saveDirectory = Path.GetFullPath(Path.Combine("Temp", "CustomHouseTest-" + Guid.NewGuid().ToString("N")));
            SetSaveDirectory(saveDirectory);
            Settings.playerNationId = 0;
            SceneManager.LoadScene("Map01");
            step = 1;
            return;
        }

        if (step == 4 || step == 6)
        {
            if (SceneManager.GetActiveScene().name != "MainMenu") return;
            MainMenu menu = UnityEngine.Object.FindAnyObjectByType<MainMenu>();
            Button load = menu.transform.Find("FramePanel/MenuPanel/LoadGameButton").GetComponent<Button>();
            Require(load.IsActive() && load.IsInteractable(), "Main Menu Load Saved Game was unavailable.");
            load.onClick.Invoke();
            step++;
            return;
        }

        if (SceneManager.GetActiveScene().name != "Map01" || game == null || game.PlayerFaction == null || !game.PlayerTurn) return;
        if (DialogManager.instance.IsOpen)
        {
            DialogManager.instance.AcknowledgeActive();
            return;
        }

        switch (step)
        {
            case 1:
                VerifyTrading(game, europe, ui);
                captureUntilFrame = 0;
                step = 2;
                break;
            case 2:
                if (captureUntilFrame == 0)
                {
                    ScreenCapture.CaptureScreenshot("Temp/CustomHouse_Europe_PlayMode.png");
                    captureUntilFrame = Time.frameCount + 5;
                    return;
                }
                if (Time.frameCount < captureUntilFrame) return;
                ui.ToggleEuropePanel(false);
                game.SetupCurrentTown(game.PlayerFaction.Towns[0]);
                BuildingSlot customHouse = ui.BuildingSlots[(int)TownBuilding.CustomHouse];
                Require(ui.IsTownPanelOpen && customHouse.isActiveAndEnabled, "The Town Panel or Custom House card did not open.");
                Require(customHouse.GetComponentsInChildren<TMP_Text>().Any(label => label.text == $"Tax collected: {savedTax}g"),
                    "The Custom House card did not show the office's receipts.");
                captureUntilFrame = Time.frameCount + 5;
                ScreenCapture.CaptureScreenshot("Temp/CustomHouse_Town_PlayMode.png");
                step = 3;
                break;
            case 3:
                if (Time.frameCount < captureUntilFrame) return;
                ui.ToggleEuropePanel(true);
                SaveAndOpenMenu(game);
                step = 4;
                break;
            case 5:
                VerifySavedState(game, europe, ui);
                NavalUnit ship = europe.ShipsInEurope.Single();
                secondReceipt = Sell(game, europe, ui, ship, 17, taxed: true);
                RecordBalances(game, europe);
                SaveAndOpenMenu(game);
                step = 6;
                break;
            case 7:
                VerifySavedState(game, europe, ui);
                File.WriteAllText(Result, "PASSED: untaxed pre-colony sale and purchase; mismatched, overflow and repeated drops; " +
                    "taxed sale and net gold; Custom House card and port receipts; two Main Menu save/load round trips without duplicate tax, goods or gold.\n" +
                    firstReceipt + "\n" + secondReceipt + $"\nFinal customs total: {savedTax}g.");
                Finish();
                break;
        }
    }

    private static void VerifyTrading(GameManager game, EuropeManager europe, UIManager ui)
    {
        NavalUnit ship = game.GenerateHiddenShip((int)NavalUnitType.Caravel);
        europe.ShipsInEurope.Add(ship);
        ui.ToggleEuropePanel(true);
        Sell(game, europe, ui, ship, 10, taxed: false);

        foreach (Hex site in game.AllHexes.Cast<Hex>().Where(hex => !hex.HasTown && hex.HexType != HexType.Ocean &&
            hex.HexType != HexType.Mountains).Take(2))
            game.GenerateTown(game.PlayerFaction, site);

        Require(game.PlayerFaction.Towns.Count == 2, "The test Custom Houses were not created.");
        ui.SelectShipInEurope(ship);
        EUStock food = europe.EuropeStocks[0];
        int gold = game.PlayerFaction.Money;
        int stock = food.Quantity;
        int ask = food.AskPrice;
        StockDrag buy = ui.StockSlotsEurope[0].StockDrag;
        PointerEventData purchase = Pointer(buy.gameObject);
        buy.OnBeginDrag(purchase);
        ui.CargoSlotsEurope[1].OnDrop(purchase);
        buy.OnEndDrag(purchase);
        Require(ship.CargoList[1].Quantity == 100 && game.PlayerFaction.Money == gold - ask * 100 &&
            food.Quantity == stock - 100 && game.PlayerFaction.Towns[0].CustomsTaxCollected == 0,
            "A purchase was taxed or did not settle at the Ask quote.");

        firstReceipt = Sell(game, europe, ui, ship, 21, taxed: true, verifyRejections: true);
        RecordBalances(game, europe);
        CheckPortLabel(ui);
    }

    private static string Sell(GameManager game, EuropeManager europe, UIManager ui, NavalUnit ship, int quantity,
        bool taxed, bool verifyRejections = false)
    {
        Require(ship.AddCargo(0, new Cargo(Sugar, quantity)) == 0, "Fixture could not fill the sugar hold.");
        ui.SelectShipInEurope(ship);
        CargoDrag cargo = ui.CargoSlotsEurope[0].CargoDrag;
        PointerEventData drop = Pointer(cargo.gameObject);
        cargo.OnBeginDrag(drop);
        Require(cargo.IsDragging, "Cargo sale did not start.");
        EUStock market = europe.EuropeStocks[Sugar];
        StockSlot destination = ui.StockSlotsEurope[Sugar];
        Town town = game.PlayerFaction.Towns.FirstOrDefault();
        long previousTax = town != null ? town.CustomsTaxCollected : 0;
        int stock = market.Quantity;
        int gold = game.PlayerFaction.Money;
        int gross = quantity * market.BidPrice;
        int tax = taxed ? gross / 10 : 0;

        if (verifyRejections)
        {
            ui.StockSlotsEurope[0].OnDrop(drop);
            game.PlayerFaction.Money = int.MaxValue;
            destination.OnDrop(drop);
            Require(cargo.IsDragging && cargo.Cargo.Quantity == quantity && market.Quantity == stock &&
                town.CustomsTaxCollected == previousTax && game.PlayerFaction.Money == int.MaxValue,
                "A rejected drop changed cargo, the market, or the tax ledger.");
            game.PlayerFaction.Money = gold;
        }

        destination.OnDrop(drop);
        destination.OnDrop(drop);
        cargo.OnEndDrag(drop);
        Require(ship.CargoList[0].Quantity == 0 && market.Quantity == stock + quantity &&
            game.PlayerFaction.Money == gold + gross - tax, "The sale did not settle exactly once at the net payout.");
        if (taxed)
            Require(tax > 0 && town.CustomsTaxCollected == previousTax + tax &&
                game.PlayerFaction.Towns[1].CustomsTaxCollected == 0, "The first colony did not collect exactly one tax payment.");

        string receipt = $"Sold {quantity} Sugar for {gross}g · Tax {tax}g · Received {gross - tax}g";
        var status = (TMP_Text)new SerializedObject(ui).FindProperty("europeStatus").objectReferenceValue;
        Require(status.text == receipt, "The port receipt did not show the gross, tax and net amounts.");
        return receipt;
    }

    private static PointerEventData Pointer(GameObject dragged) => new PointerEventData(EventSystem.current)
    {
        pointerDrag = dragged,
        button = PointerEventData.InputButton.Left
    };

    private static void RecordBalances(GameManager game, EuropeManager europe)
    {
        savedGold = game.PlayerFaction.Money;
        savedStock = europe.EuropeStocks[Sugar].Quantity;
        savedTax = game.PlayerFaction.Towns[0].CustomsTaxCollected;
    }

    private static void CheckPortLabel(UIManager ui)
    {
        TMP_Text label = ui.EuropePanel.transform.Find("CustomsRevenue").GetComponent<TMP_Text>();
        Require(label.text.Contains($"10% sales tax · {savedTax}g collected"), "The European market did not show the total tax.");
    }

    private static void VerifySavedState(GameManager game, EuropeManager europe, UIManager ui)
    {
        NavalUnit ship = europe.ShipsInEurope.Single();
        Require(ui.InEurope && game.PlayerFaction.Money == savedGold && europe.EuropeStocks[Sugar].Quantity == savedStock &&
            game.PlayerFaction.Towns[0].CustomsTaxCollected == savedTax && game.PlayerFaction.Towns[1].CustomsTaxCollected == 0 &&
            ship.CargoList[0].Quantity == 0 && ship.CargoList[1].Quantity == 100,
            "Loading changed the ledger, gold, market stock, or ship cargo.");
        CheckPortLabel(ui);
    }

    private static void SaveAndOpenMenu(GameManager game)
    {
        game.SaveGame();
        Require(File.Exists(Path.Combine(saveDirectory, "campaign-v1.json")), "The campaign save was not written.");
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
