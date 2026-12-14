namespace OverTheVeil.Magic;

using OverTheVeil.Core;

public enum SpellTargetKind { FriendlyArea, EnemyArea, AnyArea }

public sealed record SpellDefinition(
    string Id,
    Nation Nation,
    string Name,
    string ShortDesc,
    float AetherCost,
    float Cooldown,
    float Radius,
    float Duration,
    SpellTargetKind TargetKind)
{
    public Alliance Alliance => NationInfo.AllianceOf(Nation);
}

/// <summary>Registry of all 8 faction spells (2 per nation) from docs/DESIGN.md §3.</summary>
public static class SpellBook
{
    public static readonly IReadOnlyList<SpellDefinition> All = new SpellDefinition[]
    {
        // France — Luminous Wards
        new("fr_aegis_sigil", Nation.France, "Aegis Sigil", "Shields allies (+50% dmg reduction)", 25f, 18f, 10f, 8f, SpellTargetKind.FriendlyArea),
        new("fr_solar_flare", Nation.France, "Solar Flare", "Blinds & suppresses enemies", 20f, 14f, 11f, 6f, SpellTargetKind.EnemyArea),

        // Britain — Storm & Fogcraft
        new("gb_spectral_mist", Nation.Britain, "Spectral Mist", "Conceals advancing allies", 22f, 16f, 12f, 9f, SpellTargetKind.FriendlyArea),
        new("gb_arc_tempest", Nation.Britain, "Arc Tempest", "Chain lightning AP burst", 30f, 20f, 9f, 2f, SpellTargetKind.EnemyArea),

        // Germany — Alchemical Blight
        new("de_viridian_barrage", Nation.Germany, "Viridian Barrage", "Corrosive green-fire hazard zone", 28f, 18f, 10f, 8f, SpellTargetKind.EnemyArea),
        new("de_iron_hex_surge", Nation.Germany, "Iron Hex Surge", "Runic armor + suppression immunity", 24f, 17f, 10f, 8f, SpellTargetKind.FriendlyArea),

        // Austria-Hungary — Habsburg Necromancy
        new("ah_raise_muddead", Nation.AustriaHungary, "Raise the Mud-Dead", "Replenishes fallen models in area", 30f, 22f, 11f, 2f, SpellTargetKind.FriendlyArea),
        new("ah_dread_toll", Nation.AustriaHungary, "Dread Toll", "Psychic terror drains enemy morale", 22f, 15f, 12f, 5f, SpellTargetKind.EnemyArea),
    };

    private static readonly Dictionary<string, SpellDefinition> ById = All.ToDictionary(s => s.Id);

    public static SpellDefinition Get(string id) => ById[id];

    public static IReadOnlyList<SpellDefinition> ForAlliance(Alliance a) =>
        All.Where(s => s.Alliance == a).ToList();
}
