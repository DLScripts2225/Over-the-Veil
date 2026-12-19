using OverTheVeil.Campaign;
using OverTheVeil.Core;
using Xunit;

namespace OverTheVeil.Tests;

public sealed class CampaignMapTests
{
    [Fact]
    public void AllSettlements_AreOnLand_ValidProvince_UniqueIds_AndConnected()
    {
        var cities = EuropeMapData.Cities;
        Assert.Equal(38, cities.Count);
        Assert.Equal(cities.Count, cities.Select(c => c.Id).Distinct().Count());

        var provIds = EuropeMapData.Provinces.Select(p => p.Id).ToHashSet();
        var cityIds = cities.Select(c => c.Id).ToHashSet();

        foreach (var c in cities)
        {
            Assert.True(EuropeMapData.IsLand(c.X, c.Z), $"City '{c.Name}' ({c.Id}) at ({c.X}, {c.Z}) is in the sea!");
            Assert.Contains(c.ProvinceId, provIds);
            if (c.IsCapital)
                Assert.Equal(SettlementTier.Capital, c.Tier);
        }

        // Verify all road links reference valid cities
        foreach (var (a, b) in EuropeMapData.RoadLinks)
        {
            Assert.Contains(a, cityIds);
            Assert.Contains(b, cityIds);
        }

        // Verify every settlement appears in at least one RoadLink
        var connected = new HashSet<string>();
        foreach (var (a, b) in EuropeMapData.RoadLinks)
        {
            connected.Add(a);
            connected.Add(b);
        }
        foreach (var c in cities)
            Assert.Contains(c.Id, connected);
    }

    [Fact]
    public void AllNineNewStrategicSettlements_ExistWithApprovedTiers()
    {
        var expected = new (string Id, SettlementTier Tier)[]
        {
            ("dover", SettlementTier.Town),
            ("edinburgh", SettlementTier.MajorCity),
            ("amiens", SettlementTier.MajorCity),
            ("reims", SettlementTier.Town),
            ("namur", SettlementTier.Town),
            ("cologne", SettlementTier.MajorCity),
            ("dresden", SettlementTier.MajorCity),
            ("krakow", SettlementTier.MajorCity),
            ("graz", SettlementTier.Town),
        };

        foreach (var (id, tier) in expected)
        {
            var c = EuropeMapData.GetCity(id);
            Assert.Equal(tier, c.Tier);
            Assert.True(EuropeMapData.IsLand(c.X, c.Z), $"{id} should be on land.");
        }
    }

    [Fact]
    public void TerritoryOwnership_ImmediatelyFollowsNearestSettlementOwner()
    {
        var state = new GameState();
        state.StartNewCampaign(Alliance.Entente);
        var sim = new CampaignSim(state);

        var reims = sim.Provinces.GetCity("reims");
        Assert.Equal(CampaignFaction.France, reims.OwnerFaction);
        Assert.True(sim.Provinces.ControlsEntireProvince("fr_north", Alliance.Entente));

        // Simulate capture of Reims -> nearest settlement lookup immediately reports German owner
        reims.OwnerFaction = CampaignFaction.Germany;
        Assert.False(sim.Provinces.ControlsEntireProvince("fr_north", Alliance.Entente));
        Assert.Equal(CampaignFaction.Germany, sim.Provinces.GetCity(EuropeMapData.NearestCity(reims.Def.X, reims.Def.Z).Id).OwnerFaction);
    }
}
