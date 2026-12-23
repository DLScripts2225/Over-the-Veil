using OverTheVeil.Campaign;
using OverTheVeil.Core;
using Xunit;

namespace OverTheVeil.Tests;

/// <summary>The turn report tells what happened, and nothing that did not.</summary>
public sealed class TurnReportTests
{
    private static (GameState State, CampaignSim Sim) NewCampaign()
    {
        var state = new GameState();
        state.StartNewCampaign(Alliance.Entente);
        return (state, new CampaignSim(state));
    }

    private static SectorPoint At(string city) => new(EuropeMapData.GetCity(city).X, EuropeMapData.GetCity(city).Z);

    [Fact]
    public void Report_TellsOfRecruitsBuildingsAndEnemyMarches()
    {
        var (state, sim) = NewCampaign();
        state.AddBundle(Alliance.Entente, new ResourceBundle(3000, 3000, 3000, 3000, 3000, 3000));
        Assert.True(sim.TryQueueCityRecruit("paris", "fr_poilu"));
        Assert.True(sim.TryQueueBuilding("paris", BuildingType.Barracks));
        var news = new List<TurnNews>();
        for (int i = 0; i < 4; i++)
        {
            if (sim.PendingClash is not null) sim.ResolvePendingAuto();
            var before = sim.ArmiesOf(Alliance.CentralPowers).ToDictionary(a => a.Id, a => a.WorldPos);
            sim.EndTurn();
            Assert.Equal(state.Turn, sim.Report!.Turn);
            int moved = sim.ArmiesOf(Alliance.CentralPowers).Count(a => a.Id != sim.PendingClash?.AttackerArmyId && before.TryGetValue(a.Id, out var was) && was.DistanceTo(a.WorldPos) > 1f);
            Assert.Equal(moved, sim.Report.News.Count(n => n.Kind == TurnNewsKind.EnemyMarch));
            news.AddRange(sim.Report.News);
        }
        Assert.Contains(news, n => n.Kind == TurnNewsKind.Arrival && n.Text.Contains("Poilu") && n.Where == At("paris"));
        Assert.Contains(news, n => n.Kind == TurnNewsKind.Building && n.Text.Contains("Barracks"));
    }

    [Fact]
    public void Hunger_IsReportedWithTheMenItTook()
    {
        var (state, sim) = NewCampaign();
        state.SetBundle(Alliance.Entente, state.GetResources(Alliance.Entente) with { Food = 0 });
        for (int i = 0; i < 80; i++) sim.ArmyById("ent_1")!.Regiments.Add(new Regiment("fr_poilu")); // far too many mouths
        foreach (var enemy in sim.ArmiesOf(Alliance.CentralPowers).ToList()) sim.Armies.Remove(enemy);
        int before = sim.ArmiesOf(Alliance.Entente).Sum(a => a.TotalModels);
        sim.EndTurn();
        int lost = before - sim.ArmiesOf(Alliance.Entente).Sum(a => a.TotalModels);
        Assert.Contains(sim.Report!.News, n => n.Kind == TurnNewsKind.Hunger && n.Text.Contains($"{lost} men"));
    }

    [Fact]
    public void BattleTheEnemyBrought_IsToldOnceFought_ButNotAfterTheReportIsPutAway()
    {
        foreach (bool putAway in new[] { false, true })
        {
            var (_, sim) = NewCampaign();
            for (int i = 0; i < 30 && sim.PendingClash is null && !sim.IsCampaignOver; i++) sim.EndTurn();
            Assert.NotNull(sim.PendingClash);
            Assert.Single(sim.Report!.News, n => n.Kind == TurnNewsKind.Battle);
            if (putAway) sim.Report.Close();
            sim.ResolvePendingAuto();
            var battle = Assert.Single(sim.Report.News, n => n.Kind == TurnNewsKind.Battle);
            Assert.Equal(!putAway, battle.Text == sim.LastLog);
        }
    }

    [Fact]
    public void NextArmy_SkipsTheSpent_AndGoesRound()
    {
        var (_, sim) = NewCampaign();
        var selection = new CampaignSelectionState();
        Assert.Equal("ent_1", selection.NextArmy(sim, Alliance.Entente)!.Id);
        selection.LeftClickArmy(sim, Alliance.Entente, "ent_1");
        Assert.Equal("ent_2", selection.NextArmy(sim, Alliance.Entente)!.Id);
        sim.ArmyById("ent_2")!.Entrench();
        Assert.Equal("ent_1", selection.NextArmy(sim, Alliance.Entente)!.Id);
        sim.ArmyById("ent_1")!.Entrench();
        Assert.Equal("ent_2", selection.NextArmy(sim, Alliance.Entente)!.Id);
        Assert.Empty(sim.ArmiesAbleToMarch(Alliance.Entente));
    }
}
