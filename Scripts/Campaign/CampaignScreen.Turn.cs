using Godot;
using OverTheVeil.App;
using OverTheVeil.Core;
using OverTheVeil.UI;

namespace OverTheVeil.Campaign;

// From one turn to the next: the End Turn button, the keys, the strip of armies and the report.
public partial class CampaignScreen
{
    private Button _endTurnButton = null!;
    private ArmyStrip _armyStrip = null!;
    private TurnReportPanel _reportPanel = null!;

    private static Alliance Player => GameStateNode.Instance.State.PlayerAlliance;

    private void BuildTurnFlow(CanvasLayer hud)
    {
        _armyStrip = new ArmyStrip();
        _armyStrip.SetHoverCard(_hoverCard);
        _armyStrip.ArmyPressed += OnArmyClicked;
        hud.AddChild(_armyStrip);

        _reportPanel = new TurnReportPanel();
        _reportPanel.PlacePressed += place => _view.CameraController.PanTo(place.X, place.Z);
        hud.AddChild(_reportPanel);
    }

    private void RefreshTurnFlow()
    {
        var free = _sim.ArmiesAbleToMarch(Player).ToList();
        _endTurnButton.Text = free.Count == 0 ? "End turn" : $"End turn ({free.Count} can march)";
        _endTurnButton.TooltipText = (free.Count == 0 ? "All your armies are spent." : $"Can still march: {string.Join(", ", free.Select(a => a.Name))}.")
            + "\nEnding the turn brings income, moves the queues on and rests the armies. [Enter]";
        _armyStrip.Refresh(_sim, Player, _selection.SelectedArmyId);
        _reportPanel.Refresh(_sim);
    }

    // Before the interface sees them: Tab, Enter and Space would otherwise press or move between buttons.
    public override void _Input(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Echo: false } key || key.IsCommandOrControlPressed() || key.AltPressed) return;
        if (key.Keycode == Key.F1 && _fieldManualModal.Visible) SetFieldManualVisible(false);
        else if (AnyModalOpen) return;
        else if (key.Keycode == Key.F1) SetFieldManualVisible(true);
        else if (key.Keycode is Key.Enter or Key.KpEnter) OnEndTurn();
        else if (key.Keycode == Key.Tab) SelectNextArmy();
        else if (key.Keycode == Key.Space) CentreOnSelection();
        else return;
        GetViewport().SetInputAsHandled();
    }

    private void SelectNextArmy()
    {
        if (_selection.NextArmy(_sim, Player) is { } next) OnArmyClicked(next.Id);
    }

    private void CentreOnSelection()
    {
        if (_selection.SelectedArmyId is { } id && _sim.ArmyById(id) is { } army) _view.CameraController.PanTo(army.WorldPos.X, army.WorldPos.Z);
        else if (_selection.SelectedCityId is { } cityId) _view.CameraController.PanTo(EuropeMapData.GetCity(cityId).X, EuropeMapData.GetCity(cityId).Z);
    }

    private void OnEndTurn()
    {
        if (_armyCtrl.IsAnimating)
        {
            _logLabel.Text = "An army is still on the march. End the turn when it has arrived, or press Esc to halt it.";
            return;
        }
        _sim.EndTurn();
        RefreshAll();
    }
}
