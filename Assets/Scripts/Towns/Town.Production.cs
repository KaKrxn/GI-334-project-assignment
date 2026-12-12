using UnityEngine;

public partial class Town
{
    public const int WarehouseCapacity = 200;
    [SerializeField] private int hammers;
    [SerializeField] private LandUnit[] buildingWorkers = new LandUnit[TownBuildings.Count];
    private readonly int[] production = new int[TownBuildings.Count];
    private readonly bool[] productionMissingInput = new bool[TownBuildings.Count];
    private LandUnit trainingStudent;
    private LandUnit trainingTeacher;
    private int trainingTurns;
    public int Hammers => hammers;
    public int TrainingTurns => trainingTurns;
    public int ProjectedFoodChange { get; private set; }

    public LandUnit BuildingWorker(TownBuilding building)
    {
        LandUnit unit = buildingWorkers[(int)building];
        return unit != null && !unit.IsDead && unit.Faction == faction && unit.CurHex == curHex &&
            unit.UnitStatus == UnitStatus.WorkInTown ? unit : null;
    }

    public bool IsCoastal => gameManager != null && curHex != null &&
        HexCalculator.GetHexAround(gameManager.AllHexes, curHex).Exists(hex => hex.HexType == HexType.Ocean);

    public bool CanWorkAt(TownBuilding building, LandUnit worker)
    {
        return worker != null && !worker.IsDead && worker.Faction == faction && worker.CurHex == curHex &&
            (worker.UnitStatus == UnitStatus.None || worker.UnitStatus == UnitStatus.WorkInField || worker.UnitStatus == UnitStatus.WorkInTown) &&
            BuildingWorker(building) == null && (building == TownBuilding.Schoolhouse
                ? TownBuildings.CanTeach(worker.LandUnitType)
                : TownBuildings.Recipe(building).Output != TownBuildings.NoProduct && (building != TownBuilding.Dock || IsCoastal));
    }

    public void AssignBuildingWorker(TownBuilding building, LandUnit worker)
    {
        buildingWorkers[(int)building] = worker;
        worker.UnitStatus = UnitStatus.WorkInTown;
    }

    public void ClearBuildingWorker(TownBuilding building, LandUnit worker)
    {
        if (buildingWorkers[(int)building] != worker) return;
        buildingWorkers[(int)building] = null;
        if (building == TownBuilding.Schoolhouse) ResetTraining();
    }

    public int StorageCapacity => WarehouseCapacity + (faction?.Expedition?.warehouseBonus ?? 0) +
        50 * (BuildingLevel(TownBuilding.Warehouse) - 1);
    public int SchoolDuration => 4 - BuildingLevel(TownBuilding.Schoolhouse);
    public int StockadeDefense => BuildingLevel(TownBuilding.Stockade);

    public int CapacityForProduct(int id) => StorageCapacity + (id switch
    {
        0 => 50 * BuildingLevel(TownBuilding.Granary),
        5 => 50 * BuildingLevel(TownBuilding.LumberYard),
        13 => 25 * (BuildingLevel(TownBuilding.CustomHouse) - 1),
        _ => 0
    });
    public int RoomForProduct(int id) => Mathf.Max(0, CapacityForProduct(id) - warehouse[id]);
    public int ProjectedOutput(TownBuilding building) => production[(int)building];
    internal bool IsMissingProductionInput(TownBuilding building) => productionMissingInput[(int)building];
    public void PreviewBuildingTurn() => CalculateBuildingTurn(false);

    private void CompleteBuildingTurn()
    {
        // Initialize capacity and output for each town independently every turn.
        CalculateBuildingTurn(true);
        AdvanceSchool();
    }

    private void CalculateBuildingTurn(bool commit)
    {
        int[] available = (int[])warehouse.Clone();
        for (int i = 0; i < available.Length; i++)
            available[i] += Mathf.Min(totalYieldThisTurn[i], RoomForProduct(i));
        foreach (TownBuilding building in TownBuildings.ProductionOrder)
        {
            LandUnit worker = BuildingWorker(building);
            int amount = 0;
            bool missingInput = false;
            if (worker != null && (building != TownBuilding.Dock || IsCoastal))
            {
                var (input, output) = TownBuildings.Recipe(building);
                amount = 1;
                if (TerrainYield.ExpertProduct(worker.LandUnitType, building == TownBuilding.Dock ? HexType.Ocean : HexType.Plain) == output)
                    amount *= 2;
                amount += BuildingLevel(building) - 1;
                if (building == TownBuilding.TownHall) amount += BuildingLevel(TownBuilding.PrintingPress);
                amount += faction.Expedition?.BonusFor(output) ?? 0;
                if (input >= 0)
                {
                    missingInput = available[input] == 0;
                    amount = Mathf.Min(amount, available[input]);
                }
                if (output < available.Length)
                    amount = Mathf.Min(amount, Mathf.Max(0, CapacityForProduct(output) - available[output]));
                if (input >= 0) available[input] -= amount;
                if (output < available.Length) available[output] += amount;
            }
            production[(int)building] = amount;
            productionMissingInput[(int)building] = missingInput;
        }
        ProjectedFoodChange = available[0] - warehouse[0];
        if (!commit) return;
        System.Array.Copy(available, warehouse, warehouse.Length);
        hammers += ProjectedOutput(TownBuilding.Carpenter);
        crossNum += ProjectedOutput(TownBuilding.Church);
        bellNum += ProjectedOutput(TownBuilding.TownHall);
    }

    private void AdvanceSchool()
    {
        LandUnit teacher = BuildingWorker(TownBuilding.Schoolhouse);
        if (teacher == null) { ResetTraining(); return; }
        LandUnit student = null;
        foreach (Unit unit in curHex.UnitsInHex)
        {
            if (unit is not LandUnit pupil || pupil.IsDead || pupil.Faction != faction ||
                pupil.LandUnitType != LandUnitType.FreeColonists || pupil.UnitStatus != UnitStatus.None) continue;
            student = pupil;
            if (student == trainingStudent) break;
        }
        if (student == null) { ResetTraining(); return; }
        if (teacher != trainingTeacher || student != trainingStudent) trainingTurns = 0;
        trainingTeacher = teacher;
        trainingStudent = student;
        trainingTurns++;
        if (trainingTurns < SchoolDuration) return;
        student.LearnProfession(gameManager.LandUnitData[(int)teacher.LandUnitType]);
        ResetTraining();
    }

    private void ResetTraining()
    {
        trainingStudent = trainingTeacher = null;
        trainingTurns = 0;
    }
}
