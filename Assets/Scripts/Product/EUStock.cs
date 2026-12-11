using UnityEngine;

[System.Serializable]
public class EUStock
{
    [SerializeField] private int id;
    [SerializeField] private int bidPrice;
    [SerializeField] private int askPrice;
    [SerializeField] private int quantity;
    public int Id { get { return id; } }
    public int BidPrice { get { return bidPrice; } }
    public int AskPrice { get { return askPrice; } }
    public int Quantity { get { return quantity; } set { quantity = Mathf.Max(0, value); } }
    public EUStock(int i, int bid, int ask, int q)
    {
        id = i;
        bidPrice = Mathf.Clamp(bid, 0, 19);
        askPrice = Mathf.Clamp(ask, bidPrice + 1, 20);
        quantity = Mathf.Max(0, q);
    }
    public void UpdatePrice(int increment)
    {
        bidPrice = (int)System.Math.Clamp((long)bidPrice + increment, 0, 19);
        askPrice = (int)System.Math.Clamp((long)askPrice + increment, bidPrice + 1, 20);
    }

    public bool RepriceForStock(int normalQuantity)
    {
        int oldBid = bidPrice;
        int oldAsk = askPrice;
        UpdatePrice((normalQuantity - quantity) / 100);
        return bidPrice != oldBid || askPrice != oldAsk;
    }
}
