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
        state.AddBundle(Alliance.CentralPowers, new ResourceBundle(250, 40, 30, 20, 50, 35));
        sim.Provinces.GetCity("verdun").OwnerFaction = CampaignFaction.Germany;
        sim.Armies[0].Regiments[0].CurrentModels = 11;
        sim.Armies[0].FreeMp = 8.5f;

        string json = CampaignPersistence.ToJson(state, sim);

        var loadedState = new GameState();
        var loadedSim = CampaignPersistence.LoadFromJson(json, loadedState);

        Assert.True(loadedState.CampaignActive);
        Assert.Equal(Alliance.CentralPowers, loadedState.PlayerAlliance);
        Assert.Equal(2, loadedState.Turn);
        Assert.Equal(state.GetResources(Alliance.CentralPowers), loadedState.GetResources(Alliance.CentralPowers));
        Assert.Equal(CampaignFaction.Germany, loadedSim.Provinces.GetCity("verdun").OwnerFaction);
        Assert.Equal(sim.Armies.Count, loadedSim.Armies.Count);
        Assert.Equal(11, loadedSim.Armies[0].Regiments[0].CurrentModels);
        Assert.Equal(8.5f, loadedSim.Armies[0].FreeMp);
    }

    [Fact]
    public void Campaign_ReinforceAndMergeArmies_WorkAsExpected()
    {
        var state = new GameState();
        state.StartNewCampaign(Alliance.Entente);
        var sim = new CampaignSim(state);

        // Damage a regiment in 1st French Army (verdun, Entente-owned) and reinforce it
        var fr = sim.ArmyById("ent_1")!;
        fr.Regiments[0].CurrentModels = 10;
        int reinforced = sim.TryReinforceArmy(fr.Id);
        Assert.Equal(1, reinforced);
        Assert.Equal(fr.Regiments[0].Definition.ModelCount, fr.Regiments[0].CurrentModels);

        // Position BEF near Verdun and merge into 1st French Army
        var gb = sim.ArmyById("ent_2")!;
        gb.WorldPos = new SectorPoint(fr.WorldPos.X + 2f, fr.WorldPos.Z);
        Assert.True(sim.TryMergeArmies("ent_2", "ent_1"));
        Assert.Null(sim.ArmyById("ent_2"));
        Assert.Equal(8, fr.Regiments.Count);
    }

    [Fact]
    public void Campaign_DetectsVictoryWhen75PercentEnemyStartingCitiesCaptured_Entente()
    {
        var state = new GameState();
        state.StartNewCampaign(Alliance.Entente);
        var sim = new CampaignSim(state);

        // Turn 1 starting state should never trigger immediate victory
        sim.CheckCampaignVictory();
        Assert.False(sim.IsCampaignOver);

        int need = CampaignSim.EnemyCitiesRequiredToWin(Alliance.Entente);
        var cpCities = sim.Provinces.Cities
            .Where(c => FactionInfo.AllianceOf(c.Def.DefaultFaction) == Alliance.CentralPowers)
            .ToList();

        foreach (var c in cpCities.Take(need - 1))
            c.OwnerFaction = CampaignFaction.France;
        sim.CheckCampaignVictory();
        Assert.False(sim.IsCampaignOver);

        cpCities[need - 1].OwnerFaction = CampaignFaction.France;
        sim.CheckCampaignVictory();
        Assert.True(sim.IsCampaignOver);
        Assert.Equal(Alliance.Entente, sim.Winner);
    }

    [Fact]
    public void Campaign_DetectsVictoryWhen75PercentEnemyStartingCitiesCaptured_CentralPowers()
    {
        var state = new GameState();
        state.StartNewCampaign(Alliance.CentralPowers);
        var sim = new CampaignSim(state);

        int need = CampaignSim.EnemyCitiesRequiredToWin(Alliance.CentralPowers);
        var entCities = sim.Provinces.Cities
            .Where(c => FactionInfo.AllianceOf(c.Def.DefaultFaction) == Alliance.Entente)
            .ToList();

        foreach (var c in entCities.Take(need - 1))
            c.OwnerFaction = CampaignFaction.Germany;
        sim.CheckCampaignVictory();
        Assert.False(sim.IsCampaignOver);

        entCities[need - 1].OwnerFaction = CampaignFaction.Germany;
        sim.CheckCampaignVictory();
        Assert.True(sim.IsCampaignOver);
        Assert.Equal(Alliance.CentralPowers, sim.Winner);
    }
}
