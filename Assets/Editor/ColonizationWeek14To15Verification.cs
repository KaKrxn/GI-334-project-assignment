using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[InitializeOnLoad]
public static class ColonizationWeek14To15Verification
{
    private const string Request = "Temp/ColonizationWeek14To15Test.request";
    private const string Result = "Temp/ColonizationWeek14To15Test.result.txt";
    private const string SessionKey = "Colonization.Week14To15.Verify";
    private const string BackgroundKey = SessionKey + ".Background";
    private static int phase;
    private static double deadline;
    private static NavalUnit ship;
    private static NavalUnit enemy;
    private static LandUnit passenger;
    private static Hex coast;
    private static Hex land;
    private static int captureReadyFrame;

    static ColonizationWeek14To15Verification()
    {
        EditorApplication.update += Tick;
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(SessionKey, false))
            {
                phase = 0;
                deadline = EditorApplication.timeSinceStartup + 95;
                Application.runInBackground = true;
            }
            if (state == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(SessionKey, false))
            {
                Application.runInBackground = SessionState.GetBool(BackgroundKey, false);
                SessionState.EraseBool(SessionKey);
                SessionState.EraseBool(BackgroundKey);
            }
        };
    }

    private static void Tick()
    {
        if (File.Exists(Request) && !File.Exists("Temp/ColonizationEditorRefresh.request") &&
            !File.Exists(ColonizationWeek14To15Setup.Request) && !EditorApplication.isCompiling &&
            !EditorApplication.isUpdating && !EditorApplication.isPlayingOrWillChangePlaymode)
        {
            File.Delete(Request);
            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != "Assets/Scenes/Map01.unity" || scene.isDirty || SceneManager.sceneCount != 1)
            {
                File.WriteAllText(Result, "FAILED: saved Map01 alone is required.");
                return;
            }
            File.WriteAllText(Result, "RUNNING");
            SessionState.SetBool(BackgroundKey, Application.runInBackground);
            SessionState.SetBool(SessionKey, true);
            EditorApplication.isPlaying = true;
            return;
        }
        if (!EditorApplication.isPlaying || EditorApplication.isPaused || !SessionState.GetBool(SessionKey, false)) return;
        try
        {
            if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException($"Phase {phase} did not complete.");
            GameManager game = GameManager.instance;
            DialogManager dialogs = DialogManager.instance;
            if (game == null || dialogs == null || game.Factions == null || game.PlayerFaction == null ||
                game.AllHexes == null || !game.PlayerTurn) return;
            Advance(game, dialogs);
        }
        catch (Exception error)
        {
            File.WriteAllText(Result, "FAILED\n" + error);
            Debug.LogException(error);
            Finish();
        }
    }

    private static void Advance(GameManager game, DialogManager dialogs)
    {
        EuropeManager europe = EuropeManager.instance;
        switch (phase)
        {
            case 0:
                Require(dialogs.HasExplorationEvents, "Exploration scene references are missing.");
                Require(game.LandUnitData.Length == Enum.GetValues(typeof(LandUnitType)).Length &&
                    game.LandUnitData.Select((data, index) => data != null && (int)data.landUnitType == index && data.unitIcon != null).All(ok => ok),
                    "Land unit data has missing or mismatched IDs.");
                if (dialogs.IsOpen) Click(dialogs.ActiveDialog.OkayButton);
                foreach (Faction faction in game.Factions) faction.MetByPlayer = true;
                ship = game.PlayerFaction.Units.OfType<NavalUnit>().First();
                passenger = ship.Passengers.First();
                coast = game.AllHexes.Cast<Hex>().First(h => h != null && h.HexType == HexType.Ocean &&
                    h.X < GameManager.WIDTH - 2 && h.UnitsInHex.Count == 0 &&
                    Neighbors(game, h).Any(IsTownSite) && Neighbors(game, h).Any(IsEmptyOcean));
                land = Neighbors(game, coast).First(IsTownSite);
                Hex origin = Neighbors(game, coast).First(IsEmptyOcean);
                ship.SetupPosition(origin);
                foreach (LandUnit unit in ship.Passengers) unit.SetupPosition(origin);
                ship.MovePoint = 25;
                game.SelectPlayerUnit(ship);
                game.HandleMapOrder(coast);
                Require(ship.IsMoving, "Coast test did not start actual ship movement.");
                phase++;
                break;
            case 1:
                if (ship.IsMoving) return;
                Require(ship.CurHex == coast && dialogs.ActiveDialog != null && dialogs.ActiveDialog.name == "NewLandPanel",
                    "The ship reached the coast without the first discovery panel.");
                if (!VerifyBackground(dialogs.ActiveDialog, "04_Continent_Sighted")) return;
                Click(dialogs.ActiveDialog.OkayButton);
                Require(dialogs.ActiveDialog == dialogs.Dialogs[4] && dialogs.ActiveDialog.NotiText.text.Contains("right-click"),
                    "Discovery did not lead to Scout instructions.");
                Click(dialogs.ActiveDialog.OkayButton);
                passenger.MovePoint = 25;
                game.SelectPlayerUnit(passenger);
                game.HandleMapOrder(land);
                Require(passenger.IsMoving, "Disembarkation did not start.");
                phase++;
                break;
            case 2:
                if (passenger.IsMoving) return;
                Require(passenger.CurHex == land && dialogs.ActiveDialog != null && dialogs.ActiveDialog.name == "LandFirstTimePanel",
                    "The passenger landed without the first landfall panel.");
                if (!VerifyBackground(dialogs.ActiveDialog, "05_First_Landfall")) return;
                Click(dialogs.ActiveDialog.OkayButton);
                Require(dialogs.ActiveDialog == dialogs.Dialogs[6] && dialogs.ActiveDialog.NotiText.text.Contains("Hardy Pioneer"),
                    "Landfall did not lead to Colony instructions.");
                Click(dialogs.ActiveDialog.OkayButton);
                game.CheckFirstCoastDiscovery(coast);
                game.CheckFirstLandfall();
                Require(!dialogs.IsOpen, "A first-time event repeated.");
                VerifyProduction(game);
                phase++;
                break;
            case 3:
                VerifyTrade(game, europe);
                phase++;
                break;
            case 4:
                if (!dialogs.IsOpen) return;
                Require(dialogs.ActiveDialog == dialogs.Dialogs[7] && UIManager.instance.InEurope, "Price notice did not open over the market.");
                Click(dialogs.ActiveDialog.OkayButton);
                VerifySale(game, europe);
                phase = 8;
                break;
            case 8:
                if (!dialogs.IsOpen) return;
                Require(dialogs.ActiveDialog == dialogs.Dialogs[7] && UIManager.instance.InEurope, "Sale price notice did not open over the market.");
                Click(dialogs.ActiveDialog.OkayButton);
                UIManager.instance.ToggleEuropePanel(false);
                int[] stockBefore = europe.EuropeStocks.Select(stock => stock.Quantity).ToArray();
                europe.AdvanceEuropeanMarket();
                for (int i = 0; i < stockBefore.Length; i++)
                    Require(stockBefore[i] - europe.EuropeStocks[i].Quantity is >= 1 and <= 25, "Market consumption outside the manual range.");
                var limits = new EUStock(0, 18, 20, 0);
                limits.RepriceForStock(500);
                Require(limits.BidPrice == 19 && limits.AskPrice == 20, "Market exceeded the manual price cap.");
                phase = 5;
                break;
            case 5:
                if (dialogs.IsOpen)
                {
                    Require(dialogs.ActiveDialog == dialogs.Dialogs[7], "Unexpected report while draining market notices.");
                    Click(dialogs.ActiveDialog.OkayButton);
                    return;
                }
                LandUnit immigrant = europe.AddImmigrant();
                Require(europe.LandUnitsInEurope.Contains(immigrant) && immigrant.CurHex == null &&
                    immigrant.UnitStatus == UnitStatus.Hidden, "Immigrant did not wait off-map at the port.");
                phase++;
                break;
            case 6:
                if (!dialogs.IsOpen) return;
                Require(dialogs.ActiveDialog == dialogs.Dialogs[8] && dialogs.ActiveDialog.NotiText.text.Contains("waiting for passage"),
                    "Immigration notice missing.");
                Click(dialogs.ActiveDialog.OkayButton);
                VerifyWar(game, dialogs);
                phase++;
                break;
            case 7:
                if (game.CombatInProgress) return;
                Require(enemy == null && dialogs.ActiveDialog == dialogs.NavalDialog, "Declared attack did not resolve into its casualty report.");
                Click(dialogs.ActiveDialog.OkayButton);
                File.WriteAllText(Result,
                    "PASSED\n27 unit entries and sprites; real coast ship movement and passenger disembarkation fired the two bound Assignment 12 panels once; both tutorial buttons worked. " +
                    "Fish preview 4 × 2 = 8 matched the field UI and warehouse; wrong specialist stayed at 4. " +
                    "Actual buy and sell drops repriced committed stock after charging the original quote; dismissible Trade reports; per-turn stock consumption 1–25 and price cap 19/20. " +
                    "Immigrant joined Europe and Religious report fired. Actual Hex click cancelled or declared war before combat, then resolved normally.");
                Finish();
                break;
        }
    }

    private static void VerifyProduction(GameManager game)
    {
        game.GenerateTown(game.PlayerFaction, land);
        Town town = land.Town;
        Require(town != null, "Town fixture could not be created.");
        coast.ClearForest();
        coast.ResourceYield = new[] { 4, 0, 0, 0, 0, 0, 0, 0 };
        LandUnit expert = game.GenerateHiddenLandUnit((int)LandUnitType.Fishermen);
        expert.SetupPosition(land);
        expert.UnitStatus = UnitStatus.WorkInField;
        coast.Labor = expert;
        coast.YieldID = -1;
        game.SetupCurrentTown(town);
        UIManager ui = UIManager.instance;
        TerrainSlot field = ui.AreaSlots.First(slot => slot.Hex == coast);
        ui.SelectProfession(field);
        Require(field.NormalYield[0] == 8 && ui.ProfessionPanel.GetComponentsInChildren<TMP_Text>(false)
            .Any(label => label.text == "8 Food"), "The profession chooser did not show 8 Food.");
        ui.SelectYield(0);
        int baseFood = TerrainYield.Calculate(land, 0);
        town.AccumulateToWarehouse();
        Require(field.ActualYield[0] == 8 && town.Warehouse[0] == baseFood + 8, "Preview and warehouse totals disagree.");
        expert.LandUnitType = LandUnitType.Farmers;
        Require(TerrainYield.Calculate(coast, 0) == 4, "A farmer received a fishing bonus.");
        ui.ToggleTownPanel(false);
    }

    private static void VerifyTrade(GameManager game, EuropeManager europe)
    {
        UIManager ui = UIManager.instance;
        NavalUnit trader = game.GenerateHiddenShip(1);
        europe.ShipsInEurope.Add(trader);
        game.PlayerFaction.Money = 5000;
        ui.ToggleEuropePanel(true);
        ui.SelectShipInEurope(trader);
        StockSlot goods = ui.StockSlotsEurope[1];
        EUStock stock = europe.EuropeStocks[1];
        int initialAsk = stock.AskPrice;
        int initialStock = stock.Quantity;
        StockDrag drag = goods.StockDrag;
        var pointer = new PointerEventData(EventSystem.current) { pointerDrag = drag.gameObject };
        // Leave 40 capacity so half of a 100-unit reservation must return.
        trader.AddCargo(0, new Cargo(1, 60));
        stock.Quantity = initialStock - 75;
        drag.OnBeginDrag(pointer);
        Require(drag.IsDragging && stock.Quantity == initialStock - 175, "Market drag did not reserve its 100 units.");
        ui.CargoSlotsEurope[0].OnDrop(pointer);
        drag.OnEndDrag(pointer);
        Require(stock.Quantity == initialStock - 115 && stock.AskPrice == initialAsk + 1 &&
            game.PlayerFaction.Money == 5000 - 40 * initialAsk, "Purchase did not use the quoted price or reprice committed stock.");
    }

    private static void VerifyWar(GameManager game, DialogManager dialogs)
    {
        enemy = game.Factions.Where(faction => faction != game.PlayerFaction).SelectMany(faction => faction.Units)
            .OfType<NavalUnit>().First();
        Hex target = Neighbors(game, coast).First(IsEmptyOcean);
        enemy.SetupPosition(target);
        enemy.Faction.AtPeaceWithPlayer = true;
        ship.Strength = enemy.Strength + 1;
        ship.MovePoint = 25;
        game.SelectPlayerUnit(ship);
        var click = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Right };
        target.OnPointerClick(click);
        Require(dialogs.ActiveDialog == dialogs.Dialogs[2] && !ship.IsMoving && !game.CombatInProgress,
            "Hex click bypassed the peace warning or moved into the enemy tile.");
        Click(dialogs.ActiveDialog.NoButton);
        Require(enemy.Faction.AtPeaceWithPlayer && !game.CombatInProgress && !dialogs.IsOpen, "Cancel changed peace or began combat.");
        target.OnPointerClick(click);
        Click(dialogs.ActiveDialog.YesButton);
        Require(!enemy.Faction.AtPeaceWithPlayer && !game.CombatInProgress, "Declaration did not wait for acknowledgement.");
        Click(dialogs.ActiveDialog.OkayButton);
        Require(game.CombatInProgress && ship.TargetUnit == enemy, "Acknowledgement did not resume the selected attack.");
    }

    private static void VerifySale(GameManager game, EuropeManager europe)
    {
        UIManager ui = UIManager.instance;
        EUStock stock = europe.EuropeStocks[1];
        int previousBid = stock.BidPrice;
        int previousGold = game.PlayerFaction.Money;
        stock.Quantity = 501;
        CargoDrag drag = ui.CargoSlotsEurope[0].CargoDrag;
        var pointer = new PointerEventData(EventSystem.current) { pointerDrag = drag.gameObject };
        drag.OnBeginDrag(pointer);
        ui.StockSlotsEurope[1].OnDrop(pointer);
        Require(stock.Quantity == 601 && stock.BidPrice == previousBid - 1 &&
            game.PlayerFaction.Money == previousGold + 100 * previousBid, "Sale did not settle at the quoted Bid or reprice the surplus.");
    }

    private static System.Collections.Generic.List<Hex> Neighbors(GameManager game, Hex hex)
        => HexCalculator.GetHexAround(game.AllHexes, hex);

    private static bool IsEmptyOcean(Hex hex) => hex.HexType == HexType.Ocean && hex.UnitsInHex.Count == 0;
    private static bool IsTownSite(Hex hex) => hex.HexType != HexType.Ocean && hex.HexType != HexType.Mountains &&
        !hex.HasTown && hex.UnitsInHex.Count == 0;

    private static bool VerifyBackground(Dialog dialog, string file)
    {
        Sprite image = dialog.GetComponent<Image>().sprite;
        Require(image != null && AssetDatabase.GetAssetPath(image) == $"Assets/Textures/ExplorationEvents/{file}.png",
            "The event did not use its Assignment 12 illustration.");
        if (captureReadyFrame == 0)
        {
            ScreenCapture.CaptureScreenshot($"Temp/{file}_Week15.png");
            captureReadyFrame = Time.frameCount + 4;
        }
        if (Time.frameCount < captureReadyFrame) return false;
        captureReadyFrame = 0;
        return true;
    }

    private static void Click(Button button)
    {
        Require(button != null && button.isActiveAndEnabled && button.interactable, "Expected an active dialog action.");
        button.onClick.Invoke();
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void Finish()
    {
        Application.runInBackground = SessionState.GetBool(BackgroundKey, false);
        EditorApplication.isPlaying = false;
    }
}
