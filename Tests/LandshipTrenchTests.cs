using OverTheVeil.Battle;
using OverTheVeil.Core;
using Xunit;

namespace OverTheVeil.Tests;

[Collection("TerrainStaticState")]
public class LandshipTrenchTests
{
    [Fact]
    public void Landship_WithTargetInRange_RollsOffItsOwnTrenchBeforeHalting()
    {
        var sim = new BattleSim(new BattleSetup(
            "verdun", "Verdun", Alliance.Entente, Alliance.CentralPowers,
            new BattleRegimentSpec[] { new("gb_markiv", 1) }, new BattleRegimentSpec[] { new("de_infanterie", 28) }, null,
            PlayerSide: Alliance.Entente, TerrainType: "plains", AttackerMunitions: 0, DefenderMunitions: 0,
            DefenderFortLevel: 0, DefenderEntrenched: false, BattleSeed: 1916));
        sim.AiOverride = (_, _) => { };
        var tank = sim.Squads.First(s => s.Def.Id == "gb_markiv");
        var enemy = sim.Squads.First(s => s.Def.Id == "de_infanterie");

        // Park the tank astride its front trench with the enemy already well inside its firing range.
        float z = -25f;
        for (float probe = -5f; probe > -25f; probe -= 0.1f)
            if (TerrainMovement.IsOverFireTrench(0f, probe)) { z = probe - 0.8f; break; }
        tank.Position = new Vec2(0f, z);
        enemy.Position = new Vec2(0f, z + 20f);
        Assert.True(TerrainMovement.IsOverFireTrench(0f, z));

        sim.IssueAttack(tank.Id, enemy.Id);
        for (int t = 0; t < 300; t++) sim.StepFixed(BattleClock.FixedTick);

        Assert.True(tank.Position.Z > z + 1.5f, $"The tank should have rolled forward off the trench, but is at {tank.Position}.");
        for (float d = -2.2f; d <= 2.2f; d += 0.4f)
            Assert.False(TerrainMovement.IsOverFireTrench(tank.Position.X, tank.Position.Z + d), "The hull is still over the trench.");
        Assert.True(tank.CurrentSpeed < 0.2f, "The tank should halt to fire once it is clear.");
    }
}
