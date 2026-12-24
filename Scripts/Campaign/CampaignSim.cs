namespace OverTheVeil.Campaign;

using OverTheVeil.Core;

public enum MoveOutcome { Invalid, Moved, BattlePending }

public sealed record PendingClash(
    string SectorId,
    string AttackerArmyId,
    string DefenderArmyId,
    SectorPoint? AttackerOrigin = null,
    bool IsCityAssault = false,
    string? SupportArmyId = null); // the second army in the attack; null in older saves

/// <summary>Pure C# turn-based campaign simulation over 1914 Europe.</summary>
public sealed partial class CampaignSim
{
    public const int VictoryPointsRequired = 60;
    public const int EnemyCapitalsRequired = 4;
    /// <summary>A regiment regains at most 1/3 of its full strength per turn.</summary>
    public const int TurnsToRebuildRegiment = 3;
    public const float EnemyCitiesCaptureFraction = 0.75f;
    public const int MaxTurns = 60;

    public static int EnemyStartingCityCount(Alliance side) =>
        EuropeMapData.Cities.Count(c => FactionInfo.AllianceOf(c.DefaultFaction) != side);

    public static int EnemyCitiesRequiredToWin(Alliance side) =>
        (int)MathF.Ceiling(EnemyStartingCityCount(side) * EnemyCitiesCaptureFraction);

    public int EnemyStartingCitiesCapturedBy(Alliance side) =>
        Provinces.Cities.Count(c => FactionInfo.AllianceOf(c.Def.DefaultFaction) != side && c.OwnerAlliance == side);

    public int EnemyVictoryPointsCapturedBy(Alliance side) =>
        Provinces.Cities
            .Where(c => FactionInfo.AllianceOf(c.Def.DefaultFaction) != side && c.OwnerAlliance == side)
            .Sum(c => c.VictoryPoints);

    public int EnemyCapitalsCapturedBy(Alliance side) =>
        Provinces.Cities.Count(c =>
            c.Def.IsCapital &&
            FactionInfo.AllianceOf(c.Def.DefaultFaction) != side &&
            c.OwnerAlliance == side);
    public const float ZoneOfControlRadius = 2.6f;
    public const float CitySnapRadius = 1.75f;

    private readonly GameState _state;
    private readonly Random _rng = new(1914);
    private readonly HashSet<string> _recruitedThisTurn = new(StringComparer.Ordinal);
    private readonly HashSet<Regiment> _reinforcedThisTurn = new();
    private int _nextArmyNum = 5;

    public ProvinceManager Provinces { get; } = new();
    public EconomyManager Economy { get; } = new();
    public FreeRoamNav Nav { get; } = new();
    public CampaignAIManager Ai { get; }

    public List<Army> Armies { get; } = new();
    public PendingClash? PendingClash { get; private set; }
    public bool IsCampaignOver { get; private set; }
    public Alliance? Winner { get; private set; }
    public int BattlesFought { get; private set; }
    public int BattlesWonByPlayer { get; private set; }
    public int NextArmyNum => _nextArmyNum;
    public string LastLog { get; private set; } = "Left-click an army or city; right-click terrain to march.";

    public CampaignSim(GameState state, bool seedDefaultArmies = true)
    {
        _state = state;
        Ai = new CampaignAIManager(Nav);
        if (seedDefaultArmies) SeedStartingArmies();
    }

    internal void RestoreMeta(bool isOver, Alliance? winner, int battlesFought, int battlesWon, int nextArmyNum, string lastLog, PendingClash? clash)
    {
        IsCampaignOver = isOver;
        Winner = winner;
        BattlesFought = battlesFought;
        BattlesWonByPlayer = battlesWon;
        _nextArmyNum = nextArmyNum;
        LastLog = lastLog;
        PendingClash = RestoreClash(clash);
    }

    /// <summary>
    /// Saves leave garrisons out, so a waiting assault gets its defenders back from the city. A battle that has lost one of its
    /// sides for good is called off.
    /// </summary>
    private PendingClash? RestoreClash(PendingClash? clash)
    {
        if (clash is null || ArmyById(clash.AttackerArmyId) is not { } attacker) return null;
        if (ArmyById(clash.DefenderArmyId) is not null) return clash;
        var city = Provinces.Cities.FirstOrDefault(c => GarrisonId(c) == clash.DefenderArmyId);
        if (city?.OwnerAlliance is { } owner && owner != attacker.Owner)
        {
            Armies.Add(BuildGarrisonArmy(city));
            return clash;
        }
        ReturnToOrigin(attacker, clash);
        return null;
    }

    internal bool HasRecruitedThisTurn(Army army) => _recruitedThisTurn.Contains(army.Id);
    internal bool WasReinforcedThisTurn(Regiment regiment) => _reinforcedThisTurn.Contains(regiment);
    internal void RestoreRecruited(string armyId) => _recruitedThisTurn.Add(armyId);
    internal void RestoreReinforced(Regiment regiment) => _reinforcedThisTurn.Add(regiment);

    private void SeedStartingArmies()
    {
        var fr = new Army("ent_1", "1st French Army", Alliance.Entente, Nation.France, "verdun");
        fr.Regiments.AddRange(new[]
        {
            new Regiment("fr_poilu"),
            new Regiment("fr_chasseurs"),
            new Regiment("fr_canon75"),
            new Regiment("fr_templars"),
        });

        var gb = new Army("ent_2", "BEF Expeditionary", Alliance.Entente, Nation.Britain, "london");
        gb.Regiments.AddRange(new[]
        {
            new Regiment("gb_tommy"),
            new Regiment("gb_vickers"),
            new Regiment("gb_markiv"),
            new Regiment("gb_mistwalkers"),
        });

        var de = new Army("cp_1", "4th German Army", Alliance.CentralPowers, Nation.Germany, "metz");
        de.Regiments.AddRange(new[]
        {
            new Regiment("de_infanterie"),
            new Regiment("de_sturm"),
            new Regiment("de_minenwerfer"),
            new Regiment("de_ironhex"),
        });

        var ah = new Army("cp_2", "k.u.k. Veil Corps", Alliance.CentralPowers, Nation.AustriaHungary, "prague");
        ah.Regiments.AddRange(new[]
        {
            new Regiment("ah_landwehr"),
            new Regiment("ah_bosniaks"),
            new Regiment("ah_skoda"),
            new Regiment("ah_muddead"),
        });

        Armies.AddRange(new[] { fr, gb, de, ah });
    }

    public Army? ArmyById(string id) => Armies.FirstOrDefault(a => a.Id == id);
    public Army? ArmyAtSector(string sectorId) => Armies.FirstOrDefault(a => a.SectorId == sectorId);

    public MoveOutcome CompleteFreeRoamMove(Army army, SectorPoint dest, string? snappedCityId, SectorPoint? originBeforeMove = null)
    {
        if (IsCampaignOver || PendingClash is not null) return MoveOutcome.Invalid;

        var origin = originBeforeMove ?? army.WorldPos;
        army.WorldPos = dest;

        if (FindClash(army, dest, snappedCityId) is { } clash)
        {
            var defender = clash.Defender;
            string place = EuropeMapData.GetCity(clash.CityId).Name;
            if (defender.IsGarrison)
            {
                Armies.RemoveAll(a => a.IsGarrison && a.Id == defender.Id);
                Armies.Add(defender);
                LastLog = $"{army.Name} besieges {place} (defended by {defender.Regiments.Count}-regiment garrison)!";
            }
            else
            {
                LastLog = clash.Garrison is null
                    ? $"{army.Name} intercepts {defender.Name} near {place}!"
                    : $"{army.Name} assaults {place}, held by {defender.Name} and the garrison!";
            }
            PendingClash = new PendingClash(clash.CityId, army.Id, defender.Id, origin, clash.IsCityAssault,
                AttackSupport.For(army, dest, Armies, WarYear)?.Id);
            return MoveOutcome.BattlePending;
        }

        if (snappedCityId is not null)
        {
            var city = Provinces.GetCity(snappedCityId);
            army.SectorId = snappedCityId;
            army.GarrisonedCityId = snappedCityId;
            LastLog = $"{army.Name} arrived at {city.Def.Name}.";
            return MoveOutcome.Moved;
        }

        var nearest = EuropeMapData.NearestCity(dest.X, dest.Z);
        army.SectorId = nearest.Id;
        army.GarrisonedCityId = null;
        LastLog = $"{army.Name} marched into {nearest.Name} countryside.";
        return MoveOutcome.Moved;
    }

    public MoveOutcome TryMoveFreeRoam(string armyId, SectorPoint target)
    {
        if (IsCampaignOver || PendingClash is not null) return MoveOutcome.Invalid;
        var army = ArmyById(armyId);
        if (army is null || !army.CanMove) return MoveOutcome.Invalid;

        var (path, _) = Nav.FindPath(army.WorldPos, target);
        if (path.Count < 2) return MoveOutcome.Invalid;

        var origin = army.WorldPos;
        var enemyPositions = Armies.Where(e => e.Owner != army.Owner).Select(e => e.WorldPos).ToList();
        var step = FreeRoamStepper.WalkPath(Nav, origin, path, army.FreeMp, enemyPositions);

        if (step.Reached.DistanceTo(origin) < 0.25f && !step.InterceptedByZoC)
        {
            army.SpendMovement(0f, hitTurnLimit: true);
            LastLog = $"{army.Name} is exhausted — End Turn to rest.";
            return MoveOutcome.Invalid;
        }

        army.SpendMovement(step.SpentMp, hitTurnLimit: step.HitTurnLimit);
        var outcome = CompleteFreeRoamMove(army, step.Reached, step.SnappedCityId, origin);
        if (outcome == MoveOutcome.Moved && !army.CanMove)
            LastLog += " (Exhausted — End Turn to rest)";
        return outcome;
    }

    private bool IsAetherStarved(Alliance side) =>
        _state.Aether(side) == 0 &&
        Economy.CalculateNetIncome(side, Provinces, Armies, _state.GetResources(side).Manpower, _state.GetResources(side).CoalSteel, _state.Turn).Aether < 0;

    public int WarYear => WarCalendar.FromTurn(_state.Turn).WarYear;
    public Alliance PlayerAlliance => _state.PlayerAlliance;

    public CombatOddsEstimate EstimateCombatOdds(Army attacker, Army defender, string? cityId = null)
    {
        string? resolvedCity = cityId ?? defender.GarrisonedCityId;
        var city = resolvedCity is not null ? Provinces.GetCity(resolvedCity) : null;
        int fortLevel = city?.FortLevel ?? 0;
        if (city is not null && CityDefence.GarrisonJoins(defender, city))
            defender = CityDefence.Join(defender, BuildGarrisonArmy(city));
        var terrain = EuropeMapData.SampleTerrainKind(defender.WorldPos.X, defender.WorldPos.Z);
        return AutoResolve.EstimateOdds(
            attacker, defender, fortLevel, terrain, defender.IsEntrenched,
            IsAetherStarved(attacker.Owner), IsAetherStarved(defender.Owner), WarYear);
    }

    private static List<string> GetGarrisonRegimentIds(CityState city)
    {
        var nation = FactionInfo.UnitNationOf(city.OwnerFaction);
        var roster = UnitRoster.ForNation(nation).ToList();
        var lineInf = roster.First(u => !u.IsSupernatural && !u.Has(UnitTrait.Artillery) && !u.Has(UnitTrait.Armored));
        var second = roster.Skip(1).FirstOrDefault(u => !u.IsSupernatural && !u.Has(UnitTrait.Artillery)) ?? lineInf;
        var art = roster.FirstOrDefault(u => u.Has(UnitTrait.Artillery));
        var elite = roster.FirstOrDefault(u => u.IsSupernatural);

        var ids = new List<string>(5) { lineInf.Id };
        switch (city.Def.Tier)
        {
            case SettlementTier.Capital:
                ids.Add(lineInf.Id);
                ids.Add(lineInf.Id);
                ids.Add((elite ?? second).Id);
                ids.Add((art ?? second).Id);
                break;
            case SettlementTier.MajorCity:
                ids.Add(lineInf.Id);
                ids.Add(lineInf.Id);
                ids.Add(second.Id);
                if (city.FortLevel >= 2) ids.Add((art ?? second).Id);
                break;
            default:
                ids.Add(lineInf.Id);
                ids.Add(second.Id);
                if (city.FortLevel >= 2) ids.Add(lineInf.Id);
                break;
        }
        return ids;
    }

    private static string GarrisonId(CityState city) => $"garrison_{city.Def.Id}";

    internal static Army BuildGarrisonArmy(CityState city)
    {
        var alliance = city.OwnerAlliance ?? Alliance.CentralPowers;
        var nation = FactionInfo.UnitNationOf(city.OwnerFaction);
        var garrison = new Army(GarrisonId(city), $"{city.Def.Name} Garrison", alliance, nation, city.Def.Id)
        {
            Faction = city.OwnerFaction,
            IsGarrison = true,
            CarriedMunitions = city.Def.Tier == SettlementTier.Capital ? 140 : (city.Def.Tier == SettlementTier.MajorCity ? 100 : 60),
        };
        if (city.FortLevel > 0) garrison.IsEntrenched = true;

        float ratio = Math.Clamp(city.GarrisonHealthRatio, 0.25f, 1.0f);
        foreach (var id in GetGarrisonRegimentIds(city))
        {
            var reg = new Regiment(id);
            reg.CurrentModels = Math.Max(1, (int)MathF.Round(reg.Definition.ModelCount * ratio));
            garrison.Regiments.Add(reg);
        }
        return garrison;
    }

    public bool CanCancelPendingClash =>
        PendingClash is not null && ArmyById(PendingClash.AttackerArmyId)?.Owner == _state.PlayerAlliance;

    public void RetreatPendingClash()
    {
        if (!CanCancelPendingClash) return;
        var clash = PendingClash!;
        var atk = ArmyById(clash.AttackerArmyId);
        if (atk is not null) ReturnToOrigin(atk, clash);
        Armies.RemoveAll(a => a.IsGarrison && (a.Id == clash.DefenderArmyId || a.Id == clash.AttackerArmyId));
        PendingClash = null;
        LastLog = $"{atk?.Name ?? "Attacker"} called off the attack and held position.";
    }

    private void ReturnToOrigin(Army attacker, PendingClash clash)
    {
        if (clash.AttackerOrigin is not { } origin) return;
        attacker.WorldPos = origin;
        var nearest = EuropeMapData.NearestCity(origin.X, origin.Z);
        attacker.SectorId = nearest.Id;
        bool snappedFriendly = origin.DistanceTo(new SectorPoint(nearest.X, nearest.Z)) <= CitySnapRadius
            && Provinces.GetCity(nearest.Id).OwnerAlliance == attacker.Owner;
        attacker.GarrisonedCityId = snappedFriendly ? nearest.Id : null;
    }

    public bool TryQueueBuilding(string cityId, BuildingType type) =>
        Provinces.TryQueueBuilding(cityId, type, _state, _state.PlayerAlliance);

    public bool TryRepairFort(string cityId) =>
        FortWorks.TryRepair(Provinces.GetCity(cityId), _state, _state.PlayerAlliance);

    public bool TryQueueCityRecruit(string cityId, string unitId) =>
        Provinces.TryQueueRecruit(cityId, unitId, _state, _state.PlayerAlliance);

    public bool TryReinforceRegiment(string armyId, int regimentIndex)
    {
        var army = ArmyById(armyId);
        if (army is null || regimentIndex < 0 || regimentIndex >= army.Regiments.Count) return false;
        if (Provinces.GetCity(army.SectorId).OwnerAlliance != army.Owner) return false;

        var reg = army.Regiments[regimentIndex];
        var def = reg.Definition;
        if (reg.CurrentModels >= def.ModelCount || _reinforcedThisTurn.Contains(reg)) return false;

        if (def.IsSupernatural && IsAetherStarved(army.Owner)) return false;

        int perTurn = Math.Max(1, (int)MathF.Ceiling((float)def.ModelCount / TurnsToRebuildRegiment));
        int added = Math.Min(def.ModelCount - reg.CurrentModels, perTurn);
        float addedFrac = (float)added / def.ModelCount;
        var cost = new ResourceBundle(
            Treasury: Math.Max(10, (int)MathF.Ceiling(addedFrac * def.ReqCost * 0.75f)),
            Food: (def.IsSupernatural && def.IsUnbreakable) ? 0 : Math.Max(4, (int)MathF.Ceiling(addedFrac * 15f)),
            CoalSteel: (def.Has(UnitTrait.Armored) || def.Has(UnitTrait.Artillery)) ? Math.Max(5, (int)MathF.Ceiling(addedFrac * 40f)) : 0,
            Munitions: Math.Max(5, (int)MathF.Ceiling(addedFrac * 15f)),
            Manpower: Math.Max(4, (int)MathF.Ceiling(added * 1.5f)),
            Aether: (int)MathF.Ceiling(addedFrac * def.AetherCost * 0.75f));

        if (!_state.TrySpendBundle(army.Owner, cost)) return false;

        reg.CurrentModels += added;
        _reinforcedThisTurn.Add(reg);
        LastLog = $"Reinforced {def.Name} in {army.Name}.";
        return true;
    }

    public bool HasRegimentToReinforce(Army army) =>
        army.Regiments.Any(r => r.CurrentModels < r.Definition.ModelCount && !_reinforcedThisTurn.Contains(r));

    public int TryReinforceArmy(string armyId)
    {
        var army = ArmyById(armyId);
        if (army is null) return 0;
        int count = 0;
        for (int i = 0; i < army.Regiments.Count; i++)
            if (TryReinforceRegiment(armyId, i)) count++;
        return count;
    }

    public bool TryMergeArmies(string sourceArmyId, string targetArmyId)
    {
        if (sourceArmyId == targetArmyId) return false;
        var src = ArmyById(sourceArmyId);
        var dst = ArmyById(targetArmyId);
        if (src is null || dst is null || src.Owner != dst.Owner || src.FreeMp <= 0.4f) return false;
        if (src.WorldPos.DistanceTo(dst.WorldPos) > 6.5f) return false;

        bool changed = false;
        foreach (var sr in src.Regiments)
        {
            if (sr.CurrentModels <= 0) continue;
            foreach (var dr in dst.Regiments)
            {
                if (dr.UnitId != sr.UnitId || dr.CurrentModels >= dr.Definition.ModelCount) continue;
                int transfer = Math.Min(sr.CurrentModels, dr.Definition.ModelCount - dr.CurrentModels);
                dr.CurrentModels += transfer;
                sr.CurrentModels -= transfer;
                changed = true;
                if (sr.CurrentModels <= 0) break;
            }
        }
        src.Regiments.RemoveAll(r => r.IsDestroyed);

        for (int i = 0; i < src.Regiments.Count && dst.Regiments.Count < 8;)
        {
            dst.Regiments.Add(src.Regiments[i]);
            src.Regiments.RemoveAt(i);
            changed = true;
        }

        if (!changed) return false;
        dst.CarriedMunitions = Math.Min(Army.MaxCarriedMunitions, dst.CarriedMunitions + src.CarriedMunitions / 2);
        src.FreeMp = 0f;
        src.SyncMovementFromFreeMp();
        if (src.Regiments.Count == 0) Armies.Remove(src);
        LastLog = $"Merged forces from {src.Name} into {dst.Name}.";
        return true;
    }

    public bool TryEntrench(string armyId)
    {
        var army = ArmyById(armyId);
        if (army is null || army.IsEntrenched || !army.CanMove) return false;
        army.Entrench();
        LastLog = $"{army.Name} dug in and fortified its position.";
        return true;
    }

    public bool TryRecruit(string armyId, string unitId, bool allowFieldOutsideFriendly = false)
    {
        var army = ArmyById(armyId);
        if (army is null || army.Regiments.Count >= Army.MaxRegiments) return false;
        if (_recruitedThisTurn.Contains(army.Id))
        {
            LastLog = $"{army.Name} has already recruited this turn.";
            return false;
        }
        var nearest = EuropeMapData.NearestCity(army.WorldPos.X, army.WorldPos.Z);
        var nearestCity = Provinces.GetCity(nearest.Id);
        if (!allowFieldOutsideFriendly && nearestCity.OwnerAlliance != army.Owner)
        {
            LastLog = $"{army.Name} must be in friendly territory to recruit.";
            return false;
        }
        var def = UnitRoster.Get(unitId);
        if (def.Alliance != army.Owner) return false;
        if (!allowFieldOutsideFriendly && !Provinces.CanRecruitAt(nearestCity, def))
        {
            LastLog = $"{nearestCity.Def.Name} lacks the buildings required to recruit {def.Name}.";
            return false;
        }
        if (!_state.TrySpendBundle(army.Owner, RecruitCost(army, def))) return false;

        army.Regiments.Add(new Regiment(unitId));
        _recruitedThisTurn.Add(army.Id);
        LastLog = $"Recruited {def.Name} into {army.Name}.";
        return true;
    }

    /// <param name="spendAether">Whether the player's side takes Aether from the campaign into the battle. The AI always does.</param>
    public BattleSetup CreateBattleSetup(bool spendAether = true)
    {
        var clash = PendingClash ?? throw new InvalidOperationException("No pending clash.");
        var atk = PendingAttackers();
        var def = PendingDefenders();
        var city = EuropeMapData.GetCity(clash.SectorId);
        string terrain = EuropeMapData.SampleTerrainKind(def.WorldPos.X, def.WorldPos.Z).ToString().ToLowerInvariant();
        int fortLevel = clash.IsCityAssault ? Provinces.GetCity(clash.SectorId).FortLevel : 0;

        BattleFatigueTier ToTier(ArmyFatigue f) => f switch
        {
            ArmyFatigue.Winded => BattleFatigueTier.Winded,
            ArmyFatigue.Exhausted => BattleFatigueTier.Exhausted,
            _ => BattleFatigueTier.Fresh,
        };

        int Infuse(Army army) => army.Owner == _state.PlayerAlliance && !spendAether ? 0 : AetherForBattle(army);
        int atkInfuse = Infuse(atk), defInfuse = Infuse(def);
        if (atkInfuse > 0) _state.TrySpend(atk.Owner, 0, atkInfuse);
        if (defInfuse > 0) _state.TrySpend(def.Owner, 0, defInfuse);
        float atkAetherBonus = atkInfuse * BattleAetherPerCampaignAether;
        float defAetherBonus = defInfuse * BattleAetherPerCampaignAether;
        var date = WarCalendar.FromTurn(_state.Turn);

        return new BattleSetup(
            city.Id,
            city.Name,
            atk.Owner,
            def.Owner,
            CityDefence.Deployed(atk),
            CityDefence.Deployed(def),
            outcome => ApplyBattleOutcome(outcome),
            PlayerSide: _state.PlayerAlliance,
            TerrainType: terrain,
            AttackerMunitions: atk.CarriedMunitions,
            DefenderMunitions: def.CarriedMunitions,
            DefenderFortLevel: fortLevel,
            DefenderEntrenched: def.IsEntrenched,
            AttackerFatigue: ToTier(atk.Fatigue),
            DefenderFatigue: ToTier(def.Fatigue),
            AttackerAetherBonus: atkAetherBonus,
            DefenderAetherBonus: defAetherBonus,
            AttackerReserves: CityDefence.Reserves(atk),
            DefenderReserves: CityDefence.Reserves(def),
            AttackerName: atk.Name,
            DefenderName: def.Name,
            IsCityAssault: clash.IsCityAssault,
            WarYear: date.WarYear,
            DateLabel: date.Label);
    }

    public AutoResolveResult ResolvePendingAuto()
    {
        var clash = PendingClash ?? throw new InvalidOperationException("No pending clash.");
        var atk = ArmyById(clash.AttackerArmyId)!;
        var (support, attackers) = (PendingSupport(), PendingAttackers());
        var waiting = WaitingClash();
        var (def, force) = (waiting.Defender, waiting.Force);
        int fortLevel = clash.IsCityAssault ? Provinces.GetCity(clash.SectorId).FortLevel : 0;
        var terrain = EuropeMapData.SampleTerrainKind(def.WorldPos.X, def.WorldPos.Z);
        float worksLost = FortWorks.FromAssault(attackers, WarYear);
        var res = AutoResolve.Resolve(
            attackers, force, _rng, fortLevel, terrain, force.IsEntrenched,
            IsAetherStarved(atk.Owner), IsAetherStarved(def.Owner), WarYear);
        if (waiting.Garrison is not null) CityDefence.Settle(force, def, waiting.Garrison);
        int harvest = Math.Min(10, (res.AttackerLosses + res.DefenderLosses) / 25);
        if (harvest > 0)
        {
            _state.AddResources(atk.Owner, 0, harvest);
            if (!def.IsGarrison) _state.AddResources(def.Owner, 0, harvest);
        }
        string orderNews = FinalizeClash(SettleSupport(attackers, atk, support), def, waiting.Garrison, clash.SectorId, res.AttackerWon, clash.IsCityAssault);
        string fortNews = ShellFort(clash, worksLost) + orderNews;
        var (ourLosses, theirLosses) = atk.Owner == _state.PlayerAlliance ? (res.AttackerLosses, res.DefenderLosses) : (res.DefenderLosses, res.AttackerLosses);
        LastLog = TellOutcome(clash, atk, def, res.AttackerWon, $"We lost {ourLosses} men, they lost {theirLosses}.{fortNews}");
        return res;
    }

    public void ApplyBattleOutcome(BattleOutcome outcome)
    {
        if (PendingClash is null) return;
        var clash = PendingClash;
        var atk = ArmyById(clash.AttackerArmyId)!;
        var (support, attackers) = (PendingSupport(), PendingAttackers());
        var waiting = WaitingClash();
        var (def, force) = (waiting.Defender, waiting.Force);

        SyncModels(attackers, outcome.AttackerSurvivingModels);
        SyncModels(force, outcome.DefenderSurvivingModels);
        attackers.CarriedMunitions = Math.Max(0, outcome.AttackerMunitionsRemaining);
        force.CarriedMunitions = Math.Max(0, outcome.DefenderMunitionsRemaining);
        if (waiting.Garrison is not null) CityDefence.Settle(force, def, waiting.Garrison);
        if (atk.Fatigue == ArmyFatigue.Fresh) atk.SpendMovement(atk.FreeMp * 0.6f);
        if (def.Fatigue == ArmyFatigue.Fresh) def.SpendMovement(def.FreeMp * 0.6f);
        if (outcome.AttackerAetherHarvest > 0)
            _state.AddResources(atk.Owner, 0, outcome.AttackerAetherHarvest);
        if (!def.IsGarrison && outcome.DefenderAetherHarvest > 0)
            _state.AddResources(def.Owner, 0, outcome.DefenderAetherHarvest);
        string orderNews = FinalizeClash(SettleSupport(attackers, atk, support), def, waiting.Garrison, clash.SectorId, outcome.AttackerWon, clash.IsCityAssault);
        string fortNews = ShellFort(clash, FortWorks.FromBattle(outcome.DefenderWorksDamage)) + orderNews;
        LastLog = TellOutcome(clash, atk, def, outcome.AttackerWon, $"{outcome.WinReason}.{fortNews}");
    }

    /// <summary>Leaves the damage of an assault on the city's fort, and says so when its level drops.</summary>
    private string ShellFort(PendingClash clash, float share)
    {
        if (!clash.IsCityAssault) return "";
        var city = Provinces.GetCity(clash.SectorId);
        int before = city.FortLevel;
        FortWorks.Shell(city, share);
        return city.FortLevel < before ? $" Its fort is shelled down to level {city.FortLevel}." : "";
    }

    private static void SyncModels(Army army, IReadOnlyList<int> surviving)
    {
        for (int i = 0; i < army.Regiments.Count && i < surviving.Count; i++)
            army.Regiments[i].CurrentModels = Math.Max(0, surviving[i]);
        army.Regiments.RemoveAll(r => r.IsDestroyed);
    }

    /// <summary>Settles the battle, and tells what became of the orders of a city that fell.</summary>
    private string FinalizeClash(Army atk, Army def, Army? besideArmy, string cityId, bool attackerWon, bool isCityAssault)
    {
        string orderNews = "";
        BattlesFought++;
        var winnerAlliance = attackerWon ? atk.Owner : def.Owner;
        if (winnerAlliance == _state.PlayerAlliance) BattlesWonByPlayer++;

        if (attackerWon)
        {
            var clashPos = def.WorldPos;
            if (!atk.IsDefeated)
            {
                if (isCityAssault)
                {
                    var c = EuropeMapData.GetCity(cityId);
                    var cs = Provinces.GetCity(cityId);
                    atk.SectorId = cityId;
                    atk.WorldPos = new SectorPoint(c.X, c.Z);
                    atk.GarrisonedCityId = cityId;
                    if (cs.OwnerAlliance != atk.Owner)
                    {
                        cs.OwnerFaction = atk.Faction;
                        cs.RecentConquestUnrest = 18;
                        cs.GarrisonHealthRatio = 0.50f;
                        cs.IsRepairingFort = false;
                        if (cs.BuildQueue.Count + cs.RecruitQueue.Count > 0)
                        {
                            // The old owner's recruits must not turn up in the new owner's army.
                            cs.BuildQueue.Clear();
                            cs.RecruitQueue.Clear();
                            orderNews = " Its unfinished orders are lost.";
                        }
                        var prov = Provinces.GetProvince(c.ProvinceId);
                        prov.PublicOrder = Math.Max(0, prov.PublicOrder - 18);
                        prov.Edict = ProvincialEdict.None;
                    }
                }
                else
                {
                    atk.WorldPos = clashPos;
                    atk.GarrisonedCityId = null;
                    atk.SectorId = EuropeMapData.NearestCity(clashPos.X, clashPos.Z).Id;
                }
            }

            if (def.IsDefeated || def.IsGarrison) Armies.Remove(def);
            else RetreatArmy(def, clashPos);
        }
        else
        {
            if ((def.IsGarrison ? def : besideArmy) is { } garrison)
            {
                var city = Provinces.GetCity(cityId);
                int maxGarrisonModels = GetGarrisonRegimentIds(city).Sum(id => UnitRoster.Get(id).ModelCount);
                city.GarrisonHealthRatio = Math.Clamp((float)garrison.TotalModels / Math.Max(1, maxGarrisonModels), 0.25f, 1.0f);
            }
            // The garrison can hold the city although the army beside it was wiped out.
            if (def.IsGarrison || def.IsDefeated) Armies.Remove(def);
            if (atk.IsDefeated)
            {
                Armies.Remove(atk);
            }
            else if (PendingClash?.AttackerOrigin is { } orig)
            {
                atk.WorldPos = orig;
                atk.SectorId = EuropeMapData.NearestCity(orig.X, orig.Z).Id;
            }
        }

        Armies.RemoveAll(a => a.IsGarrison && (a.Id == def.Id || a.Id == atk.Id));
        PendingClash = null;
        CheckCampaignVictory();
        return orderNews;
    }

    public void CheckCampaignVictory()
    {
        if (IsCampaignOver) return;
        int entCities = Provinces.Cities.Count(c => c.OwnerAlliance == Alliance.Entente);
        int cpCities = Provinces.Cities.Count(c => c.OwnerAlliance == Alliance.CentralPowers);
        int entVp = EnemyVictoryPointsCapturedBy(Alliance.Entente);
        int cpVp = EnemyVictoryPointsCapturedBy(Alliance.CentralPowers);
        int entCaps = EnemyCapitalsCapturedBy(Alliance.Entente);
        int cpCaps = EnemyCapitalsCapturedBy(Alliance.CentralPowers);
        int entArmies = Armies.Count(a => a.Owner == Alliance.Entente);
        int cpArmies = Armies.Count(a => a.Owner == Alliance.CentralPowers);

        if (entVp >= VictoryPointsRequired || entCaps >= EnemyCapitalsRequired || (cpCities == 0 && cpArmies == 0))
        {
            IsCampaignOver = true;
            Winner = Alliance.Entente;
        }
        else if (cpVp >= VictoryPointsRequired || cpCaps >= EnemyCapitalsRequired || (entCities == 0 && entArmies == 0))
        {
            IsCampaignOver = true;
            Winner = Alliance.CentralPowers;
        }
        else if (_state.Turn >= MaxTurns)
        {
            IsCampaignOver = true;
            if (entVp != cpVp)
            {
                Winner = entVp > cpVp ? Alliance.Entente : Alliance.CentralPowers;
            }
            else
            {
                int entHeldVp = Provinces.Cities.Where(c => c.OwnerAlliance == Alliance.Entente).Sum(c => c.VictoryPoints);
                int cpHeldVp = Provinces.Cities.Where(c => c.OwnerAlliance == Alliance.CentralPowers).Sum(c => c.VictoryPoints);
                Winner = entHeldVp >= cpHeldVp ? Alliance.Entente : Alliance.CentralPowers;
            }
        }
    }

    private void RetreatArmy(Army army, SectorPoint avoidPos)
    {
        var fallbackCity = EuropeMapData.Cities
            .Where(c => Provinces.GetCity(c.Id).OwnerAlliance == army.Owner)
            .OrderBy(c => new SectorPoint(c.X, c.Z).DistanceTo(avoidPos))
            .FirstOrDefault();

        if (fallbackCity is not null)
        {
            army.SectorId = fallbackCity.Id;
            army.WorldPos = new SectorPoint(fallbackCity.X, fallbackCity.Z);
            army.GarrisonedCityId = fallbackCity.Id;
        }
        else
        {
            Armies.Remove(army);
        }
    }

    public void EndTurn()
    {
        if (IsCampaignOver || PendingClash is not null) return;
        _recruitedThisTurn.Clear();
        _reinforcedThisTurn.Clear();
        _state.AdvanceTurn();
        Report = new TurnReport(_state.Turn);
        var watch = new TurnWatch(this, _state.PlayerAlliance, Report);

        bool entDeficit = Economy.ProcessTurn(Alliance.Entente, _state, Provinces, Armies);
        bool cpDeficit = Economy.ProcessTurn(Alliance.CentralPowers, _state, Provinces, Armies);

        var recruits = Provinces.AdvanceTurnQueues((_, alliance) =>
            alliance == Alliance.Entente ? entDeficit : cpDeficit, Armies);

        watch.NoteHunger(_state.PlayerAlliance == Alliance.Entente ? entDeficit : cpDeficit);
        var arrivals = new List<(string, string, Army)>();
        foreach (var (cityId, unitId) in recruits)
            if (SpawnRecruitedUnit(cityId, unitId) is { } joined) arrivals.Add((cityId, unitId, joined));
        watch.NoteHome(arrivals);

        foreach (var a in Armies)
        {
            var nearest = EuropeMapData.NearestCity(a.WorldPos.X, a.WorldPos.Z);
            bool inHostile = Provinces.GetCity(nearest.Id).OwnerAlliance != a.Owner;
            bool deficit = a.Owner == Alliance.Entente ? entDeficit : cpDeficit;
            a.RestForNewTurn(inHostile, deficit);
        }
        watch.NoteRest();

        Ai.RunAiTurn(
            _state,
            Armies,
            cid => Provinces.GetCity(cid).OwnerAlliance ?? Alliance.Entente,
            (cid, _) => Provinces.GetCity(cid).OwnerAlliance != _state.AiAlliance,
            (army, pt) =>
            {
                var nearest = EuropeMapData.NearestCity(pt.X, pt.Z);
                string? snapped = pt.DistanceTo(new SectorPoint(nearest.X, nearest.Z)) <= CitySnapRadius
                    ? nearest.Id : null;
                return CompleteFreeRoamMove(army, pt, snapped, army.WorldPos);
            },
            (army, uid) => TryRecruit(army.Id, uid),
            army => TryReinforceArmy(army.Id),
            Provinces);
        watch.NoteEnemy();

        CheckCampaignVictory();
        if (!IsCampaignOver) RespawnIfEliminated();
    }

    private Army? SpawnRecruitedUnit(string cityId, string unitId)
    {
        var cs = Provinces.GetCity(cityId);
        if (cs.OwnerAlliance is null) return null;
        var alliance = cs.OwnerAlliance.Value;
        var cp = new SectorPoint(cs.Def.X, cs.Def.Z);

        var host = Armies.FirstOrDefault(a => a.Owner == alliance && a.Regiments.Count < 8 && a.WorldPos.DistanceTo(cp) < 5f);
        if (host is not null)
        {
            host.Regiments.Add(new Regiment(unitId));
            return host;
        }

        var nation = FactionInfo.UnitNationOf(cs.OwnerFaction);
        var army = new Army($"army_{_nextArmyNum++}", $"{cs.Def.Name} Corps", alliance, nation, cityId)
        {
            Faction = cs.OwnerFaction,
        };
        army.Regiments.Add(new Regiment(unitId));
        Armies.Add(army);
        return army;
    }

    private void RespawnIfEliminated()
    {
        foreach (Alliance a in Enum.GetValues<Alliance>())
        {
            if (Armies.Any(x => x.Owner == a)) continue;
            var home = Provinces.Cities.FirstOrDefault(c => c.OwnerAlliance == a);
            if (home is null) continue;
            var nation = FactionInfo.UnitNationOf(home.OwnerFaction);
            var army = new Army($"army_{_nextArmyNum++}", $"{NationInfo.DisplayName(a)} Reserve", a, nation, home.Def.Id)
            {
                Faction = home.OwnerFaction,
            };
            army.Regiments.Add(new Regiment(UnitRoster.ForNation(nation).First().Id));
            Armies.Add(army);
        }
    }
}
