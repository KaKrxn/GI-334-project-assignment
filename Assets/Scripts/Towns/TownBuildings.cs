using UnityEngine;

public enum TownBuilding
{
    Armory, Blacksmith, Carpenter, Church, Dock, FurTrader, PrintingPress, Distillery,
    Schoolhouse, Stable, Tobacconist, TownHall, Warehouse, Weaver, Stockade, CustomHouse
}

public static class TownBuildings
{
    public const int Count = 16;
    public const int Hammers = 16;
    public const int Crosses = 17;
    public const int Bells = 18;
    public const int NoProduct = -1;

    public static readonly string[] Names =
    {
        "Armory", "Blacksmith", "Carpenter", "Church", "Dock", "Fur trader", "Printing press", "Distillery",
        "Schoolhouse", "Stable", "Tobacconist", "Town hall", "Warehouse", "Weaver", "Stockade", "Custom house"
    };

    public static readonly string[] Summaries =
    {
        "Tools → Musket", "Ore → Tools", "Lumber → Hammers", "Crosses", "Fish", "Furs → Coats",
        "+1 Bell", "Sugar → Rum", "Train colonists", "Food → Horses", "Tobacco → Cigars", "Bells",
        "+100 per good", "Cotton → Clothes", "+1 land defense", "Tax office"
    };

    public static readonly TownBuilding[] ProductionOrder =
    {
        TownBuilding.Blacksmith, TownBuilding.Armory, TownBuilding.Carpenter, TownBuilding.Church, TownBuilding.Dock,
        TownBuilding.FurTrader, TownBuilding.Distillery, TownBuilding.Stable, TownBuilding.Tobacconist,
        TownBuilding.TownHall, TownBuilding.Weaver
    };

    public static (int Input, int Output) Recipe(TownBuilding building) => building switch
    {
        TownBuilding.Armory => (14, 15),
        TownBuilding.Blacksmith => (6, 14),
        TownBuilding.Carpenter => (5, Hammers),
        TownBuilding.Church => (NoProduct, Crosses),
        TownBuilding.Dock => (NoProduct, 0),
        TownBuilding.FurTrader => (4, 12),
        TownBuilding.Distillery => (1, 9),
        TownBuilding.Stable => (0, 8),
        TownBuilding.Tobacconist => (2, 10),
        TownBuilding.TownHall => (NoProduct, Bells),
        TownBuilding.Weaver => (3, 11),
        _ => (NoProduct, NoProduct)
    };

    public static bool CanTeach(LandUnitType type) => type is LandUnitType.Farmers or LandUnitType.Fishermen
        or LandUnitType.Lumberjacks or LandUnitType.Carpenters or LandUnitType.OreMiners
        or LandUnitType.Blacksmiths or LandUnitType.SugarPlanters or LandUnitType.TobaccoPlanters
        or LandUnitType.CottonPlanters or LandUnitType.FurTrappers;
}
