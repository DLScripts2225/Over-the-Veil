using Godot;
using OverTheVeil.App;
using OverTheVeil.UI;

namespace OverTheVeil.Campaign;

// Saving, loading and leaving: nothing the player did is lost without a question.
public partial class CampaignScreen
{
    private static bool _endTurnWithoutAsking; // until the game is closed

    private SaveSlotsModal _slotsModal = null!;
    private ConfirmModal _confirmModal = null!;

    private void BuildSaveMenus(CanvasLayer hud)
    {
        _slotsModal = new SaveSlotsModal { Name = "SaveSlotsModal" };
        _confirmModal = new ConfirmModal { Name = "ConfirmModal" };
        foreach (var modal in new ModalCard[] { _slotsModal, _confirmModal })
        {
            modal.Closed += SyncModalInputState;
            hud.AddChild(modal);
        }
        _pauseMenuModal.SaveRequested += () =>
        {
            _pauseMenuModal.Close();
            _slotsModal.OpenToSave(GameStateNode.Instance.Saves, AskToSave);
            SyncModalInputState();
        };
        _pauseMenuModal.LoadRequested += () =>
        {
            _pauseMenuModal.Close();
            _slotsModal.OpenToLoad(GameStateNode.Instance.Saves, AskToLoad);
            SyncModalInputState();
        };
        _pauseMenuModal.MainMenuRequested += LeaveToMainMenu;
    }

    private void Ask(string title, string text, string yes, Action onYes, Action? never = null)
    {
        _confirmModal.Ask(title, text, yes, onYes, never: never);
        SyncModalInputState();
    }

    private void AskToSave(SaveSlot slot, SaveInfo? held)
    {
        if (held is null) SaveTo(slot);
        else Ask("REPLACE THIS SAVE?", $"{SaveSlotsModal.SlotName(slot)} holds {SaveSlotsModal.Describe(held)}.", "Replace it", () => SaveTo(slot));
    }

    private void SaveTo(SaveSlot slot)
    {
        StopMarch();
        _logLabel.Text = GameStateNode.Instance.SaveCampaign(slot)
            ? $"Campaign saved in {SaveSlotsModal.SlotName(slot).ToLowerInvariant()}." : "The campaign could not be saved. Is the disk full?";
    }

    private void AskToLoad(SaveInfo save) =>
        Ask("LOAD THIS CAMPAIGN?", $"{SaveSlotsModal.Describe(save)}. What you did in this campaign since it was last saved is lost.", "Load it", () =>
        {
            // The whole screen starts again, so that no part of it keeps looking at the campaign that was dropped.
            if (GameStateNode.Instance.LoadCampaign(save.Slot)) SceneRouter.GoToCampaign(this);
            else _logLabel.Text = $"{SaveSlotsModal.SlotName(save.Slot)} is damaged and cannot be loaded.";
        });

    private void LeaveToMainMenu()
    {
        StopMarch();
        if (GameStateNode.Instance.Autosave()) Leave();
        else Ask("LEAVE WITHOUT SAVING?", "The campaign could not be saved. If you leave now, what you did since the last save is lost.", "Leave", Leave);

        void Leave()
        {
            GameStateNode.Instance.State.EndCampaign();
            SceneRouter.GoToMainMenu(this);
        }
    }

    /// <summary>An army on the march halts where it is, so that a save never catches it between two places.</summary>
    private void StopMarch()
    {
        if (_armyCtrl.CancelCurrentMove()) RefreshAll();
    }

    public override void _Notification(int what)
    {
        if (what != NotificationWMCloseRequest || !IsNodeReady()) return;
        StopMarch();
        GameStateNode.Instance.Autosave();
    }

    private void OnCommandBattle(bool takeAether)
    {
        // Before the battle is set up, because that may already spend Aether.
        if (GameStateNode.Instance.Autosave()) Fight();
        else Ask("FIGHT WITHOUT A SAVE?", "The campaign could not be saved. If the game closes during the battle, what you did since the last save is lost.", "Fight", Fight);

        void Fight()
        {
            GameStateNode.Instance.State.PendingBattle = _sim.CreateBattleSetup(takeAether);
            SceneRouter.GoToBattle(this);
        }
    }

    private void OnEndTurn()
    {
        if (_armyCtrl.IsAnimating)
        {
            _logLabel.Text = "An army is still on the march. End the turn when it has arrived, or press Esc to halt it.";
            return;
        }
        var free = _sim.ArmiesAbleToMarch(Player).Select(a => a.Name).ToList();
        if (free.Count == 0 || _endTurnWithoutAsking || GameStateNode.IsCaptureRun || _sim.IsCampaignOver || _sim.PendingClash is not null) EndTurn();
        else Ask("END THE TURN?", $"{(free.Count == 1 ? "This army" : "These armies")} can still march: {string.Join(", ", free)}.", "End turn", EndTurn, () => _endTurnWithoutAsking = true);
    }

    private void EndTurn()
    {
        _sim.EndTurn();
        bool saved = GameStateNode.Instance.Autosave();
        RefreshAll();
        if (!saved) _logLabel.Text = "The autosave failed. Is the disk full?";
    }
}
