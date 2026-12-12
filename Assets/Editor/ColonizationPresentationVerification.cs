using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class ColonizationPresentationVerification
{
    private const string Request = "Temp/ColonizationPresentationTest.request";
    private const string Result = "Temp/ColonizationPresentationTest.result.txt";
    private const string Active = "Colonization.PresentationTest";
    private static int step;
    private static int nextFrame;
    private static double deadline;
    private static NavalUnit returnedShip;

    static ColonizationPresentationVerification()
    {
        EditorApplication.update += Tick;
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Active, false))
            {
                Application.runInBackground = true;
                step = 0;
                nextFrame = 0;
                deadline = EditorApplication.timeSinceStartup + 100;
            }
            if (state == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(Active, false))
            {
                Application.runInBackground = SessionState.GetBool(Active + ".Background", false);
                SessionState.EraseBool(Active);
                SessionState.EraseBool(Active + ".Background");
            }
        };
    }

    private static void Tick()
    {
        if (File.Exists(Request) && !File.Exists("Temp/ColonizationPresentation.request") &&
            !File.Exists("Temp/ColonizationEditorRefresh.request") && !EditorApplication.isPlayingOrWillChangePlaymode &&
            !EditorApplication.isCompiling && !EditorApplication.isUpdating)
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
        UIManager ui = UIManager.instance;
        DialogManager dialogs = DialogManager.instance;
        EuropeManager europe = EuropeManager.instance;
        switch (step)
        {
            case 0:
                SceneManager.LoadScene("MainMenu");
                step = 1;
                return;
            case 1:
                if (SceneManager.GetActiveScene().name != "MainMenu") return;
                MainMenu menu = Object.FindAnyObjectByType<MainMenu>();
                Require(menu.transform.Find("NameText(TMP)").GetComponent<TMP_Text>().text.Replace("\n", " ") == MainMenu.GameTitle,
                    "The game title did not appear in the live menu.");
                CheckSprite(menu.transform.Find("Background").GetComponent<Image>(), "01_Main_Menu");
                Button start = menu.transform.Find("FramePanel/MenuPanel/NewGameButton").GetComponent<Button>();
                Require(!menu.transform.Find("FramePanel/MenuPanel/LoadGameButton").GetComponent<Button>().interactable,
                    "Load Game should be disabled without a save system.");
                if (!Capture("01_MainMenu")) return;
                start.onClick.Invoke();
                step = 2;
                return;
            case 2:
                if (SceneManager.GetActiveScene().name != "SelectNation") return;
                SelectNation select = Object.FindAnyObjectByType<SelectNation>();
                select.SelectEuropeNation(2);
                select.transform.Find("DownPanel/StartGameButton").GetComponent<Button>().onClick.Invoke();
                Require(select.IntroStep == 0, "Start Game did not begin the intro.");
                step = 3;
                return;
            case 3:
            case 4:
            case 5:
                SelectNation intro = Object.FindAnyObjectByType<SelectNation>();
                int index = step - 3;
                Require(intro.IntroStep == index && intro.IntroPanels[index].activeSelf, "Intro panels advanced out of order.");
                string[] scenes = { "02_Royal_Command", "02_Departure_Splashscreen", "03_Departure" };
                CheckSprite(intro.IntroPanels[index].transform.Find("Image").GetComponent<Image>(), scenes[index]);
                if (!Capture($"0{index+2}_Intro")) return;
                intro.IntroPanels[index].transform.Find("Button").GetComponent<Button>().onClick.Invoke();
                step++;
                return;
            case 6:
                if (SceneManager.GetActiveScene().name != "Map01" || game == null || game.PlayerFaction == null ||
                    dialogs == null || !dialogs.IsOpen) return;
                Require((int)game.PlayerFaction.Nation == 2, "Nation choice was lost on entering the map.");
                string[] roles = { "Naval", null, "Army", null, "Scout", "King", "Colony", "Trade", "Religion" };
                for (int i = 0; i < roles.Length; i++)
                    if (roles[i] != null)
                    {
                        CheckSprite(dialogs.Dialogs[i].CharImage, roles[i] + "_Portrait_Aligned");
                        CheckSprite(dialogs.Dialogs[i].transform.Find("DialogPlate").GetComponent<Image>(), "Dialog_Plate_Transparent");
                    }
                Require(dialogs.ActiveDialog == dialogs.Dialogs[5], "The first Royal advisor was not open.");
                if (!Capture("05_KingDialog")) return;
                Acknowledge(dialogs);
                ui.ToggleEuropePanel(true);
                step++;
                return;
            case 7:
                Require(ui.InEurope && ui.StockSlotsEurope.Length == 16 && ui.StockSlotsEurope.All(slot => slot.Image.sprite != null),
                    "The European market lost one or more live stock slots.");
                Require(ui.StockSlotsEurope.All(slot => slot.GetComponent<Image>().color.b > slot.GetComponent<Image>().color.r &&
                    slot.StockText.fontSizeMax == 31 && slot.transform.Find("ProductName").GetComponent<TMP_Text>().alignment ==
                    TextAlignmentOptions.Center), "The market slot style did not survive the scene reload.");
                CheckSprite(ui.EuropePanel.transform.Find("Background").GetComponent<Image>(), "Harbor_16x9");
                CheckMarketPrices(ui, game);
                if (!Capture("06_EuropeanHarbor")) return;
                var ore = ui.StockSlotsEurope[6];
                ExecuteEvents.Execute(ore.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerEnterHandler);
                step++;
                return;
            case 8:
                if (!Capture("06_MarketQuote")) return;
                ui.ToggleEuropePanel(false);
                ui.ToggleEuropePanel(true);
                Require(ui.EuropePanel.transform.Find("MarketPriceBar/MarketQuote").GetComponent<TMP_Text>().text.Contains("Sell / Buy"),
                    "A hovered quote remained after reopening the port.");
                NavalUnit tradeOnly = game.GenerateHiddenShip(1);
                tradeOnly.AddCargo(0, new Cargo(1, 2));
                europe.ShipsInEurope.Add(tradeOnly);
                Buy(ui, game, tradeOnly);
                Sell(ui, tradeOnly);
                dialogs.PresentTurnNotices();
                Require(!dialogs.IsOpen || dialogs.ActiveDialog.name != "FirstSalePanel", "A sale without an overseas voyage triggered the story.");
                if (dialogs.IsOpen) Acknowledge(dialogs);
                ui.ToggleEuropePanel(false);
                BuildFirstTown(game);
                step++;
                return;
            case 9:
                Require(dialogs.IsOpen && dialogs.ActiveDialog.name == "FirstColonyPanel", "First completed city did not open the splash.");
                CheckSprite(dialogs.ActiveDialog.GetComponent<Image>(), "06_First_Colony");
                if (!Capture("07_FirstColony")) return;
                Acknowledge(dialogs);
                dialogs.ShowFirstColony();
                Require(!dialogs.IsOpen, "First Colony repeated.");
                returnedShip = game.PlayerFaction.Units.OfType<NavalUnit>().First(ship => ship.CurHex != null);
                returnedShip.AddCargo(0, new Cargo(1, 10));
                europe.QuestionGoToEurope(returnedShip);
                Require(dialogs.IsEuropeQuestion, "The return voyage did not use the live naval dialog.");
                step++;
                return;
            case 10:
                if (!Capture("08_NavalDialog")) return;
                dialogs.ActiveDialog.YesButton.onClick.Invoke();
                for (int turn = 0; turn < EuropeManager.EUROPE_DISTANCE; turn++)
                {
                    game.GameTurn++;
                    europe.UpdateShipInTransitTurn();
                }
                Require(europe.ShipsInEurope.Contains(returnedShip), "The outbound ship did not reach Europe.");
                ui.ToggleEuropePanel(true);
                Sell(ui, returnedShip);
                dialogs.PresentTurnNotices();
                step++;
                return;
            case 11:
                Require(ui.InEurope && dialogs.IsOpen && dialogs.ActiveDialog.name == "FirstSalePanel",
                    "The first sale from a returning ship did not open its splash.");
                CheckSprite(dialogs.ActiveDialog.GetComponent<Image>(), "07_First_European_Sale");
                if (!Capture("09_FirstSale")) return;
                Acknowledge(dialogs);
                Require(ui.InEurope, "Dismissing the sale splash closed the European market.");
                dialogs.ShowFirstExportSale();
                dialogs.PresentTurnNotices();
                Require(!dialogs.IsOpen || dialogs.ActiveDialog.name != "FirstSalePanel", "First Sale repeated.");
                File.WriteAllText(Result, "PASSED\nLive Main Menu title and Start button; all three intro steps; preserved nation selection. " +
                    "Seven advisor portrait/plate bindings; 16 market icons, names and live buy/sell quotes; visual Naval prompt. " +
                    "First actual settlement and first sale from a returning ship each opened the assigned splash once. A local resale did not trigger the scene.");
                Finish();
                return;
        }
    }

    private static void CheckMarketPrices(UIManager ui, GameManager game)
    {
        var pointer = new PointerEventData(EventSystem.current);
        var quote = ui.EuropePanel.transform.Find("MarketPriceBar/MarketQuote").GetComponent<TMP_Text>();
        Require(quote.text.Contains("Sell / Buy"), "The market quote legend is missing.");
        foreach (StockSlot slot in ui.StockSlotsEurope)
        {
            int id = slot.ProductId;
            EUStock stock = EuropeManager.instance.EuropeStocks[id];
            string name = game.ProductData[id].DisplayName;
            TMP_Text label = slot.transform.Find("ProductName").GetComponent<TMP_Text>();
            label.ForceMeshUpdate();
            slot.StockText.ForceMeshUpdate();
            Require(label.text == name && slot.StockText.text == $"{stock.BidPrice}/{stock.AskPrice}" &&
                label.textBounds.size.x <= label.rectTransform.rect.width + 1 &&
                slot.StockText.textBounds.size.x <= slot.StockText.rectTransform.rect.width + 1,
                "The rail did not display current prices for " + name);
            ExecuteEvents.Execute(slot.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            Require(quote.text.Contains(name) && quote.text.Contains($"Sell for {stock.BidPrice}g") &&
                quote.text.Contains($"Buy for {stock.AskPrice}g"), "Missing quote for " + name);
            ExecuteEvents.Execute(slot.gameObject, pointer, ExecuteEvents.pointerExitHandler);
            Require(quote.text.Contains("Sell / Buy"), "The price legend did not return.");
        }
    }

    private static void BuildFirstTown(GameManager game)
    {
        Hex site = game.AllHexes.Cast<Hex>().First(hex => hex.X > 5 && hex.Y > 5 &&
            hex.HexType != HexType.Ocean && hex.HexType != HexType.Mountains && !hex.HasTown &&
            !game.CheckIfAroundHexHasTown(hex));
        site.ClearForest();
        LandUnit pioneer = game.GenerateHiddenLandUnit((int)LandUnitType.HardyPioneers);
        pioneer.SetupPosition(site);
        pioneer.UnitStatus = UnitStatus.None;
        pioneer.gameObject.SetActive(true);
        pioneer.BuildSettlement();
        Require(pioneer.UnitStatus == UnitStatus.Building, "Could not start the first settlement.");
        game.CheckUnitBuildingSettlement(game.PlayerFaction, pioneer);
        Require(site.HasTown, "Founding did not create the town.");
    }

    private static void Buy(UIManager ui, GameManager game, NavalUnit ship)
    {
        ui.SelectShipInEurope(ship);
        StockSlot slot = ui.StockSlotsEurope[6];
        StockDrag drag = slot.StockDrag;
        int price = EuropeManager.instance.EuropeStocks[slot.ProductId].AskPrice;
        int quantity = Math.Min(100, slot.Quantity);
        int gold = game.PlayerFaction.Money;
        var pointer = new PointerEventData(EventSystem.current) { pointerDrag = drag.gameObject };
        drag.OnBeginDrag(pointer);
        Require(drag.IsDragging, "Market stock stopped responding to drag.");
        ui.CargoSlotsEurope[1].OnDrop(pointer);
        Require(ship.CargoList[1].Quantity == quantity && game.PlayerFaction.Money == gold - quantity * price,
            "The market stock was not bought at the displayed buy price.");
    }

    private static void Sell(UIManager ui, NavalUnit ship)
    {
        ui.SelectShipInEurope(ship);
        CargoDrag cargo = ui.CargoSlotsEurope[0].CargoDrag;
        var pointer = new PointerEventData(EventSystem.current) { pointerDrag = cargo.gameObject };
        cargo.OnBeginDrag(pointer);
        Require(cargo.IsDragging, "Cargo sale did not begin.");
        ui.StockSlotsEurope[1].OnDrop(pointer);
        Require(ship.CargoList[0].Quantity == 0, "The attempted sale did not settle.");
    }
    private static bool Capture(string name)
    {
        if (nextFrame == 0)
        {
            ScreenCapture.CaptureScreenshot($"Temp/Presentation_{name}.png");
            nextFrame = Time.frameCount + 5;
            return false;
        }
        if (Time.frameCount < nextFrame) return false;
        nextFrame = 0;
        return true;
    }
    private static void Acknowledge(DialogManager dialogs) => dialogs.ActiveDialog.OkayButton.onClick.Invoke();
    private static void CheckSprite(Image image, string expected)
        => Require(image != null && image.sprite != null && image.sprite.name == expected, "Missing artwork " + expected);
    private static void Require(bool result, string message)
    { if (!result) throw new InvalidOperationException(message); }
    private static void Finish()
    {
        Application.runInBackground = SessionState.GetBool(Active + ".Background", false);
        EditorApplication.isPlaying = false;
    }
}
