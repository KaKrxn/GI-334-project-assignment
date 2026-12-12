using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

internal static class MenuControls
{
    internal static readonly Color Gold = new Color32(237, 199, 147, 255);
    internal static readonly Color Cream = new Color32(255, 241, 213, 255);
    internal static readonly Color Ink = new Color32(16, 42, 49, 255);
    internal static readonly Color Teal = new Color32(28, 65, 73, 255);
    private static readonly Color Brass = new Color32(149, 118, 79, 255);

    internal static RectTransform Panel(Transform parent, string name, Vector2 size)
    {
        RectTransform panel = Box(parent, name, Vector2.zero, size);
        Frame(Paint(panel, Ink, true), Gold);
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

    internal static Button Button(Transform parent, string name, string title, Vector2 position, Vector2 size, UnityAction clicked,
        bool primary = false)
    {
        RectTransform rect = Box(parent, name, position, size);
        Image image = Paint(rect, Teal, true);
        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(clicked);
        Label(rect, "Label", title, Vector2.zero, size - new Vector2(16, 0), 23, TextAlignmentOptions.Center);
        StyleButton(button, primary);
        return button;
    }

    internal static void StyleButton(Button button, bool primary = false)
    {
        if (button == null || button.targetGraphic is not Image image) return;
        image.sprite = null;
        image.type = Image.Type.Simple;
        image.color = primary ? Gold : Teal;
        Frame(image, primary ? Cream : Brass);

        var colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(.95f, .96f, .95f);
        colors.pressedColor = new Color(.77f, .83f, .83f);
        colors.selectedColor = new Color(.90f, .94f, .93f);
        colors.disabledColor = new Color(.61f, .68f, .69f, .85f);
        colors.colorMultiplier = 1;
        button.colors = colors;

        TMP_Text text = button.GetComponentInChildren<TMP_Text>(true);
        if (text == null) return;
        text.color = primary ? Ink : Cream;
        text.raycastTarget = false;
    }

    internal static void Frame(Image image, Color color)
    {
        if (!image.TryGetComponent(out Outline border)) border = image.gameObject.AddComponent<Outline>();
        border.effectColor = color;
        border.effectDistance = new Vector2(1.5f, -1.5f);
    }

    internal static void Fit(TMP_Text text, float minimum, float maximum, Color color)
    {
        text.enableAutoSizing = true;
        text.fontSizeMin = minimum;
        text.fontSizeMax = maximum;
        text.color = color;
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
