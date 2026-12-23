namespace OverTheVeil.Campaign;

using OverTheVeil.Core;

public enum BuildingType
{
    // Capital slots
    Barracks,
    MunitionsPlant,
    RailHub,
    FieldHospital,
    CivicPropaganda,
    Fortifications,
    AetherSanctum,
    // Minor settlement specializations
    Farmstead,
    CoalIronMine,
    SteelMill,
    Port,
}

public enum TaxRate { Low, Normal, High }

public enum ProvincialEdict
{
    None,
    WarBonds,
    TotalMobilization,
    RationingAndHarvest,
    VeilSanction,
}

public sealed record BuildingSpec(
    BuildingType Type,
    string Name,
    bool CapitalOnly,
    int MaxLevel,
    int BuildTurns,
    ResourceBundle Cost,
    ResourceBundle PerTurnYield,
    int CoalToMunitionsInput = 0,
    int MunitionsOutput = 0,
    int PublicOrderBonus = 0);

public sealed class BuildingInstance
{
    public BuildingType Type { get; }
    public int Level { get; set; } = 1;
    public BuildingInstance(BuildingType type, int level = 1) { Type = type; Level = level; }
}

public sealed class BuildQueueItem
{
    public BuildingType Type { get; }
    public int TurnsRemaining { get; set; }
    public BuildQueueItem(BuildingType type, int turns) { Type = type; TurnsRemaining = turns; }
}

public sealed class RecruitQueueItem
{
    public string UnitId { get; }
    public int TurnsRemaining { get; set; }
    public RecruitQueueItem(string unitId, int turns = 1) { UnitId = unitId; TurnsRemaining = turns; }
}

public sealed class CityState
{
    public CityDef Def { get; }
    public CampaignFaction OwnerFaction { get; set; }
    public Alliance? OwnerAlliance => FactionInfo.AllianceOf(OwnerFaction);
    public int MaxSlots => Def.Tier switch
    {
        SettlementTier.Capital => 6,
        SettlementTier.MajorCity => 4,
        _ => 2,
    };
    public int RecruitCapacityPerTurn => Def.Tier == SettlementTier.Capital ? 2 : 1;
    public int RecentConquestUnrest { get; set; }
    public float GarrisonHealthRatio { get; set; } = 1.0f; // 0.25..1.0
    public int VictoryPoints => PointsFor(Def.Tier);
    public static int PointsFor(SettlementTier tier) => tier switch
    {
        SettlementTier.Capital => 10,
        SettlementTier.MajorCity => 5,
        _ => 1,
    };
    public List<BuildingInstance> Buildings { get; } = new();
    public List<BuildQueueItem> BuildQueue { get; } = new();
    public List<RecruitQueueItem> RecruitQueue { get; } = new();
    /// <summary>The fort as built, ignoring what shells have done to it.</summary>
    public int BuiltFortLevel => Buildings.FirstOrDefault(b => b.Type == BuildingType.Fortifications)?.Level ?? (Def.IsFortified ? 1 : 0);
    /// <summary>The level the fort fights at now.</summary>
    public int FortLevel => FortWorks.LevelLeft(BuiltFortLevel, FortDamage);
    /// <summary>Share of the fort that battles have knocked down: 0 = sound, 1 = rubble.</summary>
    public float FortDamage { get; internal set; }
    public bool IsRepairingFort { get; internal set; }
    public bool HasBarracks => Buildings.Any(b => b.Type == BuildingType.Barracks);
    public int EstimatedGarrisonRegiments => Def.Tier switch
    {
        SettlementTier.Capital => 5,
        SettlementTier.MajorCity => 4 + (FortLevel >= 2 ? 1 : 0),
        _ => 3 + (FortLevel >= 2 ? 1 : 0),
    };

    public CityState(CityDef def)
    {
        Def = def;
        OwnerFaction = def.DefaultFaction;
    }
}

public sealed class ProvinceState
{
    public ProvinceDef Def { get; }
    public TaxRate Tax { get; set; } = TaxRate.Normal;
    public ProvincialEdict Edict { get; set; } = ProvincialEdict.None;
    public int PublicOrder { get; set; } = 75; // 0..100

    public ProvinceState(ProvinceDef def) => Def = def;
}

public static class BuildingCatalog
{
    public static readonly IReadOnlyDictionary<BuildingType, BuildingSpec> All = new Dictionary<BuildingType, BuildingSpec>
    {
        [BuildingType.Barracks] = new(BuildingType.Barracks, "Barracks", false, 3, 2,
            new(180, 0, 80, 0, 0, 0), new(0, 0, 0, 0, 20, 0)),
        [BuildingType.MunitionsPlant] = new(BuildingType.MunitionsPlant, "Munitions Plant", true, 3, 2,
            new(220, 0, 140, 0, 20, 0), new(0, 0, 0, 0, 0, 0), CoalToMunitionsInput: 50, MunitionsOutput: 45),
        [BuildingType.RailHub] = new(BuildingType.RailHub, "Rail Hub", true, 3, 2,
            new(200, 0, 120, 0, 0, 0), new(28, 4, 5, 0, 5, 0)),
        [BuildingType.FieldHospital] = new(BuildingType.FieldHospital, "Field Hospital", true, 3, 2,
            new(160, 0, 60, 0, 0, 0), new(0, 0, 0, 0, 25, 0), PublicOrderBonus: 4),
        [BuildingType.CivicPropaganda] = new(BuildingType.CivicPropaganda, "Civic Ministry", true, 3, 1,
            new(140, 0, 30, 0, 0, 0), new(15, 0, 0, 0, 8, 0), PublicOrderBonus: 8),
        [BuildingType.Fortifications] = new(BuildingType.Fortifications, "Fortifications", true, 3, 2,
            new(200, 0, 150, 0, 0, 0), new(0, 0, 0, 0, 0, 0), PublicOrderBonus: 3),
        [BuildingType.AetherSanctum] = new(BuildingType.AetherSanctum, "Aether Sanctum", true, 3, 2,
            new(240, 0, 80, 0, 0, 15), new(0, 0, 0, 0, 0, 10)),
        [BuildingType.Farmstead] = new(BuildingType.Farmstead, "Farmstead", false, 3, 1,
            new(120, 0, 30, 0, 0, 0), new(8, 14, 0, 0, 8, 0)),
        [BuildingType.CoalIronMine] = new(BuildingType.CoalIronMine, "Coal & Iron Mine", false, 3, 2,
            new(160, 0, 60, 0, 10, 0), new(20, 0, 30, 0, 0, 0)),
        [BuildingType.SteelMill] = new(BuildingType.SteelMill, "Steel Foundry", false, 3, 2,
            new(210, 0, 110, 0, 15, 0), new(30, 0, 40, 0, 0, 0)),
        [BuildingType.Port] = new(BuildingType.Port, "Trade Port", false, 3, 2,
            new(190, 0, 90, 0, 0, 0), new(14, 4, 0, 0, 2, 0)),
    };

    public static BuildingSpec Get(BuildingType t) => All[t];
}
