using OverTheVeil.Audio;
using OverTheVeil.Battle;
using OverTheVeil.Campaign;
using OverTheVeil.Core;
using Xunit;

namespace OverTheVeil.Tests;

/// <summary>The cues that events set off, and the words of the result screens.</summary>
public sealed class MomentsTests
{
    private static BattleSetup Setup(string city = "berlin", bool assault = true) => new(
        city, EuropeMapData.GetCity(city).Name, Alliance.Entente, Alliance.CentralPowers,
        [new("fr_poilu", 28), new("fr_templars", 12)], [new("de_infanterie", 28)], _ => { },
        DefenderReserves: [new("de_ironhex", 12)], IsCityAssault: assault);

    private static BattleOutcome Outcome(bool attackerWon, string reason = "Defenders Broken") => new(attackerWon, [20, 0], [5, 12], WinReason: reason);

    [Fact]
    public void Battle_CuesSectorsRoutsChargesAndPressure()
    {
        var sim = new BattleSim(Setup(), startPaused: true);
        var cues = new BattleCues(sim, Alliance.Entente);
        Assert.Empty(cues.Update(sim, 0.1f));

        var front = sim.Objectives.First(o => o.Kind == ObjectiveKind.FrontSector);
        front.Controller = Alliance.Entente;
        Assert.Contains(SoundIds.SectorTaken, cues.Update(sim, 0.1f));
        front.DefendersInZone = 1;
        Assert.Contains(SoundIds.Warning, cues.Update(sim, 0.1f));
        Assert.Empty(cues.Update(sim, 0.1f));
        front.Controller = Alliance.CentralPowers;
        Assert.Contains(SoundIds.SectorLost, cues.Update(sim, 0.1f));

        var ours = sim.Squads.First(s => s.Side == Alliance.Entente);
        ours.Stance = UnitStance.Charge;
        Assert.Contains(SoundIds.Whistle, cues.Update(sim, 0.1f));
        ours.IsRouted = true;
        Assert.Contains(SoundIds.Rout, cues.Update(sim, 0.1f));
        Assert.Empty(cues.Update(sim, 0.1f));

        Assert.False(cues.IsFighting);
        ours.FireFlashTimer = 0.1f;
        cues.Update(sim, 0.1f);
        Assert.True(cues.IsFighting);
    }

    [Fact]
    public void Report_ListsLossesPerRegiment_ReservesIncluded()
    {
        var report = BattleReport.From(Setup(), Outcome(true), Alliance.Entente);
        Assert.True(report.Won);
        Assert.Equal([8, 12], report.Ours.Regiments.Select(r => r.Lost));
        Assert.Equal([23, 0], report.Theirs.Regiments.Select(r => r.Lost));
        Assert.Equal("Berlin is yours: you gain 10 victory points.", report.Prize);
        Assert.Equal("Berlin has fallen: the enemy gains 10 victory points.", BattleReport.From(Setup(), Outcome(true), Alliance.CentralPowers).Prize);
    }

    [Fact]
    public void Report_TellsWhenNoCityChangesHands()
    {
        Assert.Equal("Berlin stays in enemy hands.", BattleReport.From(Setup(), Outcome(false), Alliance.Entente).Prize);
        Assert.Contains("No city", BattleReport.From(Setup(assault: false), Outcome(true), Alliance.Entente).Prize);
        Assert.Equal("", BattleReport.From(Setup() with { OnCompleted = null }, Outcome(true), Alliance.Entente).Prize);
    }

    [Theory]
    [InlineData("Command Trench Captured", true)]
    [InlineData("Trench Sectors Captured", true)]
    [InlineData("Defenders Broken", true)]
    [InlineData("Assault Momentum Exhausted", false)]
    [InlineData("Attackers Broken", false)]
    [InlineData("Time Expired — Line Held", false)]
    public void Report_HasASentenceForEveryEnding_OnBothSides(string reason, bool attackerWon)
    {
        foreach (var player in new[] { Alliance.Entente, Alliance.CentralPowers })
        {
            string text = BattleReport.From(Setup(), Outcome(attackerWon, reason), player).Reason;
            Assert.DoesNotContain(reason, text);
            Assert.EndsWith(".", text);
        }
    }

    [Fact]
    public void Campaign_CuesNewTurnCitiesAndTheEnd()
    {
        var state = new GameState();
        state.StartNewCampaign(Alliance.Entente);
        var sim = new CampaignSim(state);
        var cues = new CampaignCues(sim);
        Assert.Null(cues.Next(sim));

        var berlin = sim.Provinces.GetCity("berlin");
        var home = berlin.OwnerFaction;
        berlin.OwnerFaction = CampaignFaction.France;
        Assert.Equal(SoundIds.SectorTaken, cues.Next(sim));
        Assert.Null(cues.Next(sim));
        berlin.OwnerFaction = home;
        Assert.Equal(SoundIds.SectorLost, cues.Next(sim));

        sim.EndTurn();
        Assert.NotNull(cues.Next(sim)); // the clock, or something worse

        foreach (var city in sim.Provinces.Cities) city.OwnerFaction = CampaignFaction.Germany;
        sim.CheckCampaignVictory();
        Assert.Equal(SoundIds.Defeat, cues.Next(sim));
        Assert.StartsWith("The enemy has taken", sim.EndingReason());
        Assert.Null(cues.Next(sim));
    }
}
