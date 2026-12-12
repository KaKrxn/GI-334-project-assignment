using TMPro;
using UnityEngine;
using UnityEngine.UI;

public partial class UIManager
{
    [SerializeField] private BuildingSlot[] buildingSlots;
    [SerializeField] private TMP_Text specialProduction;
    public BuildingSlot[] BuildingSlots => buildingSlots;
    public TMP_Text SpecialProduction => specialProduction;
    private TownConstructionView constructionView;

    private void ApplyTownTheme()
    {
        if (townTitle != null) townTitle.color = MenuControls.Gold;
        if (specialProduction != null) specialProduction.color = MenuControls.Cream;
        if (townPanel != null)
        {
            if (moneyText != null && moneyText.transform.IsChildOf(townPanel.transform)) moneyText.color = MenuControls.Gold;
            foreach (Button button in townPanel.GetComponentsInChildren<Button>(true))
            {
                if (button.name == "ProductionGuideButton" || button.name == "ExitButton")
                    MenuControls.StyleButton(button);
            }
        }
    }

    private bool CanUseConstruction()
    {
        GameManager game = GameManager.instance;
        return IsTownPanelOpen && !HasUnfinishedInteraction && game != null && game.PlayerTurn &&
            !game.CombatInProgress && game.CurTown != null && game.CurTown.Faction == game.PlayerFaction &&
            DialogManager.instance?.IsOpen != true;
    }

    private void SetupBuildingWorkers(Town town)
    {
        if (buildingSlots == null) return;
        foreach (BuildingSlot slot in buildingSlots)
        {
            LandUnit worker = town.BuildingWorker(slot.Building);
            if (worker == null) continue;
            UnitDrag drag = CreateDrag(worker, slot.WorkerParent, null);
            drag.WorkAtBuilding(slot);
            drag.transform.localScale = BuildingSlot.WorkerScale;
            ((RectTransform)drag.transform).anchoredPosition = Vector2.zero;
        }
    }

    private void RefreshBuildings(Town town)
    {
        if (buildingSlots == null || specialProduction == null) return;
        constructionView ??= new TownConstructionView(townPanel, transform, CanUseConstruction, RefreshTownYield);
        constructionView.Refresh(town);
        town.PreviewBuildingTurn();
        ProductData[] products = GameManager.instance.ProductData;
        foreach (BuildingSlot slot in buildingSlots) slot.Refresh(town, products);
        specialProduction.text =
            $"Hammers   {town.Hammers}   (+{town.ProjectedOutput(TownBuilding.Carpenter)}/turn)\n" +
            $"Crosses       {town.CrossNum}   (+{town.ProjectedOutput(TownBuilding.Church)}/turn)" +
            (EuropeManager.instance == null ? "\n" :
                $"   <size=85%>Immigration: {EuropeManager.instance.ImmigrationCrosses}/{EuropeManager.CrossesPerImmigrant}</size>\n") +
            $"Bells              {town.BellNum}   (+{town.ProjectedOutput(TownBuilding.TownHall)}/turn)" +
            $"   <size=85%>Independence: {GameManager.instance.IndependenceBells}/{GameManager.IndependenceBellTarget}</size>";
    }
}
