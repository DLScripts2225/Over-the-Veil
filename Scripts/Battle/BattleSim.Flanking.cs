using OverTheVeil.Core;

namespace OverTheVeil.Battle;

/// <summary>Where fire comes from, as seen by the squad it hits.</summary>
public enum FireAngle { Front, Flank, Rear }

/// <summary>
/// Flanking. Fire from the side or rear passes any cover but a pillbox's, hurts more and shakes the men. A squad turns to
/// whoever it fights, so it takes two to flank: men in a trench who are under fire from their front cannot turn to a second
/// enemy. Fire along a trench loses only part of the cover when the men do face it. Both sides follow the same rules.
/// </summary>
public sealed partial class BattleSim
{
    private const float FlankDot = 0.25f, RearDot = -0.35f, EnfiladeDot = 0.35f;
    private const float FrontFireMemory = 1f, FlankedShown = 1.5f;

    public static bool IsInPillbox(SquadState s) => s.CurrentCover is CoverState.Pillbox or CoverState.BreachedPillbox;

    /// <summary>A pillbox has walls and slits on every side, so it has no flank.</summary>
    public static FireAngle AngleOf(SquadState target, Vec2 from)
    {
        if (IsInPillbox(target)) return FireAngle.Front;
        float front = Along(target.Facing, target.Position, from);
        return front < RearDot ? FireAngle.Rear : front < FlankDot ? FireAngle.Flank : FireAngle.Front;
    }

    /// <summary>The spot looks along the trench the squad is in, whichever way its men face.</summary>
    public static bool IsAlongTrench(SquadState target, Vec2 from) =>
        target.IsInTrench && !IsInPillbox(target) && MathF.Abs(Along(new Vec2(0f, 1f), target.Position, from)) < EnfiladeDot;

    private static float Along(Vec2 direction, Vec2 target, Vec2 from)
    {
        var to = (from - target).Normalized();
        return direction.X * to.X + direction.Z * to.Z;
    }

    /// <summary>Under fire from its front in a trench: it cannot turn.</summary>
    public static bool IsHeldFromTheFront(SquadState s) => s.FrontFireTimer > 0f && s.IsInTrench && !IsInPillbox(s);

    /// <summary>The enemy a squad would hit from the side if it halted here, as the enemy stands now; the nearest one in range.</summary>
    public SquadState? FlankedFrom(SquadState shooter, Vec2 at)
    {
        if (!shooter.Def.HasRanged || shooter.Def.Has(UnitTrait.Artillery)) return null;
        SquadState? best = null;
        float nearest = shooter.Def.Range;
        foreach (var e in Squads)
        {
            if (e.Side == shooter.Side || !e.IsCombatEffective || IsHiddenBattery(e)) continue;
            float away = e.Position.DistanceTo(at);
            if (away < nearest) (best, nearest) = (e, away); // it is the nearest enemy that a halted squad fires at
        }
        return best is not null && (AngleOf(best, at) != FireAngle.Front || IsAlongTrench(best, at)) ? best : null;
    }

    /// <summary>What an attack on this enemy would meet, fired from this spot; empty where the angle makes no difference.</summary>
    public string AngleWords(SquadState enemy, Vec2 from)
    {
        var angle = AngleOf(enemy, from);
        bool covered = FrontCoverMult(enemy.CurrentCover, enemy.IsInGunPit, enemy.IsGoneToGround, Rules) < 0.99f;
        string gone = covered ? "its cover does not count" : "more harm";
        return angle switch
        {
            FireAngle.Rear => $"From behind: {gone}",
            FireAngle.Flank => $"From the side: {gone}",
            _ when IsAlongTrench(enemy, from) => "Along its trench: less cover",
            _ => "",
        };
    }

    /// <summary>Remembers where a squad is being hit from.</summary>
    private void NoteFire(SquadState attacker, SquadState target, FireAngle angle)
    {
        if (angle == FireAngle.Front)
        {
            if (Rules.FrontFireHoldsGarrison) target.FrontFireTimer = FrontFireMemory;
            return;
        }
        (target.FlankedTimer, target.FlankedById, target.IsHitFromRear) = (FlankedShown, attacker.Id, angle == FireAngle.Rear);
    }

    /// <summary>Fire from the side or rear shakes men even when it misses.</summary>
    private void ShakeByFlankFire(SquadState target, FireAngle angle, float dt)
    {
        if (angle == FireAngle.Front || target.Def.IsUnbreakable || target.IsRouted) return;
        float shock = (angle == FireAngle.Rear ? Rules.RearFireShock : Rules.FlankFireShock) * (target.Def.Has(UnitTrait.FierceResolve) ? 0.65f : 1f);
        target.Morale = Math.Max(0f, target.Morale - shock * dt);
        if (target.Morale <= 0f) { target.IsRouted = true; CancelDigHastyTrench(target); LeaveTrench(target); }
    }

    private void UpdateFlankTimers(float dt)
    {
        foreach (var s in Squads)
        {
            if (s.FrontFireTimer > 0f) s.FrontFireTimer = Math.Max(0f, s.FrontFireTimer - dt);
            if (s.FlankedTimer > 0f) s.FlankedTimer = Math.Max(0f, s.FlankedTimer - dt);
        }
    }
}
