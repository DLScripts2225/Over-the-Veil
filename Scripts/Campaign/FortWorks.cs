namespace OverTheVeil.Campaign;

using OverTheVeil.Core;

/// <summary>
/// What a battle leaves of a city's fort. Shells knock down a share of the works, which lowers the fort's level until the
/// holder rebuilds them: slowly and for free, or quickly for money and steel.
/// </summary>
public static class FortWorks
{
    /// <summary>Share of the whole fort put right each turn by the garrison alone, and by paid work crews.</summary>
    public const float FreeRepairPerTurn = 0.10f, PaidRepairPerTurn = 0.50f;

    /// <summary>Damage below this is scratches, not worth a crew.</summary>
    public const float WorthRepairing = 0.05f;

    /// <summary>
    /// How much a battle's damage counts for. Shells reach only the forward part of the line, and a fort with that part gone
    /// is half useless: 192 test assaults with guns on garrisoned cities knocked down 7% of the line in 1914, 14% in 1917.
    /// </summary>
    private const float ForwardLineWeight = 3.5f;

    /// <summary>The same average for auto-resolved assaults. More batteries add nothing, as they share one supply of shells.</summary>
    private const float GunsIn1914 = 0.25f, GainPerYear = 0.08f;

    /// <summary>The level a damaged fort still fights at.</summary>
    public static int LevelLeft(int builtLevel, float damage) =>
        (int)MathF.Floor(builtLevel * (1f - damage) + 0.5f);

    /// <summary>Damage from a battle fought in real time, given the share of the defender's line that was knocked down.</summary>
    public static float FromBattle(float lineLost) => lineLost * ForwardLineWeight;

    /// <summary>Adds damage, which can only hit what was still standing.</summary>
    public static void Shell(CityState city, float share)
    {
        if (city.BuiltFortLevel == 0) return;
        city.FortDamage = 1f - (1f - city.FortDamage) * (1f - Math.Clamp(share, 0f, 1f));
    }

    /// <summary>Damage from an auto-resolved assault. Only guns can hurt a fort.</summary>
    public static float FromAssault(Army attacker, int warYear) =>
        attacker.Regiments.Any(r => !r.IsDestroyed && r.Definition.Has(UnitTrait.Artillery))
            ? GunsIn1914 + GainPerYear * Math.Clamp(warYear - WarCalendar.StartYear, 0, 3)
            : 0f;

    public static ResourceBundle RepairCost(CityState city)
    {
        float works = city.BuiltFortLevel * city.FortDamage;
        return new ResourceBundle((int)MathF.Ceiling(120f * works), 0, (int)MathF.Ceiling(90f * works), 0, 0, 0);
    }

    public static bool NeedsRepair(CityState city) =>
        city.BuiltFortLevel > 0 && city.FortDamage >= WorthRepairing && !city.IsRepairingFort;

    public static bool TryRepair(CityState city, GameState state, Alliance actor)
    {
        if (city.OwnerAlliance != actor || !NeedsRepair(city)) return false;
        if (!state.TrySpendBundle(actor, RepairCost(city))) return false;
        city.IsRepairingFort = true;
        return true;
    }

    public static void AdvanceTurn(CityState city)
    {
        city.FortDamage = MathF.Max(0f, city.FortDamage - (city.IsRepairingFort ? PaidRepairPerTurn : FreeRepairPerTurn));
        if (city.FortDamage < 0.001f) MakeSound(city);
    }

    public static void MakeSound(CityState city)
    {
        city.FortDamage = 0f;
        city.IsRepairingFort = false;
    }
}
