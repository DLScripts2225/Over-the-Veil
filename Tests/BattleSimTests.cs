using OverTheVeil.Battle;
using OverTheVeil.Core;
using Xunit;

namespace OverTheVeil.Tests;

[Collection("TerrainStaticState")]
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
        Assert.Equal(4, sim.Squads.Count); // three regiments and the escort of the guns
        Assert.Equal(4, sim.Objectives.Count);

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
            new BattleRegimentSpec[] { new("fr_poilu", 28) },
            new BattleRegimentSpec[] { new("de_infanterie", 28) },
            null);

        var sim = new BattleSim(setup);
        var shooter = sim.Squads.First(s => s.Side == Alliance.Entente);
        var enemy = sim.Squads.First(s => s.Side == Alliance.CentralPowers);
        shooter.Position = new Vec2(0f, -10f);
        enemy.Position = new Vec2(0f, 10f);
        sim.IssueAttack(shooter.Id, enemy.Id);
        sim.Step(0.05f);

        Assert.True(shooter.FireFlashTimer > 0f);
        Assert.Equal(enemy.Id, shooter.LastFireTargetId);
        Assert.False(shooter.LastFireWasMelee);
    }

    [Fact]
    public void BattleSim_SquadAcceleratesSmoothlyAndSlowsInTrench()
    {
        var setup = new BattleSetup(
            "verdun",
            "Verdun",
            Alliance.Entente,
            Alliance.CentralPowers,
            new BattleRegimentSpec[] { new("fr_poilu", 28) },
            new BattleRegimentSpec[] { new("de_infanterie", 28) },
            null);

        var sim = new BattleSim(setup);
        var sq = sim.Squads.First(s => s.Side == Alliance.Entente);
        sq.Position = new Vec2(0f, -20f);
        sim.IssueMove(sq.Id, new Vec2(0f, -5f));

        sim.Step(0.05f);
        float speedAfterOneStep = sq.CurrentSpeed;
        Assert.True(speedAfterOneStep > 0f && speedAfterOneStep < sq.Def.Speed);

        for (int i = 0; i < 15; i++) sim.Step(0.05f);
        float openSpeed = sq.CurrentSpeed;
        Assert.True(openSpeed > speedAfterOneStep);

        // Place directly on a trench line and step once: speed should drop below open-ground speed.
        float trenchZ = TrenchLines.All[1].CenterZ(0f);
        sq.Position = new Vec2(0f, trenchZ);
        for (int i = 0; i < 10; i++) sim.Step(0.05f);
        Assert.True(sq.CurrentSpeed < openSpeed);
    }

    [Fact]
    public void BattleSim_CraterGrantsMinorCover()
    {
        static float DamageTakenAt(Vec2 pos)
        {
            var setup = new BattleSetup(
                "verdun",
                "Verdun",
                Alliance.Entente,
                Alliance.CentralPowers,
                new BattleRegimentSpec[] { new("fr_poilu", 28) },
                new BattleRegimentSpec[] { new("de_infanterie", 28) },
                null);
            var sim = new BattleSim(setup);
            sim.AiOverride = (_, _) => { };
            var atk = sim.Squads.First(s => s.Side == Alliance.Entente);
            var def = sim.Squads.First(s => s.Side == Alliance.CentralPowers);
            def.Position = pos;
            atk.Position = new Vec2(pos.X, pos.Z - 14f);
            float startHp = def.TotalHp;
            sim.Step(0.05f);
            return startHp - def.TotalHp;
        }

        var c = TerrainField.Craters[0];
        float dmgInCrater = DamageTakenAt(new Vec2(c.X, c.Z));
        float dmgInOpen = DamageTakenAt(new Vec2(0f, 22f));
        Assert.True(dmgInCrater < dmgInOpen, $"Expected crater damage ({dmgInCrater}) < open ({dmgInOpen})");
    }
}
