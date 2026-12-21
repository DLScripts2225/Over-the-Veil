using OverTheVeil.Campaign;
using OverTheVeil.Core;
using Xunit;

namespace OverTheVeil.Tests;

public sealed class CampaignSimTests
{
    [Fact]
    public void MoveIntoEnemyArmy_CreatesPendingClash_AndAutoResolveClearsIt()
    {
        var state = new GameState();
        state.StartNewCampaign(Alliance.Entente);
        var sim = new CampaignSim(state);

        // 1st French Army starts at Verdun; 4th German Army starts at Metz (just across the border)
        var metz = EuropeMapData.GetCity("metz");
        var outcome = sim.TryMoveFreeRoam("ent_1", new SectorPoint(metz.X, metz.Z));
        Assert.Equal(MoveOutcome.BattlePending, outcome);
        Assert.NotNull(sim.PendingClash);

        var res = sim.ResolvePendingAuto();
        Assert.Null(sim.PendingClash);
        Assert.True(res.AttackerLosses >= 0 && res.DefenderLosses >= 0);
    }

    [Fact]
    public void EndTurn_AdvancesTurnAndGrantsMultiResourceIncome()
    {
        var state = new GameState();
        state.StartNewCampaign(Alliance.Entente);
        var sim = new CampaignSim(state);
        var before = state.GetResources(Alliance.Entente);

        sim.EndTurn();
        var after = state.GetResources(Alliance.Entente);
        Assert.Equal(2, state.Turn);
        Assert.True(after.Treasury > before.Treasury);
        Assert.True(after.Food > before.Food);
        Assert.True(after.Munitions > before.Munitions);
    }

    [Fact]
    public void MoveOntoUndefendedEnemyCity_TriggersGarrisonClash_AndCaptureAppliesUnrest()
    {
        var state = new GameState();
        state.StartNewCampaign(Alliance.Entente);
        var sim = new CampaignSim(state);

        // Essen has no standing field army at start, but triggers an automatic city garrison defense!
        var essen = EuropeMapData.GetCity("essen");
        var liege = EuropeMapData.GetCity("liege");
        var fr = sim.ArmyById("ent_1")!;
        fr.WorldPos = new SectorPoint(liege.X, liege.Z);

        var outcome = sim.TryMoveFreeRoam("ent_1", new SectorPoint(essen.X, essen.Z));
        Assert.Equal(MoveOutcome.BattlePending, outcome);
        Assert.NotNull(sim.PendingClash);
        var garrison = sim.ArmyById(sim.PendingClash!.DefenderArmyId);
        Assert.NotNull(garrison);
        Assert.True(garrison!.IsGarrison);

        // Win the siege tactically -> city flips immediately, unrest applies, ephemeral garrison removed
        sim.ApplyBattleOutcome(new BattleOutcome(
            AttackerWon: true,
            AttackerSurvivingModels: fr.Regiments.Select(r => r.CurrentModels).ToList(),
            DefenderSurvivingModels: garrison.Regiments.Select(_ => 0).ToList()));

        Assert.Null(sim.PendingClash);
        Assert.DoesNotContain(sim.Armies, a => a.IsGarrison);
        var essenState = sim.Provinces.GetCity("essen");
        Assert.Equal(Alliance.Entente, essenState.OwnerAlliance);
        Assert.Equal(18, essenState.RecentConquestUnrest);
        Assert.True(sim.Provinces.GetProvince("de_west").PublicOrder < 75);
    }

    [Theory]
    [InlineData(18, 24)] // ~0.75x
    [InlineData(24, 24)] // 1.0x
    [InlineData(36, 24)] // 1.5x
    public void AutoResolve_MatchesOddsCardWithinFourPoints(int atkModels, int defModels)
    {
        Army MakeArmy(Alliance side, int models)
        {
            var army = new Army("t_" + side, "Test", side,
                side == Alliance.Entente ? Nation.Britain : Nation.Germany, "verdun")
            { CarriedMunitions = 100 };
            army.Regiments.Add(new Regiment("gb_tommy", models));
            return army;
        }

        var card = AutoResolve.EstimateOdds(MakeArmy(Alliance.Entente, atkModels), MakeArmy(Alliance.CentralPowers, defModels));
        var rng = new Random(12345 + atkModels * 17);
        const int trials = 2000;
        int wins = 0;
        for (int i = 0; i < trials; i++)
        {
            var res = AutoResolve.Resolve(MakeArmy(Alliance.Entente, atkModels), MakeArmy(Alliance.CentralPowers, defModels), rng);
            if (res.AttackerWon) wins++;
        }
        float measuredPct = wins * 100f / trials;
        Assert.InRange(measuredPct, card.WinChancePercent - 4f, card.WinChancePercent + 4f);
    }

    [Fact]
    public void CampaignAi_StillAttacksWithUpdatedAutoResolve()
    {
        var state = new GameState();
        state.StartNewCampaign(Alliance.Entente);
        var sim = new CampaignSim(state);
        int startCitiesEntente = sim.Provinces.Cities.Count(c => c.OwnerAlliance == Alliance.Entente);
        int startCitiesCentral = sim.Provinces.Cities.Count(c => c.OwnerAlliance == Alliance.CentralPowers);
        int startArmies = sim.Armies.Count;

        for (int t = 0; t < 5; t++)
            sim.EndTurn();

        bool foughtOrCaptured = sim.PendingClash is not null
            || sim.Provinces.Cities.Count(c => c.OwnerAlliance == Alliance.Entente) != startCitiesEntente
            || sim.Provinces.Cities.Count(c => c.OwnerAlliance == Alliance.CentralPowers) != startCitiesCentral
            || sim.Armies.Count != startArmies
            || sim.Armies.Any(a => a.Owner == Alliance.CentralPowers && a.Regiments.Any(r => r.CurrentModels < r.Definition.ModelCount));
        Assert.True(foughtOrCaptured, "Expected campaign AI to initiate attacks within 5 turns.");
    }
}
