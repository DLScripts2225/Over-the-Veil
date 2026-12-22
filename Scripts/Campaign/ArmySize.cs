namespace OverTheVeil.Campaign;

using OverTheVeil.Core;

/// <summary>How large an army looks on the map. The number is also its count of size marks.</summary>
public enum ArmySize { Detachment = 1, Division = 2, Corps = 3, FieldArmy = 4 }

/// <summary>
/// Size follows the number of regiments, health the men left in them, and strength the rating behind the battle odds,
/// so a large but worn-out army shows as exactly that.
/// </summary>
public static class ArmySizes
{
    /// <summary>Below this many carried shells an army is marked as short of them.</summary>
    public const int LowMunitions = 40;

    public static ArmySize Of(Army army) => army.Regiments.Count switch
    {
        <= 2 => ArmySize.Detachment,
        <= 4 => ArmySize.Division,
        <= 6 => ArmySize.Corps,
        _ => ArmySize.FieldArmy,
    };

    public static string Name(ArmySize size) => size == ArmySize.FieldArmy ? "Field Army" : size.ToString();

    /// <summary>Soldiers standing on the marker's base.</summary>
    public static int Figures(ArmySize size) => size switch { ArmySize.Detachment => 1, ArmySize.Division => 3, ArmySize.Corps => 4, _ => 5 };

    /// <summary>The odds rating in the tens, which is as exact as it is worth reading.</summary>
    public static int StrengthShown(Army army, int warYear) => (int)MathF.Round(army.StrengthIn(warYear) / 10f);

    /// <summary>Average share of men left in the regiments, 0 to 1. Averaged so that one tank weighs as much as a battalion.</summary>
    public static float Health(Army army) =>
        army.Regiments.Count == 0 ? 0f : army.Regiments.Average(r => (float)r.CurrentModels / r.Definition.ModelCount);

    /// <summary>The largest machine the army really has, shown on markers from Corps up; null if it has none.</summary>
    public static UnitDefinition? HeaviestWeapon(Army army) =>
        army.Regiments.Where(r => !r.IsDestroyed && Weight(r.Definition) > 0).MaxBy(r => Weight(r.Definition))?.Definition;

    private static int Weight(UnitDefinition def) => def.VisualTag switch
    {
        "ah_golem" => 6,
        "gb_tank" => 5,
        "ah_siegemortar" => 4,
        "fr_fieldgun" => 3,
        "de_mortar" => 2,
        "gb_mg" => 1,
        _ => 0,
    };
}
