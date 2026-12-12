using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[InitializeOnLoad]
public static class ColonizationTownBuildingsVerification
{
    private const string Request = "Temp/TownBuildingsTest.request";
    private const string Result = "Temp/TownBuildingsTest.result.txt";
    private const string Active = "TownBuildings.Test";
    private static double deadline;
    private static int screenshotFrame;

    static ColonizationTownBuildingsVerification()
    {
        EditorApplication.update += Update;
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Active, false))
            {
                Application.runInBackground = true;
                deadline = EditorApplication.timeSinceStartup + 80;
                screenshotFrame = 0;
            }
            if (state == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(Active, false))
            {
                Application.runInBackground = SessionState.GetBool(Active + ".PreviousBackground", false);
                SessionState.EraseBool(Active);
                SessionState.EraseBool(Active + ".PreviousBackground");
            }
        };
    }

    private static void Update()
    {
        if (File.Exists(Request) && !File.Exists("Temp/ColonizationEditorRefresh.request") &&
            !File.Exists("Temp/TownBuildingsSetup.request") && !EditorApplication.isPlayingOrWillChangePlaymode &&
            !EditorApplication.isCompiling && !EditorApplication.isUpdating)
        {
            File.Delete(Request);
            SessionState.SetBool(Active, true);
            SessionState.SetBool(Active + ".PreviousBackground", Application.runInBackground);
            File.WriteAllText(Result, "RUNNING");
            EditorApplication.isPlaying = true;
            return;
        }
        if (!EditorApplication.isPlaying || EditorApplication.isPaused || !SessionState.GetBool(Active, false)) return;
        try
        {
            if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException("Town verification timed out.");
            if (screenshotFrame != 0)
            {
                if (Time.frameCount < screenshotFrame) return;
                File.WriteAllText(Result, "PASSED\n16 unique sprite-backed cards. UnitDrag drop, occupied-slot rejection, reassignment and town-panel reopen. " +
                    "Ore → Tools → Musket and Lumber → Hammers with 2x limits; Crosses and Bells accumulated; all six input/output recipes checked. " +
                    "Expert teaching completed at three turns. Inland Dock rejects staff; coastal Dock available. Warehouse cap preserves existing stock.");
                Finish();
                return;
            }
            GameManager game = GameManager.instance;
            if (game == null || game.Factions == null || game.AllHexes == null || !game.PlayerTurn) return;
            Verify(game);
            Canvas.ForceUpdateCanvases();
            foreach (BuildingSlot card in UIManager.instance.BuildingSlots)
                foreach (string label in new[] { "Name", "Recipe", "Output" })
                {
                    var line = card.transform.Find(label).GetComponent<TMP_Text>();
                    line.ForceMeshUpdate();
                    Require(!line.isTextOverflowing && line.textBounds.size.x <= line.rectTransform.rect.width + 1 &&
                        line.textBounds.size.y <= line.rectTransform.rect.height + 1, $"{card.Building} {label} does not fit.");
                }
            ScreenCapture.CaptureScreenshot("Temp/TownBuildings_PlayMode.png");
            screenshotFrame = Time.frameCount + 5;
        }
        catch (Exception error)
        {
            File.WriteAllText(Result, "FAILED\n" + error);
            Debug.LogException(error);
            Finish();
        }
    }

    private static void Verify(GameManager game)
    {
        DialogManager dialogs = DialogManager.instance;
        if (dialogs.IsOpen) dialogs.ActiveDialog.OkayButton.onClick.Invoke();
        UIManager ui = UIManager.instance;
        Require(ui.BuildingSlots != null && ui.BuildingSlots.Length == 16 && ui.SpecialProduction != null, "Town panel references missing.");
        Require(ui.BuildingSlots.Select(slot => slot.transform.Find("BuildingArtwork").GetComponent<Image>().sprite)
            .Distinct().Count() == 16, "Building cards do not have 16 unique sprites.");

        Hex site = FindTownSite(game, coastal: false);
        game.GenerateTown(game.PlayerFaction, site);
        Town town = site.Town;
        (TownBuilding Building, LandUnitType Type)[] jobs =
        {
            (TownBuilding.Armory, LandUnitType.Gunsmiths), (TownBuilding.Blacksmith, LandUnitType.Blacksmiths),
            (TownBuilding.Carpenter, LandUnitType.Carpenters), (TownBuilding.Church, LandUnitType.FirebrandPreachers),
            (TownBuilding.TownHall, LandUnitType.Statesmen), (TownBuilding.FurTrader, LandUnitType.FurTraders),
            (TownBuilding.Distillery, LandUnitType.RumDistillers), (TownBuilding.Tobacconist, LandUnitType.Tobacconists),
            (TownBuilding.Weaver, LandUnitType.CottonWeavers), (TownBuilding.Stable, LandUnitType.Ranchers),
        };
        LandUnit[] workers = jobs.Select(job => Create(game, site, job.Type)).ToArray();
        LandUnit teacher = Create(game, site, LandUnitType.Farmers);
        LandUnit student = Create(game, site, LandUnitType.FreeColonists);
        LandUnit spare = Create(game, site, LandUnitType.Fishermen);
        town.Warehouse[1] = town.Warehouse[2] = town.Warehouse[3] = town.Warehouse[4] = 10;
        town.Warehouse[0] = 20;
        town.Warehouse[5] = 1;
        town.Warehouse[6] = 10;
        town.Warehouse[7] = 206; // Existing towns may already exceed the new capacity.
        game.SetupCurrentTown(town);

        BuildingSlot blacksmith = ui.BuildingSlots[(int)TownBuilding.Blacksmith];
        TMP_Text recipe = blacksmith.transform.Find("Recipe").GetComponent<TMP_Text>();
        TMP_Text output = blacksmith.transform.Find("Output").GetComponent<TMP_Text>();
        Require(recipe.text == "Iron Ore → Tools" && output.text.Contains("Assign"), "The staffed building recipe or vacant state is unclear.");
        Require(blacksmith.transform.Find("InputIcon").GetComponent<Image>().sprite == game.ProductData[6].icons[0] &&
            blacksmith.transform.Find("OutputIcon").GetComponent<Image>().sprite == game.ProductData[14].icons[0],
            "Blacksmith recipe icons do not match its actual input and output.");
        Color emptySocket = blacksmith.WorkerParent.GetComponent<Image>().color;

        for (int i = 0; i < jobs.Length; i++)
            MoveIcon(workers[i], ui.BuildingSlots[(int)jobs[i].Building]);
        Require(output.text.Contains("+2 Tools") && output.text.Contains("per turn") &&
            blacksmith.WorkerParent.GetComponent<Image>().color != emptySocket,
            "The assigned specialist and projected output were not reflected on the card.");
        town.Warehouse[6] = 0;
        ui.RefreshTownYield();
        Require(output.text.Contains("Needs") && output.text.Contains("Iron Ore"), "The card did not identify a missing ingredient.");
        town.Warehouse[6] = 10;
        ui.RefreshTownYield();
        MoveIcon(teacher, ui.BuildingSlots[(int)TownBuilding.Schoolhouse]);
        MoveIcon(spare, ui.BuildingSlots[(int)TownBuilding.Blacksmith]);
        MoveIcon(spare, ui.BuildingSlots[(int)TownBuilding.Dock]);
        Require(town.BuildingWorker(TownBuilding.Blacksmith) == workers[1] && spare.UnitStatus == UnitStatus.None,
            "An occupied slot or inland dock accepted the wrong worker.");
        Require(town.ProjectedOutput(TownBuilding.Carpenter) == 1 && town.ProjectedOutput(TownBuilding.Blacksmith) == 2 &&
            town.ProjectedOutput(TownBuilding.TownHall) == 3, "Material cap, expert bonus or printing bonus missing in forecast.");
        Require(town.ProjectedFoodChange == TerrainYield.Calculate(site, 0) - 2,
            "The net Food forecast did not account for the stable's inputs.");
        Require(ui.SpecialProduction.text.Contains("Bells") && ui.SpecialProduction.text.Contains("+3/turn"),
            "Special production did not show the actual forecast.");

        ui.ToggleTownPanel(false);
        game.SetupCurrentTown(town);
        BuildingSlot carpenter = ui.BuildingSlots[(int)TownBuilding.Carpenter];
        Require(carpenter.WorkerParent.GetComponentInChildren<UnitDrag>().LandUnit == workers[2], "Town reopened without its worker.");
        MoveIcon(workers[2], ui.TownPanel.GetComponentInChildren<OutsideSlot>(true));
        Require(town.BuildingWorker(TownBuilding.Carpenter) == null && workers[2].UnitStatus == UnitStatus.None,
            "Dropping outside did not unassign the building worker.");
        MoveIcon(workers[2], carpenter);

        town.AccumulateToWarehouse();
        Require(town.Warehouse[6] == 8 && town.Warehouse[14] == 0 && town.Warehouse[15] == 2,
            "The smith and armory did not settle in dependency order.");
        Require(town.Warehouse[5] == 0 && town.Hammers == 1 && town.CrossNum == 2 && town.BellNum == 3,
            "Hammers, Crosses or Bells settled incorrectly.");
        Require(new[] { 8, 9, 10, 11, 12 }.All(id => town.Warehouse[id] == 2),
            "A manufactured good did not receive its specialist output.");
        Require(new[] { 1, 2, 3, 4 }.All(id => town.Warehouse[id] == 8) && town.Warehouse[7] == 206 &&
            town.RoomForProduct(7) == 0, "Consumption or warehouse capacity was wrong.");
        town.AccumulateToWarehouse();
        Require(town.CrossNum == 2, "Duplicate accumulation in the same turn.");
        game.GameTurn++;
        town.AccumulateToWarehouse();
        game.GameTurn++;
        town.AccumulateToWarehouse();
        Require(student.LandUnitType == LandUnitType.Farmers, "School did not train the idle colonist in three turns.");
        ui.RefreshTownYield();
        Hex coast = FindTownSite(game, coastal: true);
        game.GenerateTown(game.PlayerFaction, coast);
        Require(coast.Town.CanWorkAt(TownBuilding.Dock, Create(game, coast, LandUnitType.Fishermen)),
            "The coastal Dock rejected a fisherman.");
    }

    private static Hex FindTownSite(GameManager game, bool coastal) => game.AllHexes.Cast<Hex>().First(hex =>
        hex.HexType != HexType.Ocean && hex.HexType != HexType.Mountains && !hex.HasTown &&
        hex.UnitsInHex.Count == 0 && HexCalculator.GetHexAround(game.AllHexes, hex).Exists(tile => tile.HexType == HexType.Ocean) == coastal);

    private static LandUnit Create(GameManager game, Hex site, LandUnitType type)
    {
        LandUnit unit = game.GenerateHiddenLandUnit((int)type);
        unit.SetupPosition(site);
        unit.UnitStatus = UnitStatus.None;
        unit.gameObject.SetActive(true);
        return unit;
    }

    private static void MoveIcon(LandUnit unit, IDropHandler target)
    {
        UnitDrag drag = UnityEngine.Object.FindObjectsByType<UnitDrag>(FindObjectsSortMode.None)
            .First(icon => icon.LandUnit == unit);
        var pointer = new PointerEventData(EventSystem.current) { pointerDrag = drag.gameObject };
        drag.OnBeginDrag(pointer);
        Require(drag.IsDragging, "The unit icon could not start dragging.");
        target.OnDrop(pointer);
        drag.OnEndDrag(pointer);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void Finish()
    {
        Application.runInBackground = SessionState.GetBool(Active + ".PreviousBackground", false);
        EditorApplication.isPlaying = false;
    }
}
