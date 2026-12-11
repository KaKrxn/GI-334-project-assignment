using System.Linq;
using UnityEngine;
using UnityEngine.UI;

public partial class GameManager
{
    internal const int IndependenceBellTarget = 100;
    private bool declaredIndependence;
    private IndependenceView independenceView;

    internal long IndependenceBells => playerFaction.Towns.Sum(town => (long)town.BellNum);
    internal bool IndependenceScreenOpen => independenceView?.IsOpen == true;

    internal void CreateIndependenceView(Transform canvas, Button entry) =>
        independenceView = new IndependenceView(this, canvas, entry);

    private void RefreshIndependence() => saveControls.ShowIndependenceProgress(IndependenceBells, IndependenceBellTarget);

    internal void ReviewIndependence()
    {
        if (declaredIndependence || MapInputBlocked || CampaignActionInProgress) return;
        independenceView.ShowConfirmation();
    }

    internal void DeclareIndependence()
    {
        if (declaredIndependence || !IndependenceScreenOpen || CampaignActionInProgress ||
            IndependenceBells < IndependenceBellTarget) return;

        declaredIndependence = true;
        independenceView.ShowVictory();
    }
}
