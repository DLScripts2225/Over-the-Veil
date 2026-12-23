using OverTheVeil.Core;

namespace OverTheVeil.Battle;

/// <summary>Orders given with the buttons of the battle screen. Orders given on the ground are in OrderPlanner.</summary>
public sealed class UnitController
{
    public void ApplyStance(BattleSim sim, IReadOnlyCollection<string> selectedIds, UnitStance stance)
    {
        foreach (var id in selectedIds)
            sim.IssueStance(id, stance);
    }

    public void IssueOverTheTop(BattleSim sim, Alliance playerSide, IReadOnlyCollection<string> selectedIds)
    {
        float targetZ = playerSide == Alliance.Entente ? 15f : -15f;
        foreach (var id in selectedIds)
        {
            var sq = sim.GetSquad(id);
            if (sq is null || sq.Def.Has(UnitTrait.Artillery)) continue;
            sim.IssueAssault(id, new Vec2(sq.Position.X, targetZ));
        }
    }
}
