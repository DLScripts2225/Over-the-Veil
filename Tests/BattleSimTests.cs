using OverTheVeil.Battle;
using OverTheVeil.Core;
using Xunit;

namespace OverTheVeil.Tests;

public sealed class BattleSimTests
{
    [Fact]
    public void BattleSim_StepsCombat_AndBuildsOutcome()
    {
        var setup = new BattleSetup(
            "verdun",
            "Verdun",
            Alliance.Entente,
            Alliance.CentralPowers,
            new BattleRegimentSpec[] { new("fr_poilu", 28), new("fr_canon75", 4) },
            new BattleRegimentSpec[] { new("de_infanterie", 28) },
            null);

        var sim = new BattleSim(setup);
        Assert.Equal(3, sim.Squads.Count);
        Assert.Equal(3, sim.Objectives.Count);

        sim.IssueMove("Entente_0", new Vec2(0f, 0f));
        for (int i = 0; i < 40; i++)
            sim.Step(0.05f);

        Assert.True(sim.ElapsedTime > 1.9f);
        var outcome = sim.BuildOutcome();
        Assert.Equal(2, outcome.AttackerSurvivingModels.Count);
        Assert.Single(outcome.DefenderSurvivingModels);
    }

    [Fact]
    public void BattleSim_RangedCombat_PopulatesFireFlashAndTarget()
    {
        var setup = new BattleSetup(
            "verdun",
            "Verdun",
            Alliance.Entente,
            Alliance.CentralPowers,
            new BattleRegimentSpec[] { new("fr_canon75", 4) },
            new BattleRegimentSpec[] { new("de_infanterie", 28) },
            null);

        var sim = new BattleSim(setup);
        var artillery = sim.Squads.First(s => s.Side == Alliance.Entente);
        var enemy = sim.Squads.First(s => s.Side == Alliance.CentralPowers);
        sim.IssueAttack(artillery.Id, enemy.Id);
        sim.Step(0.05f);

        Assert.True(artillery.FireFlashTimer > 0f);
        Assert.Equal(enemy.Id, artillery.LastFireTargetId);
        Assert.False(artillery.LastFireWasMelee);
    }
}
