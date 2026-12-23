namespace OverTheVeil.Campaign;

using OverTheVeil.Core;

/// <summary>
/// A city's garrison and the field army standing in it fight side by side. An army that marches in can only make the city
/// harder to take: the garrison's prepared trenches, shells and rest are not lost to it.
/// </summary>
public static class CityDefence
{
    /// <summary>True if the city's own garrison fights beside this army when the city is assaulted.</summary>
    public static bool GarrisonJoins(Army defender, CityState city) =>
        !defender.IsGarrison && city.OwnerAlliance == defender.Owner;

    /// <summary>
    /// Both forces as one army for a single battle. It holds the same regiments, so losses reach their owners;
    /// call <see cref="Settle"/> afterwards. The first <see cref="Army.MaxRegiments"/> deploy, the rest are reserves.
    /// </summary>
    public static Army Join(Army field, Army garrison)
    {
        var force = new Army(field.Id, $"{field.Name} + garrison", field.Owner, field.PrimaryNation, garrison.SectorId)
        {
            Faction = field.Faction,
            WorldPos = field.WorldPos,
            CarriedMunitions = Math.Max(field.CarriedMunitions, garrison.CarriedMunitions),
        };
        // The larger part sets the pace: a few tired men do not tire the whole garrison.
        var fatigue = field.TotalModels >= garrison.TotalModels ? field.Fatigue : garrison.Fatigue;
        force.RestoreState(fatigue, field.IsEntrenched || garrison.IsEntrenched, field.GarrisonedCityId);
        force.Regiments.AddRange(field.Regiments);
        force.Regiments.AddRange(garrison.Regiments);
        return force;
    }

    /// <summary>Hands the result of the battle back to both parts. The field army cannot gain shells from the city's stock.</summary>
    public static void Settle(Army force, Army field, Army garrison)
    {
        field.Regiments.RemoveAll(r => r.IsDestroyed);
        garrison.Regiments.RemoveAll(r => r.IsDestroyed);
        field.CarriedMunitions = Math.Min(field.CarriedMunitions, force.CarriedMunitions);
    }

    public static IReadOnlyList<BattleRegimentSpec> Deployed(Army force) => Specs(force.Regiments.Take(Army.MaxRegiments));

    /// <summary>Regiments beyond the battle's limit, or null if all of them deploy.</summary>
    public static IReadOnlyList<BattleRegimentSpec>? Reserves(Army force) =>
        force.Regiments.Count > Army.MaxRegiments ? Specs(force.Regiments.Skip(Army.MaxRegiments)) : null;

    private static List<BattleRegimentSpec> Specs(IEnumerable<Regiment> regiments) =>
        regiments.Select(r => new BattleRegimentSpec(r.UnitId, r.CurrentModels)).ToList();
}
