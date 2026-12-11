using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

internal sealed class IndependenceView
{
    private readonly GameManager game;
    private readonly Button entry, cancel, confirm, saveAndMenu;
    private readonly RectTransform overlay, confirmationActions, resultActions;
    private readonly TMP_Text heading, progress, details, saveStatus;

    internal bool IsOpen => overlay.gameObject.activeSelf;

    internal IndependenceView(GameManager game, Transform canvas, Button entry)
    {
        this.game = game;
        this.entry = entry;
        overlay = MenuControls.Box(canvas, "IndependenceOverlay", Vector2.zero, Vector2.zero);
        overlay.anchorMin = Vector2.zero;
        overlay.anchorMax = Vector2.one;
        MenuControls.Paint(overlay, new Color32(18, 11, 9, 220), true);

        RectTransform panel = MenuControls.Panel(overlay, "IndependencePanel", new Vector2(1000, 500));
        heading = MenuControls.Label(panel, "Heading", "", new Vector2(0, 174), new Vector2(890, 67),
            48, TextAlignmentOptions.Center);
        heading.color = MenuControls.Gold;
        progress = MenuControls.Label(panel, "Progress", "", new Vector2(0, 92), new Vector2(890, 60),
            34, TextAlignmentOptions.Center);
        details = MenuControls.Label(panel, "Details", "", new Vector2(0, -4), new Vector2(810, 104),
            26, TextAlignmentOptions.Center);
        saveStatus = MenuControls.Label(panel, "SaveStatus", "", new Vector2(0, -190), new Vector2(890, 44),
            24, TextAlignmentOptions.Center);
        saveStatus.color = MenuControls.Gold;

        confirmationActions = MenuControls.Box(panel, "Confirmation", new Vector2(0, -117), Vector2.zero);
        cancel = MenuControls.Button(confirmationActions, "CancelButton", "Return to map", new Vector2(-167, 0),
            new Vector2(306, 58), CloseConfirmation);
        confirm = MenuControls.Button(confirmationActions, "ConfirmButton", "Declare Independence", new Vector2(167, 0),
            new Vector2(306, 58), game.DeclareIndependence);

        resultActions = MenuControls.Box(panel, "Result", new Vector2(0, -117), Vector2.zero);
        MenuControls.Button(resultActions, "SaveButton", "Save Game", new Vector2(-167, 0),
            new Vector2(306, 58), game.SaveGame);
        saveAndMenu = MenuControls.Button(resultActions, "SaveAndMenuButton", "Save & Main Menu", new Vector2(167, 0),
            new Vector2(306, 58), game.SaveAndReturnToMenu);
        overlay.gameObject.SetActive(false);
    }

    internal void ShowConfirmation()
    {
        long bells = game.IndependenceBells;
        int target = GameManager.IndependenceBellTarget;
        bool ready = bells >= target;
        heading.text = "Declare Independence";
        progress.text = $"{bells} / {target} Bells";
        details.text = ready
            ? "Your colonies are ready. Confirm the declaration to win and end this campaign."
            : "Staff Town Halls to produce Bells. The Printing Press increases output, and all your colonies contribute.";
        confirm.interactable = ready;
        Open(confirmation: true, cancel);
    }

    internal void CloseConfirmation()
    {
        if (!IsOpen || !confirmationActions.gameObject.activeSelf) return;
        overlay.gameObject.SetActive(false);
        EventSystem.current?.SetSelectedGameObject(entry.gameObject);
    }

    internal void ShowVictory()
    {
        heading.text = "Independence Declared";
        progress.text = $"Victory · Year {game.Year}";
        details.text = $"Your {game.PlayerFaction.Towns.Count} colonies gained independence with {game.IndependenceBells} Bells.";
        Open(confirmation: false, saveAndMenu);
    }

    internal void ShowSaveMessage(string message) => saveStatus.text = message;

    private void Open(bool confirmation, Button focus)
    {
        saveStatus.text = "";
        confirmationActions.gameObject.SetActive(confirmation);
        resultActions.gameObject.SetActive(!confirmation);
        overlay.SetAsLastSibling();
        overlay.gameObject.SetActive(true);
        EventSystem.current?.SetSelectedGameObject(focus.gameObject);
    }
}
