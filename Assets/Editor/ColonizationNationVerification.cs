using System;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class ColonizationNationVerification
{
    private const string Request = "Temp/ColonizationNationTest.request";
    private const string Result = "Temp/ColonizationNationTest.result.txt";
    private const string Session = "Colonization.NationTest";
    private static readonly string[] Nations = { "England", "France", "Spain", "Netherlands", "Portugal" };
    private static readonly string[] Leaders = { "John Smith", "Samuel de Champlain", "Hernán Cortés", "Petrus Stuyvesant", "Pedro Álvares Cabral" };
    private static readonly string[] Units = { "Company Pioneer", "Coureur des Bois", "Expedition Veteran", "Dutch Fluyt", "Atlantic Caravel" };
    private static readonly int[] Gold = { 1150, 1100, 1100, 1200, 1100 };
    private static int nation, step, captureFrame;
    private static double deadline;
    private static NavalUnit scoutShip;
    private static Hex coastalSight;
    private static LandUnit pioneer;
    private static Hex landing;

    static ColonizationNationVerification()
    {
        EditorApplication.update += Tick;
        EditorApplication.playModeStateChanged += state =>
        {
            if (!SessionState.GetBool(Session, false)) return;
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                Application.runInBackground = true;
                nation = step = captureFrame = 0;
                deadline = EditorApplication.timeSinceStartup + 150;
            }
            else if (state == PlayModeStateChange.EnteredEditMode)
            {
                Application.runInBackground = SessionState.GetBool(Session + ".Background", false);
                SessionState.EraseBool(Session);
            }
        };
    }

    private static void Tick()
    {
        if (File.Exists(Request) && !File.Exists("Temp/ColonizationEditorRefresh.request") &&
            !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling && !EditorApplication.isUpdating)
        {
            File.Delete(Request);
            if (SceneManager.GetActiveScene().isDirty || SceneManager.sceneCount != 1)
            {
                File.WriteAllText(Result, "FAILED: open one saved scene.");
                return;
            }
            SessionState.SetBool(Session, true);
            SessionState.SetBool(Session + ".Background", Application.runInBackground);
            File.WriteAllText(Result, "RUNNING");
            EditorApplication.isPlaying = true;
            return;
        }
        if (!EditorApplication.isPlaying || EditorApplication.isPaused || !SessionState.GetBool(Session, false)) return;
        try
        {
            Require(deadline > 0 && EditorApplication.timeSinceStartup < deadline, $"Timed out at nation {nation}, step {step}.");
            Advance();
        }
        catch (Exception error)
        {
            File.WriteAllText(Result, $"FAILED at {Nations[nation]}, step {step}\n{error}");
            Debug.LogException(error);
            Finish();
        }
    }

    private static void Advance()
    {
        switch (step)
        {
            case 0:
                SetSaveDirectory(Path.GetFullPath(Path.Combine("Temp", "NationTest-" + Guid.NewGuid().ToString("N"))));
                SceneManager.LoadScene("SelectNation");
                step = 1;
                return;
            case 1:
                if (SceneManager.GetActiveScene().name != "SelectNation") return;
                SelectNation selection = Object.FindAnyObjectByType<SelectNation>();
                selection.NationToggles[nation].isOn = true;
                Require(selection.Index == nation && Settings.playerNationId == nation, "The live nation toggle did not select the intended profile.");
                if (captureFrame == 0)
                {
                    captureFrame = Time.frameCount + 2;
                    return;
                }
                if (Time.frameCount < Math.Abs(captureFrame)) return;
                if (captureFrame > 0)
                {
                    CheckProfile(selection);
                    if (nation == 0 || nation == 1 || nation == 3)
                    {
                        ScreenCapture.CaptureScreenshot($"Temp/NationSelection-{Nations[nation]}.png");
                        captureFrame = -(Time.frameCount + 2);
                        return;
                    }
                }
                captureFrame = 0;
                selection.transform.Find("DownPanel/StartGameButton").GetComponent<Button>().onClick.Invoke();
                for (int i = 0; i < 3; i++)
                {
                    Require(selection.IntroStep == i && selection.IntroPanels[i].gameObject.activeInHierarchy, "Intro sequence broke.");
                    selection.IntroPanels[i].transform.Find("Button").GetComponent<Button>().onClick.Invoke();
                }
                step = 2;
                return;
            case 2:
                if (SceneManager.GetActiveScene().name != "Map01" || GameManager.instance?.PlayerFaction == null) return;
                GameManager game = GameManager.instance;
                Require((int)game.PlayerFaction.Nation == nation && game.PlayerFaction.Money == Gold[nation], "Faction or starting gold did not apply.");
                CheckRoster(game);
                if (DialogManager.instance.IsOpen) DialogManager.instance.AcknowledgeActive();
                if (nation == 0)
                {
                    StartEnglishLanding(game);
                    step = 3;
                }
                else if (nation == 4)
                {
                    StartPortugueseVoyage(game);
                    step = 4;
                }
                else
                {
                    if (nation == 3 && !CaptureMapUnit(game.PlayerFaction.Units.Single(unit => unit.IsExpeditionUnit), "DutchFluyt"))
                        return;
                    CheckProduction(game);
                    NextNation();
                }
                return;
            case 3:
                if (pioneer.IsMoving) return;
                if (DialogManager.instance.IsOpen) { DialogManager.instance.AcknowledgeActive(); return; }
                Require(pioneer.CurHex == landing && pioneer.TransportShip == null, "The Company Pioneer could not disembark.");
                if (!CaptureMapUnit(pioneer, "CompanyPioneer")) return;
                pioneer.BuildSettlement();
                Require(pioneer.UnitStatus == UnitStatus.Building && pioneer.ToolsNum == 100, "The Company Pioneer could not spend tools to found a town.");
                GameManager.instance.CheckUnitBuildingSettlement(GameManager.instance.PlayerFaction, pioneer);
                Require(landing.Town != null && landing.Town.Faction == GameManager.instance.PlayerFaction,
                    "The Company Pioneer could not complete the settlement.");
                CheckProduction(GameManager.instance);
                NextNation();
                return;
            case 4:
                if (scoutShip.IsMoving) return;
                if (DialogManager.instance.IsOpen) { DialogManager.instance.AcknowledgeActive(); return; }
                Require(coastalSight.Visible && scoutShip.MovePoint < scoutShip.MovePointMax, "The Atlantic Caravel did not sail and use its extended sight.");
                CheckProduction(GameManager.instance);
                GameManager.instance.PlayerFaction.Money -= 17;
                GameManager.instance.SaveAndReturnToMenu();
                step = 5;
                return;
            case 5:
                if (SceneManager.GetActiveScene().name != "MainMenu") return;
                var load = Object.FindAnyObjectByType<MainMenu>().transform.Find("FramePanel/MenuPanel/LoadGameButton").GetComponent<Button>();
                Require(load.interactable, "The special-unit campaign did not save.");
                load.onClick.Invoke();
                step = 6;
                return;
            case 6:
                if (SceneManager.GetActiveScene().name != "Map01" || GameManager.instance?.PlayerFaction == null) return;
                Require(GameManager.instance.PlayerFaction.Nation == Nation.Portugal && GameManager.instance.PlayerFaction.Money == Gold[nation] - 17,
                    "Load changed the selected nation or granted the starting bonus twice.");
                CheckRoster(GameManager.instance);
                CheckProfessionArt(GameManager.instance);
                captureFrame = Time.frameCount + 4;
                step = 7;
                return;
            case 7:
                if (Time.frameCount < captureFrame) return;
                ScreenCapture.CaptureScreenshot("Temp/ProfessionArt-Map.png");
                captureFrame = Time.frameCount + 4;
                step = 8;
                return;
            case 8:
                if (Time.frameCount < captureFrame) return;
                File.WriteAllText(Result, "PASSED: all five live nation profiles use the common framed portrait treatment. Four distinct profession sprites spawned on the live map. Company Pioneer and Dutch Fluyt used unique sprites in the profile and on the map. Intro sequences, national bonuses, special units and save/load identities also passed.");
                Finish();
                return;
        }
    }

    private static void CheckProfile(SelectNation selection)
    {
        Transform view = selection.LeaderImage.transform.parent;
        TMP_Text card = selection.NationToggles[nation].transform.Find("NationText(TMP)").GetComponent<TMP_Text>();
        Require(card.text == Nations[nation] && view.Find("NationName").GetComponent<TMP_Text>().text == Nations[nation] &&
            view.Find("LeaderName").GetComponent<TMP_Text>().text == Leaders[nation] &&
            view.Find("UnitName").GetComponent<TMP_Text>().text == Units[nation] &&
            view.Find("Bonuses").GetComponent<TMP_Text>().text.Contains($"+{Gold[nation] - 1000} starting gold") &&
            view.Find("UnitIcon").GetComponent<Image>().sprite != null &&
            view.Find("ArchivePortrait").GetComponent<Image>().sprite != null, "The displayed nation, leader, bonus, or unit preview did not update.");
        CheckExpeditionArt(nation, view.Find("UnitIcon").GetComponent<Image>().sprite);
        Image archive = view.Find("ArchivePortrait").GetComponent<Image>();
        Image frame = view.Find("ArchiveFrame").GetComponent<Image>();
        Material tone = Resources.Load<Material>("NationArchivePortrait");
        Require(archive.isActiveAndEnabled && archive.preserveAspect && tone != null && tone.shader.isSupported &&
            archive.material == tone && frame.isActiveAndEnabled &&
            frame.rectTransform.sizeDelta.x > archive.rectTransform.sizeDelta.x &&
            frame.rectTransform.sizeDelta.y > archive.rectTransform.sizeDelta.y,
            $"The shared historical portrait treatment did not render for {Nations[nation]}.");
        foreach (TMP_Text text in view.GetComponentsInChildren<TMP_Text>())
        {
            text.ForceMeshUpdate();
            Require(!text.isTextOverflowing, $"{text.name} overflowed for {Nations[nation]}.");
        }
    }

    private static void CheckRoster(GameManager game)
    {
        for (int i = 0; i < Nations.Length; i++)
        {
            Faction faction = game.Factions[i];
            Require(faction.Units.Count(unit => unit.IsExpeditionUnit) == 1, "Expected one special unit for " + Nations[i]);
            Unit special = faction.Units.Single(unit => unit.IsExpeditionUnit);
            Require(special.UnitName == Units[i] && special.UnitSprite.sprite != null, "Missing variant or artwork for " + Nations[i]);
            CheckExpeditionArt(i, special.UnitSprite.sprite);
            if (i == 0) Require(special.UnitSprite.sprite != game.LandUnitData[(int)LandUnitType.HardyPioneers].unitIcon,
                "Company Pioneer is sharing the Hardy Pioneer sprite.");
            if (i == 3) Require(special.UnitSprite.sprite != game.NavalUnitData[(int)NavalUnitType.Merchantman].shipIcon,
                "Dutch Fluyt is sharing the Merchantman sprite.");
            if (i == 0) Require(special is LandUnit english && english.MovePointMax == 4 && english.ToolsNum == 120, "Company Pioneer stats are incorrect.");
            if (i == 1) Require(special is LandUnit french && french.LandUnitType == LandUnitType.FurTrappers && french.MovePointMax == 4, "Coureur des Bois is not a playable fur specialist.");
            if (i == 2) Require(special is LandUnit spanish && spanish.Strength == 6 && spanish.HasMusket, "Expedition Veteran stats are incorrect.");
            if (i == 3) Require(special is NavalUnit dutch && dutch.CargoHoldNum == 6, "Dutch Fluyt did not get its cargo capacity.");
            if (i == 4) Require(special is NavalUnit portuguese && portuguese.MovePointMax == 6 && portuguese.VisualRange == 2, "Atlantic Caravel stats are incorrect.");
        }
    }

    private static void CheckExpeditionArt(int index, Sprite sprite)
    {
        string expected = index switch
        {
            0 => "Company_Pioneer.png",
            3 => "Dutch_Fluyt.png",
            _ => null
        };
        if (expected != null)
            Require(Path.GetFileName(AssetDatabase.GetAssetPath(sprite)) == expected,
                $"{Units[index]} is missing its dedicated sprite.");
    }

    private static bool CaptureMapUnit(Unit unit, string name)
    {
        if (captureFrame == 0)
        {
            Require(unit.CurHex != null && unit.UnitSprite.enabled && unit.UnitSprite.gameObject.activeInHierarchy, $"{name} is not visible on the map.");
            CameraController.instance.MoveCamera(unit.CurHex.Pos);
            Camera.main.orthographicSize = 4f;
            ScreenCapture.CaptureScreenshot($"Temp/ExpeditionArt-{name}-Map.png");
            captureFrame = Time.frameCount + 4;
            return false;
        }
        if (Time.frameCount < captureFrame) return false;
        captureFrame = 0;
        return true;
    }

    private static void CheckProduction(GameManager game)
    {
        Hex site = game.AllHexes.Cast<Hex>().First(hex => hex.HexType != HexType.Ocean &&
            hex.HexType != HexType.Mountains && !hex.HasTown && hex != landing &&
            HexCalculator.GetHexAround(game.AllHexes, hex).Any(adjacent => !adjacent.HasTown &&
                (nation != 1 || adjacent.HasForest)));
        Faction side = game.PlayerFaction;
        Unit special = side.Units.Single(unit => unit.IsExpeditionUnit);
        game.GenerateTown(side, site);
        Town town = site.Town;
        if (nation == 0)
        {
            LandUnit worker = game.GenerateHiddenLandUnit((int)LandUnitType.FreeColonists);
            worker.SetupPosition(site);
            town.AssignBuildingWorker(TownBuilding.Carpenter, worker);
            town.Warehouse[5] = 10;
            town.PreviewBuildingTurn();
            Require(town.ProjectedOutput(TownBuilding.Carpenter) == 2, "English hammer bonus did not apply.");
            town.AccumulateToWarehouse();
            Require(town.Hammers == 2 && town.Warehouse[5] == 8, "English hammers were not actually produced.");
        }
        else if (nation == 3)
        {
            town.Warehouse[0] = 200;
            Require(town.RoomForProduct(0) == 25 && ((NavalUnit)special).AddCargo(5, new Cargo(0, 14)) == 0,
                "Dutch warehouse or extra Fluyt hold did not accept cargo.");
        }
        else
        {
            int product = nation == 1 ? 4 : nation == 2 ? 7 : 1;
            Hex field = HexCalculator.GetHexAround(game.AllHexes, site).First(hex => !hex.HasTown && (nation != 1 || hex.HasForest));
            field.ResourceYield = new int[8];
            field.ResourceYield[product] = 4;
            if (nation != 1) field.ClearForest();
            LandUnit worker = special as LandUnit ?? game.GenerateHiddenLandUnit((int)LandUnitType.FreeColonists);
            worker.SetupPosition(site);
            worker.UnitStatus = UnitStatus.WorkInField;
            field.Labor = worker;
            field.YieldID = product;
            if (worker.TransportShip != null)
            {
                worker.TransportShip.Passengers.Remove(worker);
                worker.TransportShip = null;
                worker.transform.SetParent(side.UnitParent, true);
            }
            town.AccumulateToWarehouse();
            Require(town.Warehouse[product] == (nation == 1 ? 9 : 5),
                "The national yield was not added to the town warehouse.");
        }
    }

    private static void StartEnglishLanding(GameManager game)
    {
        pioneer = (LandUnit)game.PlayerFaction.Units.Single(unit => unit.IsExpeditionUnit);
        NavalUnit ship = pioneer.TransportShip;
        landing = game.AllHexes.Cast<Hex>().First(hex => hex.HexType != HexType.Ocean && hex.HexType != HexType.Mountains &&
            !hex.HasTown && !game.CheckIfAroundHexHasTown(hex) && hex.UnitsInHex.Count == 0 &&
            HexCalculator.GetHexAround(game.AllHexes, hex).Any(tile => tile.HexType == HexType.Ocean && tile.UnitsInHex.Count == 0));
        landing.ClearForest();
        Hex sea = HexCalculator.GetHexAround(game.AllHexes, landing).First(tile => tile.HexType == HexType.Ocean && tile.UnitsInHex.Count == 0);
        ship.SetupPosition(sea);
        foreach (LandUnit passenger in ship.Passengers) passenger.SetupPosition(sea);
        game.SelectPlayerUnit(pioneer);
        game.HandleMapOrder(landing);
        Require(pioneer.IsMoving, "Company Pioneer could not start a map order.");
    }

    private static void StartPortugueseVoyage(GameManager game)
    {
        scoutShip = (NavalUnit)game.PlayerFaction.Units.Single(unit => unit.IsExpeditionUnit);
        Hex startingTile = scoutShip.CurHex;
        Hex next = game.AllHexes[startingTile.X - 1, startingTile.Y];
        coastalSight = game.AllHexes[startingTile.X - 3, startingTile.Y];
        Require(!coastalSight.Visible, "Portugal voyage test requires an unseen tile.");
        game.HandleMapOrder(next);
        Require(scoutShip.IsMoving, "Atlantic Caravel could not start a map order.");
    }

    private static void CheckProfessionArt(GameManager game)
    {
        LandUnitType[] roles = { LandUnitType.Farmers, LandUnitType.Ranchers, LandUnitType.OreMiners, LandUnitType.SilverMiners };
        string[] files = { "07_Farmer.png", "Rancher.png", "11_Ore_Miner.png", "Silver_Miner.png" };
        Hex center = game.AllHexes.Cast<Hex>().First(tile => tile.X > 6 && tile.X < 25 && tile.Y > 6 && tile.Y < 54 &&
            Enumerable.Range(-1, roles.Length).All(offset =>
            {
                Hex spot = game.AllHexes[tile.X + offset, tile.Y];
                return spot.HexType != HexType.Ocean && spot.HexType != HexType.Mountains &&
                    !spot.HasTown && spot.UnitsInHex.Count == 0;
            }));
        var sprites = new Sprite[roles.Length];
        for (int i = 0; i < roles.Length; i++)
        {
            Hex spot = game.AllHexes[center.X + i - 1, center.Y];
            LandUnit unit = game.GenerateHiddenLandUnit((int)roles[i]);
            unit.SetupPosition(spot);
            unit.UnitStatus = UnitStatus.None;
            unit.gameObject.SetActive(true);
            unit.ShowHideSprite(true);
            sprites[i] = unit.UnitSprite.sprite;
            Require(unit.LandUnitType == roles[i] && sprites[i] != null &&
                Path.GetFileName(AssetDatabase.GetAssetPath(sprites[i])) == files[i],
                $"{roles[i]} spawned with the wrong artwork.");
            foreach (Hex tile in HexCalculator.GetHexesWithinRange(game.AllHexes, spot, 2)) tile.DiscoverHex();
        }
        Require(sprites.Distinct().Count() == roles.Length, "The four professions share a sprite.");
        CameraController.instance.MoveCamera((center.Pos + game.AllHexes[center.X + 1, center.Y].Pos) * .5f);
        Camera.main.orthographicSize = 4f;
    }

    private static void NextNation()
    {
        nation++;
        step = 0;
    }

    private static void SetSaveDirectory(string path)
    {
        Type storage = typeof(GameManager).Assembly.GetType("CampaignStorage", true);
        storage.GetProperty("DirectoryOverride", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, path);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void Finish()
    {
        SetSaveDirectory(null);
        EditorApplication.isPlaying = false;
    }
}
