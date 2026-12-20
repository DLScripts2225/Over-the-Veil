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
        Assert.Equal(50, cities.Count);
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

    [Fact]
    public void AllTwelveNewFrenchCities_ExistOnLand_BelongToFrance_AndAreConnected()
    {
        var ids = new[]
        {
            "brest", "rennes", "caen", "rouen", "le_mans", "nantes", "tours", "orleans", "bourges",
            "nancy", "troyes", "dijon",
        };

        var connected = new HashSet<string>();
        foreach (var (a, b) in EuropeMapData.RoadLinks)
        {
            connected.Add(a);
            connected.Add(b);
        }

        foreach (var id in ids)
        {
            var c = EuropeMapData.GetCity(id);
            Assert.Equal(CampaignFaction.France, c.DefaultFaction);
            Assert.True(EuropeMapData.IsLand(c.X, c.Z), $"{c.Name} ({id}) should be on land.");
            Assert.Contains(id, connected);
        }
    }

    [Fact]
    public void CurvedRiverSplinesAndCityPlinthFlattening_AreValid()
    {
        Assert.Equal(12, EuropeMapData.RiverPolylines.Count);
        foreach (var (_, pts) in EuropeMapData.RiverPolylines)
            Assert.True(pts.Length >= 25, "Expected Catmull-Rom subdivided river polyline.");

        // Check inland city plinth pads stay flat inside FlatR
        foreach (var c in EuropeMapData.Cities)
        {
            float flatR = c.Tier switch
            {
                SettlementTier.Capital => 0.78f,
                SettlementTier.MajorCity => 0.62f,
                _ => 0.48f,
            };
            float centerY = EuropeMapData.SampleHeight(c.X, c.Z);
            for (int i = 0; i < 8; i++)
            {
                float a = i * (MathF.Tau / 8f);
                float px = c.X + MathF.Cos(a) * (flatR * 0.90f);
                float pz = c.Z + MathF.Sin(a) * (flatR * 0.90f);
                if (!EuropeMapData.IsLand(px, pz)) continue;
                float py = EuropeMapData.SampleHeight(px, pz);
                Assert.True(MathF.Abs(py - centerY) < 0.01f,
                    $"City '{c.Name}' plinth pad not flat at angle {a:0.00}: {py} vs {centerY}");
            }
        }
    }
}
