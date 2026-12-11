using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

internal sealed class TownConstructionView
{
    private static readonly Color ButtonColor = new Color32(99, 69, 46, 255);
    private static readonly Color SelectedColor = new Color32(103, 115, 82, 255);
    private readonly Button entry, confirm;
    private readonly Button[] projects = new Button[TownBuildings.Names.Length];
    private readonly TMP_Text[] projectLabels = new TMP_Text[TownBuildings.Names.Length];
    private readonly TMP_Text summary, treasury, details, benefit, status, confirmLabel;
    private readonly GameObject overlay;
    private readonly CanvasGroup townControls;
    private readonly Func<bool> canOpen;
    private readonly Action refreshTown;
    private Town town;
    private TownBuilding selected;

    internal bool IsOpen => overlay.activeSelf;

    internal TownConstructionView(GameObject townPanel, Transform canvas, Func<bool> canOpen, Action refreshTown)
    {
        this.canOpen = canOpen;
        this.refreshTown = refreshTown;
        townControls = townPanel.GetComponent<CanvasGroup>();
        if (townControls == null) townControls = townPanel.AddComponent<CanvasGroup>();

        entry = MenuControls.Button(townPanel.transform, "ConstructionButton", "Construction", new Vector2(-665, -120),
            new Vector2(242, 39), Open);
        summary = MenuControls.Label(townPanel.transform, "ConstructionSummary", "", new Vector2(-246, -120),
            new Vector2(565, 38), 20);
        summary.color = new Color32(60, 43, 28, 255);

        RectTransform shade = MenuControls.Box(canvas, "TownConstructionOverlay", Vector2.zero, Vector2.zero);
        shade.anchorMin = Vector2.zero;
        shade.anchorMax = Vector2.one;
        MenuControls.Paint(shade, new Color32(18, 11, 9, 208), true);
        overlay = shade.gameObject;
        RectTransform panel = MenuControls.Panel(shade, "ConstructionPanel", new Vector2(1140, 760));
        MenuControls.Label(panel, "Title", "Town Construction", new Vector2(0, 323), new Vector2(1050, 54),
            41, TextAlignmentOptions.Center).color = MenuControls.Gold;
        treasury = MenuControls.Label(panel, "Hammers", "", new Vector2(0, 271), new Vector2(1000, 32),
            25, TextAlignmentOptions.Center);

        for (int i = 0; i < projects.Length; i++)
        {
            var building = (TownBuilding)i;
            var position = new Vector2(-360 + (i % 3) * 360, 205 - (i / 3) * 56);
            projects[i] = MenuControls.Button(panel, building + "Project", "", position, new Vector2(342, 51), () => Select(building));
            projectLabels[i] = projects[i].GetComponentInChildren<TMP_Text>();
            projectLabels[i].fontSize = 20;
        }

        details = MenuControls.Label(panel, "ProjectDetails", "", new Vector2(0, -131), new Vector2(1040, 44),
            27, TextAlignmentOptions.Center);
        benefit = MenuControls.Label(panel, "ProjectBenefit", "", new Vector2(0, -181), new Vector2(1050, 37),
            22, TextAlignmentOptions.Center);
        status = MenuControls.Label(panel, "ProjectStatus", "", new Vector2(0, -228), new Vector2(1050, 35),
            22, TextAlignmentOptions.Center);
        status.color = MenuControls.Gold;

        MenuControls.Button(panel, "BackButton", "Back to town", new Vector2(-170, -309), new Vector2(268, 57), Close);
        confirm = MenuControls.Button(panel, "StartProjectButton", "", new Vector2(170, -309), new Vector2(268, 57), StartProject);
        confirmLabel = confirm.GetComponentInChildren<TMP_Text>();
        overlay.SetActive(false);
    }

    internal void Refresh(Town current)
    {
        town = current;
        summary.text = town.ActiveConstruction is TownBuilding building
            ? $"Under construction: {Name(building)} ({TimeRemaining(town.ConstructionTurns)})"
            : $"Granary: Level {town.BuildingLevel(TownBuilding.Granary)}   /   Lumber yard: Level {town.BuildingLevel(TownBuilding.LumberYard)}";
        if (IsOpen) RefreshProject();
    }

    private void Open()
    {
        if (town == null || !canOpen()) return;
        selected = town.ActiveConstruction ?? TownBuilding.Granary;
        townControls.interactable = false;
        overlay.SetActive(true);
        overlay.transform.SetAsLastSibling();
        RefreshProject();
        EventSystem.current?.SetSelectedGameObject(projects[(int)selected].gameObject);
    }

    internal void Close()
    {
        if (!IsOpen) return;
        overlay.SetActive(false);
        townControls.interactable = true;
        EventSystem.current?.SetSelectedGameObject(entry.gameObject);
    }

    private void Select(TownBuilding building)
    {
        selected = building;
        RefreshProject();
    }

    private void StartProject()
    {
        if (IsOpen && canOpen() && town.TryStartConstruction(selected)) refreshTown();
    }

    private void RefreshProject()
    {
        treasury.text = $"Available Hammers: {town.Hammers}";
        for (int i = 0; i < projects.Length; i++)
        {
            var building = (TownBuilding)i;
            int level = town.BuildingLevel(building);
            string label = town.ActiveConstruction == building ? "In progress" :
                level == 0 ? "Not built" : $"Level {level}";
            projectLabels[i].text = $"{Name(building)}\n{label}";
            projects[i].targetGraphic.color = building == selected ? SelectedColor : ButtonColor;
        }

        int selectedLevel = town.BuildingLevel(selected);
        bool complete = selectedLevel >= Town.MaximumBuildingLevel;
        bool coastalOnly = selected == TownBuilding.Dock && !town.IsCoastal;
        int cost = town.ConstructionCost(selected);
        string action = selectedLevel == 0 ? "Build" : "Upgrade";
        details.text = complete ? $"{Name(selected)} · Level {selectedLevel}" :
            $"{action} {Name(selected)} · {cost} Hammers · {TimeRemaining(town.ConstructionDuration(selected))}";
        benefit.text = TownBuildings.ConstructionBenefit(selected);
        status.text = town.ActiveConstruction is TownBuilding pending ? $"{Name(pending)} · {TimeRemaining(town.ConstructionTurns)} remaining" :
            coastalOnly ? "Available in coastal towns." : complete ? "Maximum level reached." :
            town.Hammers < cost ? $"Need {cost - town.Hammers} more Hammers." : "";
        confirmLabel.text = action;
        confirm.interactable = town.CanStartConstruction(selected);
    }

    private static string Name(TownBuilding building) => TownBuildings.Names[(int)building];

    private static string TimeRemaining(int turns) => turns == 1 ? "1 turn" : $"{turns} turns";
}
