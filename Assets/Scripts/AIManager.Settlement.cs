using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public partial class AIManager
{
    private const int LandingSearchRange = 3;
    private const int InlandSearchRange = 8;

    private static IEnumerator SettlementAction(Unit unit, GameManager game)
    {
        // The initial expedition establishes one colony. Regular AI resumes afterwards.
        if (!unit.Faction.IsEuropean || unit.Faction.Towns.Count != 0) return null;
        if (unit is NavalUnit ship)
        {
            LandUnit founder = ship.Passengers.Find(passenger => CanFoundColony(passenger) &&
                passenger.UnitStatus == UnitStatus.OnBoard && passenger.TransportShip == ship);
            return founder == null ? null : LandExpedition(game, ship, founder);
        }
        if (unit is LandUnit pioneer && CanFoundColony(pioneer) && pioneer.CurHex.HexType != HexType.Ocean)
            return EstablishColony(game, pioneer);
        return null;
    }

    private static bool CanFoundColony(LandUnit pioneer) =>
        pioneer != null && !pioneer.IsDead && pioneer.LandUnitType == LandUnitType.HardyPioneers &&
        pioneer.ToolsNum >= LandUnit.PioneerWorkCost;

    private static IEnumerator LandExpedition(GameManager game, NavalUnit ship, LandUnit founder)
    {
        // Expedition navigation owns the route, so the legacy three-direction steering must not chain moves.
        ship.DestinationHex = null;
        if (!FindLanding(game, ship, founder, out Hex approach, out Hex landing, out Hex site)) yield break;

        yield return TravelTo(game, ship, approach, sea: true);
        if (ship.CurHex != approach || !CanTravel(landing, founder, sea: false)) yield break;

        // Disembark the founder before the escort. Each passenger spends their own movement points.
        var passengers = new List<LandUnit>(ship.Passengers);
        passengers.Remove(founder);
        passengers.Insert(0, founder);
        foreach (LandUnit passenger in passengers)
        {
            if (passenger == null || passenger.IsDead || passenger.UnitStatus != UnitStatus.OnBoard ||
                passenger.TransportShip != ship || !CanTravel(landing, passenger, sea: false)) continue;

            passenger.DestinationHex = null;
            passenger.gameObject.SetActive(true);
            passenger.ShowHideSprite(true);
            game.SelectAiUnit(passenger);
            passenger.PrepareMoveToHex(landing);
            if (!passenger.IsMoving)
            {
                passenger.gameObject.SetActive(false);
                if (passenger == founder) break;
                continue;
            }
            while (passenger.IsMoving) yield return null;
            if (passenger == founder) passenger.DestinationHex = site;
            game.ClearToggleBorder(passenger);
        }
        game.SelectAiUnit(ship);
    }

    private static IEnumerator EstablishColony(GameManager game, LandUnit pioneer)
    {
        Hex site = pioneer.DestinationHex;
        if (site == null || !IsFoundingSite(game, pioneer, site) ||
            !FindNextStep(game, pioneer, site, sea: false, out _))
            site = FindSite(game, pioneer, pioneer.CurHex, InlandSearchRange).Site;

        pioneer.DestinationHex = null;
        if (site == null) yield break;

        yield return TravelTo(game, pioneer, site, sea: false);
        if (pioneer.CurHex != site)
        {
            pioneer.DestinationHex = site;
            yield break;
        }
        if (!IsFoundingSite(game, pioneer, site)) yield break;
        if (site.HasForest)
        {
            pioneer.ClearingLand();
            pioneer.DestinationHex = site;
        }
        else pioneer.BuildSettlement();
    }

    private static IEnumerator TravelTo(GameManager game, Unit unit, Hex goal, bool sea)
    {
        while (unit.CurHex != goal && unit.MovePoint > 0 &&
               FindNextStep(game, unit, goal, sea, out Hex next) && next.MoveCost <= unit.MovePoint)
        {
            unit.PrepareMoveToHex(next);
            if (!unit.IsMoving) yield break;
            while (unit.IsMoving) yield return null;
        }
    }

    private static bool FindLanding(GameManager game, NavalUnit ship, LandUnit founder,
        out Hex approach, out Hex landing, out Hex site)
    {
        approach = landing = site = null;
        int closest = int.MaxValue;
        int bestScore = int.MaxValue;
        var inlandSites = new Dictionary<Hex, (Hex Site, int Score)>();
        foreach (var water in Routes(game, ship, ship.CurHex, sea: true))
        {
            if (approach != null && water.Distance > closest + 2) break;
            foreach (Hex shore in HexCalculator.GetHexAround(game.AllHexes, water.Tile))
            {
                if (!CanTravel(shore, founder, sea: false)) continue;
                if (!inlandSites.TryGetValue(shore, out var choice))
                {
                    choice = FindSite(game, founder, shore, LandingSearchRange);
                    inlandSites.Add(shore, choice);
                }
                if (choice.Site == null) continue;
                int score = water.Distance * 4 + shore.MoveCost + choice.Score;
                if (score >= bestScore) continue;
                if (approach == null) closest = water.Distance;
                bestScore = score;
                approach = water.Tile;
                landing = shore;
                site = choice.Site;
            }
        }
        return approach != null;
    }

    private static (Hex Site, int Score) FindSite(GameManager game, LandUnit pioneer, Hex start, int range)
    {
        Hex best = null;
        int bestScore = int.MaxValue;
        foreach (var route in Routes(game, pioneer, start, sea: false, range))
        {
            Hex tile = route.Tile;
            if (!IsFoundingSite(game, pioneer, tile)) continue;
            int score = route.Distance * 3 + (tile.HasForest ? 5 : 0) - Mathf.Min(8, TerrainYield.Calculate(tile, 0));
            foreach (Hex neighbor in HexCalculator.GetHexAround(game.AllHexes, tile))
                if (neighbor.HexType == HexType.Ocean) { score -= 3; break; }
            if (score >= bestScore) continue;
            best = tile;
            bestScore = score;
        }
        return (best, bestScore);
    }

    private static bool IsFoundingSite(GameManager game, LandUnit pioneer, Hex site)
    {
        if (!CanTravel(site, pioneer, sea: false) || site.HasTown ||
            (site.HasForest && (!LandUnit.CanClearForest(site) || pioneer.ToolsNum < 2 * LandUnit.PioneerWorkCost)))
            return false;

        // Reserve space for settlements already under construction this round.
        foreach (Hex neighbor in HexCalculator.GetHexesWithinRange(game.AllHexes, site, 1))
        {
            if (neighbor.HasTown) return false;
            foreach (Unit unit in neighbor.UnitsInHex)
                if (unit != null && unit != pioneer && !unit.IsDead && unit.UnitStatus == UnitStatus.Building)
                    return false;
        }
        return true;
    }

    private static bool FindNextStep(GameManager game, Unit unit, Hex goal, bool sea, out Hex next)
    {
        foreach (var route in Routes(game, unit, unit.CurHex, sea))
            if (route.Tile == goal)
            {
                next = route.FirstStep;
                return true;
            }
        next = null;
        return false;
    }

    private static IEnumerable<(Hex Tile, Hex FirstStep, int Distance)> Routes(
        GameManager game, Unit unit, Hex start, bool sea, int range = int.MaxValue)
    {
        var visited = new HashSet<Hex> { start };
        var frontier = new Queue<(Hex Tile, Hex FirstStep, int Distance)>();
        frontier.Enqueue((start, null, 0));
        while (frontier.Count > 0)
        {
            var route = frontier.Dequeue();
            yield return route;
            if (route.Distance >= range) continue;
            for (int direction = 0; direction < 6; direction++)
            {
                Hex neighbor = HexCalculator.FindHexByDir(route.Tile, (HexDirection)direction, game.AllHexes);
                if (neighbor != null && visited.Add(neighbor) && CanTravel(neighbor, unit, sea))
                    frontier.Enqueue((neighbor, route.FirstStep ?? neighbor, route.Distance + 1));
            }
        }
    }

    private static bool CanTravel(Hex tile, Unit unit, bool sea)
    {
        if (tile.MoveCost <= 0 || tile.MoveCost > unit.MovePointMax ||
            (sea ? tile.HexType != HexType.Ocean : !LandUnit.IsSettlementTerrain(tile)) ||
            (tile.Town != null && tile.Town.Faction != unit.Faction)) return false;

        foreach (Unit occupant in tile.UnitsInHex)
            if (occupant != null && !occupant.IsDead && occupant.Faction != unit.Faction &&
                occupant.UnitStatus != UnitStatus.OnBoard && occupant.UnitStatus != UnitStatus.Hidden)
                return false;
        return true;
    }
}
