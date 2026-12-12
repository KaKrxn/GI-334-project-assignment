using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public partial class UIManager
{
    [Header("Week 10–11 Europe")]
    [SerializeField] private GameObject cargoDragPrefab;
    [SerializeField] private GameObject shipDragPrefab;
    [SerializeField] private GameObject europePanel;
    [SerializeField] private Transform toEuropeShipsParent;
    [SerializeField] private Transform fromEuropeShipsParent;
    [SerializeField] private Transform europePortShipsParent;
    [SerializeField] private StockSlot[] stockSlotsEurope;
    [SerializeField] private CargoSlot[] cargoSlotsEurope;
    [SerializeField] private TMP_Text moneyText;
    [SerializeField] private TMP_Text moneyEuropeText;
    [SerializeField] private TMP_Text europeTitle;
    [SerializeField] private TMP_Text europeStatus;
    private TMP_Text immigrationProgress;
    private TMP_Text customsRevenue;
    private TMP_Text marketQuote;
    private StockSlot hoveredMarketSlot;
    private const string MarketPriceLegend = "MARKET PRICES · Sell / Buy · Gold per unit";
    private UnityEngine.UI.Button kingOrdersButton;
    [SerializeField] private NavalUnit selectedEuropeShip;
    private readonly List<GameObject> allShipToEuropeIcons = new List<GameObject>();
    private readonly List<GameObject> allShipFromEuropeIcons = new List<GameObject>();
    private readonly List<GameObject> allShipInEuropeIcons = new List<GameObject>();
    public bool InEurope { get { return europePanel != null && europePanel.activeSelf; } }
    public bool HasEuropeConfiguration { get { return europePanel != null && cargoDragPrefab != null && shipDragPrefab != null && stockSlotsEurope != null && stockSlotsEurope.Length == 16 && cargoSlotsEurope != null && cargoSlotsEurope.Length == 6; } }
    public GameObject EuropePanel { get { return europePanel; } }
    public GameObject ShipDragPrefab { get { return shipDragPrefab; } }
    public StockSlot[] StockSlotsEurope { get { return stockSlotsEurope; } }
    public CargoSlot[] CargoSlotsEurope { get { return cargoSlotsEurope; } }
    public NavalUnit SelectedEuropeShip { get { return selectedEuropeShip; } }
    public List<GameObject> AllShipInEuropeIcons { get { return allShipInEuropeIcons; } }
    public List<GameObject> AllShipToEuropeIcons { get { return allShipToEuropeIcons; } }
    public List<GameObject> AllShipFromEuropeIcons { get { return allShipFromEuropeIcons; } }
    private void ApplyEuropeTheme()
    {
        if (!HasEuropeConfiguration) return;
        var harborHeading = europePanel.transform.Find("NamePanel/HarborTitleCard/Title")?.GetComponent<TMP_Text>();
        if (harborHeading != null)
        {
            MenuControls.Fit(harborHeading, 38, 48, MenuControls.Gold);
            harborHeading.fontStyle = FontStyles.Bold;
        }
        if (europeStatus != null) MenuControls.Fit(europeStatus, 20, 25, MenuControls.Cream);
        if (moneyEuropeText != null) moneyEuropeText.color = MenuControls.Gold;

        Transform actions = europePanel.transform.Find("ButtonPanel");
        foreach (Button button in europePanel.GetComponentsInChildren<Button>(true))
            if (button.transform.parent == actions || button.name == "ExitButton")
                MenuControls.StyleButton(button, primary: button.name == "RECRUITButton");

        RectTransform priceBar = MenuControls.Box(europePanel.transform, "MarketPriceBar",
            new Vector2(-536, -390), new Vector2(848, 38));
        MenuControls.Paint(priceBar, MenuControls.Ink, false);
        marketQuote = MenuControls.Label(priceBar, "MarketQuote", MarketPriceLegend, Vector2.zero,
            new Vector2(820, 36), 25, TextAlignmentOptions.Center);
        MenuControls.Fit(marketQuote, 20, 25, MenuControls.Gold);

        for (int i = 0; i < stockSlotsEurope.Length; i++)
        {
            StockSlot slot = stockSlotsEurope[i];
            var product = slot.transform.Find("ProductName")?.GetComponent<TMP_Text>();
            if (product == null) continue;
            product.rectTransform.anchoredPosition = new Vector2(0, -8);
            product.rectTransform.sizeDelta = new Vector2(114, 25);
            MenuControls.Fit(product, 17, 21, MenuControls.Gold);

            slot.Image.rectTransform.anchoredPosition = new Vector2(0, 28);
            slot.Image.rectTransform.sizeDelta = new Vector2(46, 46);
            slot.StockText.rectTransform.anchoredPosition = new Vector2(0, -39);
            slot.StockText.rectTransform.sizeDelta = new Vector2(114, 34);
            slot.StockText.fontStyle = FontStyles.Bold;
            MenuControls.Fit(slot.StockText, 24, 31, MenuControls.Cream);

            Image cell = slot.GetComponent<Image>();
            cell.color = i % 2 == 0 ? MenuControls.Ink : MenuControls.Teal;
        }
    }

    public void CheckEuropePanel() { ToggleEuropePanel(!InEurope); }
    public void ToggleEuropePanel(bool show)
    {
        if (!HasEuropeConfiguration) return;
        if (show && (GameManager.instance == null || !GameManager.instance.PlayerTurn || GameManager.instance.IndependenceScreenOpen || GameManager.instance.CombatInProgress || (DialogManager.instance != null && DialogManager.instance.IsOpen))) return;
        CancelTradeDrags(); CancelShipDrags();
        CloseUnitMenus(); ClearEuropeUnitIcons();
        ClearEuropeIcons(); DisableCargoSet(cargoSlotsEurope); selectedEuropeShip = null;
        SetMarketHover(null);
        if (!show) { europePanel.SetActive(false); return; }
        if (IsTownPanelOpen) ToggleTownPanel(false);
        ConfigureRecruitment();
        europePanel.SetActive(true);
        if (kingOrdersButton == null)
            kingOrdersButton = MenuControls.Button(europePanel.transform, "KingOrders", "King's Orders",
                new Vector2(654, 515), new Vector2(214, 40), () => DialogManager.instance?.ReviewKingQuest());
        europeTitle.text = GameManager.instance.PlayerFaction.Nation + " / Europe / Year " + GameManager.instance.Year;
        SetEuropeStatus("Drag goods to buy or sell. Drag a docked ship to BOUND FOR NEW WORLD to sail.");
        for (int i = 0; i < stockSlotsEurope.Length; i++) stockSlotsEurope[i].StockInitEurope(i);
        RefreshEuropeShips(); SetupUnitDragInEuropePort(); UpdateMoneyTexts();
    }
    private void RefreshImmigrationProgress()
    {
        if (immigrationProgress == null)
            immigrationProgress = MenuControls.Label(europePanel.transform, "ImmigrationProgress", "",
                new Vector2(-113, 515), new Vector2(510, 44), 21, TextAlignmentOptions.Center);
        immigrationProgress.text = $"Immigration · {EuropeManager.instance.ImmigrationCrosses} / {EuropeManager.CrossesPerImmigrant} Crosses";
    }
    internal void SetMarketHover(StockSlot slot)
    {
        hoveredMarketSlot = slot;
        UpdateMarketQuote();
    }

    internal void ClearMarketHover(StockSlot slot)
    {
        if (hoveredMarketSlot == slot) SetMarketHover(null);
    }

    private void UpdateMarketQuote()
    {
        if (marketQuote == null) return;
        if (hoveredMarketSlot == null)
        {
            marketQuote.text = MarketPriceLegend;
            return;
        }
        int id = hoveredMarketSlot.ProductId;
        EUStock stock = EuropeManager.instance.EuropeStocks[id];
        string name = GameManager.instance.ProductData[id].DisplayName;
        marketQuote.text = $"<b>{name}</b>    ·    Sell for {stock.BidPrice}g / unit before tax    ·    Buy for {stock.AskPrice}g / unit";
    }

    public void RefreshEuropeStocks()
    {
        if (!InEurope) return;
        foreach (StockSlot slot in stockSlotsEurope) slot.UpdateStockText();
        UpdateMarketQuote();
    }
    public void UpdateMoneyTexts()
    {
        if (GameManager.instance == null || GameManager.instance.PlayerFaction == null) return;
        string text = GameManager.instance.PlayerFaction.Money.ToString();
        if (moneyText != null) moneyText.text = text;
        if (moneyEuropeText != null) moneyEuropeText.text = text;
        if (InEurope) RefreshCustomsRevenue();
    }
    private void RefreshCustomsRevenue()
    {
        if (customsRevenue == null)
            customsRevenue = MenuControls.Label(europePanel.transform, "CustomsRevenue", "",
                new Vector2(-625, 515), new Vector2(550, 44), 21, TextAlignmentOptions.Left);
        Town customHouse = EuropeManager.instance.CollectingCustomHouse;
        customsRevenue.text = customHouse == null
            ? "Custom House · Active after founding a colony"
            : $"Custom House · {EuropeManager.CustomsTaxPercent}% sales tax · {customHouse.CustomsTaxCollected}g collected";
    }
    public void SetEuropeStatus(string text) { if (europeStatus != null) europeStatus.text = text; }
    public bool CanSendShip(NavalUnit ship)
    {
        return InEurope && !UnitMenuOpen && GameManager.instance.PlayerTurn && ship != null && !ship.IsMoving && ship.Faction == GameManager.instance.PlayerFaction &&
            EuropeManager.instance.ShipsInEurope.Contains(ship) && !(DialogManager.instance != null && DialogManager.instance.IsOpen);
    }
    public bool IsSelectedCargoShip(NavalUnit ship, bool europe)
    {
        return europe ? CanSendShip(ship) && selectedEuropeShip == ship : IsTownPanelOpen && currentShipInPort != null && currentShipInPort.NavalUnit == ship;
    }
    public bool CanUnloadCargo(CargoDrag drag)
    {
        if (drag == null || drag.Ship == null || UnitMenuOpen || !GameManager.instance.PlayerTurn || IsProfessionPanelOpen || (DialogManager.instance != null && DialogManager.instance.IsOpen)) return false;
        NavalUnit ship = drag.Ship;
        if (ship.Faction != GameManager.instance.PlayerFaction || ship.IsMoving) return false;
        if (InEurope) return IsSelectedCargoShip(ship, true);
        return IsSelectedCargoShip(ship, false) && GameManager.instance.CurTown != null && ship.CurHex == GameManager.instance.CurTown.CurHex;
    }
    public void ToggleStockDragRaycast(bool flag)
    {
        if (stockSlots != null) foreach (StockSlot slot in stockSlots) if (slot != null) slot.ToggleRayCastStockDrag(flag);
        if (stockSlotsEurope != null) foreach (StockSlot slot in stockSlotsEurope) if (slot != null) slot.ToggleRayCastStockDrag(flag);
    }
    public void CancelTradeDrags()
    {
        CancelStockDrags();
        if (stockSlotsEurope != null) foreach (StockSlot slot in stockSlotsEurope) if (slot != null && slot.StockDrag != null) slot.StockDrag.CancelDrag();
        CancelCargoSet(cargoSlots); CancelCargoSet(cargoSlotsEurope); ToggleStockDragRaycast(true);
    }
    private static void CancelCargoSet(CargoSlot[] slots)
    { if (slots != null) foreach (CargoSlot slot in slots) if (slot != null && slot.CargoDrag != null) slot.CargoDrag.CancelDrag(); }
    private void CancelShipDrags()
    { foreach (GameObject obj in allShipInEuropeIcons) if (obj != null && obj.GetComponent<ShipInPort>().ShipDrag != null) obj.GetComponent<ShipInPort>().ShipDrag.CancelDrag(); }
    private static void DisableCargoSet(CargoSlot[] slots)
    { if (slots != null) foreach (CargoSlot slot in slots) if (slot != null) { slot.Clear(); slot.gameObject.SetActive(false); } }
    public void RefreshCargoTexts(NavalUnit ship)
    {
        foreach (CargoSlot[] slots in new[] { cargoSlots, cargoSlotsEurope })
            if (slots != null) foreach (CargoSlot slot in slots) if (slot != null && slot.Ship == ship && slot.CargoDrag != null) slot.CargoDrag.RefreshStored();
    }
    public void UpdateCargoSlots(NavalUnit ship)
    {
        CargoSlot[] slots = InEurope ? cargoSlotsEurope : cargoSlots;
        if (slots == null || cargoDragPrefab == null || ship == null) return;
        CancelCargoSet(slots);
        foreach (CargoSlot slot in slots)
            if (slot.CargoDrag != null) { slot.CargoDrag.gameObject.SetActive(false); Destroy(slot.CargoDrag.gameObject); slot.CargoDrag = null; }
        for (int i = 0; i < slots.Length && i < ship.CargoList.Count && i < ship.CargoHoldNum; i++)
        {
            Cargo stored = ship.CargoList[i];
            if (stored == null || stored.Quantity <= 0 || !slots[i].gameObject.activeSelf) continue;
            GameObject obj = Instantiate(cargoDragPrefab, slots[i].transform); CargoDrag drag = obj.GetComponent<CargoDrag>();
            drag.CargoDragInit(ship, GameManager.instance.ProductData[stored.ProductID].icons[0], i); slots[i].CargoDrag = drag;
        }
    }
    public void SelectShipInEurope(NavalUnit ship)
    {
        if (!CanSendShip(ship)) return;
        CancelTradeDrags(); selectedEuropeShip = ship;
        foreach (GameObject obj in allShipInEuropeIcons) obj.GetComponent<ShipInPort>().SetSelected(obj.GetComponent<ShipInPort>().NavalUnit == ship);
        for (int i = 0; i < cargoSlotsEurope.Length; i++)
        {
            cargoSlotsEurope[i].Clear(); bool enabled = i < ship.CargoHoldNum;
            cargoSlotsEurope[i].gameObject.SetActive(enabled); if (enabled) cargoSlotsEurope[i].SlotInit(ship, i, true);
        }
        UpdateCargoSlots(ship);
    }
    public void RefreshEuropeShips()
    {
        if (!InEurope) return;
        CancelTradeDrags(); CancelShipDrags(); ClearEuropeIcons(); DisableCargoSet(cargoSlotsEurope);
        EuropeManager europe = EuropeManager.instance;
        foreach (ShipInTransit trip in europe.ShipsToEurope) AddEuropeIcon(trip.Ship, toEuropeShipsParent, allShipToEuropeIcons, false, trip.TurnLeft);
        foreach (ShipInTransit trip in europe.ShipsFromEurope) AddEuropeIcon(trip.Ship, fromEuropeShipsParent, allShipFromEuropeIcons, false, trip.TurnLeft);
        foreach (NavalUnit ship in europe.ShipsInEurope) AddEuropeIcon(ship, europePortShipsParent, allShipInEuropeIcons, true, 0);
        if (selectedEuropeShip == null || !europe.ShipsInEurope.Contains(selectedEuropeShip)) selectedEuropeShip = europe.ShipsInEurope.Count > 0 ? europe.ShipsInEurope[0] : null;
        if (selectedEuropeShip != null) SelectShipInEurope(selectedEuropeShip);
    }
    private void AddEuropeIcon(NavalUnit ship, Transform parent, List<GameObject> list, bool drag, int turns)
    {
        if (ship == null) return;
        GameObject obj = Instantiate(shipInPortPrefab, parent); list.Add(obj); ShipInPort icon = obj.GetComponent<ShipInPort>(); icon.UnitInit(ship, drag);
        if (turns > 0) icon.UpdateTurnText(turns);
    }
    private void ClearEuropeIcons()
    {
        foreach (List<GameObject> list in new[] { allShipToEuropeIcons, allShipFromEuropeIcons, allShipInEuropeIcons })
        { foreach (GameObject obj in list) if (obj != null) { obj.SetActive(false); Destroy(obj); } list.Clear(); }
    }
}
