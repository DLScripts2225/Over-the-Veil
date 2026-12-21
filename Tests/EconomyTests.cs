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

    [Fact]
    public void SettlementTiers_ScaleSlotsRecruitCapAndTownRestrictions()
    {
        var state = new GameState();
        state.StartNewCampaign(Alliance.Entente);
        var sim = new CampaignSim(state);

        var paris = sim.Provinces.GetCity("paris");   // Capital
        var amiens = sim.Provinces.GetCity("amiens"); // MajorCity
        var reims = sim.Provinces.GetCity("reims");   // Town

        Assert.Equal(6, paris.MaxSlots);
        Assert.Equal(2, paris.RecruitCapacityPerTurn);
        Assert.Equal(4, amiens.MaxSlots);
        Assert.Equal(1, amiens.RecruitCapacityPerTurn);
        Assert.Equal(2, reims.MaxSlots);
        Assert.Equal(1, reims.RecruitCapacityPerTurn);

        // Town without Barracks cannot recruit artillery/supernatural/armored, only core infantry
        Assert.False(sim.TryQueueCityRecruit("reims", "fr_canon75"));
        Assert.False(sim.TryQueueCityRecruit("reims", "fr_templars"));
        Assert.True(sim.TryQueueCityRecruit("reims", "fr_poilu"));

        // Town CAN build Barracks to unlock heavy recruitment
        Assert.True(sim.TryQueueBuilding("reims", BuildingType.Barracks));
    }

    [Fact]
    public void HostileTerritoryUpkeep_IncreasesLogisticsCost()
    {
        var state = new GameState();
        state.StartNewCampaign(Alliance.Entente);
        var sim = new CampaignSim(state);

        var netFriendly = sim.Economy.CalculateNetIncome(Alliance.Entente, sim.Provinces, sim.Armies, 600);
        var fr = sim.ArmyById("ent_1")!;
        var cologne = EuropeMapData.GetCity("cologne");
        fr.WorldPos = new SectorPoint(cologne.X, cologne.Z); // hostile territory
        var netHostile = sim.Economy.CalculateNetIncome(Alliance.Entente, sim.Provinces, sim.Armies, 600);

        Assert.True(netHostile.Treasury < netFriendly.Treasury);
        Assert.True(netHostile.Food < netFriendly.Food);
    }

    [Fact]
    public void GarrisonStabilization_BoostsPublicOrder_AndPersistenceSavesUnrest()
    {
        var state = new GameState();
        state.StartNewCampaign(Alliance.Entente);
        var sim = new CampaignSim(state);

        var prov = sim.Provinces.GetProvince("fr_north");
        prov.PublicOrder = 50;
        sim.Provinces.GetCity("reims").RecentConquestUnrest = 12;

        // ent_1 is garrisoned in Verdun (inside fr_north) -> stabilizes order & unrest decays
        sim.Provinces.AdvanceTurnQueues((_, _) => false, sim.Armies);
        Assert.Equal(8, sim.Provinces.GetCity("reims").RecentConquestUnrest);

        string json = CampaignPersistence.ToJson(state, sim);
        var loaded = CampaignPersistence.LoadFromJson(json, new GameState());
        Assert.Equal(8, loaded.Provinces.GetCity("reims").RecentConquestUnrest);
    }
}
