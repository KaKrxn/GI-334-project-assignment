using System.Collections.Generic;
using UnityEngine;

public partial class EuropeManager : MonoBehaviour
{
    public const int EUROPE_DISTANCE = 3;
    public const int CrossesPerImmigrant = 10;
    public const int CustomsTaxPercent = 10;
    private const int NormalStock = 500;
    public static EuropeManager instance;
    [SerializeField] private List<ShipInTransit> shipsToEurope = new List<ShipInTransit>();
    [SerializeField] private List<ShipInTransit> shipsFromEurope = new List<ShipInTransit>();
    [SerializeField] private List<NavalUnit> shipsInEurope = new List<NavalUnit>();
    [SerializeField] private EUStock[] europeStocks = new EUStock[16];
    [SerializeField] private NavalUnit curShip;
    [SerializeField] private List<LandUnit> landUnitsInEurope = new List<LandUnit>();
    public List<LandUnit> LandUnitsInEurope { get { return landUnitsInEurope; } }
    private readonly Queue<NavalUnit> questions = new Queue<NavalUnit>();
    private readonly Dictionary<NavalUnit, HashSet<Cargo>> arrivingCargo = new Dictionary<NavalUnit, HashSet<Cargo>>();
    private int lastTransitTurn = -1;
    private int lastImmigrationTurn;
    public List<ShipInTransit> ShipsToEurope { get { return shipsToEurope; } }
    public List<ShipInTransit> ShipsFromEurope { get { return shipsFromEurope; } }
    public List<NavalUnit> ShipsInEurope { get { return shipsInEurope; } }
    public EUStock[] EuropeStocks { get { return europeStocks; } }
    public NavalUnit CurShip { get { return curShip; } }
    private void Awake() { instance = this; }
    private void OnDestroy() { if (instance == this) instance = null; }
    public void Initialize()
    {
        shipsToEurope.Clear(); shipsFromEurope.Clear(); shipsInEurope.Clear(); landUnitsInEurope.Clear(); questions.Clear(); curShip = null; lastTransitTurn = -1;
        arrivingCargo.Clear();
        lastImmigrationTurn = 0;
        europeStocks = new EUStock[16];
        for (int i = 0; i < 16; i++) europeStocks[i] = new EUStock(i, GameManager.instance.ProductData[i].startBid, GameManager.instance.ProductData[i].startAsk, NormalStock);
    }
    private bool IsAway(NavalUnit ship)
    {
        if (shipsInEurope.Contains(ship)) return true;
        foreach (ShipInTransit trip in shipsToEurope) if (trip.Ship == ship) return true;
        foreach (ShipInTransit trip in shipsFromEurope) if (trip.Ship == ship) return true;
        return false;
    }
    public bool CanDepart(NavalUnit ship)
    {
        GameManager manager = GameManager.instance;
        return manager != null && manager.PlayerTurn && ship != null && ship.Faction == manager.PlayerFaction &&
            ship.CurHex != null && ship.CurHex.X == GameManager.WIDTH - 1 && ship.CurHex.HexType == HexType.Ocean &&
            !ship.IsMoving && !ship.HasBoardingReservations && !IsAway(ship);
    }
    public void QuestionGoToEurope(NavalUnit ship)
    {
        if (!CanDepart(ship) || curShip == ship || questions.Contains(ship)) return;
        questions.Enqueue(ship); NextQuestion();
    }
    private void NextQuestion()
    {
        if (curShip != null) return;
        while (questions.Count > 0)
        {
            NavalUnit ship = questions.Dequeue(); if (!CanDepart(ship)) continue;
            curShip = ship; CameraController.instance.MoveCamera(ship.CurPos);
            DialogManager.instance.GoToEuropeQuestion(); break;
        }
    }
    public void DeclineGoToEurope() { curShip = null; NextQuestion(); }
    public void AllowToGoToEurope()
    {
        NavalUnit ship = curShip; curShip = null;
        if (CanDepart(ship))
        {
            GameManager manager = GameManager.instance;
            if (UIManager.instance != null) UIManager.instance.CheckActiveUIPanel();
            Hex departure = ship.CurHex;
            departure.UnitsInHex.Remove(ship); ship.CurHex = null; ship.ToggleBorder(false, Color.green);
            foreach (LandUnit passenger in ship.Passengers)
            {
                if (passenger.CurHex != null) passenger.CurHex.UnitsInHex.Remove(passenger);
                passenger.CurHex = null; passenger.gameObject.SetActive(false);
            }
            ship.gameObject.SetActive(false); shipsToEurope.Add(new ShipInTransit(ship, EUROPE_DISTANCE));
            manager.RefreshFogAfterDeparture(ship, departure);
            if (manager.CurUnit == ship || (manager.CurUnit is LandUnit land && land.TransportShip == ship)) manager.CurUnit = null;
            manager.SelectPlayerFirstUnit();
        }
        NextQuestion();
    }
    public void AllowToGoToNewWorld(NavalUnit ship)
    {
        if (UIManager.instance == null || !UIManager.instance.CanSendShip(ship)) return;
        UIManager.instance.CancelTradeDrags();
        CheckIfPassengerInEuropeReadyToBoardShip(ship);
        arrivingCargo.Remove(ship);
        shipsInEurope.Remove(ship); shipsFromEurope.Add(new ShipInTransit(ship, EUROPE_DISTANCE));
        UIManager.instance.RefreshEuropeShips();
    }
    public void UpdateShipInTransitTurn()
    {
        GameManager manager = GameManager.instance;
        if (!manager.PlayerTurn || lastTransitTurn == manager.GameTurn) return;
        lastTransitTurn = manager.GameTurn;
        for (int i = shipsToEurope.Count - 1; i >= 0; i--)
        {
            ShipInTransit trip = shipsToEurope[i]; trip.TurnLeft--;
            if (trip.TurnLeft > 0) continue;
            if (trip.Ship != null && !shipsInEurope.Contains(trip.Ship))
            {
                shipsInEurope.Add(trip.Ship);
                var carriedGoods = new HashSet<Cargo>();
                foreach (Cargo cargo in trip.Ship.CargoList)
                    if (cargo != null && cargo.Quantity > 0) carriedGoods.Add(cargo);
                arrivingCargo[trip.Ship] = carriedGoods;
                foreach (LandUnit passenger in trip.Ship.Passengers)
                {
                    passenger.TransportShip = null; passenger.UnitStatus = UnitStatus.None;
                    passenger.transform.SetParent(manager.PlayerFaction.UnitParent, true);
                    passenger.gameObject.SetActive(false);
                    if (!landUnitsInEurope.Contains(passenger)) landUnitsInEurope.Add(passenger);
                }
                trip.Ship.Passengers.Clear();
            }
            shipsToEurope.RemoveAt(i);
        }
        for (int i = shipsFromEurope.Count - 1; i >= 0; i--)
        {
            ShipInTransit trip = shipsFromEurope[i]; trip.TurnLeft--;
            if (trip.TurnLeft > 0) continue;
            if (trip.Ship != null) manager.CheckToGenerateShipFromEurope(trip.Ship);
            shipsFromEurope.RemoveAt(i);
        }
    }
    public int BuyCargo(NavalUnit ship, int hold, Cargo offered)
    {
        if (offered == null || UIManager.instance == null || !UIManager.instance.CanSendShip(ship) || offered.ProductID < 0 || offered.ProductID >= 16) return 0;
        Faction player = GameManager.instance.PlayerFaction; EUStock stock = europeStocks[offered.ProductID];
        int quantity = Mathf.Min(offered.Quantity, stock.AskPrice > 0 ? player.Money / stock.AskPrice : offered.Quantity);
        if (quantity <= 0) { UIManager.instance.SetEuropeStatus("Not enough gold."); return 0; }
        int accepted = quantity - ship.AddCargo(hold, new Cargo(offered.ProductID, quantity));
        player.Money -= accepted * stock.AskPrice;
        UIManager.instance.UpdateMoneyTexts();
        UIManager.instance.SetEuropeStatus(accepted > 0 ? "Bought " + accepted + " " + GameManager.instance.ProductData[offered.ProductID].productName + "." : "This hold cannot accept that cargo.");
        return accepted;
    }
    public void CheckIfPassengerInEuropeReadyToBoardShip(NavalUnit ship)
    {
        if (!shipsInEurope.Contains(ship)) return;
        int goods = 0; foreach (Cargo cargo in ship.CargoList) if (cargo != null && cargo.Quantity > 0) goods++;
        for (int i = 0; i < landUnitsInEurope.Count && ship.Passengers.Count + goods < ship.CargoHoldNum;)
        {
            LandUnit unit = landUnitsInEurope[i];
            if (unit == null || unit.IsDead) { landUnitsInEurope.RemoveAt(i); continue; }
            if (unit.UnitStatus != UnitStatus.ToBoard) { i++; continue; }
            unit.UnitStatus = UnitStatus.OnBoard; unit.TransportShip = ship;
            unit.transform.SetParent(ship.PassengerParent.transform, false); unit.transform.localPosition = Vector3.zero;
            ship.Passengers.Add(unit); unit.gameObject.SetActive(false); landUnitsInEurope.RemoveAt(i);
        }
        UIManager.instance.SetupUnitDragInEuropePort();
    }
    internal Town CollectingCustomHouse
    {
        get
        {
            // Towns retain their founding order in campaign saves.
            foreach (Town town in GameManager.instance.PlayerFaction.Towns)
                if (town != null && town.BuildingLevel(TownBuilding.CustomHouse) > 0) return town;
            return null;
        }
    }

    public bool SellCargo(CargoDrag drag, StockSlot destination)
    {
        if (drag == null || !drag.IsDragging || !destination.InEurope || !UIManager.instance.CanUnloadCargo(drag) || drag.Cargo.ProductID != destination.ProductId) return false;
        Cargo cargo = drag.Cargo;
        int quantity = cargo.Quantity;
        if (quantity <= 0) return false;

        GameManager game = GameManager.instance;
        Faction player = game.PlayerFaction;
        EUStock stock = europeStocks[cargo.ProductID];
        Town customHouse = CollectingCustomHouse;
        long gross = (long)quantity * stock.BidPrice;
        long tax = customHouse == null ? 0 : gross * CustomsTaxPercent / 100;
        long net = gross - tax;
        long total = player.Money + net;
        if (total > int.MaxValue || (long)stock.Quantity + quantity > int.MaxValue) return false;
        if (customHouse != null && tax > long.MaxValue - customHouse.CustomsTaxCollected) return false;

        stock.Quantity += quantity;
        player.Money = (int)total;
        customHouse?.CollectCustomsTax(tax);
        drag.AcceptAll();
        if (arrivingCargo.TryGetValue(drag.Ship, out var broughtFromMap) && drag.HoldId >= 0 &&
            drag.HoldId < drag.Ship.CargoList.Count && broughtFromMap.Remove(drag.Ship.CargoList[drag.HoldId]) &&
            DialogManager.instance != null) DialogManager.instance.ShowFirstExportSale();
        string product = game.ProductData[cargo.ProductID].productName;
        UIManager.instance.SetEuropeStatus($"Sold {quantity} {product} for {gross}g · Tax {tax}g · Received {net}g");
        UIManager.instance.UpdateMoneyTexts();
        RefreshMarketPrice(cargo.ProductID);
        game.RecordKingQuestSale(cargo.ProductID, quantity);
        return true;
    }

    private string RepriceStock(int id)
    {
        EUStock stock = europeStocks[id];
        if (!stock.RepriceForStock(NormalStock)) return null;
        string product = GameManager.instance.ProductData[id].productName;
        return $"{product}: {stock.BidPrice}/{stock.AskPrice}";
    }

    public void RefreshMarketPrice(int id)
    {
        string change = RepriceStock(id);
        if (change == null) return;
        if (UIManager.instance != null) UIManager.instance.RefreshEuropeStocks();
        if (DialogManager.instance != null) DialogManager.instance.ShowMarketReport("New European market price (Bid/Ask)\n" + change);
    }

    public void AdvanceEuropeanMarket()
    {
        var changes = new List<string>();
        for (int id = 0; id < europeStocks.Length; id++)
        {
            europeStocks[id].Quantity -= Random.Range(1, 26);
            string change = RepriceStock(id);
            if (change != null) changes.Add(change);
        }
        if (changes.Count == 0) return;
        if (UIManager.instance != null) UIManager.instance.RefreshEuropeStocks();
        if (DialogManager.instance != null)
            for (int start = 0; start < changes.Count; start += 5)
                DialogManager.instance.ShowMarketReport("New European market prices (Bid/Ask)\n" +
                    string.Join("\n", changes.GetRange(start, Mathf.Min(5, changes.Count - start))));
    }

    public long ImmigrationCrosses
    {
        get
        {
            Faction player = GameManager.instance?.PlayerFaction;
            if (player == null) return 0;
            long available = 0;
            foreach (Town town in player.Towns)
                if (town != null) available += Mathf.Max(0, town.CrossNum);
            return available;
        }
    }

    public void AdvanceImmigration()
    {
        GameManager game = GameManager.instance;
        if (game == null || game.PlayerFaction == null || game.GameTurn <= lastImmigrationTurn) return;
        lastImmigrationTurn = game.GameTurn;

        if (ImmigrationCrosses >= CrossesPerImmigrant)
        {
            int remaining = CrossesPerImmigrant;
            foreach (Town town in game.PlayerFaction.Towns)
            {
                if (town == null || town.CrossNum <= 0) continue;
                int contribution = Mathf.Min(remaining, town.CrossNum);
                town.CrossNum -= contribution;
                remaining -= contribution;
                if (remaining == 0) break;
            }

            AddWaitingImmigrant((int)LandUnitType.FreeColonists, supportedByCrosses: true);
        }

        if (Random.value < .10f) AddImmigrant();
    }

    internal LandUnit TryEnlistLandUnit(int id)
    {
        GameManager game = GameManager.instance;
        if (game == null || !game.PlayerTurn || !game.CheckLandUnitPriceAndMoney(id)) return null;
        LandUnit unit = game.GenerateHiddenLandUnit(id);
        landUnitsInEurope.Add(unit);
        game.PlayerFaction.Money -= game.LandUnitData[id].price;
        return unit;
    }

    public LandUnit AddImmigrant()
    {
        GameManager game = GameManager.instance;
        var candidates = new List<int>();
        for (int id = 0; id < game.LandUnitData.Length; id++)
        {
            LandUnitData data = game.LandUnitData[id];
            if (data != null && data.landUnitType != LandUnitType.PlainIndians &&
                data.landUnitType != LandUnitType.TropicalIndians) candidates.Add(id);
        }
        int unitId = candidates.Count == 0 ? (int)LandUnitType.FreeColonists : candidates[Random.Range(0, candidates.Count)];
        return AddWaitingImmigrant(unitId, supportedByCrosses: false);
    }

    private LandUnit AddWaitingImmigrant(int unitId, bool supportedByCrosses)
    {
        LandUnit unit = GameManager.instance.GenerateHiddenLandUnit(unitId);
        landUnitsInEurope.Add(unit);
        if (UIManager.instance != null && UIManager.instance.InEurope)
            UIManager.instance.SetupUnitDragInEuropePort();
        if (DialogManager.instance != null)
            DialogManager.instance.ShowImmigrantArrival(unit.UnitName, supportedByCrosses);
        return unit;
    }
    public void UpdateEuropePrice(int id, int increment)
    {
        if (id < 0 || id >= europeStocks.Length || europeStocks[id] == null) return;
        europeStocks[id].UpdatePrice(increment); if (UIManager.instance != null) UIManager.instance.RefreshEuropeStocks();
    }
}
