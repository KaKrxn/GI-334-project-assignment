using System;
using UnityEngine;

[Serializable]
internal sealed class Expedition
{
    public Nation nation;
    public string displayName, leader, history, bonusLabel, unitRole;
    public int startingGold, productionProduct = -1, productionBonus, warehouseBonus;
    public Sprite portrait;
    public string portraitCaption;
    public LandUnitData landUnit;
    public NavalUnitData ship;

    internal string UnitName => landUnit != null ? landUnit.unitName : ship.unitName;
    internal Sprite UnitIcon => landUnit != null ? landUnit.unitIcon : ship.shipIcon;
    internal string BonusText => $"+{startingGold} starting gold\n{bonusLabel}";
    internal string UnitDetails => landUnit != null
        ? $"{unitRole}\n{landUnit.movePointMax} movement  /  {landUnit.strength} strength  /  {landUnit.visualRange} sight"
        : $"{unitRole}\n{ship.movePointMax} movement  /  {ship.cargoHoldNum} cargo holds  /  {ship.visualRange} sight";

    internal int BonusFor(int product) => product == productionProduct ? productionBonus : 0;
}

internal sealed class EuropeanExpeditions : ScriptableObject
{
    [SerializeField] private Expedition[] expeditions;
    private static EuropeanExpeditions catalog;

    internal static Expedition For(Nation nation)
    {
        int index = (int)nation;
        if (index < 0 || index >= Settings.EuropeanNationCount) return null;
        if (catalog == null) catalog = Resources.Load<EuropeanExpeditions>("EuropeanExpeditions");
        return catalog == null || index >= catalog.expeditions.Length ? null : catalog.expeditions[index];
    }
}
