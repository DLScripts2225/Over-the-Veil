using Godot;
using OverTheVeil.Core;
using OverTheVeil.UI;

namespace OverTheVeil.Battle;

// What is under the cursor: the squad a click would take, and the order a right-click would give.
public partial class BattleScreen
{
    private const float DragPixels = 14f; // the same at every zoom
    private const float PlanEvery = 0.12f;

    private UnitBadgeOverlay _badges = null!;
    private OrderHintOverlay _orderHint = null!;
    private Vector2 _rightDragStart;
    private OrderPlan _shownPlan = OrderPlan.Nothing;
    private Vector2 _plannedAt;
    private float _planAge;
    private int _plannedFor;

    /// <summary>Stands in for the mouse while pictures are taken.</summary>
    public Vector2? PointerOverride { get; set; }

    public bool IsSelected(string squadId) => _selection.SelectedIds.Contains(squadId);

    private bool IsAiming => _armedSpellId is not null || _artilleryCtrl.ArmedMode != ArtilleryFireMode.None
        || _armedMortar != SquadMortarKind.None || _armedHastyTrench;

    private void UpdatePointer(float dt)
    {
        _selection.DropLost(_sim);
        FocusSelectedBattery();
        var cursor = PointerOverride ?? GetViewport().GetMousePosition();
        FinishDragsOverHud();

        bool onField = !AnyBattleModalOpen && !_ordnancePicker.Visible && !IsAiming && !_dragging
            && (PointerOverride is not null || _rightDragging || GetViewport().GuiGetHoveredControl() is null);
        _planAge += dt;
        int selection = 0;
        foreach (var id in _selection.SelectedIds) selection ^= id.GetHashCode();
        if (!onField || _selection.SelectedIds.Count == 0) _shownPlan = OrderPlan.Nothing;
        else if (_planAge > PlanEvery || cursor.DistanceTo(_plannedAt) > 1f || selection != _plannedFor)
        {
            (_plannedAt, _planAge, _plannedFor) = (cursor, 0f, selection);
            _shownPlan = PlanAt(cursor);
        }
        var hovered = onField && !_rightDragging ? PickSquad(cursor, _playerSide) : null;
        _orderHint.Display(hovered is null ? _shownPlan : OrderPlan.Nothing, cursor); // over their own men the player is choosing, not sending
        string? target = _shownPlan.Intent == OrderIntent.Attack ? _shownPlan.EnemyId : null;
        foreach (var v in _views)
        {
            v.IsMarkedAsTarget = v.Squad.Id == target;
            v.IsHovered = v.IsMarkedAsTarget || v.Squad == hovered;
        }
    }

    /// <summary>The order a right-click, or the end of the current right-drag, would give here.</summary>
    private OrderPlan PlanAt(Vector2 cursor)
    {
        if (IsRightDrag(cursor))
            return TerrainRaycaster.RayGround(_rtsCam.Camera, cursor) is { } end
                ? OrderPlanner.PlanLine(_sim, _playerSide, _selection.SelectedIds, _rightDragStartGround, end) : OrderPlan.Nothing;
        if (!_rightDragging && PickFriendlyArtilleryAt(cursor) is not null) return OrderPlan.Nothing; // opens the choice of shells
        var enemy = PickSquad(cursor, _playerSide == Alliance.Entente ? Alliance.CentralPowers : Alliance.Entente);
        return (TerrainRaycaster.RayGround(_rtsCam.Camera, cursor) ?? enemy?.Position) is { } at
            ? OrderPlanner.Plan(_sim, _playerSide, _selection.SelectedIds, at, enemy?.Id) : OrderPlan.Nothing;
    }

    private bool IsRightDrag(Vector2 cursor) => _rightDragging && cursor.DistanceTo(_rightDragStart) > DragPixels;

    /// <summary>The squad whose men, or whose badge, are under the cursor.</summary>
    private SquadState? PickSquad(Vector2 at, Alliance side)
    {
        SquadState? best = null;
        float nearest = 1f;
        foreach (var v in _views)
        {
            if (v.Squad.Side != side || !(side == _playerSide ? v.Squad.IsCombatEffective : v.Squad.IsAlive)) continue;
            float closeness = v.Closeness(_rtsCam.Camera, at);
            if (closeness < nearest) (nearest, best) = (closeness, v.Squad);
        }
        if (best is not null) return best;
        return _badges.BadgeAt(at) is { } badge && badge.Side == side && (side != _playerSide || badge.IsCombatEffective) ? badge : null;
    }

    private void FinishSelection(Vector2 end)
    {
        _dragging = false;
        _dragEnd = end;
        _boxOverlay.QueueRedraw();
        bool shift = Input.IsKeyPressed(Key.Shift);
        if (_dragStart.DistanceTo(end) <= DragPixels)
        {
            _selection.Click(_sim, PickSquad(end, _playerSide), shift);
            return;
        }
        var box = new Rect2(_dragStart, end - _dragStart).Abs();
        _selection.Box(_views.Where(v => v.Squad.Side == _playerSide && v.Squad.IsCombatEffective && v.HasManIn(_rtsCam.Camera, box))
            .Select(v => v.Squad.Id), shift);
    }

    /// <summary>A button let go over a panel is never reported to the field, so the drag would go on for ever.</summary>
    private void FinishDragsOverHud()
    {
        if (_dragging && !Input.IsMouseButtonPressed(MouseButton.Left)) FinishSelection(_dragEnd);
        if (!_rightDragging || Input.IsMouseButtonPressed(MouseButton.Right)) return;
        _rightDragging = false;
        _orderPreview.HidePreview();
    }

    /// <summary>A battery selected alone shows its range. It fires only once a fire button has been pressed.</summary>
    private void FocusSelectedBattery()
    {
        if (_artilleryCtrl.ArmedMode != ArtilleryFireMode.None) return;
        string? battery = _selection.SelectedIds.Count == 1 && _sim.GetSquad(_selection.SelectedIds.First()) is { } s
            && s.Def.Has(UnitTrait.Artillery) ? s.Id : null;
        _artilleryCtrl.FocusBattery(battery);
    }
}
