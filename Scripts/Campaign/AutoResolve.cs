namespace OverTheVeil.Campaign;

using OverTheVeil.Core;

public sealed record AutoResolveResult(bool AttackerWon, int AttackerLosses, int DefenderLosses);

public sealed record CombatOddsEstimate(
    int WinChancePercent,
    string Rating,
    float AttackerPower,
    float DefenderPower,
    int AttackerModels,
    int DefenderModels,
    int AttackerSquads,
    int DefenderSquads,
    int FortLevel,
    string TerrainName);

/// <summary>
/// Strength-based campaign battle auto-resolver and combat odds estimator sharing one power model.
/// The numbers are fitted to AI battles under the default <see cref="BattleRulesConfig"/>. Fit them again when its
/// capture times, or what forts, tiredness or shells do in battle, change.
/// </summary>
public static class AutoResolve
{
    /// <summary>How sharply strength decides: a fifth more of it wins about three battles in four in the open.</summary>
    private const float StrengthExponent = 8.25f;

    /// <summary>Each regiment more in the defending line needs this much more strength to beat (measured with 2 to 8).</summary>
    private const float DefenderSizeStep = 0.039f;
    private const int UsualDefenders = 5;

    /// <summary>The shells an army carries at the start, the supply the odds were fitted with.</summary>
    private const float FullShellSupply = 120f;

    private static float EffectiveStrength(Army army, bool aetherStarved, int warYear, bool defending) =>
        Army.CombinedStrength(army.Regiments, warYear, aetherStarved ? 0.95f : 1f, defending);

    public static (float AttackerPower, float DefenderPower) ComputePowers(
        Army attacker,
        Army defender,
        int defenderFortLevel = 0,
        EuropeTerrainKind terrain = EuropeTerrainKind.Plains,
        bool defenderEntrenched = false,
        bool attackerAetherStarved = false,
        bool defenderAetherStarved = false,
        int warYear = WarCalendar.StartYear)
    {
        // Shells matter more to the attacker, who has to break prepared trenches.
        float atkMunMult = 0.960f + 0.040f * ShellSupply(attacker);
        float defMunMult = 0.990f + 0.010f * ShellSupply(defender);
        float atkFatigueMult = FatigueMult(attacker.Fatigue, defending: false);
        float defFatigueMult = FatigueMult(defender.Fatigue, defending: true);
        float terrainMult = terrain switch
        {
            EuropeTerrainKind.Mountain => 0.047f,
            EuropeTerrainKind.Hills => 0.035f,
            EuropeTerrainKind.River => 0.035f,
            EuropeTerrainKind.Forest => 0.020f,
            _ => 0f,
        };
        int effectiveFort = defenderFortLevel + (defenderEntrenched ? 1 : 0);
        float fortMult = effectiveFort > 0 ? 0.007f + 0.038f * effectiveFort : 0f;
        // Only the regiments that start in the line count; more come as reserves.
        int line = Math.Min(Army.MaxRegiments, defender.Regiments.Count(r => !r.IsDestroyed));
        float defBonus = 1.055f + DefenderSizeStep * (line - UsualDefenders) + fortMult + terrainMult;
        float atkPower = Math.Max(1f, EffectiveStrength(attacker, attackerAetherStarved, warYear, defending: false)) * atkMunMult * atkFatigueMult;
        float defPower = Math.Max(1f, EffectiveStrength(defender, defenderAetherStarved, warYear, defending: true)) * defMunMult * defFatigueMult * defBonus;
        return (atkPower, defPower);
    }

    private static float ShellSupply(Army army) =>
        Math.Clamp((float)army.CarriedMunitions / FullShellSupply, 0f, (float)Army.MaxCarriedMunitions / FullShellSupply);

    /// <summary>Tired men suffer most when they have to cross open ground; behind a parapet it matters less.</summary>
    private static float FatigueMult(ArmyFatigue fatigue, bool defending) => fatigue switch
    {
        ArmyFatigue.Winded => defending ? 0.990f : 0.977f,
        ArmyFatigue.Exhausted => defending ? 0.983f : 0.956f,
        _ => 1f,
    };

    private static float WinProbability(float atkPower, float defPower)
    {
        float ratio = atkPower / MathF.Max(1f, defPower);
        float pow = MathF.Pow(ratio, StrengthExponent);
        return Math.Clamp(pow / (1f + pow), 0.05f, 0.95f);
    }

    /// <summary>A win chance in one word, for whichever side it belongs to.</summary>
    public static string RatingOf(int winChancePercent) => winChancePercent switch
    {
        >= 70 => "Decisive",
        >= 58 => "Favorable",
        >= 43 => "Even",
        >= 30 => "Risky",
        _ => "Desperate",
    };

    public static CombatOddsEstimate EstimateOdds(
        Army attacker,
        Army defender,
        int defenderFortLevel = 0,
        EuropeTerrainKind terrain = EuropeTerrainKind.Plains,
        bool defenderEntrenched = false,
        bool attackerAetherStarved = false,
        bool defenderAetherStarved = false,
        int warYear = WarCalendar.StartYear)
    {
        var (atkPower, defPower) = ComputePowers(attacker, defender, defenderFortLevel, terrain, defenderEntrenched, attackerAetherStarved, defenderAetherStarved, warYear);
        float prob = WinProbability(atkPower, defPower);
        int pct = Math.Clamp((int)MathF.Round(prob * 100f), 5, 95);

        return new CombatOddsEstimate(
            pct, RatingOf(pct), atkPower, defPower,
            attacker.TotalModels, defender.TotalModels,
            attacker.Regiments.Count, defender.Regiments.Count,
            defenderFortLevel + (defenderEntrenched ? 1 : 0), terrain.ToString());
    }

    public static AutoResolveResult Resolve(
        Army attacker,
        Army defender,
        Random? rng = null,
        int defenderFortLevel = 0,
        EuropeTerrainKind terrain = EuropeTerrainKind.Plains,
        bool defenderEntrenched = false,
        bool attackerAetherStarved = false,
        bool defenderAetherStarved = false,
        int warYear = WarCalendar.StartYear)
    {
        rng ??= new Random();
        var (baseAtk, baseDef) = ComputePowers(attacker, defender, defenderFortLevel, terrain, defenderEntrenched, attackerAetherStarved, defenderAetherStarved, warYear);
        float prob = WinProbability(baseAtk, baseDef);
        bool attackerWon = rng.NextDouble() < prob;
        float ratio = Math.Min(1f, attackerWon ? baseDef / Math.Max(1f, baseAtk) : baseAtk / Math.Max(1f, baseDef));

        float winnerLossFrac = Math.Clamp(0.15f + 0.45f * ratio, 0.12f, 0.65f);
        float loserLossFrac = Math.Clamp(0.55f + 0.35f * (1f - ratio * 0.5f), 0.55f, 0.95f);

        // Consume carried munitions on battle resolution
        attacker.CarriedMunitions = Math.Max(0, attacker.CarriedMunitions - 30);
        defender.CarriedMunitions = Math.Max(0, defender.CarriedMunitions - 25);

        int atkLosses = ApplyLosses(attacker, attackerWon ? winnerLossFrac : loserLossFrac);
        int defLosses = ApplyLosses(defender, attackerWon ? loserLossFrac : winnerLossFrac);
        return new AutoResolveResult(attackerWon, atkLosses, defLosses);
    }

    private static int ApplyLosses(Army army, float lossFraction)
    {
        int totalLost = 0;
        foreach (var reg in army.Regiments)
        {
            if (reg.CurrentModels <= 0) continue;
            int lost = (int)MathF.Round(reg.CurrentModels * lossFraction);
            lost = Math.Clamp(lost, 0, reg.CurrentModels);
            reg.CurrentModels -= lost;
            totalLost += lost;
        }
        army.Regiments.RemoveAll(r => r.IsDestroyed);
        return totalLost;
    }
}
