namespace OverTheVeil.Campaign;

using OverTheVeil.Core;

/// <summary>Attack and defence judgement for the campaign AI, using the same odds model as Auto-Resolve.</summary>
public static class CampaignAiOdds
{
    /// <summary>Lowest win chance (percent) at which the AI picks a city to attack.</summary>
    public const int MinAttackChance = 65;

    /// <summary>Lowest win chance at which the AI fights an army that blocks its march.</summary>
    public const int MinBlockedChance = 58;

    /// <summary>Win chance against a city held by its garrison, together with <paramref name="defender"/> if that army stands in it.</summary>
    public static int WinChance(Army attacker, Army? defender, CityState city, int warYear = WarCalendar.StartYear)
    {
        defender ??= CampaignSim.BuildGarrisonArmy(city);
        bool holdsCity = defender.IsGarrison
            || (city.OwnerAlliance == defender.Owner
                && defender.WorldPos.DistanceTo(new SectorPoint(city.Def.X, city.Def.Z)) <= CampaignSim.CitySnapRadius);
        if (holdsCity && CityDefence.GarrisonJoins(defender, city))
            defender = CityDefence.Join(defender, CampaignSim.BuildGarrisonArmy(city));
        return AutoResolve.EstimateOdds(
            attacker,
            defender,
            holdsCity ? city.FortLevel : 0,
            EuropeMapData.SampleTerrainKind(defender.WorldPos.X, defender.WorldPos.Z),
            defender.IsEntrenched,
            warYear: warYear).WinChancePercent;
    }

    /// <summary>True if the enemy army nearest to <paramref name="reached"/> is worth fighting.</summary>
    public static bool ShouldFightBlocker(Army army, SectorPoint reached, IReadOnlyCollection<Army> armies, ProvinceManager provinces, int warYear = WarCalendar.StartYear)
    {
        var blocker = armies.Where(e => e.Owner != army.Owner).MinBy(e => e.WorldPos.DistanceTo(reached));
        return blocker is null || WinChance(CampaignAiSupport.ForceAt(army, reached, armies, warYear), blocker, provinces.GetCity(blocker.SectorId), warYear) >= MinBlockedChance;
    }

    /// <summary>True if no other friendly field army is closer to the city, so only one army answers a threat.</summary>
    public static bool IsNearestFieldArmy(Army army, IEnumerable<Army> armies, CityDef city)
    {
        var pos = new SectorPoint(city.X, city.Z);
        return armies.Where(a => a.Owner == army.Owner && !a.IsGarrison).MinBy(a => a.WorldPos.DistanceTo(pos)) == army;
    }
}
