using System;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class ColonizationOptionsRecruitmentVerification
{
    private const string Request = "Temp/ColonizationOptionsRecruitmentTest.request";
    private const string Result = "Temp/ColonizationOptionsRecruitmentTest.result.txt";
    private const string Active = "Colonization.OptionsRecruitmentTest";
    private const string Prefix = "BeyondTheLastChart.Options.";
    private static readonly string[] Keys = { "Volume", "CameraSpeed", "Fullscreen" };
    private static int step, captureFrame, targetFrame, displayMode;
    private static double deadline;
    private static Keyboard keyboard;
    private static float cameraStart;
    private static LandUnit arrivingRecruit;
    private static Hex landing;
    private static Transform Options(MainMenu menu) => menu.transform.Find("OptionsOverlay/OptionsPanel");

    static ColonizationOptionsRecruitmentVerification()
    {
        EditorApplication.update += Tick;
        EditorApplication.playModeStateChanged += state =>
        {
            if (!SessionState.GetBool(Active, false)) return;
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                Application.runInBackground = true;
                InputSystem.settings.editorInputBehaviorInPlayMode =
                    InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                step = captureFrame = 0;
                deadline = EditorApplication.timeSinceStartup + 100;
            }
            else if (state == PlayModeStateChange.EnteredEditMode)
            {
                RestorePreferences();
                InputSystem.settings.editorInputBehaviorInPlayMode =
                    (InputSettings.EditorInputBehaviorInPlayMode)SessionState.GetInt(Active + ".Input", 0);
                InputSystem.settings.backgroundBehavior =
                    (InputSettings.BackgroundBehavior)SessionState.GetInt(Active + ".InputBackground", 0);
                Application.runInBackground = SessionState.GetBool(Active + ".Background", false);
                SessionState.EraseBool(Active);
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
            BackupPreferences();
            SessionState.SetBool(Active, true);
            SessionState.SetBool(Active + ".Background", Application.runInBackground);
            SessionState.SetInt(Active + ".Input", (int)InputSystem.settings.editorInputBehaviorInPlayMode);
            SessionState.SetInt(Active + ".InputBackground", (int)InputSystem.settings.backgroundBehavior);
            File.WriteAllText(Result, "RUNNING");
            EditorApplication.isPlaying = true;
            return;
        }
        if (!EditorApplication.isPlaying || EditorApplication.isPaused || !SessionState.GetBool(Active, false)) return;
        try
        {
            Require(deadline > 0 && EditorApplication.timeSinceStartup < deadline, $"Timed out at step {step}.");
            Advance();
        }
        catch (Exception error)
        {
            File.WriteAllText(Result, $"FAILED at step {step}\n{error}");
            Debug.LogException(error);
            Finish();
        }
    }

    private static void Advance()
    {
        MainMenu menu = Object.FindAnyObjectByType<MainMenu>();
        GameManager game = GameManager.instance;
        UIManager ui = UIManager.instance;
        EuropeManager europe = EuropeManager.instance;

        switch (step)
        {
            case 0:
                SetSaveDirectory(Path.GetFullPath(Path.Combine("Temp", "RecruitTest-" + Guid.NewGuid().ToString("N"))));
                SceneManager.LoadScene("MainMenu");
                step++;
                return;
            case 1:
                if (menu == null || Options(menu) == null) return;
                Transform options = Options(menu);
                Click(menu.transform, "FramePanel/MenuPanel/OptionButton");
                Require(options.gameObject.activeInHierarchy, "Options did not open.");
                options.Find("VolumeSlider").GetComponent<Slider>().value = 37;
                options.Find("CameraSlider").GetComponent<Slider>().value = 135;
                bool wasFullscreen = options.Find("DisplayMode/Label").GetComponent<TMP_Text>().text == "Fullscreen";
                Click(options, "DisplayMode");
                displayMode = wasFullscreen ? 0 : 1;
                step++;
                return;
            case 2:
                if (!Capture("OptionsScreen")) return;
                Click(Options(menu), "ApplyButton");
                Require(!Options(menu).gameObject.activeInHierarchy && Mathf.Approximately(AudioListener.volume, .37f),
                    "Applying Options did not set the master volume.");
                CheckPreferences();
                Click(menu.transform, "FramePanel/MenuPanel/OptionButton");
                Options(menu).Find("VolumeSlider").GetComponent<Slider>().value = 80;
                Options(menu).Find("CameraSlider").GetComponent<Slider>().value = 55;
                Click(Options(menu), "DisplayMode");
                Click(Options(menu), "CancelButton");
                CheckPreferences();
                SceneManager.LoadScene("MainMenu");
                step++;
                return;
            case 3:
                if (menu == null || Options(menu) == null) return;
                Click(menu.transform, "FramePanel/MenuPanel/OptionButton");
                Require(Options(menu).Find("VolumeSlider").GetComponent<Slider>().value == 37 &&
                    Options(menu).Find("CameraSlider").GetComponent<Slider>().value == 135 &&
                    Options(menu).Find("DisplayMode/Label").GetComponent<TMP_Text>().text == (displayMode == 1 ? "Fullscreen" : "Windowed"),
                    "Options values did not survive a Main Menu scene reload.");
                Click(Options(menu), "CancelButton");
                SceneManager.LoadScene("Map01");
                step++;
                return;
            case 4:
                if (game == null || game.PlayerFaction == null || CameraController.instance == null) return;
                if (DialogManager.instance.IsOpen) DialogManager.instance.AcknowledgeActive();
                CameraController cam = CameraController.instance;
                float panMultiplier = (float)typeof(CameraController).GetField("panMultiplier", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(cam);
                Require(Mathf.Approximately(panMultiplier, 1.35f), "Map camera did not use the saved speed.");
                cameraStart = cam.transform.position.x;
                keyboard = InputSystem.AddDevice<Keyboard>();
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.D));
                targetFrame = Time.frameCount + 40;
                step++;
                return;
            case 5:
                if (CameraController.instance.transform.position.x <= cameraStart && Time.frameCount < targetFrame) return;
                InputSystem.RemoveDevice(keyboard);
                keyboard = null;
                Require(CameraController.instance.transform.position.x > cameraStart, "Camera did not pan with the live movement action.");
                game.PlayerFaction.Money = 399;
                ui.ToggleEuropePanel(true);
                Click(ui.EuropePanel.transform, "ButtonPanel/RECRUITButton");
                Transform poor = ui.transform.Find("RecruitPanel");
                Require(ui.UnitMenuOpen && !poor.Find("FreeColonistsRecruit").GetComponent<Button>().interactable &&
                    !poor.Find("PettyCriminalsRecruit").GetComponent<Button>().interactable, "Recruitment did not disable unaffordable candidates.");
                poor.Find("PettyCriminalsRecruit").GetComponent<Button>().onClick.Invoke();
                Require(europe.LandUnitsInEurope.Count == 0 && game.PlayerFaction.Money == 399, "An unaffordable recruitment charged or spawned a unit.");
                Click(poor, "CloseButton");
                game.PlayerFaction.Money = 1200;
                ui.UpdateMoneyTexts();
                Click(ui.EuropePanel.transform, "ButtonPanel/RECRUITButton");
                step++;
                return;
            case 6:
                if (!Capture("EuropeRecruitment")) return;
                Transform panel = ui.transform.Find("RecruitPanel");
                Button recruit = panel.Find("FreeColonistsRecruit").GetComponent<Button>();
                Require(recruit.interactable, "An affordable colonist could not be recruited.");
                recruit.onClick.Invoke();
                recruit.onClick.Invoke();
                Require(europe.LandUnitsInEurope.Count == 1 && game.PlayerFaction.Money == 600,
                    "Recruitment did not charge the configured price exactly once.");
                Click(ui.EuropePanel.transform, "ButtonPanel/RECRUITButton");
                Click(panel, "PettyCriminalsRecruit");
                Require(europe.LandUnitsInEurope.Count == 2 && game.PlayerFaction.Money == 200 &&
                    ui.WaitingLandUnitsInEuropeIcons.Count == 2 &&
                    europe.LandUnitsInEurope.All(unit => unit.CurHex == null && unit.Faction == game.PlayerFaction),
                    "Recruits were not added to the port queue as player units.");
                NavalUnit docked = game.GenerateHiddenShip(0);
                docked.AddCargo(0, new Cargo(0, 10));
                europe.ShipsInEurope.Add(docked);
                game.SaveGame();
                SceneManager.LoadScene("MainMenu");
                step++;
                return;
            case 7:
                if (menu == null) return;
                Click(menu.transform, "FramePanel/MenuPanel/LoadGameButton");
                step++;
                return;
            case 8:
                if (game == null || game.PlayerFaction == null || !ui.InEurope) return;
                Require(europe.LandUnitsInEurope.Count == 2 && game.PlayerFaction.Money == 200, "Loading lost the recruits or the treasury.");
                foreach (GameObject icon in ui.WaitingLandUnitsInEuropeIcons.ToArray())
                {
                    UnitDrag drag = icon.GetComponent<UnitDrag>();
                    drag.OnPointerClick(new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Right });
                    Button order = ui.OrderPanel.GetComponentsInChildren<Button>().Single(button => button
                        .GetComponentInChildren<TMP_Text>().text.Equals("Board the next ship", StringComparison.OrdinalIgnoreCase));
                    order.onClick.Invoke();
                    Require(drag.LandUnit.UnitStatus == UnitStatus.ToBoard, "Recruit did not receive a boarding order.");
                }
                NavalUnit ship = europe.ShipsInEurope.Single();
                ShipDrag shipDrag = ui.AllShipInEuropeIcons.Single().GetComponent<ShipInPort>().ShipDrag;
                var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left, pointerDrag = shipDrag.gameObject };
                shipDrag.OnBeginDrag(pointer);
                ui.EuropePanel.GetComponentInChildren<ToNewWorldSlot>().OnDrop(pointer);
                Require(europe.ShipsFromEurope.Count == 1 && ship.Passengers.Count == 1 &&
                    europe.LandUnitsInEurope.Count == 1 && europe.LandUnitsInEurope[0].UnitStatus == UnitStatus.ToBoard,
                    "Ship departure did not board one recruit and retain the overflow at port.");
                arrivingRecruit = ship.Passengers[0];
                Require(arrivingRecruit.LandUnitType == LandUnitType.FreeColonists && arrivingRecruit.TransportShip == ship,
                    "The first waiting recruit did not get the available seat.");
                ui.ToggleEuropePanel(false);
                for (int i = 0; i < EuropeManager.EUROPE_DISTANCE; i++)
                {
                    game.GameTurn++;
                    europe.UpdateShipInTransitTurn();
                }
                Require(arrivingRecruit.CurHex != null && arrivingRecruit.CurHex == ship.CurHex &&
                    arrivingRecruit.UnitStatus == UnitStatus.OnBoard && europe.ShipsFromEurope.Count == 0,
                    "The recruited passenger did not reach the New World on its ship.");
                BeginLanding(game, ship);
                step++;
                return;
            case 9:
                if (arrivingRecruit.IsMoving) return;
                Require(arrivingRecruit.CurHex == landing && arrivingRecruit.TransportShip == null &&
                    arrivingRecruit.UnitStatus == UnitStatus.None && arrivingRecruit.gameObject.activeSelf,
                    "The recruited colonist did not disembark as a playable unit.");
                File.WriteAllText(Result, "PASSED: menu Options apply and cancel, saved preferences after scene reload, live camera pan, and recruitment price/queue, save/load, boarding order, capacity, transit and playable landfall.");
                Finish();
                return;
        }
    }

    private static void BeginLanding(GameManager game, NavalUnit ship)
    {
        landing = game.AllHexes.Cast<Hex>().First(hex => hex.HexType != HexType.Ocean && hex.UnitsInHex.Count == 0 &&
            hex.MoveCost <= arrivingRecruit.MovePoint &&
            HexCalculator.GetHexAround(game.AllHexes, hex).Any(adjacent => adjacent.HexType == HexType.Ocean && adjacent.UnitsInHex.Count == 0));
        Hex water = HexCalculator.GetHexAround(game.AllHexes, landing)
            .First(hex => hex.HexType == HexType.Ocean && hex.UnitsInHex.Count == 0);
        ship.SetupPosition(water);
        arrivingRecruit.SetupPosition(water);
        game.SelectPlayerUnit(arrivingRecruit);
        game.HandleMapOrder(landing);
        Require(arrivingRecruit.IsMoving, "Recruited passenger did not accept a map order.");
    }

    private static bool Capture(string name)
    {
        if (captureFrame == 0)
        {
            ScreenCapture.CaptureScreenshot($"Temp/{name}.png");
            captureFrame = Time.frameCount + 3;
        }
        if (Time.frameCount < captureFrame) return false;
        captureFrame = 0;
        return true;
    }

    private static void Click(Transform parent, string path)
    {
        Button button = parent.Find(path).GetComponent<Button>();
        Require(button.IsActive() && button.IsInteractable(), path + " is unavailable.");
        button.onClick.Invoke();
    }

    private static void CheckPreferences()
    {
        Require(Mathf.Approximately(PlayerPrefs.GetFloat(Prefix + Keys[0]), .37f) &&
            Mathf.Approximately(PlayerPrefs.GetFloat(Prefix + Keys[1]), 1.35f) &&
            PlayerPrefs.GetInt(Prefix + Keys[2], -1) == displayMode,
            "Applied preferences were lost or Cancel saved uncommitted values.");
    }

    private static void BackupPreferences()
    {
        for (int i = 0; i < Keys.Length; i++)
        {
            string key = Prefix + Keys[i];
            SessionState.SetBool(key, PlayerPrefs.HasKey(key));
            if (i == 2) SessionState.SetInt(key, PlayerPrefs.GetInt(key));
            else SessionState.SetFloat(key, PlayerPrefs.GetFloat(key));
        }
        SessionState.SetFloat(Active + ".Volume", AudioListener.volume);
    }

    private static void RestorePreferences()
    {
        for (int i = 0; i < Keys.Length; i++)
        {
            string key = Prefix + Keys[i];
            if (!SessionState.GetBool(key, false)) PlayerPrefs.DeleteKey(key);
            else if (i == 2) PlayerPrefs.SetInt(key, SessionState.GetInt(key, 0));
            else PlayerPrefs.SetFloat(key, SessionState.GetFloat(key, 1f));
        }
        PlayerPrefs.Save();
        AudioListener.volume = SessionState.GetFloat(Active + ".Volume", 1f);
    }

    private static void SetSaveDirectory(string path) => typeof(GameManager).Assembly.GetType("CampaignStorage", true)
        .GetProperty("DirectoryOverride", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, path);

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void Finish()
    {
        if (keyboard != null) InputSystem.RemoveDevice(keyboard);
        keyboard = null;
        SetSaveDirectory(null);
        EditorApplication.isPlaying = false;
    }
}
