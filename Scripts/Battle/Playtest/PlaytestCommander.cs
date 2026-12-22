namespace OverTheVeil.Battle.Playtest;

using OverTheVeil.Core;

/// <summary>Battle plans an AI commander can follow in a playtest.</summary>
public enum PlaytestStrategy
{
    /// <summary>The shipping battle AI: garrison forward trenches, flankers sweep, tactical retreat.</summary>
    Doctrine,
    /// <summary>Everyone garrisons the nearest free trench and fires from cover; only artillery picks targets.</summary>
    HoldTheLine,
    /// <summary>Every regiment charges its best target and never falls back.</summary>
    AllOutAssault,
    /// <summary>Infantry pins the centre from trenches while fast units swing round both flanks.</summary>
    FlankAndFix,
    /// <summary>Hold in trenches under artillery until the enemy is worn down, then go over the top.</summary>
    BombardThenAdvance,
}

/// <summary>Drives one side of a <see cref="BattleSim"/> with a <see cref="PlaytestStrategy"/>. Pure C#.</summary>
public sealed class PlaytestCommander
{
    public Alliance Side { get; }
    public PlaytestStrategy Strategy { get; }
    public bool UseSpells { get; }

    private const float DecisionInterval = 0.5f;
    private float _untilDecision;
    private float _enemyStartHp = -1f;
    private bool _overTheTop;

    public PlaytestCommander(Alliance side, PlaytestStrategy strategy, bool useSpells = true)
    {
        Side = side;
        Strategy = strategy;
        UseSpells = useSpells;
    }

    public void Update(BattleSim sim, float dt)
    {
        _untilDecision -= dt;
        if (_untilDecision > 0f) return;
        _untilDecision = DecisionInterval;

        if (_enemyStartHp < 0f) _enemyStartHp = Math.Max(1f, EnemyHp(sim));

        switch (Strategy)
        {
            case PlaytestStrategy.Doctrine:
                BattleAi.Update(sim, Side, UseSpells);
                return; // Doctrine casts its own spells
            case PlaytestStrategy.HoldTheLine:
                foreach (var s in Mine(sim)) HoldOrFire(sim, s);
                break;
            case PlaytestStrategy.AllOutAssault:
                foreach (var s in Mine(sim)) Charge(sim, s);
                break;
            case PlaytestStrategy.FlankAndFix:
                foreach (var s in Mine(sim))
                {
                    if (s.Def.Has(UnitTrait.Artillery)) Charge(sim, s);
                    else if (IsFast(s)) Flank(sim, s);
                    else HoldOrFire(sim, s);
                }
                break;
            case PlaytestStrategy.BombardThenAdvance:
                _overTheTop |= EnemyHp(sim) / _enemyStartHp < 0.6f || sim.ElapsedTime > 150f;
                foreach (var s in Mine(sim))
                {
                    if (s.Def.Has(UnitTrait.Artillery) || _overTheTop) Charge(sim, s);
                    else HoldOrFire(sim, s);
                }
                break;
        }
        if (UseSpells) BattleAi.CastBestSpell(sim, Side);
    }

    private IEnumerable<SquadState> Mine(BattleSim sim) => sim.Squads.Where(s => s.Side == Side && s.IsCombatEffective);

    private float EnemyHp(BattleSim sim) => sim.Squads.Where(s => s.Side != Side && s.IsAlive).Sum(s => s.TotalHp);

    private static bool IsFast(SquadState s) =>
        s.Def.Has(UnitTrait.Cavalry) || s.Def.Speed >= 4.8f || s.Def.Has(UnitTrait.TrenchRaiders) || s.Def.Has(UnitTrait.ShroudStep);

    private static void Charge(BattleSim sim, SquadState s)
    {
        var best = BattleAi.SelectBestTarget(sim, s);
        if (best is null) return;
        if (s.Order != OrderKind.Attack || s.TargetSquadId != best.Id) sim.IssueAttack(s.Id, best.Id);
    }

    /// <summary>Take the nearest free friendly trench (front line first) and let auto-fire do the work.</summary>
    private void HoldOrFire(BattleSim sim, SquadState s)
    {
        if (s.Def.Has(UnitTrait.Artillery)) { Charge(sim, s); return; }
        if (s.IsInTrench || s.Order == OrderKind.Garrison) return;
        var trench = sim.Trenches
            .Where(t => t.Side == Side && !t.IsDestroyed && t.OccupantSquadId is null && t.Suits(s.Def))
            .OrderBy(t => s.Position.DistanceTo(t.Center) + MathF.Abs(t.Center.Z) * 0.3f)
            .FirstOrDefault();
        if (trench is not null) sim.IssueGarrison(s.Id, trench.Id);
        else if (!s.Def.HasRanged) Charge(sim, s); // melee units with no cover still need to fight
    }

    private static void Flank(BattleSim sim, SquadState s)
    {
        var best = BattleAi.SelectBestTarget(sim, s);
        if (best is null) return;
        if (!s.FlankAssigned)
        {
            s.FlankAssigned = true;
            float flankX = (s.SpecIndex & 1) == 0 ? -38f : 38f; // alternate flanks so both wings are threatened
            sim.IssueMove(s.Id, new Vec2(flankX, best.Position.Z * 0.5f));
        }
        else if (s.Order == OrderKind.Hold || (s.Order == OrderKind.Attack && s.TargetSquadId != best.Id))
        {
            sim.IssueAttack(s.Id, best.Id);
        }
    }
}
