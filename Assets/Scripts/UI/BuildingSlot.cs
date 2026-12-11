using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

public class BuildingSlot : MonoBehaviour, IDropHandler
{
    [SerializeField] private TownBuilding building;
    [SerializeField] private RectTransform workerParent;
    [SerializeField] private TMP_Text outputText;
    public TownBuilding Building => building;
    public RectTransform WorkerParent => workerParent;
    public static readonly Vector3 WorkerScale = Vector3.one * .52f;

    public void Refresh(Town town)
    {
        LandUnit worker = town.BuildingWorker(building);
        var (input, output) = TownBuildings.Recipe(building);
        if (building == TownBuilding.Schoolhouse)
            outputText.text = worker != null ? $"Teaching {town.TrainingTurns}/{town.SchoolDuration}" : "Drop a teacher";
        else if (building == TownBuilding.Dock && !town.IsCoastal)
            outputText.text = "Coastal towns only";
        else if (output == TownBuildings.NoProduct)
            outputText.text = building switch
            {
                TownBuilding.Warehouse => $"Cap. {town.StorageCapacity} / good",
                TownBuilding.Stockade => $"Defense +{town.StockadeDefense}",
                TownBuilding.PrintingPress => $"+{town.BuildingLevel(building)} Bell / turn",
                TownBuilding.CustomHouse when town.BuildingLevel(building) > 1 => "+25 Trade Goods cap.",
                TownBuilding.CustomHouse => "No tax policy",
                _ => "Passive"
            };
        else if (worker == null)
            outputText.text = "Drop a worker";
        else
        {
            int amount = town.ProjectedOutput(building);
            outputText.text = amount > 0 ? $"+{amount} / turn" : input >= 0 && town.Warehouse[input] == 0
                ? "Needs supplies" : "No output";
        }
    }

    public void OnDrop(PointerEventData eventData)
    {
        UnitDrag drag = eventData.pointerDrag != null ? eventData.pointerDrag.GetComponent<UnitDrag>() : null;
        UIManager ui = UIManager.instance;
        if (drag == null || !drag.IsDragging || ui == null || !ui.CanAssign(drag)) return;
        Town town = GameManager.instance.CurTown;
        if (!town.CanWorkAt(building, drag.LandUnit)) return;
        drag.LeaveWorkSlot();
        town.AssignBuildingWorker(building, drag.LandUnit);
        drag.WorkAtBuilding(this);
        drag.IconParent = workerParent;
        ui.RefreshTownYield();
    }
}
