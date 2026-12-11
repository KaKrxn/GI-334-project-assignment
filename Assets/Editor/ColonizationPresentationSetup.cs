using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class ColonizationPresentationSetup
{
    private const string Request = "Temp/ColonizationPresentation.request";
    private const string Result = "Temp/ColonizationPresentation.result.txt";
    private const string AssetsRoot = "Assets/Textures/Presentation";
    private static readonly Color Ink = new Color32(16, 42, 49, 255);
    private static readonly Color Cream = new Color32(255, 241, 213, 255);
    private static readonly Color Gold = new Color32(237, 199, 147, 255);
    private static readonly Vector2 Mid = Vector2.one * .5f;

    [InitializeOnLoadMethod]
    private static void Initialize() => EditorApplication.update += Tick;

    private static void Tick()
    {
        if (!File.Exists(Request) || File.Exists("Temp/ColonizationEditorRefresh.request") ||
            EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        File.Delete(Request);
        try { Apply(); }
        catch (Exception error) { File.WriteAllText(Result, "FAILED\n" + error); Debug.LogException(error); }
    }

    [MenuItem("Tools/Colonization/Apply Assignment 11–12 Presentation")]
    public static void Apply()
    {
        Scene current = SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.sceneCount != 1 || current.isDirty)
            throw new InvalidOperationException("Open one saved scene in Edit Mode.");
        foreach (string image in Directory.GetFiles(AssetsRoot, "*.png", SearchOption.AllDirectories))
            ImportSprite(image.Replace('\\', '/'));

        try
        {
            ApplyToScene("MainMenu", StyleMainMenu);
            ApplyToScene("SelectNation", StyleIntroduction);
            ApplyToScene("Map01", StyleMap);
            AssetDatabase.SaveAssets();
            File.WriteAllText(Result, "PASSED\nSaved Assignment 11–12 art in MainMenu, SelectNation and Map01.");
        }
        finally { if (current.IsValid() && current.isLoaded) SceneManager.SetActiveScene(current); }
    }

    private static void ApplyToScene(string name, Action<Scene> style)
    {
        string path = $"Assets/Scenes/{name}.unity";
        Scene scene = SceneManager.GetSceneByPath(path);
        bool opened = !scene.isLoaded;
        if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        SceneManager.SetActiveScene(scene);
        try
        {
            style(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Failed to save " + path);
        }
        finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
    }

    private static void StyleMainMenu(Scene scene)
    {
        Transform canvas = scene.GetRootGameObjects().First(root => root.GetComponent<MainMenu>() != null).transform;
        Paint(canvas.Find("Background").GetComponent<Image>(), Sprite("Screens/01_Main_Menu"), false);
        Stretch((RectTransform)canvas.Find("Background"));
        RectTransform frame = (RectTransform)canvas.Find("FramePanel");
        Size(frame, Vector2.zero, new Vector2(1920,1080));
        frame.GetComponent<Image>().enabled = false;
        foreach (Transform child in frame)
            if (child.name.StartsWith("LineImage", StringComparison.Ordinal)) child.gameObject.SetActive(false);
        RectTransform buttons = (RectTransform)frame.Find("MenuPanel");
        Size(buttons, Vector2.zero, new Vector2(1920,1080));
        buttons.GetComponent<VerticalLayoutGroup>().enabled = false;
        buttons.Find("OptionButton").gameObject.SetActive(false);

        TMP_Text title = canvas.Find("NameText(TMP)").GetComponent<TMP_Text>();
        Size(title.rectTransform, new Vector2(-485, 269), new Vector2(704, 258));
        ThemeText(title, MainMenu.GameTitle.Replace("the Last", "the\nLast"), 96, Cream, true);
        title.alignment = TextAlignmentOptions.MidlineLeft;
        title.fontStyle = FontStyles.Bold;
        title.transform.SetAsLastSibling();
        var line = Child(frame, "TitleRule", new Vector2(-600,101), new Vector2(465,2));
        PaintColor(Component<Image>(line), Gold, false);
        StyleButton(buttons.Find("NewGameButton").GetComponent<Button>(), new Vector2(-630, 9), new Vector2(404,69), "Start New Game", true);
        StyleButton(buttons.Find("LoadGameButton").GetComponent<Button>(), new Vector2(-630, -80), new Vector2(404,69), "Load Saved Game", false);
        StyleButton(frame.Find("ExitButton").GetComponent<Button>(), new Vector2(-630, -169), new Vector2(404,69), "Exit Game", false);
        TMP_Text hint = Text(frame, "LoadAvailability", new Vector2(-630,-224), new Vector2(400,28));
        ThemeText(hint, "No saved game", 17, Cream, true);
    }

    private static void StyleIntroduction(Scene scene)
    {
        SelectNation select = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<SelectNation>(true)).Single();
        string[] files = { "02_Royal_Command", "02_Departure_Splashscreen", "03_Departure" };
        string[] headings = { "The King’s Command", "Prepare to Leave", "Leaving Europe" };
        for (int i = 0; i < files.Length; i++)
        {
            Transform panel = select.IntroPanels[i].transform;
            Image backdrop = panel.Find("Image").GetComponent<Image>();
            Paint(backdrop, Sprite("Screens/" + files[i]), false);
            Stretch(backdrop.rectTransform);
            panel.Find("ExpeditionImage").gameObject.SetActive(false);
            Image shade = panel.Find("TextBackground").GetComponent<Image>();
            Size(shade.rectTransform, new Vector2(0,-372), new Vector2(1730,208));
            PaintColor(shade, new Color(.035f,.10f,.13f,.93f), false);
            TMP_Text title = panel.Find("Title").GetComponent<TMP_Text>();
            Size(title.rectTransform, new Vector2(-138,-321), new Vector2(1350,66));
            ThemeText(title, headings[i], 53, Gold, true);
            title.alignment = TextAlignmentOptions.MidlineLeft;
            TMP_Text body = panel.Find("MissionText").GetComponent<TMP_Text>();
            Size(body.rectTransform, new Vector2(-138,-404), new Vector2(1350,84));
            ThemeText(body, body.text, 34, Cream, true);
            body.alignment = TextAlignmentOptions.MidlineLeft;
            var next = panel.Find("Button").GetComponent<Button>();
            StyleButton(next, new Vector2(692,-392), new Vector2(235,63), "Continue", true);
        }
    }

    private static void StyleMap(Scene scene)
    {
        UIManager ui = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<UIManager>(true)).Single();
        GameManager game = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<GameManager>(true)).Single();
        StyleHarbor(ui, game.ProductData);
        DialogManager manager = ui.GetComponent<DialogManager>();
        string[] roles = { "Naval", null, "Army", "Foreign", "Scout", "King", "Colony", "Trade", "Religion" };
        string[] headings = { "Naval dispatch", null, "Military report", "Diplomatic audience", "Expedition report",
            "The King’s Command", "Colony news", "European trade", "Religious affairs" };
        for (int i = 0; i < roles.Length; i++)
            if (roles[i] != null) StyleDialog(manager.Dialogs[i], roles[i], headings[i]);
        ColonizationWeek14To15Setup.BindExplorationPanel(manager, "firstColonyPanel", "FirstColonyPanel",
            Sprite("Screens/06_First_Colony"), "The First Colony",
            "Your first settlement is founded. Open the town to assign workers and begin production.", "Continue");
        ColonizationWeek14To15Setup.BindExplorationPanel(manager, "firstSalePanel", "FirstSalePanel",
            Sprite("Screens/07_First_European_Sale"), "The First Sale in Europe",
            "Your first cargo from the New World has found a buyer in the European market.", "Continue");
    }

    private static void StyleHarbor(UIManager ui, ProductData[] products)
    {
        Transform harbor = ui.EuropePanel.transform;
        Image view = harbor.Find("Background").GetComponent<Image>();
        Paint(view, Sprite("Screens/Harbor_16x9"), false);
        Transform name = harbor.Find("NamePanel");
        var title = name.Find("EuropeTitle").GetComponent<TMP_Text>();
        Size(title.rectTransform, new Vector2(-565,-124), new Vector2(640,30));
        title.alignment = TextAlignmentOptions.MidlineLeft;
        ThemeText(title, title.text, 21, Cream, true);
        Image hero = Component<Image>(Child(name, "HarborTitleCard", new Vector2(-563,-86), new Vector2(675,146)));
        PaintColor(hero, Ink, false);
        hero.transform.SetAsFirstSibling();
        ThemeText(Text(hero.transform, "Category", new Vector2(-4,45), new Vector2(593,29)), "EUROPE  /  MARKET", 21, Gold, true);
        ThemeText(Text(hero.transform, "Title", new Vector2(-4,4), new Vector2(593,61)), "European Harbor", 47, Cream, true);
        PaintColor(name.GetComponent<Image>(), Ink, false);
        Transform lanes = harbor.Find("UnitPanel");
        foreach (Transform lane in lanes)
            if (lane.TryGetComponent(out Image field)) PaintColor(field, new Color(.045f,.14f,.16f,.86f), field.raycastTarget);
        Transform market = harbor.Find("ProductPanel");
        if (market.TryGetComponent(out Image rail)) PaintColor(rail, Ink, rail.raycastTarget);
        for (int index = 0; index < ui.StockSlotsEurope.Length; index++)
        {
            StockSlot slot = ui.StockSlotsEurope[index];
            Image cell = slot.GetComponent<Image>();
            PaintColor(cell, index % 2 == 0 ? new Color32(22, 54, 61, 255) : new Color32(26, 60, 67, 255), true);
            Size(slot.Image.rectTransform, new Vector2(0,23), new Vector2(52,52));
            Size(slot.StockText.rectTransform, new Vector2(0,-37), new Vector2(114,32));
            ThemeText(slot.StockText, slot.StockText.text, 26, Cream, true);
            TMP_Text product = Text(slot.transform, "ProductName", new Vector2(0,-10), new Vector2(114,25));
            ThemeText(product, products[index].productName, 17, Gold, true);
            product.alignment = TextAlignmentOptions.Center;
            PrefabUtility.RecordPrefabInstancePropertyModifications(cell);
            PrefabUtility.RecordPrefabInstancePropertyModifications(slot.Image.rectTransform);
            PrefabUtility.RecordPrefabInstancePropertyModifications(slot.StockText.rectTransform);
            PrefabUtility.RecordPrefabInstancePropertyModifications(slot.StockText);
        }
        var status = (TMP_Text)new SerializedObject(ui).FindProperty("europeStatus").objectReferenceValue;
        var tile = Component<Image>(Child(harbor, "MarketStatusBackground", new Vector2(-130,-77), new Vector2(1210,38)));
        PaintColor(tile, new Color(.045f,.14f,.16f,.92f), false);
        tile.transform.SetSiblingIndex(lanes.GetSiblingIndex());
        status.transform.SetParent(tile.transform, false);
        Size(status.rectTransform, Vector2.zero, new Vector2(1170,36));
        ThemeText(status, status.text, 23, Cream, true);
        foreach (Button button in harbor.Find("ButtonPanel").GetComponentsInChildren<Button>(true))
            StyleButton(button, ((RectTransform)button.transform).anchoredPosition, ((RectTransform)button.transform).sizeDelta,
                button.GetComponentInChildren<TMP_Text>(true).text, false);
    }

    private static void StyleDialog(Dialog dialog, string role, string heading)
    {
        Transform root = dialog.transform;
        Size((RectTransform)root, Vector2.zero, new Vector2(1920,1080));
        Paint(dialog.GetComponent<Image>(), Sprite("Dialogs/" + (role == "King" ? "Royal_Background" : "Coastal_Background")), true);
        Image plate = Component<Image>(Child(root, "DialogPlate", Vector2.zero, new Vector2(1920,1080)));
        Paint(plate, Sprite("Dialogs/Dialog_Plate_Transparent"), false);
        plate.transform.SetAsFirstSibling();
        Image portrait = dialog.CharImage;
        if (role != "Foreign")
        {
            Size(portrait.rectTransform, Vector2.zero, new Vector2(1920,1080));
            Paint(portrait, Sprite($"Dialogs/{role}_Portrait_Aligned"), false);
        }
        else Size(portrait.rectTransform, new Vector2(-561,-10), new Vector2(535,788));
        portrait.transform.SetSiblingIndex(1);
        TMP_Text title = Text(root, "AdvisorHeading", new Vector2(316,206), new Vector2(1016,69));
        ThemeText(title, heading, 48, Gold, true);
        title.fontStyle = FontStyles.Bold;
        title.alignment = TextAlignmentOptions.MidlineLeft;
        Size((RectTransform)dialog.NotiText.transform.parent, new Vector2(316,2), new Vector2(1016,330));
        Size(dialog.NotiText.rectTransform, Vector2.zero, new Vector2(1016,330));
        ThemeText(dialog.NotiText, dialog.NotiText.text, 39, Cream, true);
        dialog.NotiText.fontSizeMin = 26;
        dialog.NotiText.alignment = TextAlignmentOptions.MidlineLeft;
        RectTransform answers = (RectTransform)dialog.OkayButton.transform.parent;
        Size(answers, Vector2.zero, new Vector2(1920,1080));
        if (answers.TryGetComponent(out VerticalLayoutGroup layout)) layout.enabled = false;
        StyleButton(dialog.YesButton, new Vector2(-29,-249), new Vector2(316,70), null, true);
        StyleButton(dialog.NoButton, new Vector2(315,-249), new Vector2(316,70), null, false);
        StyleButton(dialog.OkayButton, new Vector2(-29,-249), new Vector2(316,70), null, true);
    }

    private static void StyleButton(Button button, Vector2 position, Vector2 dimensions, string text, bool primary)
    {
        Size((RectTransform)button.transform, position, dimensions);
        PaintColor(button.GetComponent<Image>(), primary ? Gold : new Color32(28, 65, 73, 255), true);
        var colors = button.colors;
        colors.disabledColor = new Color(.70f,.73f,.72f,.80f);
        button.colors = colors;
        TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
        Size(label.rectTransform, Vector2.zero, dimensions - new Vector2(20,6));
        ThemeText(label, text ?? label.text, 30, primary ? Ink : Cream, true);
        label.fontStyle = FontStyles.Bold;
    }

    private static TMP_Text Text(Transform parent, string name, Vector2 position, Vector2 dimensions)
    {
        return Component<TextMeshProUGUI>(Child(parent, name, position, dimensions));
    }
    private static void ThemeText(TMP_Text label, string text, float maxSize, Color color, bool fit)
    {
        label.text = text;
        label.color = color;
        label.fontSize = maxSize;
        label.enableAutoSizing = fit;
        label.fontSizeMin = maxSize * .62f;
        label.fontSizeMax = maxSize;
        label.raycastTarget = false;
    }
    private static void Paint(Image image, Sprite sprite, bool raycast)
    {
        image.sprite = sprite;
        image.type = Image.Type.Simple;
        image.preserveAspect = true;
        image.color = Color.white;
        image.raycastTarget = raycast;
    }
    private static void PaintColor(Image image, Color color, bool raycast)
    {
        image.sprite = null;
        image.type = Image.Type.Simple;
        image.color = color;
        image.raycastTarget = raycast;
    }
    private static RectTransform Child(Transform parent, string name, Vector2 position, Vector2 dimensions)
    {
        Transform node = parent.Find(name);
        if (node == null)
        {
            var obj = new GameObject(name, typeof(RectTransform));
            obj.layer = parent.gameObject.layer;
            node = obj.transform;
            node.SetParent(parent, false);
        }
        var rect = (RectTransform)node;
        Size(rect, position, dimensions);
        return rect;
    }
    private static void Size(RectTransform rect, Vector2 position, Vector2 dimensions)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = Mid;
        rect.anchoredPosition = position;
        rect.sizeDelta = dimensions;
    }
    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
    private static T Component<T>(Component obj) where T : Component
        => obj.GetComponent<T>() ?? obj.gameObject.AddComponent<T>();
    private static Sprite Sprite(string entry)
        => AssetDatabase.LoadAssetAtPath<Sprite>($"{AssetsRoot}/{entry}.png") ?? throw new FileNotFoundException(entry);
    private static void ImportSprite(string path)
    {
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        if (importer.textureType == TextureImporterType.Sprite && importer.spriteImportMode == SpriteImportMode.Single &&
            !importer.mipmapEnabled && importer.wrapMode == TextureWrapMode.Clamp) return;
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.mipmapEnabled = false;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.maxTextureSize = 2048;
        importer.textureCompression = TextureImporterCompression.CompressedHQ;
        importer.SaveAndReimport();
    }
}
