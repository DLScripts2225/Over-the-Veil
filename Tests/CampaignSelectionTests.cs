using OverTheVeil.Campaign;
using OverTheVeil.Core;
using Xunit;

namespace OverTheVeil.Tests;

public class CampaignSelectionTests
{
    private static (CampaignSim Sim, CampaignSelectionState Sel) CreateSetup()
    {
        var state = new GameState();
        state.StartNewCampaign(Alliance.Entente);
        var sim = new CampaignSim(state);
        return (sim, new CampaignSelectionState());
    }

    [Fact]
    public void Startup_StartsWithNothingSelected()
    {
        var (_, sel) = CreateSetup();
        Assert.Null(sel.SelectedArmyId);
        Assert.Null(sel.SelectedCityId);
    }

    [Fact]
    public void LeftClick_SelectsFriendlyArmy_SwitchesToCity_AndDeselectsOnEmptyGround()
    {
        var (sim, sel) = CreateSetup();

        var res1 = sel.LeftClickArmy(sim, Alliance.Entente, "ent_1");
        Assert.Equal(ArmyClickResult.SelectedFriendly, res1);
        Assert.Equal("ent_1", sel.SelectedArmyId);
        Assert.Null(sel.SelectedCityId);

        var res2 = sel.LeftClickArmy(sim, Alliance.Entente, "ent_2");
        Assert.Equal(ArmyClickResult.SelectedFriendly, res2);
        Assert.Equal("ent_2", sel.SelectedArmyId);

        sel.LeftClickCity("paris");
        Assert.Null(sel.SelectedArmyId);
        Assert.Equal("paris", sel.SelectedCityId);

        sel.LeftClickEmptyTerrain();
        Assert.Null(sel.SelectedArmyId);
        Assert.Null(sel.SelectedCityId);
    }

    [Fact]
    public void LeftClick_EnemyArmy_NeverMovesSelectedFriendlyArmy()
    {
        var (sim, sel) = CreateSetup();
        sel.LeftClickArmy(sim, Alliance.Entente, "ent_1");
        var french = sim.ArmyById("ent_1")!;
        var posBefore = french.WorldPos;
        float mpBefore = french.FreeMp;

        var res = sel.LeftClickArmy(sim, Alliance.Entente, "cp_1");
        Assert.Equal(ArmyClickResult.InspectedEnemy, res);
        Assert.Equal("ent_1", sel.SelectedArmyId);
        Assert.Equal(posBefore, french.WorldPos);
        Assert.Equal(mpBefore, french.FreeMp);
        Assert.Null(sim.PendingClash);
    }

    [Fact]
    public void Escape_IsLayered_ModalThenSelectionThenPauseMenu()
    {
        var (sim, sel) = CreateSetup();
        sel.LeftClickArmy(sim, Alliance.Entente, "ent_1");

        Assert.Equal(EscapeAction.CloseModal, sel.HandleEscape(anyModalOpen: true));
        Assert.Equal("ent_1", sel.SelectedArmyId);

        Assert.Equal(EscapeAction.ClearSelection, sel.HandleEscape(anyModalOpen: false));
        Assert.Null(sel.SelectedArmyId);
        Assert.Null(sel.SelectedCityId);

        Assert.Equal(EscapeAction.OpenPauseMenu, sel.HandleEscape(anyModalOpen: false));
    }

    [Fact]
    public void Validate_ClearsMissingArmyWithoutAutoLockingAnother()
    {
        var (sim, sel) = CreateSetup();
        sel.LeftClickArmy(sim, Alliance.Entente, "ent_1");
        sim.Armies.RemoveAll(a => a.Id == "ent_1");

        sel.Validate(sim);
        Assert.Null(sel.SelectedArmyId);
    }
}
