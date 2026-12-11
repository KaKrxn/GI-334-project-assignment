using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class ColonizationTownBuildingsSetup
{
    private const string Request = "Temp/TownBuildingsSetup.request";
    private const string Result = "Temp/TownBuildingsSetup.result.txt";
    private static readonly Color Paper = new Color(1f, .91f, .74f);
    private static readonly Color Gold = new Color(.96f, .75f, .43f);
    private static readonly Color Card = new Color(.18f, .13f, .085f, .97f);

    [InitializeOnLoadMethod]
    private static void Install() => EditorApplication.update += Tick;

    private static void Tick()
    {
        if (!File.Exists(Request) || File.Exists("Temp/ColonizationEditorRefresh.request") ||
            EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        File.Delete(Request);
        try { Apply(); }
        catch (Exception error) { File.WriteAllText(Result, "FAILED\n" + error); Debug.LogException(error); }
    }

    [MenuItem("Tools/Colonization/Apply Town Buildings")]
    public static void Apply()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != "Assets/Scenes/Map01.unity" || scene.isDirty ||
            SceneManager.sceneCount != 1 || EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Open saved Map01 alone in Edit Mode.");

        UIManager ui = UnityEngine.Object.FindAnyObjectByType<UIManager>();
        Transform town = ui.TownPanel.transform;
        Transform panel = town.Find("ContentPanel/BuildingPanel");
        Transform special = town.Find("UnitPanel/SpecialPanel");
        string[] paths = Directory.GetFiles("Assets/Textures/TownBuildings", "*.png")
            .Select(path => path.Replace('\\', '/')).OrderBy(path => path, StringComparer.Ordinal).ToArray();
        if (paths.Length != TownBuildings.Count) throw new InvalidOperationException("Expected 16 building sprites.");
        Sprite[] sprites = paths.Select(ImportSprite).ToArray();
        var refs = new SerializedObject(ui);
        SerializedProperty slots = refs.FindProperty("buildingSlots");
        slots.arraySize = TownBuildings.Count;
        for (int index = 0; index < slots.arraySize; index++)
        {
            BuildingSlot slot = BindCard(panel, index, sprites[index]);
            slots.GetArrayElementAtIndex(index).objectReferenceValue = slot;
        }

        Text(special, "ProductionTitle", new Vector2(550, 33), new Vector2(0, 105), 24, Gold).text = "SPECIAL PRODUCTION";
        TMP_Text counts = Text(special, "BuildingProduction", new Vector2(555, 88), new Vector2(0, 40), 24, Paper);
        counts.alignment = TextAlignmentOptions.MidlineLeft;
        counts.text = "Hammers   0\nCrosses       0\nBells              0";
        TMP_Text hint = Text(special, "Label", new Vector2(585, 51), new Vector2(0, -38), 19, Paper);
        hint.text = "Drop units on an open building or terrain slot.\nDrag back outside town to stop working.";
        refs.FindProperty("specialProduction").objectReferenceValue = counts;
        refs.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save Map01.");
        File.WriteAllText(Result, "PASSED\nSaved 16 artwork-backed building slots and the special production readout to Map01.");
    }

    private static BuildingSlot BindCard(Transform panel, int index, Sprite sprite)
    {
        var pos = new Vector2(-402 + index % 4 * 268, 201 - index / 4 * 134);
        RectTransform card = Child(panel, $"BuildingSlot{index}", new Vector2(256, 124), pos);
        Image skin = GetOrAdd<Image>(card.gameObject);
        skin.color = Card;
        skin.raycastTarget = true;
        Image artwork = GetOrAdd<Image>(Child(card, "BuildingArtwork", new Vector2(115, 115), new Vector2(-64, 0)).gameObject);
        artwork.sprite = sprite;
        artwork.preserveAspect = true;
        artwork.raycastTarget = false;
        Text(card, "Name", new Vector2(122, 30), new Vector2(58, 42), 21, Paper).text = TownBuildings.Names[index];
        Text(card, "Recipe", new Vector2(122, 26), new Vector2(58, 13), 17, Gold).text = TownBuildings.Summaries[index];

        var building = (TownBuilding)index;
        bool workerSlot = TownBuildings.Recipe(building).Output >= 0 || building == TownBuilding.Schoolhouse;
        RectTransform worker = Child(card, "Worker", new Vector2(58, 58), new Vector2(93, -27));
        Image socket = GetOrAdd<Image>(worker.gameObject);
        socket.color = new Color(.45f, .34f, .20f, .65f);
        socket.raycastTarget = false;
        worker.gameObject.SetActive(workerSlot);
        TMP_Text state = Text(card, "Output", new Vector2(workerSlot ? 68 : 118, 38),
            new Vector2(workerSlot ? 26 : 56, -28), 16, Paper);
        state.text = workerSlot ? "Drop a worker" : "Passive";

        BuildingSlot slot = GetOrAdd<BuildingSlot>(card.gameObject);
        var refs = new SerializedObject(slot);
        refs.FindProperty("building").enumValueIndex = index;
        refs.FindProperty("workerParent").objectReferenceValue = worker;
        refs.FindProperty("outputText").objectReferenceValue = state;
        refs.ApplyModifiedPropertiesWithoutUndo();
        return slot;
    }

    private static Sprite ImportSprite(string path)
    {
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        if (importer == null) throw new FileNotFoundException(path);
        if (importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Single ||
            importer.mipmapEnabled || importer.wrapMode != TextureWrapMode.Clamp)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.maxTextureSize = 512;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path) ?? throw new InvalidOperationException(path + " did not import a sprite.");
    }

    private static RectTransform Child(Transform parent, string name, Vector2 size, Vector2 position)
    {
        Transform found = parent.Find(name);
        if (found == null)
        {
            var obj = new GameObject(name, typeof(RectTransform));
            obj.layer = parent.gameObject.layer;
            found = obj.transform;
            found.SetParent(parent, false);
        }
        var rect = (RectTransform)found;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
        return rect;
    }

    private static TMP_Text Text(Transform parent, string name, Vector2 size, Vector2 pos, int fontSize, Color color)
    {
        TMP_Text text = GetOrAdd<TextMeshProUGUI>(Child(parent, name, size, pos).gameObject);
        text.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
            "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
        text.color = color;
        text.fontSize = fontSize;
        text.enableAutoSizing = true;
        text.fontSizeMin = 12;
        text.fontSizeMax = fontSize;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
        return text;
    }

    private static T GetOrAdd<T>(GameObject obj) where T : Component
    {
        return obj.GetComponent<T>() ?? obj.AddComponent<T>();
    }
}
