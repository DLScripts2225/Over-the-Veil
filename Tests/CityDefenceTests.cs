using OverTheVeil.Battle;
using OverTheVeil.Battle.Playtest;
using OverTheVeil.Campaign;
using OverTheVeil.Core;
using Xunit;

namespace OverTheVeil.Tests;

/// <summary>An army in its own city fights beside the garrison, and every battle uses one set of rules.</summary>
public sealed class CityDefenceTests
{
    private static SectorPoint At(string id)
    {
        var c = EuropeMapData.GetCity(id);
        return new SectorPoint(c.X, c.Z);
    }

    /// <summary>The 1st French Army beside Essen, with no German army near.</summary>
    private static (CampaignSim Sim, Army French) BeforeEssen()
    {
        var state = new GameState();
        state.StartNewCampaign(Alliance.Entente);
        var sim = new CampaignSim(state);
        sim.Armies.RemoveAll(a => a.Owner == Alliance.CentralPowers);
        var french = sim.ArmyById("ent_1")!;
        french.WorldPos = At("liege");
        return (sim, french);
    }

    private static Army PutInEssen(CampaignSim sim, params Regiment[] regiments)
    {
        var army = new Army("cp_test", "Test Army", Alliance.CentralPowers, Nation.Germany, "essen");
        army.Regiments.AddRange(regiments);
        sim.Armies.Add(army);
        return army;
    }

    [Theory]
    [InlineData(ArmyFatigue.Fresh)]
    [InlineData(ArmyFatigue.Exhausted)]
    public void ASmallArmyInACity_NeverMakesItEasierToTake(ArmyFatigue fatigue)
    {
        var (sim, french) = BeforeEssen();
        var alone = sim.ForecastAttack(french, At("essen"))!;
        var army = PutInEssen(sim, new Regiment("ah_landwehr", 10));
        army.CarriedMunitions = 0;
        army.RestoreState(fatigue, false, "essen");
        var together = sim.ForecastAttack(french, At("essen"))!;

        Assert.Equal(alone.Defender.TotalModels + 10, together.Defender.TotalModels);
        Assert.True(together.Odds.WinChancePercent <= alone.Odds.WinChancePercent);
        Assert.Equal(alone.Odds.FortLevel, together.Odds.FortLevel);
        // The campaign AI judges the city by the same defenders.
        Assert.Equal(sim.EstimateCombatOdds(french, army, "essen").WinChancePercent,
            CampaignAiOdds.WinChance(french, army, sim.Provinces.GetCity("essen")));
    }

    [Fact]
    public void AFullArmyInACity_LeavesTheGarrisonInReserve()
    {
        var (sim, french) = BeforeEssen();
        int garrison = CampaignSim.BuildGarrisonArmy(sim.Provinces.GetCity("essen")).Regiments.Count;
        PutInEssen(sim, Enumerable.Range(0, Army.MaxRegiments).Select(_ => new Regiment("de_infanterie")).ToArray());
        Assert.Equal(MoveOutcome.BattlePending, sim.TryMoveFreeRoam(french.Id, At("essen")));

        var setup = sim.CreateBattleSetup();
        Assert.Equal(Army.MaxRegiments, setup.DefenderRegiments.Count);
        Assert.Equal(garrison, setup.DefenderReserves!.Count);
        Assert.Equal(sim.PendingDefenders().TotalModels, setup.DefenderMen);
    }

    [Fact]
    public void Losses_ReachBothTheArmyAndTheGarrison()
    {
        var (sim, french) = BeforeEssen();
        var army = PutInEssen(sim, new Regiment("de_infanterie"), new Regiment("de_infanterie"));
        sim.TryMoveFreeRoam(french.Id, At("essen"));
        var force = sim.PendingDefenders();
        var left = force.Regiments.Select((r, i) => i < 2 ? 0 : r.CurrentModels / 2).ToList();

        sim.ApplyBattleOutcome(new BattleOutcome(false, french.Regiments.Select(r => r.CurrentModels).ToList(), left));

        Assert.DoesNotContain(army, sim.Armies); // wiped out, although its side held the city
        Assert.DoesNotContain(sim.Armies, a => a.IsGarrison);
        Assert.Equal(Alliance.CentralPowers, sim.Provinces.GetCity("essen").OwnerAlliance);
        Assert.InRange(sim.Provinces.GetCity("essen").GarrisonHealthRatio, 0.4f, 0.6f);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void AutoResolve_LeavesNoGarrisonBehind_AndTakesNoShellsFromTheCity(int regiments)
    {
        var (sim, french) = BeforeEssen();
        var army = PutInEssen(sim, Enumerable.Range(0, regiments).Select(_ => new Regiment("de_infanterie")).ToArray());
        army.CarriedMunitions = 10;
        sim.TryMoveFreeRoam(french.Id, At("essen"));
        var result = sim.ResolvePendingAuto();

        Assert.Null(sim.PendingClash);
        Assert.DoesNotContain(sim.Armies, a => a.IsGarrison);
        Assert.InRange(army.CarriedMunitions, 0, 10);
        Assert.All(army.Regiments, r => Assert.False(r.IsDestroyed));
        Assert.Equal(result.AttackerWon, sim.Provinces.GetCity("essen").OwnerAlliance == Alliance.Entente);
    }

    [Fact]
    public void ASavedAssaultOnAnArmyInItsCity_KeepsTheGarrisonAfterLoading()
    {
        var state = new GameState();
        state.StartNewCampaign(Alliance.Entente);
        var sim = new CampaignSim(state);
        sim.TryMoveFreeRoam("ent_1", At("metz"));
        Assert.True(sim.PendingClash!.IsCityAssault);

        var loaded = CampaignPersistence.LoadFromJson(CampaignPersistence.ToJson(state, sim), new GameState());
        Assert.True(loaded.PendingDefenders().TotalModels > loaded.ArmyById(loaded.PendingClash!.DefenderArmyId)!.TotalModels);
        Assert.Equal(sim.PendingDefenders().TotalModels, loaded.PendingDefenders().TotalModels);
        Assert.Equal(sim.EstimatePendingOdds().WinChancePercent, loaded.EstimatePendingOdds().WinChancePercent);
    }

    [Fact]
    public void BattleOutcome_CountsReserves_CalledUpOrNot()
    {
        var line = new[] { new BattleRegimentSpec("de_infanterie", 28) };
        var reserves = new[] { new BattleRegimentSpec("de_infanterie", 20), new BattleRegimentSpec("ah_landwehr", 12) };
        var sim = new BattleSim(new BattleSetup("t", "T", Alliance.Entente, Alliance.CentralPowers,
            new[] { new BattleRegimentSpec("fr_poilu", 28) }, line, null, DefenderReserves: reserves, BattleSeed: 3));
        sim.AiOverride = (_, _) => { };

        var called = sim.TryDeployReserve(Alliance.CentralPowers, sim.Reserves[0].Id)!;
        Assert.Same(called, sim.Reserves[0].Squad);
        Assert.Equal(new[] { 28, 20, 12 }, sim.BuildOutcome().DefenderSurvivingModels);
    }

    [Fact]
    public void TheCampaignBattle_AndThePlaytestTool_UseTheSameRules()
    {
        var (sim, french) = BeforeEssen();
        sim.TryMoveFreeRoam(french.Id, At("essen"));
        var played = new BattleSim(sim.CreateBattleSetup());

        var cfg = new PlaytestConfig("entente_small", "central_small");
        var tested = PlaytestRunner.CreateSim(cfg, ArmyPresets.Parse(cfg.ArmyA), ArmyPresets.Parse(cfg.ArmyB), 0);
        Assert.Equal(new BattleRulesConfig(), played.Rules);
        Assert.Equal(played.Rules, tested.Rules);

        var other = new BattleRulesConfig(FrontSectorCaptureSeconds: 12f);
        Assert.Equal(other, PlaytestRunner.CreateSim(cfg with { Rules = other }, ArmyPresets.Parse(cfg.ArmyA), ArmyPresets.Parse(cfg.ArmyB), 0).Rules);
    }

    /// <summary>Attacker wins measured in 840 battles a row on maps the odds were not fitted to (all seven balance pairs).</summary>
    [Theory]
    [InlineData(0, 0.8f, 16.5)]
    [InlineData(0, 1f, 42.9)]
    [InlineData(0, 1.25f, 78.8)]
    [InlineData(1, 1f, 36.0)]
    [InlineData(1, 1.25f, 71.9)]
    [InlineData(2, 1f, 34.0)]
    [InlineData(2, 1.25f, 65.7)]
    [InlineData(3, 0.8f, 10.8)]
    [InlineData(3, 1f, 30.7)]
    [InlineData(3, 1.25f, 62.7)]
    [InlineData(4, 1f, 28.2)]
    [InlineData(4, 1.25f, 58.0)]
    public void ShownOdds_AreWithinFivePointsOfMeasuredBattles(int fort, float strength, double measured)
    {
        static Army Make(IEnumerable<BattleRegimentSpec> specs)
        {
            var army = new Army("a", "A", Alliance.Entente, Nation.France, "metz");
            army.Regiments.AddRange(specs.Select(s => new Regiment(s.UnitId, s.ModelCount)));
            return army;
        }

        double shown = ArmyPresets.BalancePairs.Average(pair =>
        {
            var (e, c) = (ArmyPresets.Parse(pair.Entente), ArmyPresets.Parse(pair.Central));
            var (a1, d1) = ArmyPresets.MatchPower(e, c, strength);
            var (a2, d2) = ArmyPresets.MatchPower(c, e, strength);
            return (AutoResolve.EstimateOdds(Make(a1), Make(d1), fort).WinChancePercent
                + AutoResolve.EstimateOdds(Make(a2), Make(d2), fort).WinChancePercent) / 2.0;
        });
        Assert.InRange(shown, measured - 5, measured + 5);
    }

    [Fact]
    public void TheBattleScreen_HasNoRulesOfItsOwn()
    {
        string dir = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(dir, "project.godot"))) dir = Path.GetDirectoryName(dir)!;
        foreach (var file in Directory.GetFiles(Path.Combine(dir, "Scripts", "Battle"), "BattleScreen*.cs"))
            Assert.DoesNotContain("new BattleRulesConfig", File.ReadAllText(file));
    }
}
