using OverTheVeil.Battle;
using OverTheVeil.Core;
using Xunit;

namespace OverTheVeil.Tests;

/// <summary>The battle screen speaks in words, and says trouble before cover.</summary>
public sealed class SquadTextTests
{
    private static BattleSim NewBattle() => new(new BattleSetup("arras", "Arras", Alliance.Entente, Alliance.CentralPowers,
        new[] { new BattleRegimentSpec("fr_poilu", 28) }, new[] { new BattleRegimentSpec("de_infanterie", 28) }, _ => { }, BattleSeed: 7));

    [Fact]
    public void Status_NamesTroubleBeforeCover()
    {
        var sq = NewBattle().Squads.First(s => s.Side == Alliance.Entente);
        sq.CurrentCover = CoverState.Trench;
        Assert.Equal("In a trench", SquadText.Status(sq));
        sq.Suppression = 90f;
        Assert.Equal("Pinned down", SquadText.Status(sq));
        sq.IsRouted = true;
        Assert.Equal("Fleeing", SquadText.Status(sq));
    }

    [Fact]
    public void Protection_FollowsTheRules()
    {
        var sim = NewBattle();
        var sq = sim.Squads.First(s => s.Side == Alliance.Entente);
        sq.CurrentCover = CoverState.HastyTrench;
        Assert.Contains($"{(1f - sim.Rules.HastyTrenchRifleDamageMult) * 100f:0}% less harm from rifles", SquadText.Protection(sq, sim.Rules));
        sq.CurrentCover = CoverState.Open;
        (sq.IsGoneToGround, sq.IsInWoods, sq.IsByWalls) = (false, false, false);
        Assert.Equal("", SquadText.Protection(sq, sim.Rules));
    }
}
