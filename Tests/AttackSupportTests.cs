using OverTheVeil.Battle;
using OverTheVeil.Campaign;
using OverTheVeil.Core;
using Xunit;

namespace OverTheVeil.Tests;

[Collection("TerrainStaticState")]
public class AttackSupportTests
{
    private static Army Add(CampaignSim sim, string id, Alliance side, SectorPoint at, int regiments, string unit)
    {
        var army = new Army(id, id, side, side == Alliance.Entente ? Nation.France : Nation.Germany, EuropeMapData.NearestCity(at.X, at.Z).Id) { WorldPos = at, GarrisonedCityId = null };
        for (int i = 0; i < regiments; i++) army.Regiments.Add(new Regiment(unit));
        sim.Armies.Add(army);
        return army;
    }

    /// <summary>One French army reaches Metz while a second one stands close by.</summary>
    private static (GameState State, CampaignSim Sim, Army First, Army Second) AtMetz(int first = 8, int second = 6)
    {
        var state = new GameState();
        state.StartNewCampaign(Alliance.Entente);
        var sim = new CampaignSim(state, seedDefaultArmies: false);
        var metz = EuropeMapData.GetCity("metz");
        var at = new SectorPoint(metz.X, metz.Z);
        var a = Add(sim, "first", Alliance.Entente, new SectorPoint(at.X - 4f, at.Z), first, "fr_poilu");
        var b = Add(sim, "second", Alliance.Entente, new SectorPoint(at.X - 5f, at.Z), second, "fr_chasseurs");
        Assert.Equal(MoveOutcome.BattlePending, sim.CompleteFreeRoamMove(a, at, "metz"));
        return (state, sim, a, b);
    }

    [Fact]
    public void ASecondArmyNearby_BringsTheAttackToTwelveRegiments_TheRestAsReserves()
    {
        var (_, sim, _, second) = AtMetz();
        Assert.Same(second, sim.PendingSupport());
        float with = sim.EstimatePendingOdds().AttackerPower;
        var setup = sim.CreateBattleSetup();
        Assert.Equal(8, setup.AttackerRegiments.Count);
        Assert.Equal(4, setup.AttackerReserves!.Count);
        Assert.All(setup.AttackerReserves, r => Assert.Equal("fr_chasseurs", r.UnitId));

        sim.SetPendingSupport(false);
        Assert.Null(sim.CreateBattleSetup().AttackerReserves);
        Assert.True(sim.EstimatePendingOdds().AttackerPower < with);
        sim.SetPendingSupport(true);
        Assert.Same(second, sim.PendingSupport());
    }

    [Fact]
    public void ATiredOrDistantArmyDoesNotJoin()
    {
        var (_, sim, first, second) = AtMetz();
        Assert.NotNull(AttackSupport.For(first, first.WorldPos, sim.Armies, 1914));
        second.WorldPos = new SectorPoint(first.WorldPos.X - AttackSupport.Radius - 1f, first.WorldPos.Z);
        Assert.Null(AttackSupport.For(first, first.WorldPos, sim.Armies, 1914));
        second.WorldPos = new SectorPoint(first.WorldPos.X - 5f, first.WorldPos.Z);
        second.SpendMovement(0f, hitTurnLimit: true);
        Assert.Null(AttackSupport.For(first, first.WorldPos, sim.Armies, 1914));
    }

    [Fact]
    public void LossesReachBothArmies_AndTheSecondGoesBackTired()
    {
        var (_, sim, first, second) = AtMetz();
        var stood = second.WorldPos;
        var setup = sim.CreateBattleSetup();
        int men = setup.AttackerRegiments[0].ModelCount;
        var left = Enumerable.Repeat(men - 8, 8).Concat(new[] { 5, 0, 20, 20 }).ToList();
        sim.ApplyBattleOutcome(new BattleOutcome(true, left, setup.DefenderRegiments.Select(_ => 0).ToList()));
        Assert.All(first.Regiments, r => Assert.Equal(men - 8, r.CurrentModels));
        Assert.Equal(5, second.Regiments.Count); // one was wiped out, two never went
        Assert.Contains(second.Regiments, r => r.CurrentModels == 5);
        Assert.Equal(stood, second.WorldPos);
        Assert.True(second.FreeMp < second.MaxFreeMp);
        Assert.Equal(Alliance.Entente, sim.Provinces.GetCity("metz").OwnerAlliance);
    }

    [Fact]
    public void IfOnlyTheSecondArmyIsLeft_ItTakesTheCity()
    {
        var (_, sim, first, second) = AtMetz();
        var setup = sim.CreateBattleSetup();
        sim.ApplyBattleOutcome(new BattleOutcome(true, Enumerable.Repeat(0, 8).Concat(new[] { 20, 20, 20, 20 }).ToList(), setup.DefenderRegiments.Select(_ => 0).ToList()));
        Assert.DoesNotContain(first, sim.Armies);
        Assert.Equal("metz", second.GarrisonedCityId);
        Assert.Equal(Alliance.Entente, sim.Provinces.GetCity("metz").OwnerAlliance);
    }

    [Fact]
    public void AWaitingAttackKeepsItsSecondArmyInASave_AndAutoResolveCountsIt()
    {
        var (state, sim, _, second) = AtMetz();
        var loaded = CampaignPersistence.LoadFromJson(CampaignPersistence.ToJson(state, sim), new GameState());
        Assert.Equal(second.Id, loaded.PendingSupport()!.Id);
        int before = loaded.PendingSupport()!.TotalModels;
        loaded.ResolvePendingAuto();
        Assert.True((loaded.ArmyById(second.Id)?.TotalModels ?? 0) < before);
        Assert.Null(loaded.PendingClash);
    }

    [Fact]
    public void AnAttackWithReservesLeft_IsNotBroken_AndItsMomentumCountsThem()
    {
        var (_, sim, _, _) = AtMetz();
        var battle = new BattleSim(sim.CreateBattleSetup() with { BattleSeed = 5 }) { AiOverride = (_, _) => { } };
        Assert.Equal(12 * battle.Rules.MomentumPerRegiment, battle.StartingAssaultMomentum, 1f);
        foreach (var s in battle.Squads.Where(s => s.Side == Alliance.Entente)) s.IsRouted = true;
        foreach (var s in battle.Squads) s.Suppression = 100f;
        for (int i = 0; i < 20 * 25; i++)
        {
            foreach (var s in battle.Squads.Where(s => s.Side == Alliance.Entente)) { s.IsRouted = true; s.Morale = 0f; }
            battle.Step(0.05f);
        }
        Assert.False(battle.IsFinished);
        Assert.NotNull(battle.TryDeployReserve(Alliance.Entente, battle.Reserves.First(r => r.Side == Alliance.Entente).Id));
    }

    [Fact]
    public void TheCampaignAiBringsTwoArmiesToAnAttackNeitherWouldMakeAlone()
    {
        var state = new GameState();
        state.StartNewCampaign(Alliance.Entente);
        var sim = new CampaignSim(state, seedDefaultArmies: false);
        var verdun = sim.Provinces.GetCity("verdun");
        var at = new SectorPoint(verdun.Def.X, verdun.Def.Z);
        var metz = EuropeMapData.GetCity("metz");
        var strong = Add(sim, "strong", Alliance.CentralPowers, new SectorPoint(metz.X, metz.Z), 4, "de_infanterie");
        var weak = Add(sim, "weak", Alliance.CentralPowers, new SectorPoint(at.X + 4f, at.Z), 4, "de_infanterie");
        int alone = CampaignAiOdds.WinChance(strong, null, verdun);
        int both = CampaignAiOdds.WinChance(CampaignAiSupport.ForceAt(strong, at, sim.Armies, 1914), null, verdun);
        Assert.True(both >= alone + 20, $"{alone} -> {both}");
        weak.WorldPos = new SectorPoint(at.X + 15f, at.Z);
        if (alone < CampaignAiOdds.MinAttackChance)
            Assert.NotNull(CampaignAiSupport.StagingPoint(weak, sim.Armies, sim.Provinces, 1914));
    }
}
