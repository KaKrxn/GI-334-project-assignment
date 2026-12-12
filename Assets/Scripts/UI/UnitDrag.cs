using UnityEngine;
using UnityEngine.EventSystems;

public class UnitDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
{
    [SerializeField] private UnityEngine.UI.Image unitImage;
    [SerializeField] private LandUnit landUnit;
    public LandUnit LandUnit { get { return landUnit; } }
    [SerializeField] private Transform iconParent;
    public Transform IconParent { get { return iconParent; } set { iconParent = value; } }
    [SerializeField] private TerrainSlot terrainSlot;
    public TerrainSlot TerrainSlot { get { return terrainSlot; } }
    private BuildingSlot buildingSlot;
    public bool IsDragging { get; private set; }
    [SerializeField] private UnityEngine.UI.Image statusIcon;
    public UnityEngine.UI.Image StatusIcon { get { return statusIcon; } }
    public void CheckStatusIcon()
    {
        if (statusIcon == null || landUnit == null) return;
        bool show = landUnit.UnitStatus == UnitStatus.ToBoard && landUnit.StatusSpritesList != null && landUnit.StatusSpritesList.Length > 2;
        statusIcon.sprite = show ? landUnit.StatusSpritesList[2] : null; statusIcon.gameObject.SetActive(show);
    }

    public void UnitInit(LandUnit unit)
    {
        landUnit = unit;
        unitImage.sprite = unit.UnitSprite.sprite;
        iconParent = transform.parent;
        CheckStatusIcon();
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (UIManager.instance == null || !UIManager.instance.CanAssign(this)) return;
        iconParent = transform.parent;
        IsDragging = true;
        transform.SetParent(UIManager.instance.transform, true);
        transform.localScale = Vector3.one;
        transform.SetAsLastSibling();
        unitImage.raycastTarget = false;
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (IsDragging) transform.position = eventData.position;
    }

    public void OnEndDrag(PointerEventData eventData) { CancelDrag(); }
    public void CancelDrag()
    {
        if (!IsDragging) return;
        IsDragging = false;
        transform.SetParent(iconParent, false);
        transform.localScale = buildingSlot != null ? BuildingSlot.WorkerScale : Vector3.one;
        ((RectTransform)transform).anchoredPosition = Vector2.zero;
        unitImage.raycastTarget = true;
    }

    public void LeaveWorkSlot()
    {
        if (terrainSlot != null && terrainSlot.Hex != null && terrainSlot.Hex.Labor == landUnit)
        {
            terrainSlot.Hex.Labor = null;
            terrainSlot.Hex.YieldID = -1;
        }
        terrainSlot = null;
        if (buildingSlot != null && GameManager.instance.CurTown != null)
            GameManager.instance.CurTown.ClearBuildingWorker(buildingSlot.Building, landUnit);
        buildingSlot = null;
        if (UIManager.instance != null) UIManager.instance.RefreshTownYield();
    }
    public void WorkAtNewTerrainSlot(TerrainSlot slot) { terrainSlot = slot; }
    public void WorkAtBuilding(BuildingSlot slot)
    {
        buildingSlot = slot;
        var rect = (RectTransform)transform;
        // The outside-town layout drives its children from the top-left corner.
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
    }
    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Right && terrainSlot != null && UIManager.instance != null && UIManager.instance.CanAssign(this))
            UIManager.instance.SelectProfession(terrainSlot);
        else if (eventData.button == PointerEventData.InputButton.Right && UIManager.instance != null) UIManager.instance.OpenUnitOrders(this);
    }
}
