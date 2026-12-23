using OverTheVeil.App;
using OverTheVeil.Audio;
using OverTheVeil.Core;

namespace OverTheVeil.Battle;

// The cues heard during the battle, and the result shown after it.
public partial class BattleScreen
{
    private BattleCues _cues = null!;
    private BattleResultModal _resultModal = null!;

    private void PlayDueCues(float seconds)
    {
        foreach (string cue in _cues.Update(_sim, seconds)) AudioManager.PlayCue(cue);
        AudioManager.SetFighting(_cues.IsFighting && !_sim.IsFinished);
    }

    /// <summary>Stops the battle and shows how it went. The campaign hears of it when the player moves on.</summary>
    internal void ShowResult(BattleOutcome outcome)
    {
        var report = BattleReport.From(_sim.Setup, outcome, _playerSide);
        OpenBattleModal(() => _resultModal.Show(report, IsCampaignBattle ? "Return to the campaign" : "Return to the main menu", () => FinishBattle(outcome)));
        _rtsCam.IsDrifting = true;
        AudioManager.PlayCue(report.Won ? SoundIds.Victory : SoundIds.Defeat);
    }

    private void Retreat() => ShowResult(_sim.BuildOutcome() with
    {
        AttackerWon = _sim.Setup.AttackerAlliance != _playerSide,
        WinReason = BattleReport.Withdrawal,
    });

    private void FinishBattle(BattleOutcome outcome)
    {
        var state = GameStateNode.Instance.State;
        var tellCampaign = state.PendingBattle?.OnCompleted;
        tellCampaign?.Invoke(outcome);
        state.PendingBattle = null;
        if (tellCampaign is not null) SceneRouter.GoToCampaign(this);
        else SceneRouter.GoToMainMenu(this);
    }
}
