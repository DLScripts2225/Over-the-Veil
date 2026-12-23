using OverTheVeil.App;
using OverTheVeil.Core;
using OverTheVeil.UI;

namespace OverTheVeil.Battle;

// Ways out of a battle before it is decided. Each one asks first, with the battle paused.
public partial class BattleScreen
{
    private ConfirmModal _confirmModal = null!;

    private static bool IsCampaignBattle => GameStateNode.Instance.State.PendingBattle?.OnCompleted is not null;

    private void AskToRetreat()
    {
        if (_sim.IsFinished || AnyBattleModalOpen) return;
        string cost = !IsCampaignBattle ? ""
            : _sim.Setup.PlayerRole == BattleRole.Attacker ? " The attack fails, and your army goes back to where it came from."
            : _sim.Setup.IsCityAssault ? $" {_sim.Setup.SectorName} falls to the enemy."
            : " The enemy takes the field, and your army falls back to your nearest city.";
        OpenBattleModal(() => _confirmModal.Ask("GIVE UP THIS BATTLE?", $"It counts as a defeat.{cost}", "Retreat", () => FinishBattle(false), "Fight on"));
    }

    private void AskToLeave()
    {
        string fate = !IsCampaignBattle ? "The battle ends here without a result."
            : GameStateNode.Instance.AutosaveWorked ? "The battle ends here without a result. Your campaign was saved just before it, and Continue in the main menu takes you back there."
            : "The battle ends here without a result. Your campaign could not be saved before it, so what you did since the last save is lost.";
        OpenBattleModal(() => _confirmModal.Ask("LEAVE THE BATTLE?", fate, "Leave", () =>
        {
            GameStateNode.Instance.State.PendingBattle = null;
            GameStateNode.Instance.State.EndCampaign();
            SceneRouter.GoToMainMenu(this);
        }, "Fight on"));
    }
}
