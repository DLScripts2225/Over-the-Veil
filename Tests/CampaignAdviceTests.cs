using OverTheVeil.Campaign;
using OverTheVeil.Core;
using Xunit;

namespace OverTheVeil.Tests;

/// <summary>What the campaign screen tells the player has to be what then happens.</summary>
public sealed class CampaignAdviceTests
{
    private static (GameState State, CampaignSim Sim) NewCampaign()
    {
        var state = new GameState();
        state.StartNewCampaign(Alliance.Entente);
        return (state, new CampaignSim(state));
    }

    private static SectorPoint At(string city)
    {
        var def = EuropeMapData.GetCity(city);
        return new SectorPoint(def.X, def.Z);
    }

    [Fact]
    public void ForecastForACityWithoutAnArmy_IsTheBattleThatFollows()
    {
        var (_, sim) = NewCampaign();
        var army = sim.ArmyById("ent_1")!;
        army.WorldPos = At("liege");

        var forecast = sim.ForecastAttack(army, At("essen"));
        Assert.NotNull(forecast);
        Assert.True(forecast!.Defender.IsGarrison);
        Assert.True(forecast.ArrivesThisTurn);

        Assert.Equal(MoveOutcome.BattlePending, sim.TryMoveFreeRoam(army.Id, At("essen")));
        Assert.Equal(sim.EstimatePendingOdds().WinChancePercent, forecast.Odds.WinChancePercent);
    }

    [Fact]
    public void ForecastForAnArmy_IsTheBattleThatFollows_AndChangesNothing()
    {
        var (_, sim) = NewCampaign();
        var army = sim.ArmyById("ent_1")!;
        float mp = army.FreeMp;
        int armies = sim.Armies.Count;

        var forecast = sim.ForecastAttack(army, At("metz"));
        Assert.Equal(mp, army.FreeMp);
        Assert.Equal(armies, sim.Armies.Count);
        Assert.Null(sim.PendingClash);

        Assert.Equal(MoveOutcome.BattlePending, sim.TryMoveFreeRoam(army.Id, At("metz")));
        Assert.Equal(sim.EstimatePendingOdds().WinChancePercent, forecast!.Odds.WinChancePercent);
    }

    [Theory]
    [InlineData(80, "Decisive")]
    [InlineData(50, "Even")]
    [InlineData(20, "Desperate")]
    public void Rating_BelongsToTheSideWhoseChanceItIs(int percent, string rating) =>
        Assert.Equal(rating, AutoResolve.RatingOf(percent));

    [Fact]
    public void EdictText_NamesEveryYield()
    {
        foreach (var edict in Enum.GetValues<ProvincialEdict>())
        {
            var spec = EdictCatalog.Get(edict);
            foreach (var (name, amount) in spec.PerTurn.Parts())
                Assert.Contains($"{amount:+0;-0} {name}", spec.Describe());
        }
    }

    [Fact]
    public void UpgradeCostShown_IsWhatIsPaid()
    {
        var (state, sim) = NewCampaign();
        state.SetBundle(Alliance.Entente, new ResourceBundle(9000, 9000, 9000, 9000, 9000, 9000));
        var city = sim.Provinces.Cities.First(c => c.OwnerAlliance == Alliance.Entente
            && c.Buildings.Any(b => b.Level < BuildingCatalog.Get(b.Type).MaxLevel && c.BuildQueue.All(q => q.Type != b.Type)));
        var type = city.Buildings.First(b => b.Level < BuildingCatalog.Get(b.Type).MaxLevel).Type;
        var price = ProvinceManager.BuildCost(city, type);
        var before = state.GetResources(Alliance.Entente);

        Assert.True(price.Treasury > BuildingCatalog.Get(type).Cost.Treasury);
        Assert.True(sim.TryQueueBuilding(city.Def.Id, type));
        Assert.Equal(before - price, state.GetResources(Alliance.Entente));
    }

    [Fact]
    public void RecruitObstacle_AgreesWithRecruiting()
    {
        var (state, sim) = NewCampaign();
        foreach (var army in sim.Armies.Where(a => a.Owner == Alliance.Entente).ToList())
            foreach (var unit in UnitRoster.ForAlliance(Alliance.Entente))
            {
                bool free = sim.RecruitObstacle(army, unit) is null;
                Assert.Equal(free, sim.TryRecruit(army.Id, unit.Id));
            }

        state.SetBundle(Alliance.Entente, ResourceBundle.Zero);
        Assert.NotNull(state.GetResources(Alliance.Entente).Shortfall(new ResourceBundle(10, 0, 0, 0, 0, 0)));
    }

    [Theory]
    [InlineData(1, ArmySize.Detachment)]
    [InlineData(2, ArmySize.Detachment)]
    [InlineData(3, ArmySize.Division)]
    [InlineData(5, ArmySize.Corps)]
    [InlineData(6, ArmySize.Corps)]
    [InlineData(8, ArmySize.FieldArmy)]
    public void ArmySize_FollowsRegiments(int regiments, ArmySize size)
    {
        var army = new Army("a", "A", Alliance.Entente, Nation.Britain, "verdun");
        for (int i = 0; i < regiments; i++) army.Regiments.Add(new Regiment("gb_tommy", 6));
        Assert.Equal(size, ArmySizes.Of(army));
        Assert.Null(ArmySizes.HeaviestWeapon(army));
        Assert.InRange(ArmySizes.Health(army), 0.01f, 0.99f);
    }
}
