namespace OverTheVeil.Campaign;

using OverTheVeil.Core;

public enum MoveOutcome { Invalid, Moved, BattlePending }

public sealed record PendingClash(string SectorId, string AttackerArmyId, string DefenderArmyId);

/// <summary>Pure C# turn-based campaign simulation.</summary>
public sealed class CampaignSim
{
    private readonly GameState _state;
    private readonly Random _rng = new(1916);
    private int _nextArmyNum = 5;

    public SectorGraph Sectors { get; } = new();
    public List<Army> Armies { get; } = new();
    public PendingClash? PendingClash { get; private set; }
    public string LastLog { get; private set; } = "Select an army and click an adjacent sector to march.";

    public CampaignSim(GameState state)
    {
        _state = state;
        SeedStartingArmies();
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
        if (PendingClash is not null) return MoveOutcome.Invalid;
        var army = ArmyById(armyId);
        if (army is null || army.MovementPoints <= 0) return MoveOutcome.Invalid;
        if (!Sectors.AreConnected(army.SectorId, targetSectorId)) return MoveOutcome.Invalid;

        var occupant = ArmyAtSector(targetSectorId);
        if (occupant is not null && occupant.Owner == army.Owner)
        {
            LastLog = $"{targetSectorId} already holds a friendly army.";
            return MoveOutcome.Invalid;
        }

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
        return MoveOutcome.Moved;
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
        if (PendingClash is not null) return;
        _state.AdvanceTurn();

        foreach (var s in Sectors.All)
            _state.AddResources(s.Owner, s.ReqIncome / 2, s.AetherIncome / 2);

        foreach (var a in Armies)
            a.MovementPoints = Army.DefaultMovement;

        RunAiTurn();
        RespawnIfEliminated();
    }

    private void RunAiTurn()
    {
        var ai = _state.AiAlliance;
        foreach (var army in Armies.Where(a => a.Owner == ai).ToList())
        {
            if (PendingClash is not null) break;
            if (army.Regiments.Count < 5)
            {
                var pool = UnitRoster.ForAlliance(ai).Where(u => u.ReqCost <= _state.Requisition(ai) && u.AetherCost <= _state.Aether(ai)).ToList();
                if (pool.Count > 0) TryRecruit(army.Id, pool[_rng.Next(pool.Count)].Id);
            }

            var current = Sectors.Get(army.SectorId);
            var target = current.Neighbors
                .Select(id => Sectors.Get(id))
                .Where(s => s.Owner != ai || ArmyAtSector(s.Id) is null)
                .OrderBy(s => s.Owner == ai ? 1 : 0)
                .ThenBy(s => ArmyAtSector(s.Id)?.TotalStrength ?? 0f)
                .FirstOrDefault();

            if (target is not null && target.Owner != ai)
                TryMoveArmy(army.Id, target.Id);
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
