using System.Globalization;
using OverTheVeil.Campaign;
using OverTheVeil.Core;
using Xunit;

namespace OverTheVeil.Tests;

public sealed class WarCalendarTests
{
    private static (GameState State, CampaignSim Sim) CampaignAtTurn(int turn)
    {
        var state = new GameState();
        state.StartNewCampaign(Alliance.Entente);
        while (state.Turn < turn) state.AdvanceTurn();
        return (state, new CampaignSim(state));
    }

    [Fact]
    public void Turns1To60_MatchDateTable()
    {
        var table = new (int Year, string Months)[]
        {
            (1914, "Aug Sep Oct Nov"),
            (1915, "Jan Feb Mar May Jun Jul Sep Oct Nov"),
            (1916, "Jan Feb Mar Apr Jun Jul Aug Oct Nov Dec"),
            (1917, "Feb Mar Apr Jun Jul Aug Sep Nov Dec"),
            (1918, "Jan Mar Apr May Jul Aug Sep Nov Dec"),
            (1919, "Jan Feb Apr May Jun Aug Sep Oct Dec"),
            (1920, "Jan Feb Apr May Jun Jul Sep Oct Nov"),
            (1921, "Jan"),
        };
        var expected = table.SelectMany(r => r.Months.Split(' ').Select(m => $"{m} {r.Year}")).ToList();

        Assert.Equal(60, expected.Count);
        Assert.Equal(expected, Enumerable.Range(1, 60).Select(t => WarCalendar.FromTurn(t).Label));
    }

    [Fact]
    public void EachTurn_AdvancesOneOrTwoMonths()
    {
        static int Months(int turn)
        {
            var d = WarCalendar.FromTurn(turn);
            return d.Year * 12 + d.Month;
        }

        for (int t = 1; t < 100; t++)
            Assert.InRange(Months(t + 1) - Months(t), 1, 2);
    }

    [Theory]
    [InlineData(int.MinValue, "Aug 1914")]
    [InlineData(-5, "Aug 1914")]
    [InlineData(0, "Aug 1914")]
    [InlineData(40, "Nov 1918")]
    [InlineData(41, "Dec 1918")]
    public void OutOfRangeAndArmisticeTurns(int turn, string label) =>
        Assert.Equal(label, WarCalendar.FromTurn(turn).Label);

    [Fact]
    public void HugeTurn_DoesNotOverflow()
    {
        var d = WarCalendar.FromTurn(int.MaxValue);
        Assert.InRange(d.Month, 1, 12);
        Assert.True(d.Year > 1914);
    }

    [Theory]
    [InlineData(1900, WarPhase.EarlyWar)]
    [InlineData(1914, WarPhase.EarlyWar)]
    [InlineData(1915, WarPhase.Stalemate)]
    [InlineData(1916, WarPhase.Attrition)]
    [InlineData(1917, WarPhase.Crisis)]
    [InlineData(1918, WarPhase.LateWar)]
    [InlineData(1920, WarPhase.LateWar)]
    public void PhaseFollowsYear(int year, WarPhase phase)
    {
        Assert.Equal(phase, WarCalendar.PhaseOf(year));
        Assert.Equal(phase, new WarDate(1, year).Phase);
    }

    [Fact]
    public void Label_StaysEnglish_UnderOtherCulture()
    {
        var old = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            Assert.Equal("Oct 1916", WarCalendar.FromTurn(21).Label);
        }
        finally { CultureInfo.CurrentCulture = old; }
    }

    [Fact]
    public void BattleSetup_DefaultsTo1914WithoutLabel()
    {
        var none = Array.Empty<BattleRegimentSpec>();
        var setup = new BattleSetup("verdun", "Verdun", Alliance.Entente, Alliance.CentralPowers, none, none, null);
        Assert.Equal(1914, setup.WarYear);
        Assert.Equal("", setup.DateLabel);
    }

    [Fact]
    public void CampaignBattle_CarriesDate()
    {
        var (_, sim) = CampaignAtTurn(21);
        var metz = EuropeMapData.GetCity("metz");
        Assert.Equal(MoveOutcome.BattlePending, sim.TryMoveFreeRoam("ent_1", new SectorPoint(metz.X, metz.Z)));

        var setup = sim.CreateBattleSetup();
        Assert.Equal(1916, setup.WarYear);
        Assert.Equal("Oct 1916", setup.DateLabel);
    }

    [Theory]
    [InlineData(40, false)]
    [InlineData(59, false)]
    [InlineData(60, true)]
    public void Campaign_EndsAtTurn60_WithoutOutrightWinner(int turn, bool over)
    {
        var (_, sim) = CampaignAtTurn(turn);
        sim.CheckCampaignVictory();
        Assert.Equal(over, sim.IsCampaignOver);
        Assert.Equal(over, sim.Winner is not null);
    }

    [Fact]
    public void SaveInProgressAtTurn39_PlaysPastTurn40()
    {
        var (state, sim) = CampaignAtTurn(39);
        var loadedState = new GameState();
        var loaded = CampaignPersistence.LoadFromJson(CampaignPersistence.ToJson(state, sim), loadedState);

        for (int i = 0; i < 2; i++)
        {
            loaded.EndTurn();
            if (loaded.PendingClash is not null) loaded.ResolvePendingAuto();
        }
        Assert.Equal(41, loadedState.Turn);
        Assert.False(loaded.IsCampaignOver);
    }

    [Fact]
    public void SaveEndedAtTurn40_StaysEnded()
    {
        var (state, sim) = CampaignAtTurn(40);
        sim.RestoreMeta(true, Alliance.CentralPowers, 3, 1, 5, "", null);
        var loadedState = new GameState();
        var loaded = CampaignPersistence.LoadFromJson(CampaignPersistence.ToJson(state, sim), loadedState);

        loaded.EndTurn();
        Assert.Equal(40, loadedState.Turn);
        Assert.True(loaded.IsCampaignOver);
        Assert.Equal(Alliance.CentralPowers, loaded.Winner);
    }

    [Fact]
    public void SaveLoad_KeepsDate_WithoutNewSaveFields()
    {
        var (state, sim) = CampaignAtTurn(21);
        string json = CampaignPersistence.ToJson(state, sim);
        Assert.Contains("\"Version\": 4", json);
        Assert.DoesNotContain("WarYear", json);
        Assert.DoesNotContain("DateLabel", json);

        var loaded = new GameState();
        CampaignPersistence.LoadFromJson(json, loaded);
        Assert.Equal("Oct 1916", WarCalendar.FromTurn(loaded.Turn).Label);
    }
}
