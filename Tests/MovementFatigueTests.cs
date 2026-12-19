using OverTheVeil.Campaign;
using OverTheVeil.Core;
using Xunit;

namespace OverTheVeil.Tests;

public sealed class MovementFatigueTests
{
    [Fact]
    public void TryMoveFreeRoam_DeductsMp_ExhaustsAtLimit_AndBlocksFurtherMoves()
    {
        var state = new GameState();
        state.StartNewCampaign(Alliance.Entente);
        var sim = new CampaignSim(state);
        var army = sim.ArmyById("ent_1")!;

        Assert.Equal(ArmyFatigue.Fresh, army.Fatigue);
        Assert.Equal(Army.DefaultFreeMp, army.RemainingMovementPoints);
        Assert.True(army.CanMove);

        // Order a march far beyond 14 MP (Verdun -> Berlin)
        var berlin = EuropeMapData.GetCity("berlin");
        var outcome = sim.TryMoveFreeRoam("ent_1", new SectorPoint(berlin.X, berlin.Z));
        Assert.NotEqual(MoveOutcome.Invalid, outcome);
        Assert.Equal(ArmyFatigue.Exhausted, army.Fatigue);
        Assert.Equal(0f, army.RemainingMovementPoints);
        Assert.False(army.CanMove);

        // Further movement this turn is blocked
        var paris = EuropeMapData.GetCity("paris");
        var second = sim.TryMoveFreeRoam("ent_1", new SectorPoint(paris.X, paris.Z));
        Assert.Equal(MoveOutcome.Invalid, second);
    }

    [Fact]
    public void EndTurn_RestsExhaustedArmies_AndRestoresMovementPoints()
    {
        var state = new GameState();
        state.StartNewCampaign(Alliance.Entente);
        var sim = new CampaignSim(state);
        var army = sim.ArmyById("ent_1")!;

        army.SpendMovement(army.MaxMovementPoints, hitTurnLimit: true);
        Assert.Equal(ArmyFatigue.Exhausted, army.Fatigue);
        Assert.False(army.CanMove);

        sim.EndTurn();

        Assert.Equal(ArmyFatigue.Fresh, army.Fatigue);
        Assert.True(army.CanMove);
        Assert.True(army.RemainingMovementPoints > 0f);
    }
}
