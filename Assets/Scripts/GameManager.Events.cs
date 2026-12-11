public partial class GameManager
{
    private bool coastDiscovered;
    private bool firstLandfall;

    public void CheckFirstCoastDiscovery(Hex sea)
    {
        if (coastDiscovered || sea.HexType != HexType.Ocean ||
            DialogManager.instance == null || !DialogManager.instance.HasExplorationEvents) return;

        for (int direction = 0; direction < 6; direction++)
        {
            Hex neighbor = HexCalculator.FindHexByDir(sea, (HexDirection)direction, allHexes);
            if (neighbor == null || neighbor.HexType == HexType.Ocean) continue;
            coastDiscovered = true;
            DialogManager.instance.ShowCoastDiscovery();
            break;
        }
    }

    public void CheckFirstLandfall()
    {
        if (firstLandfall || DialogManager.instance == null || !DialogManager.instance.HasExplorationEvents) return;
        firstLandfall = true;
        DialogManager.instance.ShowFirstLandfall();
    }
}
