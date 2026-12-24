namespace OverTheVeil.Campaign;

using OverTheVeil.Core;

/// <summary>Who an attack would meet and the odds on arrival, tired from the march.</summary>
/// <param name="Attackers">The marching army, and the second one that would join it.</param>
public sealed record AttackForecast(Army Attackers, Army Defender, CombatOddsEstimate Odds, bool ArrivesThisTurn);

// What the player is told before deciding. It follows the same path as the orders themselves, so the two cannot disagree.
public sealed partial class CampaignSim
{
    public const int MaxAetherForBattle = 20;
    public const float BattleAetherPerCampaignAether = 1.5f;

    /// <summary>How the war is won, in the words used wherever the player can ask.</summary>
    public static string VictoryRule =>
        $"Take enemy cities worth {VictoryPointsRequired} victory points: a capital gives {CityState.PointsFor(SettlementTier.Capital)}, "
        + $"a major city {CityState.PointsFor(SettlementTier.MajorCity)}, a town {CityState.PointsFor(SettlementTier.Town)}. "
        + $"Taking {EnemyCapitalsRequired} enemy capitals also wins the war. If nobody gets there by turn {MaxTurns}, the side with more points wins.";

    /// <summary>The rule, and how far both sides have come.</summary>
    public string DescribeVictoryRace()
    {
        var (us, them) = (PlayerAlliance, NationInfo.Opponent(PlayerAlliance));
        return $"{VictoryRule}\n\nYou: {EnemyVictoryPointsCapturedBy(us)} points and {EnemyCapitalsCapturedBy(us)} of {EnemyCapitalsRequired} capitals.\n"
            + $"The enemy: {EnemyVictoryPointsCapturedBy(them)} points and {EnemyCapitalsCapturedBy(them)} of {EnemyCapitalsRequired} capitals.";
    }

    /// <summary>The victory points the player would gain by taking this city: none for their own, or for one of their own that was lost.</summary>
    public int PointsToGain(CityState city) =>
        city.OwnerAlliance != PlayerAlliance && FactionInfo.AllianceOf(city.Def.DefaultFaction) != PlayerAlliance ? city.VictoryPoints : 0;

    /// <summary>The campaign Aether an army takes into a battle it fights itself. A garrison without an army takes none.</summary>
    private int AetherForBattle(Army army) => army.IsGarrison ? 0 : Math.Min(MaxAetherForBattle, _state.Aether(army.Owner) / 3);

    /// <summary>What taking command of the waiting battle costs the player, and how much Aether for spells that adds.</summary>
    public (int Cost, float Gain) PlayerAetherForBattle()
    {
        var clash = PendingClash ?? throw new InvalidOperationException("No pending clash.");
        var attacker = ArmyById(clash.AttackerArmyId)!;
        int cost = AetherForBattle(attacker.Owner == PlayerAlliance ? attacker : PendingDefenders());
        return (cost, cost * BattleAetherPerCampaignAether);
    }

    /// <param name="Defender">The army or garrison the clash is with.</param>
    /// <param name="Garrison">The city's garrison, when it fights beside a field army.</param>
    /// <summary>Why the war is over, as the player sees it.</summary>
    public string EndingReason()
    {
        if (Winner is not { } winner) return "";
        bool won = winner == PlayerAlliance;
        int points = EnemyVictoryPointsCapturedBy(winner), capitals = EnemyCapitalsCapturedBy(winner);
        if (capitals >= EnemyCapitalsRequired) return won ? $"You have taken {capitals} enemy capitals." : $"The enemy has taken {capitals} capitals.";
        if (points >= VictoryPointsRequired) return won ? $"Your conquests are worth {points} victory points." : $"The enemy's conquests are worth {points} victory points.";
        if (_state.Turn >= MaxTurns) return won ? "Time ran out, and you had conquered more." : "Time ran out, and the enemy had conquered more.";
        return won ? "The enemy has no city and no army left." : "You have no city and no army left.";
    }

    private sealed record Clash(Army Defender, string CityId, bool IsCityAssault, Army? Garrison)
    {
        /// <summary>Everyone who defends.</summary>
        public Army Force { get; } = Garrison is null ? Defender : CityDefence.Join(Defender, Garrison);
    }

    private Clash MakeClash(Army defender, string cityId, bool isCityAssault)
    {
        var city = Provinces.GetCity(cityId);
        return new Clash(defender, cityId, isCityAssault,
            isCityAssault && CityDefence.GarrisonJoins(defender, city) ? BuildGarrisonArmy(city) : null);
    }

    private Clash WaitingClash()
    {
        var clash = PendingClash ?? throw new InvalidOperationException("No pending clash.");
        return MakeClash(ArmyById(clash.DefenderArmyId)!, clash.SectorId, clash.IsCityAssault);
    }

    /// <summary>Everyone who defends in the battle that is waiting: an army in its own city has the garrison beside it.</summary>
    public Army PendingDefenders() => WaitingClash().Force;

    /// <summary>Who an army meets at the end of a march: an enemy army close by, else the garrison of the city it enters.</summary>
    private Clash? FindClash(Army army, SectorPoint dest, string? snappedCityId)
    {
        var enemyArmy = Armies
            .Where(e => e.Owner != army.Owner)
            .OrderBy(e => e.WorldPos.DistanceTo(dest))
            .FirstOrDefault(e => e.WorldPos.DistanceTo(dest) <= ZoneOfControlRadius);
        if (enemyArmy is not null)
        {
            // An army stopped on the way out of its own city fights at the enemy's position, not at its own city.
            if (snappedCityId is not null && Provinces.GetCity(snappedCityId).OwnerAlliance == army.Owner)
                snappedCityId = null;
            string clashCity = snappedCityId ?? enemyArmy.SectorId;
            var cityDef = EuropeMapData.GetCity(clashCity);
            bool isCityAssault = Provinces.GetCity(clashCity).OwnerAlliance != army.Owner
                && (snappedCityId is not null
                    || enemyArmy.WorldPos.DistanceTo(new SectorPoint(cityDef.X, cityDef.Z)) <= CitySnapRadius);
            return MakeClash(enemyArmy, clashCity, isCityAssault);
        }
        if (snappedCityId is null) return null;
        var city = Provinces.GetCity(snappedCityId);
        return city.OwnerAlliance is { } owner && owner != army.Owner ? MakeClash(BuildGarrisonArmy(city), snappedCityId, true) : null;
    }

    private CombatOddsEstimate Odds(Army attacker, Clash clash)
    {
        int fortLevel = clash.IsCityAssault ? Provinces.GetCity(clash.CityId).FortLevel : 0;
        var def = clash.Force;
        return AutoResolve.EstimateOdds(
            attacker, def, fortLevel, EuropeMapData.SampleTerrainKind(def.WorldPos.X, def.WorldPos.Z), def.IsEntrenched,
            IsAetherStarved(attacker.Owner), IsAetherStarved(def.Owner), WarYear);
    }

    /// <summary>The attacker's odds in the battle that is waiting to be fought.</summary>
    public CombatOddsEstimate EstimatePendingOdds()
    {
        var clash = WaitingClash();
        return Odds(PendingAttackers(), clash);
    }

    /// <summary>The battle that marching on a hostile city or army would bring, or null if nobody would fight.</summary>
    public AttackForecast? ForecastAttack(Army army, SectorPoint target)
    {
        var enemies = Armies.Where(e => e.Owner != army.Owner).Select(e => e.WorldPos).ToList();
        var (path, _) = Nav.FindPath(army.WorldPos, target);
        if (path.Count >= 2 && army.CanMove)
        {
            var step = FreeRoamStepper.WalkPath(Nav, army.WorldPos, path, army.FreeMp, enemies);
            if (FindClash(army, step.Reached, step.SnappedCityId) is { } now)
            {
                var tired = new Army(army.Id, army.Name, army.Owner, army.PrimaryNation, army.SectorId)
                {
                    FreeMp = army.FreeMp, MaxFreeMp = army.MaxFreeMp, CarriedMunitions = army.CarriedMunitions,
                };
                tired.RestoreState(army.Fatigue, false, null);
                tired.Regiments.AddRange(army.Regiments);
                tired.SpendMovement(step.SpentMp, step.HitTurnLimit);
                var force = AttackSupport.Join(tired, AttackSupport.For(army, step.Reached, Armies, WarYear), WarYear);
                return new AttackForecast(force, now.Force, Odds(force, now), true);
            }
        }
        var near = EuropeMapData.NearestCity(target.X, target.Z);
        string? city = target.DistanceTo(new SectorPoint(near.X, near.Z)) <= CitySnapRadius ? near.Id : null;
        return FindClash(army, target, city) is { } later ? new AttackForecast(army, later.Force, Odds(army, later), false) : null;
    }

    /// <summary>What a regiment costs this army: a quarter more money outside a city.</summary>
    public ResourceBundle RecruitCost(Army army, UnitDefinition def)
    {
        var cost = ProvinceManager.UnitCostBundle(def);
        string nearest = EuropeMapData.NearestCity(army.WorldPos.X, army.WorldPos.Z).Id;
        return string.Equals(army.GarrisonedCityId, nearest, StringComparison.Ordinal)
            ? cost
            : cost with { Treasury = (int)MathF.Round(cost.Treasury * 1.25f) };
    }

    /// <summary>Why this army cannot take on a regiment now, or null if it can.</summary>
    public string? RecruitObstacle(Army army, UnitDefinition def)
    {
        if (army.Regiments.Count >= Army.MaxRegiments) return $"{army.Name} is full ({Army.MaxRegiments} regiments).";
        if (_recruitedThisTurn.Contains(army.Id)) return $"{army.Name} has already recruited this turn.";
        var city = Provinces.GetCity(EuropeMapData.NearestCity(army.WorldPos.X, army.WorldPos.Z).Id);
        if (city.OwnerAlliance != army.Owner) return $"{army.Name} must be in friendly territory to recruit.";
        if (!Provinces.CanRecruitAt(city, def)) return $"{city.Def.Name} lacks the buildings required to recruit {def.Name}.";
        return _state.GetResources(army.Owner).Shortfall(RecruitCost(army, def));
    }
}
