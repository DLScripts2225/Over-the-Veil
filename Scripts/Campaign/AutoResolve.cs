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

/// <summary>Strength-based campaign battle auto-resolver and combat odds estimator sharing one power model.</summary>
public static class AutoResolve
{
    private static float EffectiveStrength(Army army, bool aetherStarved, int warYear)
    {
        float total = 0f;
        foreach (var r in army.Regiments)
        {
            float s = r.StrengthIn(warYear);
            if (aetherStarved && r.Definition.IsSupernatural) s *= 0.90f;
            total += s;
        }
        return total;
    }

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
        float atkMunMult = 0.85f + 0.15f * Math.Clamp(attacker.CarriedMunitions / 100f, 0f, 1.5f);
        float defMunMult = 0.85f + 0.15f * Math.Clamp(defender.CarriedMunitions / 100f, 0f, 1.5f);
        float atkFatigueMult = attacker.Fatigue switch
        {
            ArmyFatigue.Winded => 0.92f,
            ArmyFatigue.Exhausted => 0.82f,
            _ => 1.0f,
        };
        float defFatigueMult = defender.Fatigue switch
        {
            ArmyFatigue.Winded => 0.92f,
            ArmyFatigue.Exhausted => 0.84f,
            _ => 1.0f,
        };
        float terrainMult = terrain switch
        {
            EuropeTerrainKind.Mountain => 0.18f,
            EuropeTerrainKind.Hills => 0.10f,
            EuropeTerrainKind.River => 0.08f,
            EuropeTerrainKind.Forest => 0.06f,
            _ => 0f,
        };
        int effectiveFort = defenderFortLevel + (defenderEntrenched ? 1 : 0);
        float defBonus = 1.02f + effectiveFort * 0.12f + terrainMult;
        float atkPower = Math.Max(1f, EffectiveStrength(attacker, attackerAetherStarved, warYear)) * atkMunMult * atkFatigueMult;
        float defPower = Math.Max(1f, EffectiveStrength(defender, defenderAetherStarved, warYear)) * defMunMult * defFatigueMult * defBonus;
        return (atkPower, defPower);
    }

    private static float WinProbability(float atkPower, float defPower)
    {
        float ratio = atkPower / MathF.Max(1f, defPower);
        float pow = MathF.Pow(ratio, 3f);
        return Math.Clamp(pow / (1f + pow), 0.05f, 0.95f);
    }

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
        string rating = pct >= 70 ? "Decisive"
            : pct >= 58 ? "Favorable"
            : pct >= 43 ? "Even"
            : pct >= 30 ? "Risky"
            : "Desperate";

        return new CombatOddsEstimate(
            pct, rating, atkPower, defPower,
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
