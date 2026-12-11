using System.Collections;
using UnityEngine;

public partial class AIManager : MonoBehaviour
{
    public static AIManager instance;
    public bool IsRunning { get; private set; }
    private CursorLockMode previousCursorLock;
    private bool previousCursorVisible;

    private void Awake() { instance = this; }

    private bool AttackNearbyPlayer(Unit unit, GameManager game)
    {
        if (unit.Faction.AtPeaceWithPlayer) return false;
        foreach (Hex neighbor in HexCalculator.GetHexAround(game.AllHexes, unit.CurHex))
            foreach (Unit target in neighbor.UnitsInHex)
                if (target != null && target.Faction == game.PlayerFaction && game.CanStartCombat(unit, target))
                {
                    game.StartCombat(unit, target);
                    return true;
                }
        return false;
    }
    public void RandomMoveOneHex(Unit unit)
    {
        Hex target = HexCalculator.FindHexByDir(unit.CurHex, (HexDirection)Random.Range(0, 6), GameManager.instance.AllHexes);
        if (target == null) return;
        unit.ShowHideSprite(true);
        MoveOrAttack(unit, target);
    }

    public void MoveOrAttack(Unit unit, Hex target)
    {
        GameManager game = GameManager.instance;
        bool occupied = false;
        foreach (Unit other in target.UnitsInHex)
        {
            if (other == null || other.IsDead || other.Faction == unit.Faction ||
                other.UnitStatus == UnitStatus.OnBoard || other.UnitStatus == UnitStatus.Hidden) continue;
            occupied = true;
            if (!game.CanStartCombat(unit, other)) continue;
            game.StartCombat(unit, other);
            return;
        }
        if (!occupied) unit.PrepareMoveToHex(target);
    }

    public void StartAITurn()
    {
        if (IsRunning || GameManager.instance.PlayerTurn) return;
        IsRunning = true;
        previousCursorLock = Cursor.lockState;
        previousCursorVisible = Cursor.visible;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        if (DialogManager.instance != null) DialogManager.instance.ToggleAiMoveDialog(true);
        StartCoroutine(EnemyUnitMoves());
    }

    private IEnumerator EnemyUnitMoves()
    {
        GameManager manager = GameManager.instance;
        foreach (Faction fact in manager.Factions)
        {
            manager.ResetAllUnits(fact);
            if (fact == manager.PlayerFaction) continue;
            foreach (Unit unit in fact.Units.ToArray())
            {
                if (unit == null || unit.IsDead || unit.CurHex == null || unit.UnitStatus != UnitStatus.None) continue;
                manager.SelectAiUnit(unit);
                if (unit.Visible) CameraController.instance.MoveCamera(unit.CurPos);
                unit.ShowHideSprite(true);
                if (!AttackNearbyPlayer(unit, manager))
                {
                    IEnumerator expedition = SettlementAction(unit, manager);
                    if (expedition != null) yield return expedition;
                    else if (unit.DestinationHex != null) unit.CheckMoveToDestination();
                    else RandomMoveOneHex(unit);
                }
                // Keep authority on this unit until its chained destination moves finish.
                while (manager.CombatInProgress || (unit != null && unit.DestinationHex != null && unit.IsMoving))
                    yield return null;
                yield return new WaitForSeconds(0.1f);
                if (unit != null && !unit.IsDead) manager.ClearToggleBorder(unit);
            }
        }
        // Keep the manual's 0.1-second stagger, but finish all animations before
        // handing control back to the player.
        foreach (Faction fact in manager.Factions)
            foreach (Unit unit in fact.Units)
                while (unit.IsMoving) yield return null;
        manager.CurAiUnit = null;
        manager.GameTurn++;
        RestoreCursor();
        IsRunning = false;
        if (DialogManager.instance != null) DialogManager.instance.ToggleAiMoveDialog(false);
        manager.StartNewTurn();
    }

    private void RestoreCursor()
    {
        Cursor.lockState = previousCursorLock;
        Cursor.visible = previousCursorVisible;
    }

    private void OnDisable()
    {
        if (IsRunning) { StopAllCoroutines(); RestoreCursor(); IsRunning = false; if (DialogManager.instance != null) DialogManager.instance.ToggleAiMoveDialog(false); }
        if (instance == this) instance = null;
    }
}
