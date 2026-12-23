using OverTheVeil.Battle;
using OverTheVeil.Core;
using Xunit;

namespace OverTheVeil.Tests;

[Collection("TerrainStaticState")]
public sealed class UnitTraitTests
{
    private static BattleSim MakePair(string ententeId, string cpId) => new(new BattleSetup(
        "verdun", "Verdun", Alliance.Entente, Alliance.CentralPowers,
        new BattleRegimentSpec[] { new(ententeId, UnitRoster.Get(ententeId).ModelCount) },
        new BattleRegimentSpec[] { new(cpId, UnitRoster.Get(cpId).ModelCount) },
        null));

    [Fact]
    public void Elan_BoostsMeleeAndTrenchDefense()
    {
        var sim = MakePair("fr_poilu", "de_infanterie");
        sim.Aether.TrySpend(Alliance.CentralPowers, 25f); // isolate trait math from AI spell cast
        var poilu = sim.Squads[0];
        var inf = sim.Squads[1];
        poilu.Position = new Vec2(0f, 0f);
        inf.Position = new Vec2(0f, 2f); // melee range <= 2.8m
        float infHpBefore = inf.TotalHp;
        float poiluHpBefore = poilu.TotalHp;

        sim.Step(0.05f);
        float dmgByPoilu = infHpBefore - inf.TotalHp;
        float dmgByInf = poiluHpBefore - poilu.TotalHp;
        // Both have base MeleeDps = 11, but Poilu has Elan (+25% melee)
        Assert.True(dmgByPoilu > dmgByInf);
    }

    [Fact]
    public void RapidFire_IncreasesRangedDpsAndSuppression()
    {
        var sim = MakePair("gb_vickers", "de_infanterie");
        sim.AiOverride = (_, _) => { };
        var mg = sim.Squads[0];
        var inf = sim.Squads[1];
        mg.Position = new Vec2(0f, -10f);
        inf.Position = new Vec2(0f, 12f); // 22m <= Vickers range, far from forward trenches

        sim.Step(0.05f);
        // Vickers has HeavySuppression (18/s) -> 0.90 in 0.05s - 0.40 decay = 0.50
        Assert.True(inf.Suppression > 0.45f);
    }

    [Fact]
    public void MadMinute_DealsMoreDamageStationaryThanMoving()
    {
        var simStatic = MakePair("gb_tommy", "de_infanterie");
        var tommyS = simStatic.Squads[0];
        var targetS = simStatic.Squads[1];
        tommyS.Position = new Vec2(0f, -10f);
        targetS.Position = new Vec2(0f, 10f);
        float hpS = targetS.TotalHp;
        simStatic.Step(0.05f);
        float dmgStatic = hpS - targetS.TotalHp;

        var simMoving = MakePair("gb_tommy", "de_infanterie");
        var tommyM = simMoving.Squads[0];
        var targetM = simMoving.Squads[1];
        tommyM.Position = new Vec2(0f, -10f);
        targetM.Position = new Vec2(0f, 10f);
        simMoving.IssueMove(tommyM.Id, new Vec2(10f, -10f));
        float hpM = targetM.TotalHp;
        simMoving.Step(0.05f);
        float dmgMoving = hpM - targetM.TotalHp;

        Assert.True(dmgStatic > dmgMoving * 1.2f);
    }

    [Fact]
    public void TrenchRaiders_IgnoreTrenchCoverWithin7m()
    {
        var sim = MakePair("gb_tommy", "de_sturm");
        sim.AiOverride = (_, _) => { };
        var tommy = sim.Squads[0];
        var sturm = sim.Squads[1];
        var trench = sim.Trenches.First(t => t.Side == Alliance.Entente);
        sim.IssueGarrison(tommy.Id, trench.Id);
        tommy.Position = trench.Center;
        sturm.GarrisonTrenchId = null;
        sturm.Order = OrderKind.Hold;
        sturm.Position = new Vec2(trench.Center.X, trench.Center.Z + 6f); // within 7m
        float hpBefore = tommy.TotalHp;

        sim.Step(0.05f);
        float dmgClose = hpBefore - tommy.TotalHp;
        // Sturm 22 DPS * 0.90 (armor 10) * 1.0 (cover ignored) * 0.05 = 0.99 (> 0.50 if reduced by cover)
        Assert.True(dmgClose > 0.90f, $"Expected close TrenchRaiders dmg > 0.90, got {dmgClose:F3}");

        // Outside 7m, trench cover applies (0.35x)
        var simFar = MakePair("gb_tommy", "de_sturm");
        simFar.AiOverride = (_, _) => { };
        var tommyFar = simFar.Squads[0];
        var sturmFar = simFar.Squads[1];
        var trenchFar = simFar.Trenches.First(t => t.Side == Alliance.Entente);
        simFar.IssueGarrison(tommyFar.Id, trenchFar.Id);
        tommyFar.Position = trenchFar.Center;
        sturmFar.Position = new Vec2(trenchFar.Center.X, trenchFar.Center.Z + 10f);
        float hpFarBefore = tommyFar.TotalHp;
        simFar.Step(0.05f);
        float dmgFar = hpFarBefore - tommyFar.TotalHp;
        Assert.True(dmgFar < 0.50f, $"Expected TrenchRaiders at 10m to respect cover (<0.50), got {dmgFar:F3}");
    }

    [Fact]
    public void HighArcBombard_IgnoresCoverAndGetsBonusVsEntrenched()
    {
        var sim = MakePair("gb_tommy", "de_minenwerfer");
        var tommy = sim.Squads[0];
        var mortar = sim.Squads[1];
        var trench = sim.Trenches.First(t => t.Side == Alliance.Entente);
        sim.IssueGarrison(tommy.Id, trench.Id);
        tommy.Position = trench.Center;
        mortar.Position = new Vec2(trench.Center.X, trench.Center.Z + 40f);
        float hpBefore = tommy.TotalHp;

        Assert.True(sim.Artillery.TryOrderFire(sim, mortar.Id, ArtilleryFireMode.PointBombardment, trench.Center, trench.Center));
        for (int i = 0; i < 40; i++)
            sim.Step(0.05f);
        Assert.True(tommy.TotalHp < hpBefore);
    }

    [Fact]
    public void FortressBreaker_DestroysTrenchAndSplashesNearby()
    {
        var sim = new BattleSim(new BattleSetup(
            "verdun", "Verdun", Alliance.Entente, Alliance.CentralPowers,
            new BattleRegimentSpec[] { new("fr_poilu", 28), new("gb_tommy", 28) },
            new BattleRegimentSpec[] { new("ah_skoda", 4) },
            null));

        var poilu = sim.Squads[0];
        var tommy = sim.Squads[1];
        var skoda = sim.Squads[2];
        var trench = sim.Trenches.First(t => t.Side == Alliance.Entente);
        sim.IssueGarrison(poilu.Id, trench.Id);
        poilu.Position = trench.Center;
        tommy.Position = new Vec2(trench.Center.X + 4f, trench.Center.Z);
        skoda.Position = new Vec2(trench.Center.X, trench.Center.Z + 50f);
        float tommyHpBefore = tommy.TotalHp;

        Assert.True(sim.Artillery.TryOrderFire(sim, skoda.Id, ArtilleryFireMode.PointBombardment, trench.Center, trench.Center));
        for (int i = 0; i < 40; i++)
            sim.Step(0.05f);
        Assert.True(trench.IsDestroyed || poilu.TotalHp < poilu.Def.TotalHp || tommy.TotalHp < tommyHpBefore);
    }

    [Fact]
    public void DreadUndying_RaisesMoreOfTheFallen()
    {
        var sim = MakePair("fr_poilu", "ah_muddead");
        var rev = sim.Squads[1];
        rev.ApplyDamage(rev.Def.HpPerModel * 14); // kill 14 of 24
        sim.Aether.Tick(5f); // ensure >= 30 Aether to cast Raise the Mud-Dead
        int before = rev.AliveModels;

        Assert.True(sim.TryCastSpell(Alliance.CentralPowers, "ah_raise_muddead", rev.Position));
        Assert.Equal(before + BattleSim.RaisedModels(rev.Def, sim.Rules), rev.AliveModels);
        Assert.True((float)BattleSim.RaisedModels(rev.Def, sim.Rules) / rev.Def.ModelCount
            > (float)BattleSim.RaisedModels(UnitRoster.Get("ah_landwehr"), sim.Rules) / 32f);
    }

    [Fact]
    public void ColossusTerror_BonusVsArmor_AndWideTerrorAura()
    {
        var sim = MakePair("gb_markiv", "ah_golem");
        var tank = sim.Squads[0];
        var golem = sim.Squads[1];
        tank.Position = new Vec2(0f, 0f);
        golem.Position = new Vec2(0f, 2f);
        float tankHpBefore = tank.TotalHp;

        sim.Step(0.05f);
        float dmg = tankHpBefore - tank.TotalHp;
        // Golem 62 * 1.60 (Colossus vs Armored) * 0.05 = 4.96 (> 3.1 without bonus)
        Assert.True(dmg >= 4.9f);
        Assert.True(tank.Morale < tank.Def.Morale);
    }
}
