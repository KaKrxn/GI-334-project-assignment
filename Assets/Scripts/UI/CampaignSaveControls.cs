using TMPro;
using UnityEngine;
using UnityEngine.UI;

internal sealed class CampaignSaveControls : MonoBehaviour
{
    private static readonly Color Ink = new Color32(43, 32, 25, 245);
    private static readonly Color Parchment = new Color32(249, 224, 173, 255);
    private GameManager game;
    private RectTransform buttons;
    private TMP_Text status, independenceProgress;
    private float expires;

    internal static CampaignSaveControls Create(GameManager game)
    {
        Canvas canvas = UIManager.instance.GetComponentInParent<Canvas>();
        if (canvas == null) canvas = FindAnyObjectByType<Canvas>();
        RectTransform root = CornerBox(canvas.transform, "CampaignSaveControls", new Vector2(-24, -22), new Vector2(864, 92));
        CampaignSaveControls controls = root.gameObject.AddComponent<CampaignSaveControls>();
        controls.game = game;
        controls.buttons = CornerBox(root, "Actions", Vector2.zero, new Vector2(864, 44));
        Button independence = controls.AddButton("Independence", 270, -594, game.ReviewIndependence);
        controls.independenceProgress = independence.GetComponentInChildren<TMP_Text>();
        game.CreateIndependenceView(canvas.transform, independence);
        controls.AddButton("King's Orders", 200, -386, () => DialogManager.instance?.ReviewKingQuest());
        controls.AddButton("Save Game (F5)", 170, -208, game.SaveGame);
        controls.AddButton("Save & Main Menu", 200, 0, game.SaveAndReturnToMenu);
        RectTransform message = CornerBox(root, "SaveStatus", new Vector2(0, -52), new Vector2(448, 36));
        Image background = message.gameObject.AddComponent<Image>();
        background.color = Ink;
        background.raycastTarget = false;
        controls.status = AddLabel(message, "");
        message.gameObject.SetActive(false);
        return controls;
    }

    internal void ShowIndependenceProgress(long bells, int target)
    {
        independenceProgress.text = bells >= target ? "Independence · Ready" : $"Independence · {bells}/{target} Bells";
    }

    internal void ShowMessage(string message)
    {
        status.text = message;
        expires = Time.unscaledTime + 3.5f;
        status.transform.parent.gameObject.SetActive(true);
    }

    private void LateUpdate()
    {
        bool modal = game.IndependenceScreenOpen || DialogManager.instance?.IsOpen == true || game.CombatInProgress;
        buttons.gameObject.SetActive(!modal && game.PlayerTurn && !UIManager.instance.InEurope && !game.TownPanelOpen);
        status.transform.parent.gameObject.SetActive(!modal && Time.unscaledTime < expires);
    }

    private Button AddButton(string title, float width, float x, UnityEngine.Events.UnityAction action)
    {
        RectTransform rect = CornerBox(buttons, title, new Vector2(x, 0), new Vector2(width, 44));
        Image background = rect.gameObject.AddComponent<Image>();
        background.color = Ink;
        var border = rect.gameObject.AddComponent<Outline>();
        border.effectColor = new Color32(184, 145, 79, 255);
        border.effectDistance = new Vector2(1, -1);
        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = background;
        button.onClick.AddListener(action);
        AddLabel(rect, title);
        return button;
    }

    private static RectTransform CornerBox(Transform parent, string name, Vector2 position, Vector2 size)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1, 1);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    private static TMP_Text AddLabel(RectTransform parent, string value)
    {
        var label = new GameObject("Label", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        label.rectTransform.SetParent(parent, false);
        label.rectTransform.anchorMin = Vector2.zero;
        label.rectTransform.anchorMax = Vector2.one;
        label.rectTransform.offsetMin = new Vector2(8, 0);
        label.rectTransform.offsetMax = new Vector2(-8, 0);
        label.alignment = TextAlignmentOptions.Center;
        label.fontSize = 18;
        label.color = Parchment;
        label.raycastTarget = false;
        label.text = value;
        return label;
    }
}
