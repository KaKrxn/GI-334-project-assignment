using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public partial class GameManager
{
    [SerializeField] private Unit winner;
    [SerializeField] private Unit loser;
    [SerializeField] private Faction curForeignFaction;
    public Faction CurForeignFaction { get { return curForeignFaction; } set { curForeignFaction = value; } }
    public bool CombatInProgress { get; private set; }
    public Unit Winner { get { return winner; } }
    public Unit Loser { get { return loser; } }
    public static bool AttackerWins(int attackerStrength, int defenderStrength)
    { return attackerStrength == defenderStrength ? Random.Range(0,2) == 0 : attackerStrength > defenderStrength; }
    public bool CanStartCombat(Unit attacker, Unit defender)
    {
        if (CombatInProgress || DialogManager.instance == null || !DialogManager.instance.HasWeek12Configuration ||
            !IsCombatOccupant(attacker) || !IsCombatOccupant(defender) || attacker.UnitType != defender.UnitType ||
            attacker.Faction == defender.Faction || attacker.IsMoving || defender.IsMoving ||
            attacker.UnitStatus != UnitStatus.None ||
            (attacker is NavalUnit attackingShip && attackingShip.HasBoardingReservations) ||
            (defender is NavalUnit defendingShip && defendingShip.HasBoardingReservations) ||
            attacker.CurHex == null || defender.CurHex == null || !CheckIfHexIsAdjacent(attacker.CurHex,defender.CurHex) || defender.CurHex.MoveCost > attacker.MovePoint) return false;
        if (attacker.Faction == playerFaction) return playerTurn && !MapInputBlocked && attacker == curUnit;
        return !playerTurn && AIManager.instance != null && AIManager.instance.IsRunning && attacker == curAiUnit &&
            (defender.Faction != playerFaction || !attacker.Faction.AtPeaceWithPlayer);
    }

    private static bool IsCombatOccupant(Unit unit) => unit != null && !unit.IsDead && unit.Faction != null &&
        unit.UnitStatus != UnitStatus.Hidden && unit.UnitStatus != UnitStatus.OnBoard;

    public void StartCombat(Unit attacker, Unit defender)
    {
        if (!CanStartCombat(attacker,defender)) return;
        if (attacker.Faction == playerFaction && defender.Faction.AtPeaceWithPlayer)
        {
            DialogManager.instance.ConfirmWar(attacker, defender);
            return;
        }
        CombatInProgress = true; attacker.TargetUnit = defender; attacker.TargetHex = defender.CurHex;
        int stockade = defender is LandUnit && defender.CurHex.Town != null &&
            defender.CurHex.Town.Faction == defender.Faction ? defender.CurHex.Town.StockadeDefense : 0;
        bool win = AttackerWins(attacker.Strength,defender.Strength + stockade);
        winner = win ? attacker : defender; loser = win ? defender : attacker;
        bool playerInvolved = attacker.Faction == playerFaction || defender.Faction == playerFaction;
        CombatReportKind report = playerInvolved
            ? (attacker.UnitType == UnitType.Naval ? CombatReportKind.Naval : CombatReportKind.Army)
            : (attacker.Faction.MetByPlayer || defender.Faction.MetByPlayer ? CombatReportKind.Scout : CombatReportKind.None);
        if (playerInvolved) DialogManager.instance.CombatAnalysisInit(attacker, defender, stockade);
        StartCoroutine(ResolveCombat(attacker, loser, winner.Faction.Nation + " " + winner.UnitName,
            loser.Faction.Nation + " " + loser.UnitName, report, playerInvolved));
    }

    public void HandleMapOrder(Hex target, Unit clickedUnit = null)
    {
        Unit attacker = curUnit;
        if (!playerTurn || MapInputBlocked || attacker == null || target == null ||
            !CheckIfHexIsAdjacent(attacker.CurHex, target)) return;

        Unit defender = clickedUnit != null && clickedUnit.Faction != playerFaction &&
            clickedUnit.UnitStatus != UnitStatus.OnBoard ? clickedUnit : null;
        bool occupied = false;
        foreach (Unit unit in target.UnitsInHex)
        {
            if (unit == null || unit.IsDead || unit.Faction == playerFaction || unit.UnitStatus == UnitStatus.OnBoard) continue;
            occupied = true;
            if (unit.UnitType != attacker.UnitType) continue;
            if (defender == null || defender.UnitType != attacker.UnitType) defender = unit;
        }
        if (defender != null) StartCombat(attacker, defender);
        else if (!occupied) attacker.PrepareMoveToHex(target);
    }
    private IEnumerator ResolveCombat(Unit attacker, Unit defeated, string winningName, string losingName,
        CombatReportKind report, bool playerInvolved)
    {
        if (playerInvolved)
        {
            yield return new WaitForSeconds(.5f);
            DialogManager.instance.BeginCombatAnalysis();
            yield return new WaitForSeconds(3.5f);
            DialogManager.instance.EndCombatAnalysis();
        }
        else yield return null;
        SetupDeadUnit(defeated);
        if (attacker != null) { attacker.TargetHex = null; attacker.TargetUnit = null; }
        CombatInProgress = false;
        DialogManager.instance.ShowCombatResult(report, winningName, losingName);
    }
    public void SetupDeadUnit(Unit deadUnit)
    {
        if (deadUnit == null || deadUnit.IsDead) return;
        Hex departure = deadUnit.Faction == playerFaction && GrantsVision(deadUnit) ? deadUnit.CurHex : null;
        if (deadUnit is NavalUnit ship)
        {
            foreach (LandUnit passenger in new List<LandUnit>(ship.Passengers))
            { passenger.TransportShip = null; RemoveDeadUnit(passenger); }
            ship.Passengers.Clear(); ship.CargoList.Clear();
        }
        RemoveDeadUnit(deadUnit);
        if (departure != null) RefreshFogAfterDeparture(deadUnit, departure);
    }
    private void RemoveDeadUnit(Unit unit)
    {
        if (unit == null || unit.IsDead) return;
        unit.MarkDead();
        if (unit.CurHex != null) unit.CurHex.UnitsInHex.Remove(unit);
        unit.CurHex = null; unit.Faction.Units.Remove(unit);
        if (curUnit == unit) curUnit = null;
        if (curAiUnit == unit) curAiUnit = null;
        Destroy(unit.gameObject);
    }
    public void CompleteCombatPresentation()
    { if (!CombatInProgress && curUnit == null) SelectPlayerFirstUnit(); }
    public void CheckUnmetFaction(Unit unit)
    {
        if (!IsCombatOccupant(unit) || unit.CurHex == null || DialogManager.instance == null) return;
        bool isPlayer = unit.Faction == playerFaction;
        if (!isPlayer && unit.Faction.MetByPlayer) return;
        foreach (Hex neighbor in HexCalculator.GetHexAround(allHexes, unit.CurHex))
            foreach (Unit other in neighbor.UnitsInHex)
            {
                if (!IsCombatOccupant(other)) continue;
                if (isPlayer && other.Faction != playerFaction && !other.Faction.MetByPlayer)
                    DialogManager.instance.RequestForeignFaction(other.Faction);
                else if (!isPlayer && other.Faction == playerFaction)
                {
                    DialogManager.instance.RequestForeignFaction(unit.Faction);
                    return;
                }
            }
    }
    public void ShowFirstKingDialogText() { if (DialogManager.instance != null) DialogManager.instance.ShowFirstKingQuestDialogText(); }
    public bool CheckIfAroundHexHasTown(Hex hex) { return HexCalculator.CheckIfHexAroundHasTown(allHexes,hex); }
}
