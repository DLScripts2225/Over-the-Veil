namespace OverTheVeil.Battle;

using OverTheVeil.Core;

/// <summary>What a squad is doing and how well it is covered, in words, for the battle screen.</summary>
public static class SquadText
{
    /// <summary>The one thing to know about a squad: trouble first, then what protects it.</summary>
    public static string Status(SquadState sq) =>
        sq.IsRouted ? "Fleeing"
        : sq.IsDiggingHastyTrench ? $"Digging, {sq.DigProgress * 100f:0}% done"
        : sq.IsPinned ? "Pinned down"
        : sq.IsFlanked ? sq.IsHitFromRear ? "Hit from behind" : "Hit from the side"
        : sq.IsRepairing ? $"Repairing trench, {sq.TrenchCondition * 100f:0}%"
        : Place(sq);

    public static string Place(SquadState sq) =>
        sq.CurrentCover == CoverState.Trench && sq.TrenchCondition < 0.5f ? "In a battered trench"
        : Place(sq.CurrentCover, sq.IsInGunPit, sq.IsGoneToGround, sq.IsInWoods, sq.IsByWalls);

    /// <summary>The same words for the place a squad is in and for one it is about to be sent to.</summary>
    public static string Place(CoverState cover, bool gunPit, bool down, bool woods, bool walls) => cover switch
    {
        CoverState.Pillbox => "In a pillbox",
        CoverState.BreachedPillbox => "In a broken pillbox",
        CoverState.Trench => "In a trench",
        CoverState.HastyTrench => "In a dug trench",
        _ when gunPit => "In a gun pit",
        CoverState.Crater => "In a shell hole",
        _ when woods => "In the woods",
        _ when walls => "Behind walls",
        _ when down => "Lying low",
        _ => "In the open",
    };

    /// <summary>How much less the squad suffers where it is, from rifles to its front and from shells nearby; empty in the open.</summary>
    public static string Protection(SquadState sq, BattleRulesConfig rules)
    {
        var (rifle, shell) = BattleSim.HarmMults(sq, rules);
        return Protection(BattleSim.Percent(rifle), BattleSim.Percent(shell));
    }

    public static string Protection(int riflePercent, int shellPercent) => (riflePercent, shellPercent) switch
    {
        (0, 0) => "",
        (_, 0) => $"{riflePercent}% less harm from rifles",
        (0, _) => $"{shellPercent}% less harm from shells",
        _ => $"{riflePercent}% less harm from rifles, {shellPercent}% less from shells",
    };

    public static string Stance(UnitStance stance) => stance switch
    {
        UnitStance.HoldFire => "holding fire",
        UnitStance.DugIn => "dug in",
        UnitStance.Charge => "charging",
        UnitStance.FallBack => "falling back",
        _ => "firing at will",
    };

    public static string Men(SquadState sq) => $"{sq.AliveModels} of {sq.FullStrength}";
}
