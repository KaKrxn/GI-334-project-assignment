using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class ColonizationWeek14To15Setup
{
    public const string Request = "Temp/ColonizationWeek14To15.request";
    public const string Result = "Temp/ColonizationWeek14To15.result.txt";

    private static readonly (string Name, string Art)[] NewUnits =
    {
        ("Sugar Planters", "LandUnits/SugarPlanter"),
        ("Tobacco Planters", "LandUnits/TobaccoPlanter"),
        ("Cotton Planters", "UserArtwork/Land/15_Cotton_Planter"),
        ("Fur Trappers", "UserArtwork/Land/13_Fur_Trapper"),
        ("Silver Miners", "UserArtwork/Land/11_Ore_Miner"),
        ("Ranchers", "UserArtwork/Land/07_Farmer"),
        ("Rum Distillers", "LandUnits/MasterDistiller"),
        ("Tobacconists", "LandUnits/MasterTobacconist"),
        ("Cotton Weavers", "UserArtwork/Land/16_Cotton_Weaver"),
        ("Fur Traders", "UserArtwork/Land/14_Fur_Trader"),
        ("Missionaries", "UserArtwork/Land/17_Missionary"),
        ("Firebrand Preachers", "LandUnits/Preacher"),
        ("Statesmen", "UserArtwork/Land/18_Statesman"),
        ("Gunsmiths", "UserArtwork/Land/19_Gunsmith"),
        ("Petty Criminals", "UserArtwork/Land/20_Criminal"),
    };

    [InitializeOnLoadMethod]
    private static void Initialize() => EditorApplication.update += CheckRequest;

    private static void CheckRequest()
    {
        if (!File.Exists(Request) || File.Exists("Temp/ColonizationEditorRefresh.request") ||
            EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isUpdating || EditorApplication.isCompiling) return;
        File.Delete(Request);
        try { Apply(); }
        catch (Exception error) { File.WriteAllText(Result, "FAILED\n" + error); Debug.LogException(error); }
    }

    [MenuItem("Tools/Colonization/Apply Weeks 14–15")]
    public static void Apply()
    {
        Scene map = SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || map.isDirty ||
            map.path != "Assets/Scenes/Map01.unity" || SceneManager.sceneCount != 1)
            throw new InvalidOperationException("Open saved Map01 alone in Edit Mode first.");

        GameManager game = Object.FindAnyObjectByType<GameManager>();
        UIManager ui = Object.FindAnyObjectByType<UIManager>();
        DialogManager manager = ui.GetComponent<DialogManager>();
        if (!manager.HasWeek12Configuration || !ui.HasWeek13Configuration)
            throw new InvalidOperationException("Weeks 12–13 must be configured first.");

        Sprite coast = ImportEventSprite("04_Continent_Sighted");
        Sprite landing = ImportEventSprite("05_First_Landfall");
        AddSpecialists(game, ui);
        BindExplorationPanel(manager, "newLandPanel", "NewLandPanel", coast,
            "Land on the horizon", "Sir, we have found a new land!", "Land Ho!");
        BindExplorationPanel(manager, "landFirstTimePanel", "LandFirstTimePanel", landing,
            "First footsteps ashore", "We have landed in the New World for the first time!", "Hurrah!");

        Dialog army = manager.Dialogs[2];
        army.YesButton.interactable = army.NoButton.interactable = true;
        SetButton(army.YesButton, manager.DeclareWar);
        SetButton(army.NoButton, manager.CancelWar);
        army.CharImage.sprite = game.LandUnitData[(int)LandUnitType.VeteranSoldiers].unitIcon;
        manager.Dialogs[4].CharImage.sprite = game.LandUnitData[(int)LandUnitType.SeasonedScouts].unitIcon;
        manager.Dialogs[7].CharImage.sprite = game.LandUnitData[(int)LandUnitType.FurTraders].unitIcon;
        manager.Dialogs[8].CharImage.sprite = game.LandUnitData[(int)LandUnitType.Missionaries].unitIcon;

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(map);
        if (!EditorSceneManager.SaveScene(map)) throw new IOException("Could not save Map01.");
        File.WriteAllText(Result, "PASSED\nSaved Map01 with two Assignment 12 event panels, Army buttons and all 27 land unit data entries.");
    }

    private static Sprite ImportEventSprite(string name)
    {
        string path = $"Assets/Textures/ExplorationEvents/{name}.png";
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) throw new FileNotFoundException(path);
        if (importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Single ||
            importer.mipmapEnabled || importer.maxTextureSize != 2048 || importer.wrapMode != TextureWrapMode.Clamp)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.maxTextureSize = 2048;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static void AddSpecialists(GameManager game, UIManager ui)
    {
        var serializedGame = new SerializedObject(game);
        SerializedProperty units = serializedGame.FindProperty("landUnitData");
        int first = (int)LandUnitType.SugarPlanters;
        if (units.arraySize < first) throw new InvalidOperationException("Existing unit IDs are incomplete.");
        RectTransform content = ui.TrainUnitPanel.GetComponentInChildren<ScrollRect>(true).content;
        Button template = content.Find("Train0").GetComponent<Button>();
        units.arraySize = first + NewUnits.Length;
        for (int index = 0; index < NewUnits.Length; index++)
        {
            int id = first + index;
            var definition = NewUnits[index];
            string path = $"Assets/Scripts/LandUnitsSO/{id:000}_{(LandUnitType)id}.asset";
            LandUnitData data = AssetDatabase.LoadAssetAtPath<LandUnitData>(path);
            if (data == null)
            {
                Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/Textures/{definition.Art}.png");
                if (sprite == null)
                    sprite = AssetDatabase.LoadAllAssetsAtPath($"Assets/Textures/{definition.Art}.png").OfType<Sprite>().FirstOrDefault();
                if (sprite == null)
                {
                    sprite = game.LandUnitData[0].unitIcon;
                    Debug.LogWarning($"Using Free Colonist artwork for {definition.Name}: {definition.Art} has no imported sprite.");
                }
                data = ScriptableObject.CreateInstance<LandUnitData>();
                data.unitName = definition.Name;
                data.landUnitType = (LandUnitType)id;
                data.movePointMax = 3;
                data.visualRange = 1;
                data.strength = 1;
                data.unitIcon = sprite;
                data.price = id == (int)LandUnitType.PettyCriminals ? 400 : 900;
                AssetDatabase.CreateAsset(data, path);
            }
            units.GetArrayElementAtIndex(id).objectReferenceValue = data;
            Button row = content.Find($"Train{id}")?.GetComponent<Button>();
            if (row == null) row = Object.Instantiate(template, content);
            row.name = $"Train{id}";
            row.transform.Find("ProfessionText").GetComponent<TMP_Text>().text = data.unitName;
            row.transform.Find("UnitImage").GetComponent<Image>().sprite = data.unitIcon;
            row.transform.Find("PriceText").GetComponent<TMP_Text>().text = data.price.ToString();
            row.onClick = new Button.ButtonClickedEvent();
            UnityEventTools.AddIntPersistentListener(row.onClick, ui.CreateUnitDragInEuropePort, id);
        }
        serializedGame.ApplyModifiedPropertiesWithoutUndo();
    }

    internal static void BindExplorationPanel(DialogManager manager, string field, string name,
        Sprite sprite, string title, string message, string buttonText)
    {
        Transform parent = manager.Dialogs[0].transform.parent;
        Transform existing = parent.Find(name);
        if (existing != null) Object.DestroyImmediate(existing.gameObject);
        RectTransform root = CreateRect(parent, name, Vector2.zero, Vector2.zero);
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        Image backdrop = root.gameObject.AddComponent<Image>();
        backdrop.sprite = sprite;
        backdrop.preserveAspect = true;

        RectTransform caption = CreateRect(root, "Caption", new Vector2(1460, 212), new Vector2(0, 52));
        caption.anchorMin = caption.anchorMax = new Vector2(.5f, 0);
        caption.pivot = new Vector2(.5f, 0);
        caption.gameObject.AddComponent<Image>().color = new Color(.035f, .10f, .13f, .95f);
        CreateText(caption, "Title", title, new Vector2(960, 72), new Vector2(-170, 42), 56, new Color(1f, .86f, .61f));
        TMP_Text body = CreateText(caption, "Text", message, new Vector2(960, 63), new Vector2(-170, -38), 33, Color.white);
        RectTransform buttonRect = CreateRect(caption, "OkayButton", new Vector2(250, 70), new Vector2(536, -18));
        Image buttonImage = buttonRect.gameObject.AddComponent<Image>();
        buttonImage.color = new Color(.85f, .62f, .34f);
        Button button = buttonRect.gameObject.AddComponent<Button>();
        button.targetGraphic = buttonImage;
        TMP_Text buttonLabel = CreateText(buttonRect, "Text", buttonText, new Vector2(236, 60), Vector2.zero, 32, Color.black);
        buttonLabel.alignment = TextAlignmentOptions.Center;
        SetButton(button, manager.AcknowledgeActive);

        Dialog dialog = root.gameObject.AddComponent<Dialog>();
        SetReference(dialog, "notiText", body);
        SetReference(dialog, "btnOkay", button);
        SetReference(manager, field, dialog);
        root.gameObject.SetActive(false);
    }

    private static RectTransform CreateRect(Transform parent, string name, Vector2 size, Vector2 position)
    {
        var obj = new GameObject(name, typeof(RectTransform));
        obj.layer = parent.gameObject.layer;
        var rect = (RectTransform)obj.transform;
        rect.SetParent(parent, false);
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
        return rect;
    }

    private static TMP_Text CreateText(Transform parent, string name, string value, Vector2 size, Vector2 position, int fontSize, Color color)
    {
        TMP_Text label = CreateRect(parent, name, size, position).gameObject.AddComponent<TextMeshProUGUI>();
        label.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
        label.text = value;
        label.fontSize = fontSize;
        label.color = color;
        label.raycastTarget = false;
        label.alignment = TextAlignmentOptions.MidlineLeft;
        return label;
    }

    private static void SetButton(Button button, UnityEngine.Events.UnityAction action)
    {
        button.onClick = new Button.ButtonClickedEvent();
        UnityEventTools.AddPersistentListener(button.onClick, action);
    }

    private static void SetReference(Object target, string field, Object value)
    {
        var serialized = new SerializedObject(target);
        serialized.FindProperty(field).objectReferenceValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }
}
