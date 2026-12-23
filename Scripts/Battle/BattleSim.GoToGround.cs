using OverTheVeil.Core;

namespace OverTheVeil.Battle;

/// <summary>
/// Riflemen who halt outside a trench go to ground: some lie down, others kneel. They are harder to hit
/// until they get up to move, charge or fight hand to hand. Both sides follow the same rule.
/// </summary>
public sealed partial class BattleSim
{
    private const float HaltedSpeed = 0.15f;

    /// <summary>Foot soldiers with firearms. Vehicles, guns, horsemen, armoured troops and the undead stay on their feet.</summary>
    public static bool CanGoToGround(UnitDefinition def) =>
        def.HasRanged && !def.Has(UnitTrait.Artillery) && !def.Has(UnitTrait.Armored) && !def.Has(UnitTrait.Cavalry)
        && !def.Has(UnitTrait.ColossusTerror) && !def.Has(UnitTrait.DreadUndying);

    private void UpdateGoneToGround(float dt)
    {
        for (int i = 0; i < Squads.Count; i++)
        {
            var s = Squads[i];
            bool halted = s.IsCombatEffective && s.CurrentSpeed < HaltedSpeed && !s.HasGarrisonOrder && !s.IsDiggingHastyTrench
                && s.Stance is not (UnitStance.Charge or UnitStance.FallBack)
                && !(s.LastFireWasMelee && s.FireFlashTimer > 0f)
                && CanGoToGround(s.Def);
            s.HaltedSeconds = halted ? s.HaltedSeconds + dt : 0f;
            s.IsGoneToGround = s.HaltedSeconds >= Rules.GoToGroundSeconds;
        }
    }

    /// <summary>Share of rifle damage that still reaches a squad because of its posture. Craters already count as cover.</summary>
    private float PostureRifleMult(SquadState target)
    {
        if (target.Stance == UnitStance.DugIn) return 0.65f;
        if (target.Stance == UnitStance.Charge) return 1.15f;
        return target.IsGoneToGround && target.CurrentCover == CoverState.Open ? Rules.GroundRifleDamageMult : 1f;
    }

    /// <summary>Share of shell damage that still reaches a squad lying or kneeling in the open, or guns in their pit. A crater already protects better.</summary>
    public static float PostureShellMult(SquadState target, BattleRulesConfig rules) =>
        target.IsInGunPit && target.CurrentCover == CoverState.Open ? rules.GunPitDamageMult
        : target.IsGoneToGround && target.CurrentCover == CoverState.Open ? rules.GroundArtilleryDamageMult : 1f;
}
