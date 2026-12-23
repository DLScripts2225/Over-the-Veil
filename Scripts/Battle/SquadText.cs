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
        : sq.IsRepairing ? $"Repairing trench, {sq.TrenchCondition * 100f:0}%"
        : Place(sq);

    public static string Place(SquadState sq) => sq.CurrentCover switch
    {
        CoverState.Pillbox => "In a pillbox",
        CoverState.BreachedPillbox => "In a broken pillbox",
        CoverState.Trench => sq.TrenchCondition < 0.5f ? "In a battered trench" : "In a trench",
        CoverState.HastyTrench => "In a dug trench",
        CoverState.Crater => "In a crater",
        _ when sq.IsInGunPit => "In a gun pit",
        _ when sq.IsGoneToGround => "Lying low",
        _ when sq.IsInWoods => "In the woods",
        _ when sq.IsByWalls => "Behind walls",
        _ => "In the open",
    };

    /// <summary>How much less the squad suffers where it is, from rifles to its front and from shells nearby; empty in the open.</summary>
    public static string Protection(SquadState sq, BattleRulesConfig rules)
    {
        static string Less(float rifle, float shell) =>
            $"{rifle:0}% less harm from rifles{(shell > 0f ? $", {shell:0}% less from shells" : "")}";
        static float Cut(float multiplier) => (1f - multiplier) * 100f;
        float shells = Cut(BattleSim.ArtilleryCoverMultipliers(sq.CurrentCover, rules: rules).DamageMult);
        return sq.CurrentCover switch
        {
            CoverState.Pillbox => Less(78f, shells),
            CoverState.BreachedPillbox => Less(65f, shells),
            CoverState.Trench => Less(65f, shells),
            CoverState.HastyTrench => Less(Cut(rules.HastyTrenchRifleDamageMult), shells),
            CoverState.Crater => Less(sq.IsInGunPit ? MathF.Max(32f, Cut(rules.GunPitDamageMult)) : 32f, shells),
            _ when sq.IsInGunPit => Less(Cut(rules.GunPitDamageMult), Cut(rules.GunPitDamageMult)),
            _ when sq.IsGoneToGround => Less(Cut(rules.GroundRifleDamageMult), Cut(rules.GroundArtilleryDamageMult)),
            _ when sq.IsInWoods || sq.IsByWalls => Less(Cut(rules.WoodsRifleDamageMult), 0f),
            _ => "",
        };
    }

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
