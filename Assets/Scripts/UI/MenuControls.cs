using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

internal static class MenuControls
{
    internal static readonly Color Gold = new Color32(233, 194, 121, 255);
    private static readonly Color Cream = new Color32(248, 231, 201, 255);

    internal static RectTransform Panel(Transform parent, string name, Vector2 size)
    {
        RectTransform panel = Box(parent, name, Vector2.zero, size);
        Image background = Paint(panel, new Color32(41, 29, 24, 255), true);
        Outline border = background.gameObject.AddComponent<Outline>();
        border.effectColor = Gold;
        border.effectDistance = new Vector2(1, -1);
        return panel;
    }

    internal static TMP_Text Label(Transform parent, string name, string value, Vector2 position, Vector2 size,
        float fontSize, TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft)
    {
        var label = Box(parent, name, position, size).gameObject.AddComponent<TextMeshProUGUI>();
        label.text = value;
        label.fontSize = fontSize;
        label.color = Cream;
        label.alignment = alignment;
        label.raycastTarget = false;
        return label;
    }

    internal static Button Button(Transform parent, string name, string title, Vector2 position, Vector2 size, UnityAction clicked)
    {
        RectTransform rect = Box(parent, name, position, size);
        Image image = Paint(rect, new Color32(99, 69, 46, 255), true);
        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(clicked);
        Label(rect, "Label", title, Vector2.zero, size - new Vector2(16, 0), 23, TextAlignmentOptions.Center);
        return button;
    }

    internal static RectTransform Box(Transform parent, string name, Vector2 position, Vector2 size)
    {
        RectTransform rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
        return rect;
    }

    internal static Image Paint(RectTransform rect, Color color, bool raycast)
    {
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = raycast;
        return image;
    }
}
