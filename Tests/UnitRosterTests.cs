using OverTheVeil.Core;
using Xunit;

namespace OverTheVeil.Tests;

public sealed class UnitRosterTests
{
    [Fact]
    public void Roster_PassesBuiltInValidation()
    {
        Assert.Empty(UnitRoster.Validate());
    }

    [Fact]
    public void GameState_TrySpend_RespectsAvailableResources()
    {
        var state = new GameState();
        state.StartNewCampaign(Alliance.Entente);

        Assert.True(state.TrySpend(Alliance.Entente, 100, 10));
        Assert.Equal(GameState.StartingRequisition - 100, state.Requisition(Alliance.Entente));
        Assert.Equal(GameState.StartingAether - 10, state.Aether(Alliance.Entente));
        Assert.False(state.TrySpend(Alliance.Entente, 99999, 0));
    }
}
