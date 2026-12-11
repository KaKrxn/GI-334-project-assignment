using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public partial class UIManager
{
    private static readonly LandUnitType[] RecruitTypes = { LandUnitType.FreeColonists, LandUnitType.PettyCriminals };
    private GameObject recruitPanel;
    private Button recruitOpener, closeRecruitment;
    private CanvasGroup europeControls;
    private TMP_Text recruitBalance;
    private readonly Button[] recruitChoices = new Button[RecruitTypes.Length];

    private void ConfigureRecruitment()
    {
        if (recruitPanel != null || unitOrderBlock == null) return;
        recruitOpener = europePanel.transform.Find("ButtonPanel/RECRUITButton")?.GetComponent<Button>();
        if (recruitOpener == null) return;
        recruitOpener.interactable = true;
        recruitOpener.onClick.AddListener(OpenRecruitment);
        europeControls = europePanel.GetComponent<CanvasGroup>();
        if (europeControls == null) europeControls = europePanel.AddComponent<CanvasGroup>();

        RectTransform panel = MenuControls.Panel(unitOrderBlock.transform.parent, "RecruitPanel", new Vector2(762, 498));
        recruitPanel = panel.gameObject;
        MenuControls.Label(panel, "Title", "Recruit Colonists", new Vector2(0, 188), new Vector2(650, 55), 42,
            TextAlignmentOptions.Center).color = MenuControls.Gold;
        recruitBalance = MenuControls.Label(panel, "Balance", "", new Vector2(0, 135), new Vector2(650, 39), 23,
            TextAlignmentOptions.Center);

        for (int i = 0; i < RecruitTypes.Length; i++)
        {
            LandUnitType type = RecruitTypes[i];
            LandUnitData unit = GameManager.instance.LandUnitData[(int)type];
            float y = 62 - i * 103;
            RectTransform icon = MenuControls.Box(panel, type + "Icon", new Vector2(-276, y), new Vector2(82, 88));
            Image portrait = MenuControls.Paint(icon, Color.white, false);
            portrait.sprite = unit.unitIcon;
            portrait.preserveAspect = true;
            MenuControls.Label(panel, type + "Name", unit.unitName, new Vector2(-62, y), new Vector2(320, 44), 27);
            recruitChoices[i] = MenuControls.Button(panel, type + "Recruit", $"Recruit · {unit.price} gold",
                new Vector2(223, y), new Vector2(268, 54), () => Recruit(type));
        }
        MenuControls.Label(panel, "BoardingHint", "Right-click a waiting colonist to order them aboard the next ship.",
            new Vector2(0, -127), new Vector2(682, 46), 21, TextAlignmentOptions.Center);
        closeRecruitment = MenuControls.Button(panel, "CloseButton", "Back to port", new Vector2(0, -196),
            new Vector2(200, 52), CloseUnitMenus);
        recruitPanel.SetActive(false);
    }

    private void OpenRecruitment()
    {
        ShowUnitMenu(recruitPanel, true);
        if (!recruitPanel.activeSelf) return;

        GameManager game = GameManager.instance;
        recruitBalance.text = $"Treasury: {game.PlayerFaction.Money} gold";
        for (int i = 0; i < RecruitTypes.Length; i++)
            recruitChoices[i].interactable = game.CheckLandUnitPriceAndMoney((int)RecruitTypes[i]);
        europeControls.interactable = false;
        EventSystem.current?.SetSelectedGameObject(closeRecruitment.gameObject);
    }

    private void CloseRecruitment()
    {
        if (recruitPanel == null || !recruitPanel.activeSelf) return;
        recruitPanel.SetActive(false);
        europeControls.interactable = true;
        EventSystem.current?.SetSelectedGameObject(recruitOpener.gameObject);
    }

    private void Recruit(LandUnitType type)
    {
        if (!CanUseEuropeUnits || recruitPanel == null || !recruitPanel.activeSelf) return;
        LandUnit unit = EuropeManager.instance.TryEnlistLandUnit((int)type);
        if (unit == null) return;
        CloseUnitMenus();
        SetupUnitDragInEuropePort();
        UpdateMoneyTexts();
        SetEuropeStatus($"Recruited {unit.UnitName}. Right-click the waiting unit to order it aboard.");
    }
}
