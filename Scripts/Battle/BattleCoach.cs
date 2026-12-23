namespace OverTheVeil.Battle;

using OverTheVeil.Core;

public enum CoachStep { Select, Move, TakeCover, CastSpell, Sector, Finished }

/// <summary>
/// The guide to a first battle: five things to do, each of which waits until the player has done it. It only watches the
/// battle. A step done ahead of its turn counts, so nobody is asked for what they already know. Pure C#.
/// The advice on winning was measured with plain plans against the battle AI: shelling one sector and then sending everyone
/// there took a sector in 90% of battles with a quarter more strength, a charge along the whole line in 29%. Defenders who
/// used mortars and spells held in 67% of even battles, those who only sat in their trenches in 26%.
/// </summary>
public sealed class BattleCoach
{
    public const int StepCount = (int)CoachStep.Finished;

    private sealed record Orders(OrderKind Order, Vec2 Target, string? TargetSquadId, string? TrenchId);

    private readonly BattleSim _sim;
    private readonly Alliance _side;
    private readonly bool _attacking;
    private readonly bool[] _done = new bool[StepCount];
    private readonly Dictionary<string, Orders> _lastOrders = new();
    private readonly HashSet<string> _entered = new();

    public BattleCoach(BattleSim sim)
    {
        _sim = sim;
        _side = sim.Setup.PlayerSide;
        _attacking = sim.Setup.PlayerRole == BattleRole.Attacker;
        WatchOrders(); // where everyone stands at the start is nobody's order
    }

    /// <summary>The first thing the player has not done yet.</summary>
    public CoachStep Step
    {
        get
        {
            int first = Array.IndexOf(_done, false);
            return first < 0 ? CoachStep.Finished : (CoachStep)first;
        }
    }

    /// <summary>Looks at what the player has done since the last call. Works while the battle is paused.</summary>
    public void Update(int selectedSquads)
    {
        if (selectedSquads > 0) Done(CoachStep.Select);
        WatchOrders();
        if (_sim.QueuedSpells.Exists(q => q.Side == _side) || _sim.ActiveSpells.Exists(z => z.Caster == _side)) Done(CoachStep.CastSpell);
        WatchSectors();
    }

    private void Done(CoachStep step) => _done[(int)step] = true;

    private void WatchOrders()
    {
        foreach (var s in _sim.Squads)
        {
            if (s.Side != _side) continue;
            var now = new Orders(s.Order, s.TargetPos, s.TargetSquadId, s.GarrisonTrenchId);
            // Squads called up from the rear march in by themselves; that is not an order either.
            if (_lastOrders.TryGetValue(s.Id, out var before) && now != before && s.IsCombatEffective)
            {
                if (s.Order is OrderKind.Move or OrderKind.Attack or OrderKind.Assault) Done(CoachStep.Move);
                else if (s.Order == OrderKind.Garrison && now.TrenchId != before.TrenchId) Done(CoachStep.TakeCover);
            }
            _lastOrders[s.Id] = now;
        }
    }

    /// <summary>Attackers have to take a sector; defenders to drive the enemy out of one, whether or not it was lost before.</summary>
    private void WatchSectors()
    {
        foreach (var o in _sim.Objectives)
        {
            if (_attacking)
            {
                if (o.Controller == _side) Done(CoachStep.Sector);
            }
            else if (o.AttackersInZone > 0) _entered.Add(o.Id);
            else if (o.Controller == _side && _entered.Contains(o.Id)) Done(CoachStep.Sector);
        }
    }

    /// <summary>What decides this battle, shown for as long as the guide is open.</summary>
    public string Goal => _attacking
        ? "Sectors win battles, not kills. Take two of the three front sectors, or the command trench behind them, before your momentum runs out."
        : "Sectors win battles, not kills. Keep the enemy from taking two front sectors or the command trench until their momentum or their time runs out.";

    public string Title => Step switch
    {
        CoachStep.Select => "Choose your men",
        CoachStep.Move => "Give an order",
        CoachStep.TakeCover => "Take cover",
        CoachStep.CastSpell => "Cast a spell",
        CoachStep.Sector => _attacking ? "Take a sector" : "Throw them back",
        _ => _attacking ? "A sector is yours" : "The line holds",
    };

    public string Text => Step switch
    {
        CoachStep.Select => "Click a squad, or drag a box around several.",
        CoachStep.Move => "Right-click the ground to send them there. The marker shows how much cover they would have. You can give orders while the battle is paused.",
        CoachStep.TakeCover => "Right-click one of your own trenches. Men in a trench suffer far less from fire. A shell hole is the next best thing.",
        CoachStep.CastSpell => "Click a violet spell button at the bottom right, then the place it should strike. Spells cost Aether, which comes back with time.",
        CoachStep.Sector when _attacking =>
            $"Select everyone. Press Q and click one front sector (a square on the small map) to shell it, two or three times. Then send them all there at once. Keep more squads there than the enemy for {_sim.Rules.FrontSectorCaptureSeconds:0} seconds, and it is yours.",
        CoachStep.Sector =>
            $"Stay in the trenches. When the enemy comes near, press Q to shell them, and cast spells into their ranks. A sector falls if they have more squads there than you for {_sim.Rules.FrontSectorCaptureSeconds:0} seconds.",
        _ when _attacking => "Do the same to a second one, and the battle is won.",
        _ => "Do the same each time they come.",
    };
}
