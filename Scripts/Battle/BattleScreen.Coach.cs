using Godot;
using OverTheVeil.App;

namespace OverTheVeil.Battle;

// The guide to a first battle: opens by itself until it has been seen once, and at any time from the game menu.
public partial class BattleScreen
{
    private BattleCoachPanel _coachPanel = null!;

    private void BuildCoach(CanvasLayer hud)
    {
        _coachPanel = new BattleCoachPanel { Name = "BattleCoachPanel" };
        _coachPanel.Finished += BattleGuideMemory.MarkSeen;
        hud.AddChild(_coachPanel);
        bool playerCommands = _sim.AiOverride is null; // not in a playtest, where the computer plays both sides
        if (playerCommands && !GameStateNode.IsCaptureRun && !BattleGuideMemory.Seen) StartCoach();
    }

    internal void StartCoach() => _coachPanel.Start(new BattleCoach(_sim));

    private void RefreshCoach(float seconds)
    {
        if (!_coachPanel.Visible) return;
        if (_sim.IsFinished)
        {
            _coachPanel.Visible = false;
            BattleGuideMemory.MarkSeen();
        }
        else _coachPanel.Refresh(_selection.SelectedIds.Count, seconds);
    }
}
