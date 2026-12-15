using OverTheVeil.Campaign;
using OverTheVeil.Core;
using Xunit;

namespace OverTheVeil.Tests;

public sealed class CampaignPersistenceTests
{
    [Fact]
    public void SaveAndLoad_RoundTripsFullCampaignState()
    {
        var state = new GameState();
        state.StartNewCampaign(Alliance.CentralPowers);
        var sim = new CampaignSim(state);
        state.AdvanceTurn();
        state.AddResources(Alliance.CentralPowers, 250, 35);
        sim.Sectors.Get("marne").Owner = Alliance.CentralPowers;
        sim.Armies[0].Regiments[0].CurrentModels = 11;
        sim.Armies[0].MovementPoints = 1;

        string json = CampaignPersistence.ToJson(state, sim);

        var loadedState = new GameState();
        var loadedSim = CampaignPersistence.LoadFromJson(json, loadedState);

        Assert.True(loadedState.CampaignActive);
        Assert.Equal(Alliance.CentralPowers, loadedState.PlayerAlliance);
        Assert.Equal(2, loadedState.Turn);
        Assert.Equal(state.Requisition(Alliance.CentralPowers), loadedState.Requisition(Alliance.CentralPowers));
        Assert.Equal(state.Aether(Alliance.CentralPowers), loadedState.Aether(Alliance.CentralPowers));
        Assert.Equal(Alliance.CentralPowers, loadedSim.Sectors.Get("marne").Owner);
        Assert.Equal(sim.Armies.Count, loadedSim.Armies.Count);
        Assert.Equal(11, loadedSim.Armies[0].Regiments[0].CurrentModels);
        Assert.Equal(1, loadedSim.Armies[0].MovementPoints);
    }

    [Fact]
    public void Campaign_ReinforceAndMergeArmies_WorkAsExpected()
    {
        var state = new GameState();
        state.StartNewCampaign(Alliance.Entente);
        var sim = new CampaignSim(state);

        // Damage a regiment in 1st French Army (champagne, Entente-owned) and reinforce it
        var fr = sim.ArmyById("ent_1")!;
        fr.Regiments[0].CurrentModels = 10;
        int reinforced = sim.TryReinforceArmy(fr.Id);
        Assert.Equal(1, reinforced);
        Assert.Equal(fr.Regiments[0].Definition.ModelCount, fr.Regiments[0].CurrentModels);

        // Move ent_2 from picardy to marne (connected to champagne), then merge into ent_1
        Assert.Equal(MoveOutcome.Moved, sim.TryMoveArmy("ent_2", "marne"));
        Assert.True(sim.TryMergeArmies("ent_2", "ent_1"));
        Assert.Null(sim.ArmyById("ent_2"));
        Assert.Equal(8, fr.Regiments.Count);
    }

    [Fact]
    public void Campaign_DetectsVictoryWhenEightSectorsHeld()
    {
        var state = new GameState();
        state.StartNewCampaign(Alliance.Entente);
        var sim = new CampaignSim(state);

        // Entente starts with 5 sectors; capture 3 more -> 8 sectors
        sim.Sectors.Get("ardennes").Owner = Alliance.Entente;
        sim.Sectors.Get("verdun").Owner = Alliance.Entente;
        sim.Sectors.Get("alsace").Owner = Alliance.Entente;
        sim.CheckCampaignVictory();

        Assert.True(sim.IsCampaignOver);
        Assert.Equal(Alliance.Entente, sim.Winner);
    }
}
