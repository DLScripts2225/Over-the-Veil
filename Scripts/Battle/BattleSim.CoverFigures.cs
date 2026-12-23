using OverTheVeil.Core;

namespace OverTheVeil.Battle;

/// <summary>What a squad gains from a place: its name and how much less harm frontal rifle fire and nearby shells do there.</summary>
public readonly record struct CoverEstimate(string Place, int RiflePercent, int ShellPercent);

/// <summary>
/// The one table of what cover is worth. Combat, the squad's description and the preview shown while ordering a move
/// all read it, so the percentages promised are the ones applied.
/// </summary>
public sealed partial class BattleSim
{
    /// <summary>Share of rifle damage from the front that reaches a squad behind this cover.</summary>
    public static float FrontCoverMult(CoverState cover, bool gunPit, bool down, BattleRulesConfig rules)
    {
        float mult = cover switch
        {
            CoverState.Pillbox => 0.22f,
            CoverState.Trench or CoverState.BreachedPillbox => 0.35f,
            CoverState.HastyTrench => rules.HastyTrenchRifleDamageMult,
            CoverState.Crater => down ? rules.ShellHoleRifleDamageMult : rules.CraterRifleDamageMult,
            _ => 1f,
        };
        return gunPit ? MathF.Min(mult, rules.GunPitDamageMult) : mult;
    }

    private static float PostureRifleMult(UnitStance stance, bool down, CoverState cover, BattleRulesConfig rules) =>
        stance == UnitStance.DugIn ? 0.65f
        : stance == UnitStance.Charge ? 1.15f
        : down && cover == CoverState.Open ? rules.GroundRifleDamageMult : 1f;

    private static float PostureShellMult(bool gunPit, bool down, CoverState cover, BattleRulesConfig rules) =>
        cover != CoverState.Open ? 1f : gunPit ? rules.GunPitDamageMult : down ? rules.GroundArtilleryDamageMult : 1f;

    /// <summary>Trees and walls. A trench is better cover, and the two do not add up.</summary>
    private static float ScreenRifleMult(bool screened, CoverState cover, BattleRulesConfig rules) =>
        screened && cover is (CoverState.Open or CoverState.Crater) ? rules.WoodsRifleDamageMult : 1f;

    /// <summary>Shares of frontal rifle and nearby shell damage that reach the squad where it is now.</summary>
    public static (float Rifle, float Shell) HarmMults(SquadState s, BattleRulesConfig rules) =>
        HarmMults(s.CurrentCover, s.IsInGunPit, s.IsGoneToGround, s.IsInWoods || s.IsByWalls, s.Stance, rules);

    private static (float Rifle, float Shell) HarmMults(CoverState cover, bool gunPit, bool down, bool screened, UnitStance stance, BattleRulesConfig rules) =>
        (FrontCoverMult(cover, gunPit, down, rules) * PostureRifleMult(stance, down, cover, rules) * ScreenRifleMult(screened, cover, rules),
            ArtilleryCoverMultipliers(cover, rules: rules).DamageMult * PostureShellMult(gunPit, down, cover, rules));

    /// <summary>The cover a squad would have once it has halted at a spot, or has manned the given trench.</summary>
    public CoverEstimate EstimateCover(SquadState s, Vec2 at, TrenchSegment? trench = null)
    {
        at = ClampToField(at);
        var cover = trench is not null ? CoverOf(trench)
            : IsInAnyCrater(at.X, at.Z) || IsInRubble(at) ? CoverState.Crater : CoverState.Open;
        // A charge ends where the squad halts, so it lies down there like any other.
        var stance = s.Stance is UnitStance.Charge or UnitStance.FallBack ? UnitStance.Standard : s.Stance;
        bool pit = trench is null && s.Def.Has(UnitTrait.Artillery);
        bool down = trench is null && CanGoToGround(s.Def);
        bool woods = IsInWoods(at), walls = IsByWalls(at);
        var (rifle, shell) = HarmMults(cover, pit, down, woods || walls, stance, Rules);
        return new CoverEstimate(SquadText.Place(cover, pit, down, woods, walls), Percent(rifle), Percent(shell));
    }

    private static CoverState CoverOf(TrenchSegment tr) =>
        tr.Pillbox is { } box ? box.Stage >= StructureStage.Breached ? CoverState.BreachedPillbox : CoverState.Pillbox
        : tr.IsHasty ? CoverState.HastyTrench : CoverState.Trench;

    public static int Percent(float harmMult) => (int)MathF.Round(Math.Clamp(1f - harmMult, 0f, 1f) * 100f);
}
