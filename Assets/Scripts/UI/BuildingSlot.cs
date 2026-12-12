using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class BuildingSlot : MonoBehaviour, IDropHandler
{
    [SerializeField] private TownBuilding building;
    [SerializeField] private RectTransform workerParent;
    [SerializeField] private TMP_Text outputText;
    public TownBuilding Building => building;
    public RectTransform WorkerParent => workerParent;
    public static readonly Vector3 WorkerScale = Vector3.one * .52f;

    private static readonly Color StaffedSocket = new Color32(49, 105, 84, 255);
    private static readonly Color ProductiveText = new Color32(170, 232, 188, 255);
    private Image workerSocket;
    private string inputName, outputName;
    private bool configured;

    private void Configure(ProductData[] products)
    {
        var title = transform.Find("Name")?.GetComponent<TMP_Text>();
        var recipe = transform.Find("Recipe")?.GetComponent<TMP_Text>();
        var artwork = transform.Find("BuildingArtwork") as RectTransform;
        if (title == null || recipe == null || artwork == null) return;
        configured = true;

        Image card = GetComponent<Image>();
        card.color = MenuControls.Ink;
        MenuControls.Frame(card, MenuControls.Teal);

        Place(title.rectTransform, 0, 45, 232, 28);
        title.fontStyle = FontStyles.Bold;
        MenuControls.Fit(title, 20, 25, MenuControls.Gold);
        var (input, output) = TownBuildings.Recipe(building);
        inputName = input >= 0 ? products[input].DisplayName : null;
        outputName = output switch
        {
            TownBuildings.Hammers => "Hammers",
            TownBuildings.Crosses => "Crosses",
            TownBuildings.Bells => "Bells",
            >= 0 => products[output].DisplayName,
            _ => null
        };
        recipe.text = inputName != null ? $"{inputName} → {outputName}" : building switch
        {
            TownBuilding.Dock => "Fishing → Food",
            TownBuilding.Schoolhouse => "Trains colonists",
            TownBuilding.Warehouse => "Stores goods",
            TownBuilding.Stockade => "Protects the colony",
            TownBuilding.PrintingPress => "Town Hall Bell bonus",
            TownBuilding.CustomHouse => "Collects trade tax",
            _ => $"Produces {outputName}"
        };
        bool hasOutputIcon = output >= 0 && output < products.Length;
        if (input >= 0) AddRecipeIcon("InputIcon", products[input], -107);
        if (hasOutputIcon) AddRecipeIcon("OutputIcon", products[output], 107);
        Place(recipe.rectTransform, 0, 20, input >= 0 || hasOutputIcon ? 184 : 232, 25);
        MenuControls.Fit(recipe, 17, 21, MenuControls.Cream);

        Place(artwork, -84, -25, 74, 70);
        bool hasWorkerSlot = workerParent.gameObject.activeSelf;
        Place(outputText.rectTransform, hasWorkerSlot ? 6 : 36, -26, hasWorkerSlot ? 96 : 150, 54);
        outputText.textWrappingMode = TextWrappingModes.Normal;
        MenuControls.Fit(outputText, 17, 21, MenuControls.Cream);
        if (hasWorkerSlot)
        {
            workerParent.anchoredPosition = new Vector2(89, -29);
            workerSocket = workerParent.GetComponent<Image>();
        }
    }

    private void AddRecipeIcon(string objectName, ProductData product, float x)
    {
        var rect = MenuControls.Box(transform, objectName, new Vector2(x, 20), new Vector2(23, 23));
        Image icon = MenuControls.Paint(rect, Color.white, false);
        icon.sprite = product.icons[0];
        icon.preserveAspect = true;
    }

    private static void Place(RectTransform rect, float x, float y, float width, float height)
    {
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(width, height);
    }

    public void Refresh(Town town, ProductData[] products)
    {
        if (!configured) Configure(products);

        LandUnit worker = town.BuildingWorker(building);
        if (workerSocket != null) workerSocket.color = worker != null ? StaffedSocket : MenuControls.Teal;
        outputText.color = MenuControls.Cream;
        int output = TownBuildings.Recipe(building).Output;
        if (building == TownBuilding.Schoolhouse)
        {
            outputText.text = worker != null ? $"Teaching\n{town.TrainingTurns}/{town.SchoolDuration}" : "Assign\nteacher";
            if (worker != null) outputText.color = ProductiveText;
        }
        else if (building == TownBuilding.Dock && !town.IsCoastal)
            outputText.text = "Coastal towns only";
        else if (output == TownBuildings.NoProduct)
            outputText.text = building switch
            {
                TownBuilding.Warehouse => $"Cap. {town.StorageCapacity} / good",
                TownBuilding.Stockade => $"Defense +{town.StockadeDefense}",
                TownBuilding.PrintingPress => $"+{town.BuildingLevel(building)} Bell\nif staffed",
                TownBuilding.CustomHouse => $"Tax collected: {town.CustomsTaxCollected}g",
                _ => "Passive"
            };
        else if (worker == null)
            outputText.text = "Assign\nworker";
        else
        {
            int amount = town.ProjectedOutput(building);
            outputText.text = amount > 0 ? $"+{amount} {outputName}\nper turn" :
                town.IsMissingProductionInput(building) ? $"Needs\n{inputName}" : "No output\nthis turn";
            outputText.color = amount > 0 ? ProductiveText : MenuControls.Gold;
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
