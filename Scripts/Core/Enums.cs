namespace OverTheVeil.Core;

public enum Nation { France, Britain, Germany, AustriaHungary }

public enum Alliance { Entente, CentralPowers }

public enum BattleRole { Attacker, Defender }

[Flags]
public enum UnitTrait : long
{
    None = 0,
    // Generic mechanics
    Unbreakable       = 1L << 0,
    Dread             = 1L << 1,
    Terror            = 1L << 2,
    ArmorPiercing     = 1L << 3,
    Indirect          = 1L << 4,
    Armored           = 1L << 5,
    WireCrusher       = 1L << 6,
    Artillery         = 1L << 7,
    Cavalry           = 1L << 8,
    // France
    Elan              = 1L << 10,
    LightFoot         = 1L << 11,
    RapidFire         = 1L << 12,
    AegisAura         = 1L << 13,
    BlindingCharge    = 1L << 14,
    // Britain
    MadMinute         = 1L << 15,
    HeavySuppression  = 1L << 16,
    TrenchCrosser     = 1L << 17,
    ShroudStep        = 1L << 18,
    ArcConduit        = 1L << 19,
    // Germany
    DisciplinedVolley = 1L << 20,
    TrenchRaiders     = 1L << 21,
    HighArcBombard    = 1L << 22,
    RunicPlate        = 1L << 23,
    ViridianHazard    = 1L << 24,
    // Austria-Hungary
    MassConscription  = 1L << 25,
    FierceResolve     = 1L << 26,
    FortressBreaker   = 1L << 27,
    DreadUndying      = 1L << 28,
    ColossusTerror    = 1L << 29,
}

public static class NationInfo
{
    public static Alliance AllianceOf(Nation n) =>
        n is Nation.France or Nation.Britain ? Alliance.Entente : Alliance.CentralPowers;

    public static IReadOnlyList<Nation> NationsOf(Alliance a) => a == Alliance.Entente
        ? new[] { Nation.France, Nation.Britain }
        : new[] { Nation.Germany, Nation.AustriaHungary };

    public static Alliance Opponent(Alliance a) =>
        a == Alliance.Entente ? Alliance.CentralPowers : Alliance.Entente;

    public static string DisplayName(Nation n) => n switch
    {
        Nation.France => "France",
        Nation.Britain => "Britain",
        Nation.Germany => "Germany",
        Nation.AustriaHungary => "Austria-Hungary",
        _ => n.ToString(),
    };

    public static string DisplayName(Alliance a) =>
        a == Alliance.Entente ? "Entente" : "Central Powers";

    /// <summary>Primary and accent colors as RGB floats (0..1); presentation converts to Godot Color.</summary>
    public static (float R, float G, float B) PrimaryColor(Nation n) => n switch
    {
        Nation.France => (0.47f, 0.60f, 0.78f),         // horizon blue
        Nation.Britain => (0.62f, 0.56f, 0.38f),        // khaki
        Nation.Germany => (0.45f, 0.48f, 0.42f),        // feldgrau
        Nation.AustriaHungary => (0.55f, 0.58f, 0.62f), // pike gray
        _ => (1f, 1f, 1f),
    };

    public static (float R, float G, float B) AccentColor(Nation n) => n switch
    {
        Nation.France => (1.00f, 0.84f, 0.35f),         // luminous gold
        Nation.Britain => (0.30f, 0.90f, 0.95f),        // storm cyan
        Nation.Germany => (0.30f, 0.95f, 0.55f),        // viridian green
        Nation.AustriaHungary => (0.68f, 0.45f, 1.00f), // spectral violet
        _ => (1f, 1f, 1f),
    };
}

public enum CampaignFaction
{
    UnitedKingdom,
    France,
    Belgium,
    Germany,
    AustriaHungary,
    Neutral,
}

public static class FactionInfo
{
    public static Alliance? AllianceOf(CampaignFaction f) => f switch
    {
        CampaignFaction.UnitedKingdom or CampaignFaction.France or CampaignFaction.Belgium => Alliance.Entente,
        CampaignFaction.Germany or CampaignFaction.AustriaHungary => Alliance.CentralPowers,
        _ => null,
    };

    public static Nation UnitNationOf(CampaignFaction f) => f switch
    {
        CampaignFaction.UnitedKingdom => Nation.Britain,
        CampaignFaction.France => Nation.France,
        CampaignFaction.Belgium => Nation.France,
        CampaignFaction.Germany => Nation.Germany,
        CampaignFaction.AustriaHungary => Nation.AustriaHungary,
        _ => Nation.France,
    };

    public static string DisplayName(CampaignFaction f) => f switch
    {
        CampaignFaction.UnitedKingdom => "United Kingdom",
        CampaignFaction.France => "France",
        CampaignFaction.Belgium => "Belgium",
        CampaignFaction.Germany => "German Empire",
        CampaignFaction.AustriaHungary => "Austria-Hungary",
        CampaignFaction.Neutral => "Neutral",
        _ => f.ToString(),
    };

    /// <summary>Territory on the map: the Entente's nations are blues, the Central Powers' reds and oranges, so a glance tells friend from foe.</summary>
    public static (float R, float G, float B) PoliticalColor(CampaignFaction f) => f switch
    {
        CampaignFaction.UnitedKingdom => (0.12f, 0.50f, 0.62f),
        CampaignFaction.France => (0.20f, 0.36f, 0.76f),
        CampaignFaction.Belgium => (0.48f, 0.56f, 0.86f),
        CampaignFaction.Germany => (0.68f, 0.18f, 0.16f),
        CampaignFaction.AustriaHungary => (0.84f, 0.48f, 0.14f),
        CampaignFaction.Neutral => (0.58f, 0.55f, 0.46f),
        _ => (0.58f, 0.55f, 0.46f),
    };
}
