using Godot;
using OverTheVeil.Core;
using OverTheVeil.UI;

namespace OverTheVeil.Battle;

// What is under the cursor: the squad a click would take, and the order a right-click would give.
public partial class BattleScreen
{
    private const float DragPixels = 14f, DragPixelsFromEnemy = 60f; // the same at every zoom
    private const float PlanEvery = 0.12f;

    private UnitBadgeOverlay _badges = null!;
    private OrderHintOverlay _orderHint = null!;
    private Vector2 _rightDragStart;
    private string? _rightDragEnemyId;
    private OrderPlan _shownPlan = OrderPlan.Nothing, _previewPlan = OrderPlan.Nothing;
    private Vector2 _plannedAt;
    private float _planAge;
    private int _plannedFor;

    /// <summary>Stands in for the mouse while pictures are taken.</summary>
    public Vector2? PointerOverride { get; set; }

    /// <summary>What a right-click would do now.</summary>
    public OrderIntent PreviewIntent => _previewPlan.Intent;

    public bool IsSelected(string squadId) => _selection.SelectedIds.Contains(squadId);

    private bool IsAiming => _armedSpellId is not null || _artilleryCtrl.ArmedMode != ArtilleryFireMode.None
        || _armedMortar != SquadMortarKind.None || _armedHastyTrench || _armedSmoke;

    private void UpdatePointer(float dt)
    {
        _selection.DropLost(_sim);
        FocusSelectedBattery();
        var cursor = PointerOverride ?? GetViewport().GetMousePosition();
        FinishDragsOverHud();

        bool onField = !AnyBattleModalOpen && !_ordnancePicker.Visible && !IsAiming && !_dragging
            && (PointerOverride is not null || _rightDragging || GetViewport().GuiGetHoveredControl() is null);
        _planAge += dt;
        int selection = Input.IsKeyPressed(Key.Shift) ? 1 : 0; // Shift changes the order too
        foreach (var id in _selection.SelectedIds) selection ^= id.GetHashCode();
        if (!onField || _selection.SelectedIds.Count == 0) _shownPlan = OrderPlan.Nothing;
        else if (_planAge > PlanEvery || cursor.DistanceTo(_plannedAt) > 1f || selection != _plannedFor)
        {
            (_plannedAt, _planAge, _plannedFor) = (cursor, 0f, selection);
            _shownPlan = PlanAt(cursor);
        }
        var hovered = onField && !_rightDragging && _shownPlan.Intent != OrderIntent.Attack ? PickSquad(cursor, _playerSide) : null;
        _previewPlan = hovered is null ? _shownPlan : OrderPlan.Nothing; // over their own men the player is choosing, not sending
        _orderHint.Display(_previewPlan, cursor);
        if (_armedSpellId is not null || _armedMortar != SquadMortarKind.None || _armedHastyTrench || _artilleryCtrl.ArmedMode != ArtilleryFireMode.None)
            _armedSmoke = false; // something else was picked up
        ShowSmokeAim(cursor);
        string? target = _previewPlan.Intent == OrderIntent.Attack ? _previewPlan.EnemyId : null;
        _badges.Targets.Clear();
        if (target is not null) _badges.Targets.Add(target);
        foreach (var id in _selection.SelectedIds)
            if (_sim.GetSquad(id) is { Order: OrderKind.Attack, TargetSquadId: { } ordered }) _badges.Targets.Add(ordered);
        foreach (var v in _views)
        {
            v.IsMarkedAsTarget = v.Squad.Id == target;
            v.IsHovered = v.IsMarkedAsTarget || v.Squad == hovered;
        }
    }

    /// <summary>The order a right-click, or the end of the current right-drag, would give here.</summary>
    private OrderPlan PlanAt(Vector2 cursor)
    {
        bool attackMove = Input.IsKeyPressed(Key.Shift);
        if (IsRightDrag(cursor))
            return TerrainRaycaster.RayGround(_rtsCam.Camera, cursor) is { } end
                ? OrderPlanner.PlanLine(_sim, _playerSide, _selection.SelectedIds, _rightDragStartGround, end, attackMove) : OrderPlan.Nothing;
        // The button went down on an enemy: a twitch of the hand, or his next step, does not turn that into a move.
        var enemy = _rightDragging && _rightDragEnemyId is not null ? _sim.GetSquad(_rightDragEnemyId) : PickEnemy(cursor);
        if (enemy is { IsAlive: false }) enemy = null;
        if (!_rightDragging && enemy is null && PickFriendlyArtilleryAt(cursor) is not null) return OrderPlan.Nothing; // opens the choice of shells
        return (TerrainRaycaster.RayGround(_rtsCam.Camera, cursor) ?? enemy?.Position) is { } at
            ? OrderPlanner.Plan(_sim, _playerSide, _selection.SelectedIds, at, enemy?.Id, attackMove) : OrderPlan.Nothing;
    }

    private SquadState? PickEnemy(Vector2 at) => PickSquad(at, _playerSide == Alliance.Entente ? Alliance.CentralPowers : Alliance.Entente);

    private bool IsRightDrag(Vector2 cursor) =>
        _rightDragging && cursor.DistanceTo(_rightDragStart) > (_rightDragEnemyId is null ? DragPixels : DragPixelsFromEnemy);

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
