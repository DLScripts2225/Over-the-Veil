namespace OverTheVeil.Campaign;

public sealed record AutoResolveResult(bool AttackerWon, int AttackerLosses, int DefenderLosses);

/// <summary>Strength-based campaign battle auto-resolver.</summary>
public static class AutoResolve
{
    public static AutoResolveResult Resolve(Army attacker, Army defender, Random? rng = null)
    {
        rng ??= new Random();
        float atkStr = Math.Max(1f, attacker.TotalStrength) * (0.9f + (float)rng.NextDouble() * 0.2f);
        float defStr = Math.Max(1f, defender.TotalStrength) * 1.08f * (0.9f + (float)rng.NextDouble() * 0.2f); // slight defender trench bonus

        bool attackerWon = atkStr >= defStr;
        float ratio = attackerWon ? defStr / atkStr : atkStr / defStr;

        float winnerLossFrac = Math.Clamp(0.15f + 0.45f * ratio, 0.12f, 0.65f);
        float loserLossFrac = Math.Clamp(0.55f + 0.35f * (1f - ratio * 0.5f), 0.55f, 0.95f);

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
