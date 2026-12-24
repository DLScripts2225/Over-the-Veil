using OverTheVeil.Core;

namespace OverTheVeil.Campaign;

/// <summary>
/// How the campaign AI brings two armies to one attack. An army with nothing to attack alone goes to one of its own cities near
/// an enemy city that it and another army could take together, and waits there until the other can strike. Pure C#.
/// </summary>
public static class CampaignAiSupport
{
    private const float PartnerReach = 28f, Arrived = 1.75f;

    /// <summary>The attacker as it would go in here, with the army that would join it now.</summary>
    public static Army ForceAt(Army army, SectorPoint battle, IEnumerable<Army> armies, int warYear) =>
        AttackSupport.Join(army, AttackSupport.For(army, battle, armies, warYear), warYear);

    /// <summary>The city to wait in, or null when there is no such plan or the army is already there.</summary>
    public static SectorPoint? StagingPoint(Army army, IReadOnlyList<Army> armies, ProvinceManager provinces, int warYear)
    {
        SectorPoint? best = null;
        float bestScore = float.NegativeInfinity;
        foreach (var partner in armies)
        {
            if (partner == army || partner.Owner != army.Owner || partner.IsGarrison) continue;
            var together = AttackSupport.Join(partner, army, warYear);
            foreach (var city in provinces.Cities)
            {
                if (city.OwnerAlliance is not { } owner || owner == army.Owner) continue;
                var at = new SectorPoint(city.Def.X, city.Def.Z);
                float reach = partner.WorldPos.DistanceTo(at);
                if (reach > PartnerReach || Staging(army, at, armies, provinces) is not { } wait) continue;
                var defender = armies.FirstOrDefault(e => e.Owner != army.Owner && e.WorldPos.DistanceTo(at) < 3f);
                int chance = CampaignAiOdds.WinChance(together, defender, city, warYear);
                if (chance < CampaignAiOdds.MinAttackChance) continue;
                float score = city.VictoryPoints * 2f + chance * 0.5f - reach - army.WorldPos.DistanceTo(wait);
                if (score > bestScore) (best, bestScore) = (wait, score);
            }
        }
        return best is { } point && army.WorldPos.DistanceTo(point) > Arrived ? point : null;
    }

    /// <summary>The army's own city nearest to the enemy one from which it could join, unless another army stands there.</summary>
    private static SectorPoint? Staging(Army army, SectorPoint target, IReadOnlyList<Army> armies, ProvinceManager provinces)
    {
        SectorPoint? best = null;
        float nearest = AttackSupport.Radius;
        foreach (var city in provinces.Cities)
        {
            if (city.OwnerAlliance != army.Owner) continue;
            var at = new SectorPoint(city.Def.X, city.Def.Z);
            float away = at.DistanceTo(target);
            if (away >= nearest || armies.Any(a => a != army && a.WorldPos.DistanceTo(at) < Arrived)) continue;
            (best, nearest) = (at, away);
        }
        return best;
    }
}
