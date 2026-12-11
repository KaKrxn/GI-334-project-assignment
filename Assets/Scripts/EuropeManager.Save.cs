using System;
using System.Collections.Generic;
using System.Linq;

public partial class EuropeManager
{
    internal bool HasDepartureQuestion => curShip != null || questions.Count != 0;

    internal CampaignSave.Market CaptureMarket(Func<Unit, int> id)
    {
        CampaignSave.Voyage[] Voyages(IEnumerable<ShipInTransit> trips) => trips.Select(trip =>
            new CampaignSave.Voyage { ship = id(trip.Ship), turns = trip.TurnLeft }).ToArray();

        return new CampaignSave.Market
        {
            lastTurn = lastTransitTurn,
            lastImmigrationTurn = this.lastImmigrationTurn,
            quotes = europeStocks.Select(stock => new CampaignSave.Quote
            { bid = stock.BidPrice, ask = stock.AskPrice, quantity = stock.Quantity }).ToArray(),
            docked = shipsInEurope.Select(ship => id(ship)).ToArray(),
            immigrants = landUnitsInEurope.Select(unit => id(unit)).ToArray(),
            outbound = Voyages(shipsToEurope),
            inbound = Voyages(shipsFromEurope),
            imports = arrivingCargo.Select(entry => new CampaignSave.Import
            {
                ship = id(entry.Key),
                holds = entry.Value.Select(cargo => entry.Key.CargoList.IndexOf(cargo)).Where(index => index >= 0).ToArray()
            }).ToArray()
        };
    }

    internal void RestoreMarket(CampaignSave.Market save, Unit[] units)
    {
        Initialize();
        lastTransitTurn = save.lastTurn;
        lastImmigrationTurn = save.lastImmigrationTurn;
        for (int i = 0; i < save.quotes.Length; i++)
        {
            CampaignSave.Quote quote = save.quotes[i];
            europeStocks[i] = new EUStock(i, quote.bid, quote.ask, quote.quantity);
        }
        foreach (int ship in save.docked) shipsInEurope.Add((NavalUnit)units[ship]);
        foreach (int unit in save.immigrants) landUnitsInEurope.Add((LandUnit)units[unit]);
        foreach (CampaignSave.Voyage trip in save.outbound) shipsToEurope.Add(new ShipInTransit((NavalUnit)units[trip.ship], trip.turns));
        foreach (CampaignSave.Voyage trip in save.inbound) shipsFromEurope.Add(new ShipInTransit((NavalUnit)units[trip.ship], trip.turns));
        foreach (CampaignSave.Import import in save.imports)
        {
            var ship = (NavalUnit)units[import.ship];
            arrivingCargo.Add(ship, new HashSet<Cargo>(import.holds.Select(index => ship.CargoList[index])));
        }
    }
}
