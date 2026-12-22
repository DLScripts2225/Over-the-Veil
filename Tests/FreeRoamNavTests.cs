using OverTheVeil.Campaign;
using OverTheVeil.Core;
using Xunit;

namespace OverTheVeil.Tests;

public sealed class FreeRoamNavTests
{
    [Fact]
    public void FindPath_ParisToVerdun_ReturnsValidContinentalPath()
    {
        var nav = new FreeRoamNav();
        var paris = EuropeMapData.GetCity("paris");
        var verdun = EuropeMapData.GetCity("verdun");

        var (path, cost) = nav.FindPath(new SectorPoint(paris.X, paris.Z), new SectorPoint(verdun.X, verdun.Z));
        Assert.True(path.Count >= 2);
        Assert.True(cost > 0f && !float.IsInfinity(cost));
    }

    [Fact]
    public void FindPath_LondonToYpres_CrossesEnglishChannelViaSeaLane()
    {
        var nav = new FreeRoamNav();
        var london = EuropeMapData.GetCity("london");
        var ypres = EuropeMapData.GetCity("ypres");

        var (path, cost) = nav.FindPath(new SectorPoint(london.X, london.Z), new SectorPoint(ypres.X, ypres.Z));
        Assert.True(path.Count >= 2);
        Assert.True(cost > 0f && !float.IsInfinity(cost));
    }

    [Fact]
    public void MovementAreaShown_CostsWhatTheMarchCosts()
    {
        var nav = new FreeRoamNav();
        var london = EuropeMapData.GetCity("london");
        var from = new SectorPoint(london.X, london.Z);
        var cost = nav.CostField(from, 20f);
        int near = 0;
        foreach (var city in EuropeMapData.Cities.Where(c => c.Id != "london"))
        {
            var to = new SectorPoint(city.X, city.Z);
            float march = nav.FindPath(from, to).TotalCost, shown = cost[nav.WorldToCell(to.X, to.Z)];
            if (march > 20f) { Assert.True(float.IsInfinity(shown), city.Id); continue; }
            Assert.InRange(shown, march - 0.01f, march + 0.01f);
            near++;
        }
        Assert.True(near > 3);
        Assert.False(float.IsInfinity(cost[nav.WorldToCell(EuropeMapData.GetCity("ypres").X, EuropeMapData.GetCity("ypres").Z)])); // over the Channel
    }

    [Fact]
    public void AllCitiesAndStartingArmies_SitOnValidLand_AndPassableNavCells()
    {
        var nav = new FreeRoamNav();

        foreach (var city in EuropeMapData.Cities)
        {
            Assert.True(EuropeMapData.IsLand(city.X, city.Z), $"City '{city.Id}' at ({city.X}, {city.Z}) is not on land.");
            Assert.True(EuropeMapData.SampleHeight(city.X, city.Z) > 0.08f, $"City '{city.Id}' elevation is invalid.");
            Assert.True(nav.CostAt(city.X, city.Z) < FreeRoamNav.Impassable, $"City '{city.Id}' nav cell is impassable.");
        }

        var state = new GameState();
        state.StartNewCampaign(Alliance.Entente);
        var sim = new CampaignSim(state);
        foreach (var army in sim.Armies)
        {
            Assert.True(EuropeMapData.IsLand(army.WorldPos.X, army.WorldPos.Z), $"Army '{army.Id}' at ({army.WorldPos.X}, {army.WorldPos.Z}) is not on land.");
        }

        foreach (var lane in EuropeMapData.SeaLanes)
        {
            var a = EuropeMapData.GetCity(lane.CityA);
            var b = EuropeMapData.GetCity(lane.CityB);
            Assert.True(EuropeMapData.IsLand(a.X, a.Z));
            Assert.True(EuropeMapData.IsLand(b.X, b.Z));
        }

        var routes = new[]
        {
            ("london", "ypres"),
            ("london", "antwerp"),
            ("manchester", "dublin"),
            ("paris", "berlin"),
            ("vienna", "trieste"),
        };
        foreach (var (fromId, toId) in routes)
        {
            var a = EuropeMapData.GetCity(fromId);
            var b = EuropeMapData.GetCity(toId);
            var (path, cost) = nav.FindPath(new SectorPoint(a.X, a.Z), new SectorPoint(b.X, b.Z));
            Assert.True(path.Count >= 2 && cost > 0f && !float.IsInfinity(cost), $"No valid path from {fromId} to {toId}.");
        }
    }
}
