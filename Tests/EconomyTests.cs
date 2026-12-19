using OverTheVeil.Campaign;
using OverTheVeil.Core;
using Xunit;

namespace OverTheVeil.Tests;

public sealed class EconomyTests
{
    [Fact]
    public void QueueBuilding_CompletesAfterBuildTurns_AndIncreasesOutput()
    {
        var state = new GameState();
        state.StartNewCampaign(Alliance.Entente);
        var sim = new CampaignSim(state);

        var netBefore = sim.Economy.CalculateNetIncome(Alliance.Entente, sim.Provinces, sim.Armies, 600);
        Assert.True(sim.TryQueueBuilding("paris", BuildingType.CivicPropaganda));
        Assert.Single(sim.Provinces.GetCity("paris").BuildQueue);

        sim.EndTurn();
        Assert.Empty(sim.Provinces.GetCity("paris").BuildQueue);
        Assert.Contains(sim.Provinces.GetCity("paris").Buildings, b => b.Type == BuildingType.CivicPropaganda);

        var netAfter = sim.Economy.CalculateNetIncome(Alliance.Entente, sim.Provinces, sim.Armies, 600);
        Assert.True(netAfter.Treasury > netBefore.Treasury);
    }

    [Fact]
    public void ProvincialEdict_RequiresFullProvinceControl()
    {
        var state = new GameState();
        state.StartNewCampaign(Alliance.Entente);
        var sim = new CampaignSim(state);

        // Entente controls all of Northern France (paris, lille, verdun)
        Assert.True(sim.Provinces.TrySetEdict("fr_north", ProvincialEdict.WarBonds, Alliance.Entente));
        // Entente does NOT control Rhineland & Bavaria
        Assert.False(sim.Provinces.TrySetEdict("de_west", ProvincialEdict.WarBonds, Alliance.Entente));
    }
}
