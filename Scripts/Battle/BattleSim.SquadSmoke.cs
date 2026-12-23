using OverTheVeil.Core;

namespace OverTheVeil.Battle;

/// <summary>What a squad was doing before it left to throw smoke, so it can go back to it.</summary>
public sealed record OrderToResume(OrderKind Order, UnitStance Stance, Vec2 TargetPos, string? TargetSquadId, string? TrenchId, Vec2? HoldFacing, bool IsAttackMove);

/// <summary>A smoke canister in the air.</summary>
public sealed class SmokeCanister
{
    public required Vec2 Target { get; init; }
    public required Alliance Side { get; init; }
    public float Remaining { get; set; }
}

/// <summary>
/// Smoke grenades of the attacking infantry. The cloud joins those of the guns and mortars in
/// <see cref="ArtillerySystem.SmokeClouds"/>, so the same rules blind the defenders.
/// </summary>
public sealed partial class BattleSim
{
    /// <summary>From, to, and seconds in the air.</summary>
    public event Action<Vec2, Vec2, float>? SquadSmokeThrown;
    /// <summary>Centre, radius and seconds the cloud lasts.</summary>
    public event Action<Vec2, float, float>? SquadSmokeLanded;
    private readonly List<SmokeCanister> _canisters = new();

    /// <summary>Ordinary infantry on foot. Guns, vehicles and the supernatural carry no grenades.</summary>
    public static bool CarriesSmoke(UnitDefinition def) => !def.IsSupernatural && def.CanGarrison;

    /// <summary>Has a canister ready and nobody stopping it.</summary>
    public static bool IsReadyToThrowSmoke(SquadState s) =>
        s.IsCombatEffective && s.SmokeCharges > 0 && s.SmokeCooldown <= 0f && s.PendingSmoke is null && s.BuriedTimer <= 0f;

    /// <summary>Close enough to throw, or to walk up first. A squad digging does not leave its work.</summary>
    public bool CanReachWithSmoke(SquadState s, Vec2 target) =>
        s.Position.DistanceTo(target) <= Rules.SquadSmokeRange + (s.IsDiggingHastyTrench ? 0f : Rules.SquadSmokeWalk);

    /// <summary>The nearest of these squads that could throw smoke there now, or null.</summary>
    public SquadState? SmokeThrowerFor(IEnumerable<string> squadIds, Vec2 target) => squadIds.Select(GetSquad).OfType<SquadState>()
        .Where(s => IsReadyToThrowSmoke(s) && CanReachWithSmoke(s, target)).MinBy(s => s.Position.DistanceTo(target));

    /// <summary>Throws at once when in range, on the first tick after a pause, or after walking the last few metres.</summary>
    public bool OrderThrowSmoke(string squadId, Vec2 targetPos)
    {
        var target = ClampToField(targetPos);
        if (IsFinished || GetSquad(squadId) is not { } s || !IsReadyToThrowSmoke(s) || !CanReachWithSmoke(s, target)) return false;
        s.PendingSmoke = target;
        if (!IsPaused && InSmokeRange(s, target)) ThrowSmoke(s, target);
        return true;
    }

    private bool InSmokeRange(SquadState s, Vec2 target) => s.Position.DistanceTo(target) <= Rules.SquadSmokeRange;

    private void ThrowSmoke(SquadState s, Vec2 target)
    {
        s.PendingSmoke = null;
        s.SmokeCharges--;
        s.SmokeCooldown = Rules.SquadSmokeCooldown;
        _canisters.Add(new SmokeCanister { Target = target, Side = s.Side, Remaining = Rules.SquadSmokeFlightSeconds });
        SquadSmokeThrown?.Invoke(s.Position, target, Rules.SquadSmokeFlightSeconds);
    }

    private void StepSquadSmoke(float dt)
    {
        for (int i = _canisters.Count - 1; i >= 0; i--)
        {
            var c = _canisters[i];
            c.Remaining -= dt;
            if (c.Remaining > 0f) continue;
            _canisters.RemoveAt(i);
            Artillery.AddSquadSmoke(c.Target, Rules.SquadSmokeRadius, Rules.SquadSmokeDuration, c.Side);
            SquadSmokeLanded?.Invoke(c.Target, Rules.SquadSmokeRadius, Rules.SquadSmokeDuration);
        }

        foreach (var s in Squads)
        {
            if (s.SmokeCooldown > 0f) s.SmokeCooldown = Math.Max(0f, s.SmokeCooldown - dt);
            if (s.PendingSmoke is not { } target) continue;
            if (!s.IsCombatEffective)
            {
                s.PendingSmoke = null;
                s.ResumeAfterSmoke = null;
            }
            else if (InSmokeRange(s, target))
            {
                ThrowSmoke(s, target);
                Resume(s);
            }
            else if (s.ResumeAfterSmoke is null) WalkIntoSmokeRange(s, target);
            else if (s.Order == OrderKind.Hold) // could not get close enough
            {
                s.PendingSmoke = null;
                Resume(s);
            }
        }
    }

    private void WalkIntoSmokeRange(SquadState s, Vec2 target)
    {
        var before = new OrderToResume(s.Order, s.Stance, s.TargetPos, s.TargetSquadId, s.GarrisonTrenchId, s.HoldFacing, s.IsAttackMove);
        IssueMove(s.Id, target + (s.Position - target).Normalized() * (Rules.SquadSmokeRange - 1f), keepSlotReservation: true);
        s.ResumeAfterSmoke = before;
    }

    private void Resume(SquadState s)
    {
        if (s.ResumeAfterSmoke is not { } was) return;
        s.ResumeAfterSmoke = null;
        switch (was.Order)
        {
            case OrderKind.Move:
                IssueMove(s.Id, was.TargetPos, was.HoldFacing, keepSlotReservation: true, attackMove: was.IsAttackMove);
                break;
            case OrderKind.Assault:
                IssueAssault(s.Id, was.TargetPos, keepSlotReservation: true);
                break;
            case OrderKind.Attack when was.TargetSquadId is not null && GetSquad(was.TargetSquadId) is { IsAlive: true }:
                IssueAttack(s.Id, was.TargetSquadId);
                break;
            case OrderKind.Garrison when was.TrenchId is not null
                && Trenches.Any(t => t.Id == was.TrenchId && !t.IsDestroyed && t.OccupantSquadId is null):
                IssueGarrison(s.Id, was.TrenchId);
                break;
            default:
                s.Order = OrderKind.Hold;
                s.TargetPos = s.Position;
                s.Waypoints.Clear();
                s.WaypointIndex = 0;
                break;
        }
        s.Stance = was.Stance;
    }

    /// <summary>A new order replaces an attack-move and calls off a walk to throw smoke.</summary>
    private static void DropOldOrder(SquadState s)
    {
        s.IsAttackMove = false;
        if (s.ResumeAfterSmoke is null) return;
        s.ResumeAfterSmoke = null;
        s.PendingSmoke = null;
    }
}
