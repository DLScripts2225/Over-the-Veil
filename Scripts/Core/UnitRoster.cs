namespace OverTheVeil.Core;

using static UnitTrait;

/// <summary>Static registry of all 20 units. Source of truth: docs/ROSTER.md.</summary>
public static class UnitRoster
{
    private const int U = 100; // morale placeholder for Unbreakable units

    public static readonly IReadOnlyList<UnitDefinition> All = new UnitDefinition[]
    {
        // ---- France ----
        new("fr_poilu", Nation.France, "Poilu Line Infantry", false, 28, 100, 10, 12, 28, 11, 75, 4.2f, 100, 0, Elan, "fr_poilu"),
        new("fr_chasseurs", Nation.France, "Chasseurs Alpins", false, 20, 105, 10, 15, 32, 10, 80, 5.2f, 140, 0, LightFoot, "fr_beret"),
        new("fr_canon75", Nation.France, "Canon de 75mm", false, 4, 90, 5, 45, 75, 4, 65, 2.0f, 200, 0, RapidFire | Artillery | ArmorPiercing, "fr_fieldgun"),
        new("fr_templars", Nation.France, "Templars of the Marne", true, 12, 240, 65, 16, 26, 26, 95, 3.8f, 180, 35, AegisAura | Armored, "fr_templar"),
        new("fr_cuirassiers", Nation.France, "Radiant Cuirassiers", true, 10, 290, 50, 12, 24, 34, 90, 6.5f, 220, 45, BlindingCharge | Cavalry, "fr_cuirassier"),

        // ---- Britain ----
        new("gb_tommy", Nation.Britain, "Tommy Riflemen", false, 28, 100, 10, 15, 30, 9, 78, 4.2f, 105, 0, MadMinute, "gb_tommy"),
        new("gb_vickers", Nation.Britain, "Vickers MG Team", false, 6, 125, 10, 48, 42, 4, 70, 2.6f, 150, 0, HeavySuppression, "gb_mg"),
        new("gb_markiv", Nation.Britain, "Mark IV Landship", false, 1, 1650, 85, 40, 36, 35, 95, 2.2f, 300, 0, TrenchCrosser | WireCrusher | Armored | ArmorPiercing, "gb_tank"),
        new("gb_mistwalkers", Nation.Britain, "Mist-Walkers", true, 16, 185, 20, 14, 18, 30, 85, 5.4f, 160, 30, ShroudStep, "gb_mistwalker"),
        new("gb_sappers", Nation.Britain, "Tempest Sappers", true, 10, 140, 30, 30, 22, 12, 80, 4.0f, 190, 40, ArcConduit | ArmorPiercing, "gb_sapper"),

        // ---- Germany ----
        new("de_infanterie", Nation.Germany, "Infanterie Regiment", false, 28, 105, 12, 13, 29, 11, 80, 4.2f, 110, 0, DisciplinedVolley, "de_infantry"),
        new("de_sturm", Nation.Germany, "Sturmtruppen", false, 18, 135, 25, 22, 18, 22, 88, 5.0f, 175, 0, TrenchRaiders, "de_sturm"),
        new("de_minenwerfer", Nation.Germany, "Minenwerfer Crew", false, 5, 90, 5, 50, 55, 4, 65, 2.2f, 185, 0, HighArcBombard | Indirect | Artillery | ArmorPiercing, "de_mortar"),
        new("de_ironhex", Nation.Germany, "Iron Hex Squads", true, 12, 270, 62, 18, 23, 28, 95, 3.6f, 210, 40, RunicPlate | WireCrusher | Armored, "de_ironhex"),
        new("de_alchemists", Nation.Germany, "Blight Alchemists", true, 10, 160, 25, 27, 26, 9, 78, 4.0f, 180, 35, ViridianHazard | ArmorPiercing, "de_alchemist"),

        // ---- Austria-Hungary ----
        new("ah_landwehr", Nation.AustriaHungary, "k.u.k. Landwehr", false, 32, 90, 8, 10, 27, 9, 65, 4.3f, 85, 0, MassConscription, "ah_landwehr"),
        new("ah_bosniaks", Nation.AustriaHungary, "Bosniak Assault Bn.", false, 20, 125, 15, 12, 22, 23, 85, 4.8f, 150, 0, FierceResolve, "ah_fez"),
        new("ah_skoda", Nation.AustriaHungary, "Skoda 305mm Mortar", false, 4, 110, 10, 85, 85, 3, 65, 1.5f, 260, 0, FortressBreaker | Indirect | Artillery | ArmorPiercing, "ah_siegemortar"),
        new("ah_muddead", Nation.AustriaHungary, "Mud-Dead Revenants", true, 24, 58, 15, 0, 0, 14, U, 3.7f, 160, 35, DreadUndying | Unbreakable | Dread, "ah_revenant"),
        new("ah_golem", Nation.AustriaHungary, "Prague Golem", true, 1, 2200, 80, 0, 0, 64, U, 2.6f, 280, 60, ColossusTerror | Unbreakable | Terror | WireCrusher | Armored, "ah_golem"),
    };

    private static readonly Dictionary<string, UnitDefinition> ById = All.ToDictionary(u => u.Id);

    public static UnitDefinition Get(string id) =>
        ById.TryGetValue(id, out var def) ? def : throw new KeyNotFoundException($"Unknown unit id '{id}'");

    public static bool TryGet(string id, out UnitDefinition? def) => ById.TryGetValue(id, out def);

    public static IEnumerable<UnitDefinition> ForNation(Nation nation) => All.Where(u => u.Nation == nation);

    public static IEnumerable<UnitDefinition> ForAlliance(Alliance alliance) => All.Where(u => u.Alliance == alliance);

    /// <summary>Sanity checks; returns a list of problems (empty = OK).</summary>
    public static List<string> Validate()
    {
        var errors = new List<string>();
        if (All.Count != 20) errors.Add($"Expected 20 units, found {All.Count}.");
        foreach (Nation n in Enum.GetValues<Nation>())
        {
            int count = ForNation(n).Count();
            if (count != 5) errors.Add($"{n} has {count} units, expected 5.");
        }
        foreach (var u in All)
        {
            if (u.ModelCount <= 0 || u.HpPerModel <= 0) errors.Add($"{u.Id}: invalid models/HP.");
            if (u.Armor is < 0 or > 100) errors.Add($"{u.Id}: armor out of range.");
            if (u.Speed is < 1.5f or > 6.5f) errors.Add($"{u.Id}: speed out of range.");
            if (u.IsSupernatural != (u.AetherCost > 0)) errors.Add($"{u.Id}: supernatural/Aether cost mismatch.");
        }
        return errors;
    }
}
