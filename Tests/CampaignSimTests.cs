using OverTheVeil.Campaign;
using OverTheVeil.Core;
using Xunit;

namespace OverTheVeil.Tests;

public sealed class CampaignSimTests
{
    [Fact]
    public void MoveIntoEnemyArmy_CreatesPendingClash_AndAutoResolveClearsIt()
    {
        var state = new GameState();
        state.StartNewCampaign(Alliance.Entente);
        var sim = new CampaignSim(state);

        // 1st French Army starts in champagne; k.u.k. Veil Corps starts in verdun (adjacent)
        var outcome = sim.TryMoveArmy("ent_1", "verdun");
        Assert.Equal(MoveOutcome.BattlePending, outcome);
        Assert.NotNull(sim.PendingClash);

        var res = sim.ResolvePendingAuto();
        Assert.Null(sim.PendingClash);
        Assert.True(res.AttackerLosses >= 0 && res.DefenderLosses >= 0);
    }

    [Fact]
    public void EndTurn_AdvancesTurnAndGrantsIncome()
    {
        var state = new GameState();
        state.StartNewCampaign(Alliance.Entente);
        var sim = new CampaignSim(state);
        int reqBefore = state.Requisition(Alliance.Entente);

        sim.EndTurn();
        Assert.Equal(2, state.Turn);
        Assert.True(state.Requisition(Alliance.Entente) > reqBefore);
    }
}
