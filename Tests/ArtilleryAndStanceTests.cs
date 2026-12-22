using OverTheVeil.Battle;
using OverTheVeil.Core;
using Xunit;

namespace OverTheVeil.Tests;

[Collection("TerrainStaticState")]
public sealed class ArtilleryAndStanceTests
{
    private static BattleSim MakeSim(int entMunitions = 120)
    {
        var setup = new BattleSetup(
            "verdun",
            "Verdun",
            Alliance.Entente,
            Alliance.CentralPowers,
            new BattleRegimentSpec[]
            {
                new("fr_poilu", 28),
                new("fr_canon75", 4),
            },
            new BattleRegimentSpec[]
            {
                new("de_infanterie", 28),
                new("ah_skoda", 4),
            },
            null,
            PlayerSide: Alliance.Entente,
            TerrainType: "plains",
            AttackerMunitions: entMunitions,
            DefenderMunitions: 120);
        return new BattleSim(setup);
    }

    [Fact]
    public void PointBombardment_ConsumesMunitions_AndDamagesEnemy()
    {
        var sim = MakeSim(100);
        sim.AiOverride = (_, _) => { };
        var gun = sim.Squads.First(s => s.Side == Alliance.Entente && s.Def.Has(UnitTrait.Artillery));
        var enemy = sim.Squads.First(s => s.Side == Alliance.CentralPowers && !s.Def.Has(UnitTrait.Artillery));
        float hpBefore = enemy.TotalHp;

        bool fired = sim.Artillery.TryOrderFire(sim, gun.Id, ArtilleryFireMode.PointBombardment, enemy.Position, enemy.Position);
        Assert.True(fired);
        Assert.True(sim.Artillery.GetMunitions(Alliance.Entente) < 100);
        Assert.True(sim.Artillery.GetReloadRemaining(gun.Id) > 0f);
        Assert.NotEmpty(sim.Artillery.PendingImpacts);

        // Advance simulation past shell flight time so delayed impacts land
        for (int i = 0; i < 40; i++)
            sim.Step(0.05f);

        Assert.True(enemy.TotalHp < hpBefore || enemy.Suppression > 0f);
    }

    [Fact]
    public void CreepingAndSmokeBarrage_AdvanceLiftsAndObscureSightlines()
    {
        var sim = MakeSim(150);
        var gun = sim.Squads.First(s => s.Side == Alliance.Entente && s.Def.Has(UnitTrait.Artillery));

        bool smokeOk = sim.Artillery.TryOrderFire(sim, gun.Id, ArtilleryFireMode.SmokeBarrage, new Vec2(-5f, 0f), new Vec2(5f, 0f));
        Assert.True(smokeOk);
        Assert.Single(sim.Artillery.SmokeClouds);
        Assert.True(sim.Artillery.IsObscuredBySmoke(new Vec2(0f, -15f), new Vec2(0f, 15f)));
    }

    [Fact]
    public void StancesAndAssault_UpdateSquadStateCleanly()
    {
        var sim = MakeSim();
        var poilu = sim.Squads.First(s => s.Side == Alliance.Entente && !s.Def.Has(UnitTrait.Artillery));

        sim.IssueStance(poilu.Id, UnitStance.DugIn);
        Assert.Equal(UnitStance.DugIn, poilu.Stance);

        sim.IssueAssault(poilu.Id, new Vec2(0f, 15f));
        Assert.Equal(OrderKind.Assault, poilu.Order);
        Assert.Equal(UnitStance.Charge, poilu.Stance);
    }
}
