namespace OverTheVeil.Campaign;

using OverTheVeil.Core;

public enum MoveOutcome { Invalid, Moved, BattlePending }

public sealed record PendingClash(string SectorId, string AttackerArmyId, string DefenderArmyId);

/// <summary>Pure C# turn-based campaign simulation.</summary>
public sealed class CampaignSim
{
    public const int SectorsToWin = 8;
    public const int MaxTurns = 30;

    private readonly GameState _state;
    private readonly Random _rng = new(1916);
    private int _nextArmyNum = 5;

    public SectorGraph Sectors { get; } = new();
    public List<Army> Armies { get; } = new();
    public PendingClash? PendingClash { get; private set; }
    public bool IsCampaignOver { get; private set; }
    public Alliance? Winner { get; private set; }
    public int BattlesFought { get; private set; }
    public int BattlesWonByPlayer { get; private set; }
    public int NextArmyNum => _nextArmyNum;
    public string LastLog { get; private set; } = "Select an army and click an adjacent sector to march.";

    public CampaignSim(GameState state, bool seedDefaultArmies = true)
    {
        _state = state;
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
        PendingClash = clash;
    }

    private void SeedStartingArmies()
    {
        var fr = new Army("ent_1", "1st French Army", Alliance.Entente, Nation.France, "champagne");
        fr.Regiments.AddRange(new[]
        {
            new Regiment("fr_poilu"),
            new Regiment("fr_chasseurs"),
            new Regiment("fr_canon75"),
            new Regiment("fr_templars"),
        });

        var gb = new Army("ent_2", "BEF Expeditionary", Alliance.Entente, Nation.Britain, "picardy");
        gb.Regiments.AddRange(new[]
        {
            new Regiment("gb_tommy"),
            new Regiment("gb_vickers"),
            new Regiment("gb_markiv"),
            new Regiment("gb_mistwalkers"),
        });

        var de = new Army("cp_1", "4th German Army", Alliance.CentralPowers, Nation.Germany, "ardennes");
        de.Regiments.AddRange(new[]
        {
            new Regiment("de_infanterie"),
            new Regiment("de_sturm"),
            new Regiment("de_minenwerfer"),
            new Regiment("de_ironhex"),
        });

        var ah = new Army("cp_2", "k.u.k. Veil Corps", Alliance.CentralPowers, Nation.AustriaHungary, "verdun");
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

    public MoveOutcome TryMoveArmy(string armyId, string targetSectorId)
    {
        if (IsCampaignOver || PendingClash is not null) return MoveOutcome.Invalid;
        var army = ArmyById(armyId);
        if (army is null || army.MovementPoints <= 0) return MoveOutcome.Invalid;
        if (!Sectors.AreConnected(army.SectorId, targetSectorId)) return MoveOutcome.Invalid;

        var occupant = ArmyAtSector(targetSectorId);
        if (occupant is not null && occupant.Owner == army.Owner)
            return TryMergeArmies(army.Id, occupant.Id) ? MoveOutcome.Moved : MoveOutcome.Invalid;

        army.MovementPoints--;
        if (occupant is not null && occupant.Owner != army.Owner)
        {
            PendingClash = new PendingClash(targetSectorId, army.Id, occupant.Id);
            LastLog = $"{army.Name} engages {occupant.Name} at {Sectors.Get(targetSectorId).Name}!";
            return MoveOutcome.BattlePending;
        }

        army.SectorId = targetSectorId;
        Sectors.Get(targetSectorId).Owner = army.Owner;
        LastLog = $"{army.Name} secured {Sectors.Get(targetSectorId).Name}.";
        CheckCampaignVictory();
        return MoveOutcome.Moved;
    }

    public bool TryReinforceRegiment(string armyId, int regimentIndex)
    {
        var army = ArmyById(armyId);
        if (army is null || regimentIndex < 0 || regimentIndex >= army.Regiments.Count) return false;
        if (Sectors.Get(army.SectorId).Owner != army.Owner) return false;

        var reg = army.Regiments[regimentIndex];
        var def = reg.Definition;
        if (reg.CurrentModels >= def.ModelCount) return false;

        float missingFrac = (float)(def.ModelCount - reg.CurrentModels) / def.ModelCount;
        int reqCost = Math.Max(10, (int)MathF.Ceiling(missingFrac * def.ReqCost * 0.75f));
        int aeCost = (int)MathF.Ceiling(missingFrac * def.AetherCost * 0.75f);
        if (!_state.TrySpend(army.Owner, reqCost, aeCost)) return false;

        reg.CurrentModels = def.ModelCount;
        LastLog = $"Reinforced {def.Name} in {army.Name}.";
        return true;
    }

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
        if (src is null || dst is null || src.Owner != dst.Owner || src.MovementPoints <= 0) return false;
        if (src.SectorId != dst.SectorId && !Sectors.AreConnected(src.SectorId, dst.SectorId)) return false;

        bool changed = false;
        // First top up matching partial regiments in destination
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

        // Move remaining regiments while destination has room (< 8)
        for (int i = 0; i < src.Regiments.Count && dst.Regiments.Count < 8;)
        {
            dst.Regiments.Add(src.Regiments[i]);
            src.Regiments.RemoveAt(i);
            changed = true;
        }

        if (!changed) return false;
        src.MovementPoints--;
        if (src.Regiments.Count == 0) Armies.Remove(src);
        LastLog = $"Merged forces from {src.Name} into {dst.Name}.";
        return true;
    }

    public bool TryRecruit(string armyId, string unitId)
    {
        var army = ArmyById(armyId);
        if (army is null || army.Regiments.Count >= 8) return false;
        var def = UnitRoster.Get(unitId);
        if (def.Alliance != army.Owner) return false;
        if (!_state.TrySpend(army.Owner, def.ReqCost, def.AetherCost)) return false;

        army.Regiments.Add(new Regiment(unitId));
        LastLog = $"Recruited {def.Name} into {army.Name}.";
        return true;
    }

    public BattleSetup CreateBattleSetup()
    {
        var clash = PendingClash ?? throw new InvalidOperationException("No pending clash.");
        var atk = ArmyById(clash.AttackerArmyId)!;
        var def = ArmyById(clash.DefenderArmyId)!;
        var sec = Sectors.Get(clash.SectorId);

        return new BattleSetup(
            sec.Id,
            sec.Name,
            atk.Owner,
            def.Owner,
            atk.Regiments.Select(r => new BattleRegimentSpec(r.UnitId, r.CurrentModels)).ToList(),
            def.Regiments.Select(r => new BattleRegimentSpec(r.UnitId, r.CurrentModels)).ToList(),
            outcome => ApplyBattleOutcome(outcome));
    }

    public AutoResolveResult ResolvePendingAuto()
    {
        var clash = PendingClash ?? throw new InvalidOperationException("No pending clash.");
        var atk = ArmyById(clash.AttackerArmyId)!;
        var def = ArmyById(clash.DefenderArmyId)!;
        var res = AutoResolve.Resolve(atk, def, _rng);
        FinalizeClash(atk, def, clash.SectorId, res.AttackerWon);
        LastLog = $"{Sectors.Get(clash.SectorId).Name}: {(res.AttackerWon ? atk.Name : def.Name)} victorious (losses: {res.AttackerLosses} / {res.DefenderLosses}).";
        return res;
    }

    public void ApplyBattleOutcome(BattleOutcome outcome)
    {
        if (PendingClash is null) return;
        var clash = PendingClash;
        var atk = ArmyById(clash.AttackerArmyId)!;
        var def = ArmyById(clash.DefenderArmyId)!;

        SyncModels(atk, outcome.AttackerSurvivingModels);
        SyncModels(def, outcome.DefenderSurvivingModels);
        FinalizeClash(atk, def, clash.SectorId, outcome.AttackerWon);
        LastLog = $"{Sectors.Get(clash.SectorId).Name}: Tactical battle {(outcome.AttackerWon ? "won by attacker" : "held by defender")}.";
    }

    private static void SyncModels(Army army, IReadOnlyList<int> surviving)
    {
        for (int i = 0; i < army.Regiments.Count && i < surviving.Count; i++)
            army.Regiments[i].CurrentModels = Math.Max(0, surviving[i]);
        army.Regiments.RemoveAll(r => r.IsDestroyed);
    }

    private void FinalizeClash(Army atk, Army def, string sectorId, bool attackerWon)
    {
        BattlesFought++;
        var winnerAlliance = attackerWon ? atk.Owner : def.Owner;
        if (winnerAlliance == _state.PlayerAlliance) BattlesWonByPlayer++;

        if (attackerWon)
        {
            if (def.IsDefeated) Armies.Remove(def);
            else RetreatArmy(def, atk.SectorId);
            if (!atk.IsDefeated)
            {
                atk.SectorId = sectorId;
                Sectors.Get(sectorId).Owner = atk.Owner;
            }
        }
        else if (atk.IsDefeated)
        {
            Armies.Remove(atk);
        }
        PendingClash = null;
        CheckCampaignVictory();
    }

    public void CheckCampaignVictory()
    {
        if (IsCampaignOver) return;
        int entSec = Sectors.All.Count(s => s.Owner == Alliance.Entente);
        int cpSec = Sectors.All.Count(s => s.Owner == Alliance.CentralPowers);
        int entArmies = Armies.Count(a => a.Owner == Alliance.Entente);
        int cpArmies = Armies.Count(a => a.Owner == Alliance.CentralPowers);

        if (entSec >= SectorsToWin || (cpSec == 0 && cpArmies == 0))
        {
            IsCampaignOver = true;
            Winner = Alliance.Entente;
        }
        else if (cpSec >= SectorsToWin || (entSec == 0 && entArmies == 0))
        {
            IsCampaignOver = true;
            Winner = Alliance.CentralPowers;
        }
        else if (_state.Turn >= MaxTurns)
        {
            IsCampaignOver = true;
            Winner = entSec >= cpSec ? Alliance.Entente : Alliance.CentralPowers;
        }
    }

    private void RetreatArmy(Army army, string avoidSectorId)
    {
        var sec = Sectors.Get(army.SectorId);
        var retreat = sec.Neighbors.FirstOrDefault(n => n != avoidSectorId && ArmyAtSector(n) is null && Sectors.Get(n).Owner == army.Owner)
                   ?? sec.Neighbors.FirstOrDefault(n => ArmyAtSector(n) is null);
        if (retreat is not null) army.SectorId = retreat;
        else Armies.Remove(army);
    }

    public void EndTurn()
    {
        if (IsCampaignOver || PendingClash is not null) return;
        _state.AdvanceTurn();

        foreach (var s in Sectors.All)
            _state.AddResources(s.Owner, s.ReqIncome / 2, s.AetherIncome / 2);

        foreach (var a in Armies)
            a.MovementPoints = Army.DefaultMovement;

        RunAiTurn();
        CheckCampaignVictory();
        if (!IsCampaignOver) RespawnIfEliminated();
    }

    private void RunAiTurn()
    {
        var ai = _state.AiAlliance;
        bool playerHasArmor = Armies
            .Where(a => a.Owner != ai)
            .SelectMany(a => a.Regiments)
            .Any(r => r.Definition.Has(UnitTrait.Armored));

        foreach (var army in Armies.Where(a => a.Owner == ai).ToList())
        {
            if (PendingClash is not null || !Armies.Contains(army)) break;
            var current = Sectors.Get(army.SectorId);

            // 1. Tactical retreat & reinforce when badly depleted or outnumbered
            int maxModels = army.Regiments.Sum(r => r.Definition.ModelCount);
            float modelRatio = maxModels > 0 ? (float)army.TotalModels / maxModels : 1f;
            float maxAdjEnemy = current.Neighbors
                .Select(ArmyAtSector)
                .Where(a => a is not null && a.Owner != ai)
                .Select(a => a!.TotalStrength)
                .DefaultIfEmpty(0f)
                .Max();

            if (modelRatio < 0.55f || maxAdjEnemy > army.TotalStrength * 1.35f)
            {
                TryReinforceArmy(army.Id);
                if (maxAdjEnemy > army.TotalStrength * 1.35f)
                {
                    var safeNeighbor = current.Neighbors
                        .Select(Sectors.Get)
                        .Where(s => s.Owner == ai && ArmyAtSector(s.Id) is null)
                        .OrderBy(s => s.Neighbors.Count(n => ArmyAtSector(n)?.Owner != ai))
                        .FirstOrDefault();
                    if (safeNeighbor is not null)
                    {
                        TryMoveArmy(army.Id, safeNeighbor.Id);
                        continue;
                    }
                }
            }

            // 2. Merge small depleted stacks with an adjacent friendly army
            if (army.Regiments.Count <= 3)
            {
                var allyNeighbor = current.Neighbors
                    .Select(ArmyAtSector)
                    .FirstOrDefault(a => a is not null && a.Owner == ai && a.Id != army.Id && a.Regiments.Count + army.Regiments.Count <= 8);
                if (allyNeighbor is not null && TryMergeArmies(army.Id, allyNeighbor.Id))
                    continue;
            }

            // 3. Counter-recruit anti-armor/artillery if player fields armored units
            if (army.Regiments.Count < 6)
            {
                var pool = UnitRoster.ForAlliance(ai)
                    .Where(u => u.ReqCost <= _state.Requisition(ai) && u.AetherCost <= _state.Aether(ai))
                    .ToList();
                if (pool.Count > 0)
                {
                    var pick = playerHasArmor
                        ? pool.OrderByDescending(u => (u.Has(UnitTrait.ArmorPiercing) || u.Has(UnitTrait.Artillery)) ? 1 : 0).ThenByDescending(u => u.ReqCost).First()
                        : pool[_rng.Next(pool.Count)];
                    TryRecruit(army.Id, pick.Id);
                }
            }

            // 4. Flank into undefended enemy sectors, or attack weaker defenders
            var bestTarget = current.Neighbors
                .Select(Sectors.Get)
                .Where(s => s.Owner != ai)
                .Select(s => (Sector: s, Defender: ArmyAtSector(s.Id)))
                .Where(x => x.Defender is null || army.TotalStrength >= x.Defender.TotalStrength * 0.85f)
                .OrderByDescending(x => (x.Defender is null ? 50f : -x.Defender.TotalStrength) + x.Sector.ReqIncome * 0.2f)
                .FirstOrDefault();

            if (bestTarget.Sector is not null)
                TryMoveArmy(army.Id, bestTarget.Sector.Id);
        }
    }

    private void RespawnIfEliminated()
    {
        foreach (Alliance a in Enum.GetValues<Alliance>())
        {
            if (Armies.Any(x => x.Owner == a)) continue;
            var home = Sectors.All.FirstOrDefault(s => s.Owner == a && ArmyAtSector(s.Id) is null);
            if (home is null) continue;
            var nation = NationInfo.NationsOf(a)[0];
            var army = new Army($"army_{_nextArmyNum++}", $"{NationInfo.DisplayName(a)} Reserve", a, nation, home.Id);
            army.Regiments.Add(new Regiment(UnitRoster.ForNation(nation).First().Id));
            Armies.Add(army);
        }
    }
}
