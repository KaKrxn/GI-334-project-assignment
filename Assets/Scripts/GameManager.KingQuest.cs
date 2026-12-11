public partial class GameManager
{
    private const int KingColonyTarget = 3;
    private const int KingSaleTarget = 50;
    private const int SugarProduct = 1;
    private const int TobaccoProduct = 2;
    private const int CottonProduct = 3;

    private long kingSugarSold, kingTobaccoSold, kingCottonSold;
    private bool kingQuestCompleted;

    internal string KingQuestOrders =>
        (kingQuestCompleted ? "Your commission is complete." : "Found colonies and sell these goods in Europe.") + KingQuestProgress;

    internal string KingQuestCompletionNotice => "<b>Royal commission fulfilled</b>" + KingQuestProgress;

    private string KingQuestProgress =>
        $"\nColonies founded   {playerFaction.Towns.Count} / {KingColonyTarget}" +
        $"\nSugar sold   {kingSugarSold} / {KingSaleTarget}" +
        $"\nTobacco sold   {kingTobaccoSold} / {KingSaleTarget}" +
        $"\nCotton sold   {kingCottonSold} / {KingSaleTarget}";

    internal void RecordKingQuestSale(int product, int quantity)
    {
        switch (product)
        {
            case SugarProduct: kingSugarSold += quantity; break;
            case TobaccoProduct: kingTobaccoSold += quantity; break;
            case CottonProduct: kingCottonSold += quantity; break;
            default: return;
        }
        CheckKingQuestCompletion();
    }

    private void CheckKingQuestCompletion()
    {
        if (kingQuestCompleted || playerFaction.Towns.Count < KingColonyTarget ||
            kingSugarSold < KingSaleTarget || kingTobaccoSold < KingSaleTarget || kingCottonSold < KingSaleTarget)
            return;

        kingQuestCompleted = true;
        DialogManager.instance?.ShowKingQuestCompleted();
    }
}
