using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

public partial class GameManager
{
    private CampaignSaveControls saveControls;

    public void SaveGame() => SaveCampaign();

    public void SaveAndReturnToMenu()
    {
        if (SaveCampaign()) SceneManager.LoadScene("MainMenu");
    }

    private bool CampaignActionInProgress =>
        !playerTurn || CombatInProgress || AIManager.instance?.IsRunning == true ||
        DialogManager.instance?.HasUnresolvedNotices == true || EuropeManager.instance?.HasDepartureQuestion == true ||
        UIManager.instance?.HasUnfinishedInteraction == true ||
        factions.Any(side => side.Units.Any(unit => unit != null &&
            (unit.IsMoving || unit is NavalUnit ship && ship.HasBoardingReservations)));

    private bool SaveCampaign()
    {
        if (CampaignActionInProgress || (IndependenceScreenOpen && !declaredIndependence))
        {
            ShowSaveMessage("Finish the current action before saving.");
            return false;
        }

        try
        {
            CampaignStorage.Write(CaptureCampaign());
            ShowSaveMessage($"Game saved · Turn {gameTurn}");
            return true;
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
        {
            ShowSaveMessage("Could not write the save file.");
            Debug.LogWarning(error.Message);
            return false;
        }
    }

    private void ShowSaveMessage(string message)
    {
        if (IndependenceScreenOpen) independenceView.ShowSaveMessage(message);
        else saveControls.ShowMessage(message);
    }

    internal static int SaveTile(Hex tile) => tile == null ? -1 : tile.X * HEIGHT + tile.Y;

    private Hex RestoreTile(int index) => index < 0 ? null : allHexes[index / HEIGHT, index % HEIGHT];

    private CampaignSave CaptureCampaign()
    {
        var pieces = new List<CampaignSave.Piece>();
        var ids = new Dictionary<Unit, int>();
        foreach (Faction side in factions)
            foreach (Unit unit in side.Units)
                if (unit != null && !unit.IsDead) ids.Add(unit, ids.Count + 1);
        int Id(Unit unit) => unit != null && ids.TryGetValue(unit, out int id) ? id : 0;

        UIManager ui = UIManager.instance;
        var save = new CampaignSave
        {
            nation = Array.IndexOf(factions, playerFaction), turn = gameTurn, year = year, oceanEdge = oceanEdgeIndex,
            coastDiscovered = coastDiscovered, firstLandfall = firstLandfall, selected = Id(curUnit),
            hexLabels = showingText, randomState = JsonUtility.ToJson(UnityEngine.Random.state),
            tiles = new CampaignSave.Tile[WIDTH * HEIGHT], sides = new CampaignSave.Side[factions.Length],
            europeOpen = ui.InEurope, openTown = TownPanelOpen ? SaveTile(curTown.CurHex) : -1,
            selectedPortShip = Id(ui.InEurope ? ui.SelectedEuropeShip : ui.CurrentShipInPort?.NavalUnit),
            kingSugarSold = kingSugarSold, kingTobaccoSold = kingTobaccoSold, kingCottonSold = kingCottonSold,
            kingQuestCompleted = kingQuestCompleted, declaredIndependence = declaredIndependence
        };
        Camera camera = Camera.main;
        save.cameraPosition = camera.transform.position;
        save.zoom = camera.orthographicSize;
        DialogManager.instance.CaptureMilestones(save);

        for (int i = 0; i < factions.Length; i++)
        {
            Faction side = factions[i];
            save.sides[i] = new CampaignSave.Side
            {
                money = side.Money, met = side.MetByPlayer, peace = side.AtPeaceWithPlayer,
                towns = side.Towns.Select(town => town.CaptureSettlement(Id)).ToArray()
            };
            foreach (Unit unit in side.Units)
            {
                if (Id(unit) == 0) continue;
                var piece = new CampaignSave.Piece
                {
                    side = i, tile = SaveTile(unit.CurHex), destination = SaveTile(unit.DestinationHex),
                    status = (int)unit.UnitStatus, move = unit.MovePoint, strength = unit.Strength,
                    expedition = unit.IsExpeditionUnit,
                    active = unit.gameObject.activeSelf, visible = unit.Visible, shown = unit.UnitSprite.gameObject.activeSelf
                };
                if (unit is NavalUnit ship)
                {
                    piece.naval = true;
                    piece.type = (int)ship.NavalUnitType;
                    piece.passengers = ship.Passengers.Select(passenger => Id(passenger)).ToArray();
                    piece.cargo = ship.CargoList.Select(cargo => new CampaignSave.Hold
                    {
                        product = cargo?.ProductID ?? -1, quantity = cargo?.Quantity ?? 0
                    }).ToArray();
                }
                else if (unit is LandUnit land)
                {
                    piece.type = (int)land.LandUnitType;
                    piece.tools = land.ToolsNum;
                    piece.muskets = land.MusketsNum;
                    piece.horses = land.HorseNum;
                    piece.armed = land.Armed;
                    piece.hasMusket = land.HasMusket;
                    piece.hasHorse = land.HasHorse;
                }
                pieces.Add(piece);
            }
        }

        foreach (Hex tile in allHexes) save.tiles[SaveTile(tile)] = tile.CaptureTile(Id);
        save.units = pieces.ToArray();
        save.europe = EuropeManager.instance.CaptureMarket(Id);
        return save;
    }

    private void RestoreCampaign(CampaignSave save)
    {
        gameTurn = save.turn;
        year = save.year;
        oceanEdgeIndex = save.oceanEdge;
        playerTurn = true;
        coastDiscovered = save.coastDiscovered;
        firstLandfall = save.firstLandfall;
        kingSugarSold = save.kingSugarSold;
        kingTobaccoSold = save.kingTobaccoSold;
        kingCottonSold = save.kingCottonSold;
        kingQuestCompleted = save.kingQuestCompleted;
        declaredIndependence = save.declaredIndependence;
        DialogManager.instance.RestoreMilestones(save);
        showingText = save.hexLabels;

        for (int x = 0; x < WIDTH; x++)
        for (int y = 0; y < HEIGHT; y++)
        {
            Vector3 position = grid.GetCellCenterWorld(new Vector3Int(x, y));
            Hex tile = Instantiate(hexPrefab, position, Quaternion.identity, hexParent).GetComponent<Hex>();
            tile.RestoreTile(x, y, position, this, save.tiles[x * HEIGHT + y]);
            tile.ToggleAllBasicText(showingText);
            allHexes[x, y] = tile;
        }

        // IDs follow the saved faction roster order. Rebuild objects before linking them.
        var units = new Unit[save.units.Length + 1];
        for (int i = 0; i < save.units.Length; i++)
            units[i + 1] = RestorePiece(save.units[i]);

        for (int i = 0; i < save.units.Length; i++)
        {
            if (units[i + 1] is not NavalUnit ship) continue;
            foreach (int passenger in save.units[i].passengers)
            {
                var land = (LandUnit)units[passenger];
                land.TransportShip = ship;
                land.transform.SetParent(ship.PassengerParent.transform, false);
                land.transform.localPosition = Vector3.zero;
                ship.Passengers.Add(land);
            }
        }

        foreach (Hex tile in allHexes)
        {
            CampaignSave.Tile state = save.tiles[SaveTile(tile)];
            tile.Labor = units[state.worker];
            tile.UnitsInHex.Clear();
            foreach (int occupant in state.occupants) tile.UnitsInHex.Add(units[occupant]);
        }

        for (int i = 0; i < factions.Length; i++)
        {
            Faction side = factions[i];
            CampaignSave.Side state = save.sides[i];
            side.Money = state.money;
            side.MetByPlayer = state.met;
            side.AtPeaceWithPlayer = state.peace;
            foreach (CampaignSave.Settlement settlement in state.towns)
            {
                Hex tile = RestoreTile(settlement.tile);
                GenerateTown(side, tile);
                tile.Town.RestoreSettlement(settlement, units);
            }
        }

        EuropeManager.instance.RestoreMarket(save.europe, units);
        curUnit = units[save.selected];
        if (curUnit != null && curUnit.CurHex != null && curUnit.gameObject.activeSelf)
        {
            curUnit.SetUnitToFrontLayerOrder();
            FocusPlayerUnit(curUnit);
        }

        UIManager ui = UIManager.instance;
        var portShip = (NavalUnit)units[save.selectedPortShip];
        if (save.europeOpen)
        {
            ui.ToggleEuropePanel(true);
            if (portShip != null) ui.SelectShipInEurope(portShip);
        }
        else if (save.openTown >= 0)
        {
            curTown = RestoreTile(save.openTown).Town;
            ui.SetupCurrentTown(curTown.CurHex, HexCalculator.GetHexAroundToArray(allHexes, curTown.CurHex), boardWaitingUnits: false);
            ui.ToggleTownPanel(true);
            if (portShip != null)
                ui.SelectShipInPort(ui.AllShipIcons.Select(icon => icon.GetComponent<ShipInPort>())
                    .FirstOrDefault(icon => icon.NavalUnit == portShip));
        }
        ui.UpdateMoneyTexts();

        Camera camera = Camera.main;
        camera.transform.position = save.cameraPosition;
        camera.orthographicSize = save.zoom;
        UnityEngine.Random.state = JsonUtility.FromJson<UnityEngine.Random.State>(save.randomState);
    }

    private Unit RestorePiece(CampaignSave.Piece state)
    {
        Faction side = factions[state.side];
        GameObject obj = Instantiate(state.naval ? navalUnitPrefab : landUnitPrefab, side.UnitParent);
        Unit unit;
        if (state.naval)
        {
            var ship = obj.GetComponent<NavalUnit>();
            NavalUnitData special = state.expedition ? side.Expedition?.ship : null;
            ship.UnitInit(this, side, special != null ? special : navalUnitData[state.type]);
            ship.IsExpeditionUnit = special != null;
            foreach (CampaignSave.Hold hold in state.cargo)
                ship.CargoList.Add(hold.product < 0 ? null : new Cargo(hold.product, hold.quantity));
            unit = ship;
        }
        else
        {
            var land = obj.GetComponent<LandUnit>();
            LandUnitData special = state.expedition ? side.Expedition?.landUnit : null;
            land.UnitInit(this, side, special != null ? special : landUnitData[state.type]);
            land.IsExpeditionUnit = special != null;
            land.ToolsNum = state.tools;
            land.MusketsNum = state.muskets;
            land.HorseNum = state.horses;
            land.Armed = state.armed;
            land.HasMusket = state.hasMusket;
            land.HasHorse = state.hasHorse;
            unit = land;
        }

        Hex tile = RestoreTile(state.tile);
        if (tile != null) unit.SetupPosition(tile);
        unit.DestinationHex = RestoreTile(state.destination);
        unit.UnitStatus = (UnitStatus)state.status;
        unit.MovePoint = state.move;
        unit.Strength = state.strength;
        unit.Visible = state.visible;
        unit.ShowHideSprite(state.shown);
        obj.SetActive(state.active);
        side.Units.Add(unit);
        return unit;
    }
}
