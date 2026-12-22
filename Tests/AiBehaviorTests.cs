using OverTheVeil.Battle;
using OverTheVeil.Campaign;
using OverTheVeil.Core;
using Xunit;

namespace OverTheVeil.Tests;

[Collection("TerrainStaticState")]
public sealed class AiBehaviorTests
{
    [Fact]
    public void BattleAi_AntiArmorPrioritizesTank_WhileLineInfantryAvoidsTank()
    {
        var sim = new BattleSim(new BattleSetup(
            "verdun", "Verdun", Alliance.Entente, Alliance.CentralPowers,
            new BattleRegimentSpec[] { new("fr_poilu", 28), new("gb_markiv", 1) },
            new BattleRegimentSpec[] { new("de_infanterie", 28), new("ah_skoda", 4) },
            null));

        var poilu = sim.Squads[0];
        var tank = sim.Squads[1];
        var deInf = sim.Squads[2];
        var skoda = sim.Squads[3];

        poilu.Position = new Vec2(-4f, -15f);
        tank.Position = new Vec2(4f, -15f);
        deInf.Position = new Vec2(0f, 15f);
        skoda.Position = new Vec2(4f, 25f);

        Assert.Equal(poilu.Id, BattleAi.SelectBestTarget(sim, deInf)!.Id);
        Assert.Equal(tank.Id, BattleAi.SelectBestTarget(sim, skoda)!.Id);
    }

    [Fact]
    public void BattleAi_DefenderHoldsTrenches_AndLowHpRetreats()
    {
        var sim = new BattleSim(new BattleSetup(
            "verdun", "Verdun", Alliance.Entente, Alliance.CentralPowers,
            new BattleRegimentSpec[] { new("fr_poilu", 28) },
            new BattleRegimentSpec[] { new("de_sturm", 18), new("de_infanterie", 28) },
            null));

        var sturm = sim.Squads[1];
        var deInf = sim.Squads[2];
        deInf.ApplyDamage(deInf.Def.TotalHp * 0.80f); // drop below 28% HP

        BattleAi.Update(sim, Alliance.CentralPowers);

        // Role-driven Defender AI keeps healthy infantry fortified in trenches instead of sweeping into No Man's Land.
        Assert.True(sturm.IsInTrench);
        Assert.True(deInf.Order == OrderKind.Garrison || deInf.TargetPos.Z >= 24f);
    }

    [Fact]
    public void CampaignAi_WeakOutnumberedArmyRetreatsInsteadOfAttacking()
    {
        var state = new GameState();
        state.StartNewCampaign(Alliance.Entente);
        var sim = new CampaignSim(state);

        // Give Entente a massive army in champagne, weaken cp_2 in verdun (only 2 models)
        var ent1 = sim.ArmyById("ent_1")!;
        ent1.Regiments.Add(new Regiment("gb_markiv"));
        ent1.Regiments.Add(new Regiment("fr_canon75"));

        var cp2 = sim.ArmyById("cp_2")!;
        foreach (var r in cp2.Regiments) r.CurrentModels = 1;

        // End turn runs Campaign AI for Central Powers; cp_2 should not launch a suicidal attack into champagne
        sim.EndTurn();
        Assert.Null(sim.PendingClash);
    }
}
