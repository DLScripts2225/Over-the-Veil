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
        new("fr_aegis_sigil", Nation.France, "Aegis Sigil", "Shields your men, who take half the harm", 22f, 18f, 11f, 10f, SpellTargetKind.FriendlyArea),
        new("fr_solar_flare", Nation.France, "Solar Flare", "Blinds and pins the enemy", 20f, 14f, 11f, 6f, SpellTargetKind.EnemyArea),

        // Britain — Storm & Fogcraft
        new("gb_spectral_mist", Nation.Britain, "Spectral Mist", "Hides your advancing men and spoils the enemy's aim", 20f, 16f, 13f, 11f, SpellTargetKind.FriendlyArea),
        new("gb_arc_tempest", Nation.Britain, "Arc Tempest", "Lightning that leaps between enemies and pierces armour", 30f, 20f, 9f, 2f, SpellTargetKind.EnemyArea),

        // Germany — Alchemical Blight
        new("de_viridian_barrage", Nation.Germany, "Viridian Barrage", "Green fire that eats at everyone in it", 28f, 18f, 10f, 8f, SpellTargetKind.EnemyArea),
        new("de_iron_hex_surge", Nation.Germany, "Iron Hex Surge", "Runes harden your men, and nothing pins them", 24f, 17f, 10f, 8f, SpellTargetKind.FriendlyArea),

        // Austria-Hungary — Habsburg Necromancy
        new("ah_raise_muddead", Nation.AustriaHungary, "Raise the Mud-Dead", "Raises fallen men to fight again", 30f, 22f, 11f, 2f, SpellTargetKind.FriendlyArea),
        new("ah_dread_toll", Nation.AustriaHungary, "Dread Toll", "Terror that drains the enemy's morale", 22f, 15f, 12f, 5f, SpellTargetKind.EnemyArea),
    };

    private static readonly Dictionary<string, SpellDefinition> ById = All.ToDictionary(s => s.Id);

    public static SpellDefinition Get(string id) => ById[id];

    public static IReadOnlyList<SpellDefinition> ForAlliance(Alliance a) =>
        All.Where(s => s.Alliance == a).ToList();
}
