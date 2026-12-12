using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public enum CombatReportKind { None, Naval, Army, Scout }

public partial class DialogManager : MonoBehaviour
{
    public static DialogManager instance;
    [SerializeField] private Dialog navalDialog;
    [SerializeField] private DialogData toEuropeData;
    [SerializeField] private GameObject modalBlock;
    // Manual order: Naval, AI, Army, Foreign, Scout, King, Colony, Trade, Religious, Combat.
    [SerializeField] private Dialog[] dialogs;
    private readonly Queue<Action> pending = new Queue<Action>();
    private readonly HashSet<Faction> queuedFactions = new HashSet<Faction>();
    private Dialog activeDialog;
    private Dialog combatReport;
    private bool resumeAiNotice;
    private bool europeQuestion;
    private int lastClosedFrame = -1;
    public bool HasWeek12Configuration { get { return dialogs != null && dialogs.Length == 10 && dialogs[9] != null; } }
    public bool IsOpen { get { return activeDialog != null && activeDialog.gameObject.activeSelf; } }
    public bool ConsumesEscape => IsOpen || Time.frameCount == lastClosedFrame;
    public bool IsAIMoveOpen { get { return HasWeek12Configuration && activeDialog == dialogs[1] && IsOpen; } }
    public bool IsEuropeQuestion { get { return europeQuestion && activeDialog == navalDialog && IsOpen; } }
    public Dialog ActiveDialog { get { return activeDialog; } }
    public Dialog NavalDialog { get { return navalDialog; } }
    public Dialog[] Dialogs { get { return dialogs; } }
    private void Awake() { instance = this; }
    private void OnDestroy() { if (instance == this) instance = null; }
    private void Update()
    {
        if (IsOpen && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            if (IsEuropeQuestion) NoGoToEurope();
            else if (activeDialog.OkayButton != null && activeDialog.OkayButton.gameObject.activeSelf && !IsAIMoveOpen) AcknowledgeActive();
        }
        Pump();
    }
    private void Pump()
    { if (!IsOpen && pending.Count > 0 && GameManager.instance != null && GameManager.instance.PlayerTurn && !GameManager.instance.CombatInProgress) pending.Dequeue()(); }
    private void Queue(Action action) { pending.Enqueue(action); Pump(); }
    private void Show(Dialog dialog, bool preserveEurope = false)
    {
        if (!preserveEurope) UIManager.instance.CheckActiveUIPanel();
        if (dialog.transform.Find("AdvisorHeading")?.GetComponent<TMPro.TMP_Text>() is TMPro.TMP_Text heading)
        {
            MenuControls.Fit(heading, 36, 48, MenuControls.Gold);
            dialog.NotiText.color = MenuControls.Cream;
            MenuControls.StyleButton(dialog.YesButton, primary: true);
            MenuControls.StyleButton(dialog.NoButton);
            MenuControls.StyleButton(dialog.OkayButton, primary: true);
        }
        activeDialog = dialog;
        modalBlock.SetActive(true); modalBlock.transform.SetAsLastSibling(); dialog.transform.parent.SetAsLastSibling();
        dialog.gameObject.SetActive(true); dialog.transform.SetAsLastSibling();
    }
    private void Close()
    {
        if (activeDialog != null)
        {
            activeDialog.gameObject.SetActive(false);
            lastClosedFrame = Time.frameCount;
        }
        activeDialog = null;
        combatReport = null;
        modalBlock.SetActive(false);
        europeQuestion = false;
    }
    public void GoToEuropeQuestion()
    { Queue(() => { navalDialog.DialogGoToEuropeInit(toEuropeData); europeQuestion = true; Show(navalDialog); }); }
    public void YesGoToEurope() { if (!IsEuropeQuestion) return; Close(); EuropeManager.instance.AllowToGoToEurope(); }
    public void NoGoToEurope() { if (!IsEuropeQuestion) return; Close(); EuropeManager.instance.DeclineGoToEurope(); }
    public void ToggleNavalDialog(bool show)
    { if (show) Show(navalDialog); else if (activeDialog == navalDialog) { if (IsEuropeQuestion) NoGoToEurope(); else { Close(); GameManager.instance.CompleteCombatPresentation(); } } }
    public void CombatAnalysisInit(Unit attacker, Unit defender, int defenseBonus = 0)
    { dialogs[9].DialogCombatAnalysisInit(attacker, defender, defenseBonus); }
    public void ToggleCombatPanel(bool show)
    { if (show) Show(dialogs[9]); else if (activeDialog == dialogs[9]) Close(); }
    public void BeginCombatAnalysis()
    {
        resumeAiNotice = IsAIMoveOpen;
        if (resumeAiNotice) Close();
        ToggleCombatPanel(true);
    }
    public void EndCombatAnalysis()
    {
        ToggleCombatPanel(false);
        if (resumeAiNotice && AIManager.instance != null && AIManager.instance.IsRunning)
            ToggleAiMoveDialog(true);
        resumeAiNotice = false;
    }
    public void ShowCombatResult(CombatReportKind kind, string winner, string loser)
    {
        if (kind == CombatReportKind.None) return;
        Dialog dialog = kind == CombatReportKind.Naval ? navalDialog : dialogs[kind == CombatReportKind.Army ? 2 : 4];
        void Present()
        {
            dialog.DialogCombatResultInit(winner, loser);
            Show(dialog);
            combatReport = dialog;
        }
        // Reports caused by the AI wait for the player turn. Player attacks keep immediate feedback.
        if (GameManager.instance.PlayerTurn && !IsOpen) Present();
        else Queue(Present);
    }
    public void PresentTurnNotices() => Pump();
    public void ToggleAiMoveDialog(bool show)
    {
        if (!HasWeek12Configuration) return;
        if (show) { dialogs[1].ShowNotiText($"Year: {GameManager.instance.Year}\nAI is moving..."); dialogs[1].OkayButton.gameObject.SetActive(false); Show(dialogs[1]); }
        else if (activeDialog == dialogs[1]) Close();
    }
    public void RequestForeignFaction(Faction faction)
    {
        if (!HasWeek12Configuration || faction == null || faction.MetByPlayer || (activeDialog == dialogs[3] && GameManager.instance.CurForeignFaction == faction) || !queuedFactions.Add(faction)) return;
        Queue(() => { queuedFactions.Remove(faction); if (faction == null || faction.MetByPlayer) return; GameManager.instance.CurForeignFaction = faction; dialogs[3].DialogNativeIntroInit(faction); Show(dialogs[3]); });
    }
    public void ToggleForeignDialog(bool show)
    {
        if (show) RequestForeignFaction(GameManager.instance.CurForeignFaction);
        else if (HasWeek12Configuration && activeDialog == dialogs[3]) { Close(); GameManager.instance.CurForeignFaction = null; }
    }
    public void MakePeaceWithNation(bool peace)
    {
        Faction faction = GameManager.instance.CurForeignFaction;
        if (!HasWeek12Configuration || activeDialog != dialogs[3] || faction == null || faction.MetByPlayer) return;
        faction.MetByPlayer = true; faction.AtPeaceWithPlayer = peace;
        if (peace) ToggleForeignDialog(false); else dialogs[3].ThisMeansWar(faction);
    }
    public void ShowFirstKingQuestDialogText()
    {
        if (!HasWeek12Configuration) return;
        Queue(() => ShowKingQuest(GameManager.instance.KingQuestOrders));
    }

    internal void ReviewKingQuest()
    {
        GameManager game = GameManager.instance;
        if (!HasWeek12Configuration || HasUnresolvedNotices || !game.PlayerTurn || game.CombatInProgress ||
            UIManager.instance.HasUnfinishedInteraction) return;
        ShowKingQuest(game.KingQuestOrders);
    }

    internal void ShowKingQuestCompleted()
    {
        // Wait for the cargo drop or founding action to finish and keep earlier notices in order.
        if (HasWeek12Configuration)
            pending.Enqueue(() => ShowKingQuest(GameManager.instance.KingQuestCompletionNotice));
    }

    private void ShowKingQuest(string text)
    {
        Dialog king = dialogs[5];
        king.ShowNotiText(text);
        Show(king, preserveEurope: true);
    }

    public void ToggleKingDialog(bool show) { if (show) ShowFirstKingQuestDialogText(); else if (HasWeek12Configuration && activeDialog == dialogs[5]) Close(); }
    private void Colony(string text) { if (HasWeek12Configuration) Queue(() => { dialogs[6].ShowNotiText(text); Show(dialogs[6]); }); }
    public void ShowColonyClearLandText() { Colony("You must build a settlement on cleared land or hill, not forest or mountain. Press <color=yellow>P</color> to clear forest."); }
    public void ShowColonyNotEnoughToolsText(int count) { Colony($"You don't have enough tools. This unit currently has only <color=yellow>{count}</color> tools. You must have at least 20 tools. Buy more tools from Europe or get it from Blacksmith's house"); }
    public void ShowColonyHasOtherTownAround() { Colony("You can't build a settlement next to another settlement or village."); }
    public void ToggleColonyDialog(bool show) { if (!show && HasWeek12Configuration && activeDialog == dialogs[6]) Close(); }
    public void AcknowledgeActive()
    {
        if (!IsOpen || activeDialog.OkayButton == null || !activeDialog.OkayButton.gameObject.activeSelf) return;
        if (activeDialog == combatReport)
        {
            Close();
            GameManager.instance.CompleteCombatPresentation();
        }
        else if (activeDialog == newLandPanel || activeDialog == landFirstTimePanel) ContinueExplorationEvent();
        else if (HasWeek12Configuration && activeDialog == dialogs[2] && warDefender != null) AttackAfterDeclaration();
        else if (activeDialog == navalDialog) ToggleNavalDialog(false);
        else if (HasWeek12Configuration && activeDialog == dialogs[3]) ToggleForeignDialog(false);
        else Close();
    }
}
