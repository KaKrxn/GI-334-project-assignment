using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class ColonizationAiCombatVerification
{
    private const string Request = "Temp/ColonizationAiCombatTest.request";
    private const string Result = "Temp/ColonizationAiCombatTest.result.txt";
    private const string Active = "Colonization.AiCombatVerification";
    private static readonly HashSet<string> Seen = new HashSet<string>();
    private static NavalUnit seaVictim;
    private static LandUnit landVictim;
    private static NavalUnit rivalVictim;
    private static NavalUnit unknownVictim;
    private static NavalUnit incoming;
    private static NavalUnit peacefulPlayer;
    private static Hex contact;
    private static Faction incomingFaction;
    private static int phase;
    private static int captureFrame;
    private static int foreignShows;
    private static double deadline;

    static ColonizationAiCombatVerification()
    {
        EditorApplication.update += Tick;
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Active, false))
            {
                Application.runInBackground = true;
                deadline = EditorApplication.timeSinceStartup + 75;
                phase = captureFrame = foreignShows = 0;
                Seen.Clear();
            }
            if (state == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(Active, false))
            {
                Application.runInBackground = SessionState.GetBool(Active + ".Background", false);
                SessionState.EraseBool(Active);
                SessionState.EraseBool(Active + ".Background");
            }
        };
    }

    private static void Tick()
    {
        if (File.Exists(Request) && !File.Exists("Temp/ColonizationEditorRefresh.request") &&
            !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling && !EditorApplication.isUpdating)
        {
            File.Delete(Request);
            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != "Assets/Scenes/Map01.unity" || scene.isDirty || SceneManager.sceneCount != 1)
            {
                File.WriteAllText(Result, "FAILED: open saved Map01 alone.");
                return;
            }
            SessionState.SetBool(Active + ".Background", Application.runInBackground);
            SessionState.SetBool(Active, true);
            File.WriteAllText(Result, "RUNNING");
            EditorApplication.isPlaying = true;
            return;
        }
        if (!EditorApplication.isPlaying || EditorApplication.isPaused || !SessionState.GetBool(Active, false)) return;
        try
        {
            Require(EditorApplication.timeSinceStartup < deadline, $"Timed out at phase {phase}; reports: {string.Join(", ", Seen)}.");
            GameManager game = GameManager.instance;
            DialogManager dialogs = DialogManager.instance;
            if (game == null || dialogs == null || game.Factions == null || game.PlayerFaction == null) return;
            if (phase == 0 && game.PlayerTurn)
            {
                Arrange(game, dialogs);
                phase = 1;
                game.Endturn();
                Require(AIManager.instance.IsRunning && !game.PlayerTurn, "End turn did not start the real AI coroutine.");
                return;
            }
            if (phase != 1 || !game.PlayerTurn) return;
            if (dialogs.IsOpen)
            {
                Dialog active = dialogs.ActiveDialog;
                if (captureFrame == 0)
                {
                    ScreenCapture.CaptureScreenshot($"Temp/AiCombat_{active.name}.png");
                    captureFrame = Time.frameCount + 4;
                }
                if (Time.frameCount < captureFrame) return;
                captureFrame = 0;
                if (active == dialogs.Dialogs[3])
                {
                    foreignShows++;
                    Require(game.CurForeignFaction == incomingFaction && !incomingFaction.MetByPlayer, "Foreign dialog showed the wrong faction.");
                    active.YesButton.onClick.Invoke();
                    Require(incomingFaction.MetByPlayer && incomingFaction.AtPeaceWithPlayer, "Foreign choice was not recorded.");
                }
                else
                {
                    if (active == dialogs.Dialogs[4])
                        Require(active.NotiText.text.Contains("Known Victim"), "An unknown battle should not receive a Scout report.");
                    if (active == dialogs.Dialogs[2] || active == dialogs.Dialogs[0] || active == dialogs.Dialogs[4])
                        Require(Seen.Add(active.name), "Duplicate combat report: " + active.name);
                    Require(active.OkayButton != null && active.OkayButton.isActiveAndEnabled, "Unexpected modal: " + active.name);
                    active.OkayButton.onClick.Invoke();
                }
                dialogs.PresentTurnNotices();
                return;
            }
            Require(!AIManager.instance.IsRunning && !game.CombatInProgress, "AI turn finished with a battle in progress.");
            Require(seaVictim == null && landVictim == null && rivalVictim == null && unknownVictim == null,
                "Expected AI-initiated outcomes did not resolve.");
            Require(peacefulPlayer != null && incoming != null && incoming.CurHex == contact, "Peaceful encounter moved onto or harmed a player unit.");
            Require(foreignShows == 1 && Seen.SetEquals(new[] { "NavalDialog", "ArmyDialog", "ScoutDialog" }),
                "Did not receive exactly one report in each expected dialog.");
            File.WriteAllText(Result, "PASSED\nActual AI turn initiated naval and land combat against the player and two AI-vs-AI battles. " +
                "Only the known battle generated Scout news. The peaceful AI moved next to the player, stopped short, and Foreign Dialog appeared once after the turn. " +
                "All three report buttons and the treaty choice were invoked from saved Map01.");
            Stop();
        }
        catch (Exception error)
        {
            File.WriteAllText(Result, "FAILED\n" + error);
            Debug.LogException(error);
            Stop();
        }
    }

    private static void Arrange(GameManager game, DialogManager dialogs)
    {
        if (dialogs.IsOpen) dialogs.ActiveDialog.OkayButton.onClick.Invoke();
        foreach (Faction faction in game.Factions)
            foreach (Unit unit in faction.Units) unit.UnitStatus = UnitStatus.Hidden;

        Faction[] europe = game.Factions.Where(faction => faction != game.PlayerFaction && faction.IsEuropean).ToArray();
        Faction aggressor = europe[0];
        aggressor.AtPeaceWithPlayer = false;
        aggressor.MetByPlayer = true;
        incomingFaction = europe[1];
        incomingFaction.MetByPlayer = false;
        incomingFaction.AtPeaceWithPlayer = true;
        Faction rival = europe[2];
        rival.MetByPlayer = true;
        Faction unknown = europe[3];
        unknown.MetByPlayer = false;
        Faction unfamiliar = game.Factions.First(faction => !faction.IsEuropean);
        unfamiliar.MetByPlayer = false;

        SpawnShip(game, aggressor, Sea(game, 46, 8), "AI Caravel", 90);
        seaVictim = SpawnShip(game, game.PlayerFaction, Sea(game, 47, 8), "Player Ship", 1);

        Hex site = game.AllHexes.Cast<Hex>().First(hex => hex.X > 4 && hex.X < 25 && hex.Y > 8 && hex.Y < 25 &&
            hex.HexType != HexType.Ocean && !hex.HasTown && HexCalculator.GetHexAround(game.AllHexes, hex)
                .Exists(neighbor => neighbor.HexType != HexType.Ocean && !neighbor.HasTown && neighbor.MoveCost <= 3));
        Hex neighbor = HexCalculator.GetHexAround(game.AllHexes, site)
            .First(hex => hex.HexType != HexType.Ocean && !hex.HasTown && hex.MoveCost <= 3);
        SpawnLand(game, aggressor, site, 90);
        landVictim = SpawnLand(game, game.PlayerFaction, neighbor, 1);

        contact = Sea(game, 47, 20);
        Hex playerPort = Sea(game, 48, 20);
        incoming = SpawnShip(game, incomingFaction, Sea(game, 46, 20), "Peaceful Envoy", 90);
        peacefulPlayer = SpawnShip(game, game.PlayerFaction, playerPort, "Peaceful Player", 1);
        incoming.SetUnitDestination(playerPort);

        Hex rivalHex = Sea(game, 47, 35);
        rivalVictim = SpawnShip(game, unknown, rivalHex, "Known Victim", 1);
        SpawnShip(game, rival, Sea(game, 46, 35), "Known Attacker", 90).SetUnitDestination(rivalHex);

        Hex unknownHex = Sea(game, 47, 50);
        unknownVictim = SpawnShip(game, unfamiliar, unknownHex, "Unknown Victim", 1);
        SpawnShip(game, unknown, Sea(game, 46, 50), "Unknown Attacker", 90).SetUnitDestination(unknownHex);
        game.SelectPlayerUnit(seaVictim);
    }

    private static Hex Sea(GameManager game, int x, int y)
    {
        Hex hex = game.AllHexes[x, y];
        Require(hex.HexType == HexType.Ocean, "Expected an eastern sea fixture.");
        return hex;
    }

    private static NavalUnit SpawnShip(GameManager game, Faction faction, Hex hex, string name, int strength)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<NavalUnit>("Assets/Prefabs/Units/NavalUnit.prefab");
        NavalUnit unit = Object.Instantiate(prefab, faction.UnitParent);
        unit.UnitInit(game, faction, game.NavalUnitData[0]);
        var data = new SerializedObject(unit);
        data.FindProperty("unitName").stringValue = name;
        data.ApplyModifiedPropertiesWithoutUndo();
        unit.Strength = strength;
        unit.SetupPosition(hex);
        faction.Units.Add(unit);
        return unit;
    }

    private static LandUnit SpawnLand(GameManager game, Faction faction, Hex hex, int strength)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<LandUnit>("Assets/Prefabs/Units/LandUnit.prefab");
        LandUnit unit = Object.Instantiate(prefab, faction.UnitParent);
        unit.UnitInit(game, faction, game.LandUnitData[1]);
        unit.Strength = strength;
        unit.SetupPosition(hex);
        faction.Units.Add(unit);
        return unit;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void Stop()
    {
        Application.runInBackground = SessionState.GetBool(Active + ".Background", false);
        EditorApplication.isPlaying = false;
    }
}
