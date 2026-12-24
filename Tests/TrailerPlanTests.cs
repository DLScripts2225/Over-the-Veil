using OverTheVeil.App;
using OverTheVeil.Battle;
using OverTheVeil.Campaign;
using OverTheVeil.Core;
using Xunit;

namespace OverTheVeil.Tests;

/// <summary>The trailer's narration promises that Metz falls. Filming takes minutes, so a balance change that breaks it should show here first.</summary>
[Collection("TerrainStaticState")]
public class TrailerPlanTests
{
    [Fact]
    public void TheFilmedAssaultTakesMetz()
    {
        var state = new GameState();
        state.StartNewCampaign(Alliance.Entente);
        var campaign = new CampaignSim(state);
        new FrontAdvancePlan(state, campaign).PrepareAttack("ent_1", "metz");
        foreach (var unit in FrontAdvancePlan.OpeningRecruits) campaign.TryRecruit("ent_1", unit);
        campaign.TryMoveFreeRoam("ent_1", FrontAdvancePlan.PointOf("metz"));
        Assert.NotNull(campaign.PendingClash);

        var sim = new BattleSim(campaign.CreateBattleSetup()) { AiOverride = FrontAdvancePlan.OpeningAssault().AgainstDoctrine() };
        while (!sim.IsFinished) sim.StepFixed(BattleClock.FixedTick);
        Assert.Equal(Alliance.Entente, sim.Winner);
        Assert.Equal("Trench Sectors Captured", sim.WinReason);
    }
}
