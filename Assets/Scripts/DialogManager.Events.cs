using UnityEngine;

public partial class DialogManager
{
    [SerializeField] private Dialog newLandPanel;
    [SerializeField] private Dialog landFirstTimePanel;
    [SerializeField] private Dialog firstColonyPanel;
    [SerializeField] private Dialog firstSalePanel;
    public bool HasExplorationEvents => HasWeek12Configuration && newLandPanel != null && landFirstTimePanel != null;
    private Unit warAttacker;
    private Unit warDefender;
    private bool showedFirstColony;
    private bool showedFirstSale;

    internal bool HasUnresolvedNotices => IsOpen || pending.Count != 0;

    internal void CaptureMilestones(CampaignSave save)
    {
        save.firstColony = showedFirstColony;
        save.firstSale = showedFirstSale;
    }

    internal void RestoreMilestones(CampaignSave save)
    {
        showedFirstColony = save.firstColony;
        showedFirstSale = save.firstSale;
    }

    public void ShowFirstColony()
    {
        if (firstColonyPanel == null || showedFirstColony) return;
        showedFirstColony = true;
        Queue(() => Show(firstColonyPanel));
    }

    public void ShowFirstExportSale()
    {
        if (firstSalePanel == null || showedFirstSale) return;
        showedFirstSale = true;
        // Open after the market's cargo drag has released its hold.
        pending.Enqueue(() => Show(firstSalePanel, preserveEurope: true));
    }

    public void ShowCoastDiscovery()
    {
        Queue(() => Show(newLandPanel));
    }

    public void ShowFirstLandfall()
    {
        Queue(() => Show(landFirstTimePanel));
    }

    private void ContinueExplorationEvent()
    {
        bool coast = activeDialog == newLandPanel;
        Close();
        Dialog advisor = dialogs[coast ? 4 : 6];
        advisor.ShowNotiText(coast
            ? "Select a passenger with Tab, then right-click the adjacent land to go ashore."
            : "Select a Hardy Pioneer. On a forest tile press P to clear it, then end the turn. On clear land or hills press B and end the turn to found a colony. Each job costs 20 Tools.");
        Show(advisor);
    }

    public void ConfirmWar(Unit attacker, Unit defender)
    {
        warAttacker = attacker;
        warDefender = defender;
        Dialog army = dialogs[2];
        army.ShowChoice($"We are at peace with {defender.Faction.Nation}. Do you want to attack?",
            "Declare war", "Call off the attack");
        Show(army);
    }

    public void DeclareWar()
    {
        if (activeDialog != dialogs[2] || warDefender == null || !activeDialog.YesButton.gameObject.activeSelf) return;
        Faction faction = warDefender.Faction;
        faction.MetByPlayer = true;
        faction.AtPeaceWithPlayer = false;
        activeDialog.ShowNotiText($"You are now at war with {faction.Nation}.");
    }

    public void CancelWar()
    {
        if (activeDialog != dialogs[2]) return;
        warAttacker = warDefender = null;
        Close();
    }

    private void AttackAfterDeclaration()
    {
        Unit attacker = warAttacker;
        Unit defender = warDefender;
        CancelWar();
        GameManager.instance.StartCombat(attacker, defender);
    }

    public void ShowMarketReport(string message)
    {
        if (!HasWeek12Configuration) return;
        // Let the current drop/drag finish before showing the modal over the market.
        pending.Enqueue(() =>
        {
            dialogs[7].ShowNotiText(message);
            Show(dialogs[7], preserveEurope: true);
        });
    }

    public void ShowImmigrantArrival(string unitName, bool supportedByCrosses = false)
    {
        if (!HasWeek12Configuration) return;
        pending.Enqueue(() =>
        {
            string message = supportedByCrosses
                ? $"Your churches' Crosses have attracted {unitName}. They are waiting for passage at the European port. Press E to visit Europe."
                : $"{unitName} has arrived at the European port and is waiting for passage. Press E to visit Europe.";
            dialogs[8].ShowNotiText(message);
            Show(dialogs[8]);
        });
    }
}
