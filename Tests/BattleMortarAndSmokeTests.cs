using OverTheVeil.Battle;
using OverTheVeil.Core;
using Xunit;

namespace OverTheVeil.Tests;

[Collection("TerrainStaticState")]
public sealed class BattleMortarAndSmokeTests
{
    private static BattleSim MakePausedSim()
    {
        var setup = new BattleSetup(
            "verdun",
            "Verdun",
            Alliance.Entente,
            Alliance.CentralPowers,
            new BattleRegimentSpec[] { new("fr_poilu", 28) },
            new BattleRegimentSpec[] { new("de_infanterie", 28) },
            null,
            PlayerSide: Alliance.Entente);
        return new BattleSim(setup, startPaused: true);
    }

    [Fact]
    public void BattleSim_StartsPaused_QueuesMoveAndMortar_AndExecutesOnUnpause()
    {
        var sim = MakePausedSim();
        Assert.True(sim.IsPaused);
        Assert.Equal(0f, sim.SpeedMultiplier);

        var poilu = sim.Squads.First(s => s.Side == Alliance.Entente);
        var enemy = sim.Squads.First(s => s.Side == Alliance.CentralPowers);
        poilu.Position = new Vec2(0f, -15f);
        enemy.Position = new Vec2(0f, 15f);

        // Queue move and HE mortar while paused
        sim.IssueMove(poilu.Id, new Vec2(0f, -8f));
        bool queued = sim.TryOrderSquadMortar(poilu.Id, SquadMortarKind.HighExplosive, enemy.Position);
        Assert.True(queued);
        Assert.NotNull(poilu.PendingMortar);
        Assert.Equal(3, poilu.HeMortarAmmo);

        // Stepping while paused does not advance time or fire
        sim.Step(0.05f);
        Assert.Equal(0f, sim.ElapsedTime);
        Assert.NotNull(poilu.PendingMortar);

        // Unpause and step -> queued mortar fires immediately, then lands after flight time
        float enemyHpBefore = enemy.TotalHp;
        sim.IsPaused = false;
        sim.Step(0.05f);
        Assert.Null(poilu.PendingMortar);
        Assert.Equal(2, poilu.HeMortarAmmo);
        for (int i = 0; i < 30; i++)
            sim.Step(0.05f);
        Assert.True(enemy.TotalHp < enemyHpBefore || enemy.Suppression > 0f);
    }

    [Fact]
    public void SmokeMortar_DegradesDefenderVisionAndAccuracy_MoreThanAttacker()
    {
        var sim = MakePausedSim();
        sim.IsPaused = false;
        var attacker = sim.Squads.First(s => s.Side == Alliance.Entente);
        var defender = sim.Squads.First(s => s.Side == Alliance.CentralPowers);
        attacker.Position = new Vec2(0f, -12f);
        defender.Position = new Vec2(0f, 12f);

        bool smokeFired = sim.TryOrderSquadMortar(attacker.Id, SquadMortarKind.Smoke, new Vec2(0f, 0f));
        Assert.True(smokeFired);
        Assert.Single(sim.Artillery.SmokeClouds);
        Assert.True(sim.IsDefendingInSmoke(defender, attacker));
        Assert.False(sim.IsDefendingInSmoke(attacker, defender));

        // Step combat: attacker should deal significantly more damage through smoke than defender
        float atkBefore = attacker.TotalHp;
        float defBefore = defender.TotalHp;
        for (int i = 0; i < 10; i++)
            sim.Step(0.05f);

        float dmgToDefender = defBefore - defender.TotalHp;
        float dmgToAttacker = atkBefore - attacker.TotalHp;
        Assert.True(dmgToDefender > dmgToAttacker);
    }
}
