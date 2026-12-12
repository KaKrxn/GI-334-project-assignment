using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

internal sealed class MainMenuOptions
{
    private readonly GameObject overlay;
    private readonly CanvasGroup menu;
    private readonly Button opener, mode;
    private readonly TMP_Text modeLabel, volumeValue, cameraValue;
    private readonly Slider volume, camera;
    private bool fullscreen;

    internal MainMenuOptions(Transform canvas, RectTransform frame, Button opener)
    {
        this.opener = opener;
        menu = frame.GetComponent<CanvasGroup>();
        if (menu == null) menu = frame.gameObject.AddComponent<CanvasGroup>();
        RectTransform shade = MenuControls.Box(canvas, "OptionsOverlay", Vector2.zero, Vector2.zero);
        shade.anchorMin = Vector2.zero;
        shade.anchorMax = Vector2.one;
        MenuControls.Paint(shade, new Color32(18, 11, 9, 198), true);
        overlay = shade.gameObject;

        RectTransform panel = MenuControls.Panel(shade, "OptionsPanel", new Vector2(720, 486));
        MenuControls.Label(panel, "Title", "Options", new Vector2(0, 183), new Vector2(610, 54), 43,
            TextAlignmentOptions.Center).color = MenuControls.Gold;

        MenuControls.Label(panel, "VolumeLabel", "Master volume", new Vector2(-176, 101), new Vector2(252, 44), 25);
        volume = CreateSlider(panel, "VolumeSlider", 104, 0, 100);
        volumeValue = MenuControls.Label(panel, "VolumeValue", "", new Vector2(271, 101), new Vector2(72, 36), 22);
        volume.onValueChanged.AddListener(value => volumeValue.text = $"{value:0}%");

        MenuControls.Label(panel, "CameraLabel", "Camera pan speed", new Vector2(-176, 30), new Vector2(252, 44), 25);
        camera = CreateSlider(panel, "CameraSlider", 33, 50, 150);
        cameraValue = MenuControls.Label(panel, "CameraValue", "", new Vector2(271, 30), new Vector2(72, 36), 22);
        camera.onValueChanged.AddListener(value => cameraValue.text = $"{value:0}%");

        MenuControls.Label(panel, "ModeLabel", "Display mode", new Vector2(-176, -46), new Vector2(252, 44), 25);
        mode = MenuControls.Button(panel, "DisplayMode", "", new Vector2(105, -46), new Vector2(270, 50), ToggleMode);
        modeLabel = mode.GetComponentInChildren<TMP_Text>();
        MenuControls.Label(panel, "DisplayHint", "Display mode applies in the standalone game.", new Vector2(0, -109),
            new Vector2(620, 36), 20, TextAlignmentOptions.Center);
        MenuControls.Button(panel, "CancelButton", "Cancel", new Vector2(-123, -181), new Vector2(193, 54), Close);
        MenuControls.Button(panel, "ApplyButton", "Apply", new Vector2(123, -181), new Vector2(193, 54), Apply, primary: true);
        overlay.SetActive(false);
        opener.onClick.AddListener(Open);
    }

    internal void HandleInput()
    {
        if (overlay.activeSelf && Keyboard.current?.escapeKey.wasPressedThisFrame == true)
            Close();
    }

    private void Open()
    {
        PlayerPreferences current = PlayerPreferences.Read();
        volume.SetValueWithoutNotify(Mathf.RoundToInt(current.Volume * 100));
        camera.SetValueWithoutNotify(Mathf.RoundToInt(current.CameraSpeed * 100));
        volumeValue.text = $"{volume.value:0}%";
        cameraValue.text = $"{camera.value:0}%";
        fullscreen = current.Fullscreen;
        modeLabel.text = fullscreen ? "Fullscreen" : "Windowed";
        menu.interactable = false;
        overlay.SetActive(true);
        overlay.transform.SetAsLastSibling();
        EventSystem.current?.SetSelectedGameObject(volume.gameObject);
    }

    private void ToggleMode()
    {
        fullscreen = !fullscreen;
        modeLabel.text = fullscreen ? "Fullscreen" : "Windowed";
    }

    private void Apply()
    {
        new PlayerPreferences(volume.value / 100f, camera.value / 100f, fullscreen).Save();
        Close();
    }

    private void Close()
    {
        overlay.SetActive(false);
        menu.interactable = true;
        EventSystem.current?.SetSelectedGameObject(opener.gameObject);
    }

    private static Slider CreateSlider(RectTransform parent, string name, float y, int minimum, int maximum)
    {
        RectTransform rect = MenuControls.Box(parent, name, new Vector2(103, y), new Vector2(270, 44));
        MenuControls.Paint(rect, new Color32(58, 40, 29, 255), true);
        RectTransform rail = MenuControls.Box(rect, "Rail", Vector2.zero, new Vector2(244, 7));
        MenuControls.Paint(rail, new Color32(128, 90, 55, 255), false);
        RectTransform handle = MenuControls.Box(rail, "Handle", Vector2.zero, new Vector2(19, 27));
        Image knob = MenuControls.Paint(handle, MenuControls.Gold, true);
        Slider slider = rect.gameObject.AddComponent<Slider>();
        slider.targetGraphic = knob;
        slider.handleRect = handle;
        slider.minValue = minimum;
        slider.maxValue = maximum;
        slider.wholeNumbers = true;
        return slider;
    }
}
