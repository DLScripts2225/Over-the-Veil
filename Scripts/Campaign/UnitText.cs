namespace OverTheVeil.Campaign;

using OverTheVeil.Core;

/// <summary>What a kind of unit is for, in one line, for the panels.</summary>
public static class UnitText
{
    public static string Describe(UnitDefinition unit) => $"{unit.Name}: {Role(unit)}.";

    private static string Role(UnitDefinition u) =>
        u.Has(UnitTrait.HeavySuppression) ? "machine guns that pin attackers down"
        : u.Has(UnitTrait.Artillery) ? "artillery that shells from far behind the line, with a small infantry escort"
        : u.Has(UnitTrait.TrenchCrosser) ? "a tank that crushes wire and shrugs off rifle fire"
        : u.Has(UnitTrait.ColossusTerror) ? "a giant that terrifies men and smashes trenches"
        : u.Has(UnitTrait.Cavalry) ? "fast riders for wide flanking attacks"
        : u.Has(UnitTrait.TrenchRaiders) ? "assault troops who clear trenches at close range"
        : u.IsSupernatural ? "soldiers of the Veil, few but strong"
        : "infantry that holds the line";
}
