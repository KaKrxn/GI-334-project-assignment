using UnityEngine;

public static class TerrainYield
{
    public static int ExpertProduct(LandUnitType type, HexType terrain)
    {
        return type switch
        {
            LandUnitType.Farmers when terrain != HexType.Ocean => 0,
            LandUnitType.Fishermen when terrain == HexType.Ocean => 0,
            LandUnitType.SugarPlanters => 1,
            LandUnitType.TobaccoPlanters => 2,
            LandUnitType.CottonPlanters => 3,
            LandUnitType.FurTrappers => 4,
            LandUnitType.Lumberjacks => 5,
            LandUnitType.OreMiners => 6,
            LandUnitType.SilverMiners => 7,
            LandUnitType.Ranchers => 8,
            LandUnitType.RumDistillers => 9,
            LandUnitType.Tobacconists => 10,
            LandUnitType.CottonWeavers => 11,
            LandUnitType.FurTraders => 12,
            LandUnitType.Blacksmiths => 14,
            LandUnitType.Gunsmiths => 15,
            LandUnitType.Carpenters => 16,
            LandUnitType.FirebrandPreachers => 17,
            LandUnitType.Statesmen => 18,
            _ => -1
        };
    }

    public static int Calculate(Hex hex, int id)
    {
        if (hex == null || id < 0 || id >= 8 || hex.ResourceYield == null || id >= hex.ResourceYield.Length) return 0;
        int amount = hex.ResourceYield[id];
        if (id == 4 || id == 5)
        {
            if (!hex.HasForest) amount = 0;
        }
        else if (hex.HasForest) amount -= 2;
        if (hex.HasTown) amount = Mathf.CeilToInt(amount / 2f);
        else if (amount > 0 && hex.Labor is LandUnit worker)
        {
            if (ExpertProduct(worker.LandUnitType, hex.HexType) == id) amount *= 2;
            amount += worker.Faction?.Expedition?.BonusFor(id) ?? 0;
        }
        return Mathf.Max(0, amount);
    }
}
