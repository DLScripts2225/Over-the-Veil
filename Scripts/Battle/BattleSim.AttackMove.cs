using OverTheVeil.Core;

namespace OverTheVeil.Battle;

/// <summary>
/// Attack-move: the squad heads for its spot, halts to fight whoever comes within good range, and goes on once they
/// are gone. Squads without firearms close in on enemies near their way instead.
/// </summary>
public sealed partial class BattleSim
{
    /// <summary>Share of its range at which a squad halts to fire, for attacks and attack-moves alike.</summary>
    public const float EngageRangeShare = 0.85f;
    private const float KeepEngagingShare = 0.95f, MeleeNotice = 14f;

    /// <summary>Halts, or closes in, when an enemy is near. False when the way is clear.</summary>
    private bool EngageOnTheWay(SquadState s, float dt)
    {
        if (IsBridgingTrench(s)) return false; // a landship rolls clear of its own trench first
        bool shoots = s.Def.HasRanged && s.Stance != UnitStance.HoldFire;
        float notice = shoots ? s.Def.Range * (s.CurrentSpeed < 0.1f ? KeepEngagingShare : EngageRangeShare) : s.Def.HasRanged ? 0f : MeleeNotice;
        SquadState? foe = null;
        foreach (var e in Squads)
        {
            if (e.Side == s.Side || !e.IsCombatEffective) continue;
            float away = e.Position.DistanceTo(s.Position);
            if (away >= notice || (away > 14f && IsDefendingInSmoke(s, e))) continue;
            (foe, notice) = (e, away);
        }
        if (foe is null) return false;
        if (!shoots && notice > MeleeReach(foe) - 0.6f)
        {
            FollowRoute(s, foe.Position, 1f, dt, goalMoves: true);
            return true;
        }
        s.IsEngaging = true;
        Decelerate(s, dt);
        TurnToward(s, (foe.Position - s.Position).Normalized(), dt);
        return true;
    }
}
