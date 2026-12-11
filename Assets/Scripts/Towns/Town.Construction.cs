using System;
using UnityEngine;

public partial class Town
{
    public const int MaximumBuildingLevel = 2;
    private int[] buildingLevels;
    private TownBuilding? construction;
    private int constructionTurns;

    public TownBuilding? ActiveConstruction => construction;
    public int ConstructionTurns => constructionTurns;

    public int BuildingLevel(TownBuilding building)
    {
        int id = (int)building;
        if (id < 0 || id >= TownBuildings.Names.Length) return 0;
        return buildingLevels != null ? buildingLevels[id] : StarterLevel(id);
    }

    public int ConstructionCost(TownBuilding building) =>
        BuildingLevel(building) == 0 ? 8 : TownBuildings.UpgradeCost(building);

    public int ConstructionDuration(TownBuilding building) =>
        BuildingLevel(building) == 1 && (building == TownBuilding.Warehouse || building == TownBuilding.Stockade) ? 3 : 2;

    public bool CanStartConstruction(TownBuilding building) =>
        gameManager != null && gameManager.PlayerTurn && !gameManager.CombatInProgress &&
        faction == gameManager.PlayerFaction && DialogManager.instance?.IsOpen != true && construction == null &&
        IsSupportedProject(building) && BuildingLevel(building) < MaximumBuildingLevel && hammers >= ConstructionCost(building);

    internal bool TryStartConstruction(TownBuilding building)
    {
        if (!CanStartConstruction(building)) return false;
        int cost = ConstructionCost(building);
        constructionTurns = ConstructionDuration(building);
        construction = building;
        hammers -= cost;
        return true;
    }

    private bool IsSupportedProject(TownBuilding building) =>
        (int)building >= 0 && (int)building < TownBuildings.Names.Length && (building != TownBuilding.Dock || IsCoastal);

    private static int StarterLevel(int id) => id < TownBuildings.Count ? 1 : 0;

    private void InitializeConstruction()
    {
        buildingLevels = new int[TownBuildings.Names.Length];
        for (int i = 0; i < buildingLevels.Length; i++) buildingLevels[i] = StarterLevel(i);
        construction = null;
        constructionTurns = 0;
    }

    private void AdvanceConstruction()
    {
        if (construction is not TownBuilding building) return;
        constructionTurns--;
        if (constructionTurns > 0) return;
        buildingLevels[(int)building]++;
        construction = null;
    }

    private void RestoreConstruction(CampaignSave.Settlement save)
    {
        InitializeConstruction();
        if (save.buildingLevels != null)
            for (int i = 0; i < Math.Min(buildingLevels.Length, save.buildingLevels.Length); i++)
                buildingLevels[i] = Mathf.Clamp(save.buildingLevels[i], StarterLevel(i), MaximumBuildingLevel);
        var project = (TownBuilding)save.constructionBuilding;
        if (save.constructionTurns > 0 && IsSupportedProject(project) && BuildingLevel(project) < MaximumBuildingLevel)
        {
            construction = project;
            constructionTurns = Mathf.Min(save.constructionTurns, ConstructionDuration(project));
        }
    }
}
