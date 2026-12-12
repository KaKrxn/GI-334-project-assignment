using TMPro;
using UnityEngine;
using UnityEngine.UI;

internal sealed class NationProfileView
{
    private static readonly Color Gold = MenuControls.Gold;
    private static readonly Color Cream = MenuControls.Cream;
    private readonly TMP_Text nationName, leader, history, bonuses, unitName, unitDetails;
    private readonly Image unitIcon, archivePortrait, expeditionArtwork;
    private readonly TMP_Text portraitCaption;

    internal NationProfileView(RectTransform panel, Image portrait)
    {
        RectTransform root = Box(panel, "NationProfile", Vector2.zero, panel.rect.size);
        Image background = root.gameObject.AddComponent<Image>();
        background.color = MenuControls.Ink;
        MenuControls.Frame(background, Gold);
        background.raycastTarget = false;
        var portraitPosition = new Vector2(156, 159);
        var portraitSize = new Vector2(214, 264);
        MenuControls.Paint(Box(root, "ArchiveFrame", portraitPosition, new Vector2(236, 286)),
            new Color32(181, 134, 75, 255), false);
        MenuControls.Paint(Box(root, "ArchiveMat", portraitPosition, new Vector2(232, 282)),
            new Color32(61, 38, 25, 255), false);

        Material portraitTone = Resources.Load<Material>("NationArchivePortrait");
        expeditionArtwork = portrait;
        portrait.rectTransform.SetParent(root, false);
        Place(portrait.rectTransform, portraitPosition, portraitSize);
        portrait.preserveAspect = true;
        portrait.material = portraitTone;
        archivePortrait = Box(root, "ArchivePortrait", portraitPosition, portraitSize).gameObject.AddComponent<Image>();
        archivePortrait.preserveAspect = true;
        archivePortrait.raycastTarget = false;
        archivePortrait.material = portraitTone;
        portraitCaption = Text(root, "PortraitCaption", new Vector2(156, 3), new Vector2(235, 26), 15, Gold);
        portraitCaption.alignment = TextAlignmentOptions.Center;

        nationName = Text(root, "NationName", new Vector2(0, 355), new Vector2(538, 62), 48, Gold);
        nationName.fontStyle = FontStyles.Bold;
        Rule(root, 314);
        leader = Text(root, "LeaderName", new Vector2(-118, 249), new Vector2(304, 76), 28, Cream);
        history = Text(root, "History", new Vector2(-118, 122), new Vector2(304, 170), 23, Cream);

        Rule(root, -18);
        Text(root, "BonusTitle", new Vector2(0, -53), new Vector2(538, 40), 23, Gold).text = "NATIONAL BONUSES";
        bonuses = Text(root, "Bonuses", new Vector2(0, -109), new Vector2(538, 66), 24, Cream);
        Rule(root, -159);

        Text(root, "UnitTitle", new Vector2(0, -195), new Vector2(538, 39), 23, Gold).text = "UNIQUE STARTING UNIT";
        unitIcon = Box(root, "UnitIcon", new Vector2(-209, -288), new Vector2(123, 123)).gameObject.AddComponent<Image>();
        unitIcon.preserveAspect = true;
        unitIcon.raycastTarget = false;
        unitName = Text(root, "UnitName", new Vector2(65, -240), new Vector2(396, 48), 30, Cream);
        unitDetails = Text(root, "UnitDetails", new Vector2(65, -310), new Vector2(396, 99), 22, Cream);
    }

    internal void Show(Expedition expedition)
    {
        nationName.text = expedition.displayName;
        leader.text = expedition.leader;
        history.text = expedition.history;
        bonuses.text = expedition.BonusText;
        unitName.text = expedition.UnitName;
        unitDetails.text = expedition.UnitDetails;
        unitIcon.sprite = expedition.UnitIcon;
        archivePortrait.sprite = expedition.portrait;
        archivePortrait.gameObject.SetActive(expedition.portrait != null);
        expeditionArtwork.gameObject.SetActive(expedition.portrait == null);
        portraitCaption.text = expedition.portraitCaption;
    }

    private static TMP_Text Text(RectTransform parent, string name, Vector2 pos, Vector2 size, float fontSize, Color color)
    {
        TextMeshProUGUI label = Box(parent, name, pos, size).gameObject.AddComponent<TextMeshProUGUI>();
        label.fontSize = fontSize;
        label.color = color;
        label.alignment = TextAlignmentOptions.TopLeft;
        label.raycastTarget = false;
        return label;
    }

    private static void Rule(RectTransform parent, float y)
    {
        Image line = Box(parent, "Rule", new Vector2(0, y), new Vector2(538, 1)).gameObject.AddComponent<Image>();
        line.color = new Color32(139, 102, 61, 255);
        line.raycastTarget = false;
    }

    private static RectTransform Box(Transform parent, string name, Vector2 pos, Vector2 size)
    {
        RectTransform rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        Place(rect, pos, size);
        return rect;
    }

    private static void Place(RectTransform rect, Vector2 pos, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
        rect.sizeDelta = size;
        rect.anchoredPosition = pos;
    }
}
