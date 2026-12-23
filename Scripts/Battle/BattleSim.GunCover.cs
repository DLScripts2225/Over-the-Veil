namespace OverTheVeil.Battle;

using OverTheVeil.Core;

// Gun cover: the riflemen every battery brings along. Gun crews cannot hold a trench, their escort can.
public sealed partial class BattleSim
{
    /// <summary>
    /// The escort of a battery: line infantry of its own nation, fewer when the crew is thinned.
    /// It exists only for this battle and never appears among the survivors of a regiment.
    /// </summary>
    public static BattleRegimentSpec? EscortFor(BattleRegimentSpec battery, BattleRulesConfig rules)
    {
        var gun = UnitRoster.Get(battery.UnitId);
        if (!gun.Has(UnitTrait.Artillery) || battery.ModelCount <= 0) return null;
        var line = UnitRoster.ForNation(gun.Nation).First(u => !u.IsSupernatural && u.CanHoldGround);
        int men = (int)MathF.Round(line.ModelCount * rules.GunEscortShare * battery.ModelCount / gun.ModelCount);
        return men > 0 ? new BattleRegimentSpec(line.Id, men) : null;
    }

    /// <summary>Regiments followed by the escorts of their batteries.</summary>
    private List<BattleRegimentSpec> WithEscorts(IReadOnlyList<BattleRegimentSpec> regiments)
    {
        var all = regiments.ToList();
        foreach (var r in regiments)
            if (EscortFor(r, Rules) is { } escort) all.Add(escort);
        return all;
    }
}
