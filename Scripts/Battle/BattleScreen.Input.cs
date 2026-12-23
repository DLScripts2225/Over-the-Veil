using Godot;
using OverTheVeil.App;
using OverTheVeil.Core;
using OverTheVeil.Magic;
using OverTheVeil.UI;

namespace OverTheVeil.Battle;

// Mouse and keyboard input, plus the drag-select box.
public partial class BattleScreen
{
    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventKey key && key.Pressed && !key.Echo)
        {
            if (key.Keycode == Key.Escape)
            {
                if (_confirmModal.Visible)
                {
                    _confirmModal.Close();
                    return;
                }
                if (_fieldManualModal.Visible)
                {
                    _fieldManualModal.Close();
                    return;
                }
                if (_pauseMenuModal.Visible)
                {
                    if (_pauseMenuModal.CloseSettings()) return;
                    _pauseMenuModal.Close();
                    OnBattleModalClosed();
                    return;
                }
                if (_ordnancePicker.Visible)
                {
                    _ordnancePicker.Visible = false;
                    return;
                }
                if (_armedSpellId is not null || _artilleryCtrl.ArmedMode != ArtilleryFireMode.None || _armedMortar != SquadMortarKind.None || _armedHastyTrench || _armedSmoke)
                {
                    _armedSmoke = false;
                    _armedSpellId = null;
                    _vfx.ShowReticle(false, default, 1f);
                    _artilleryCtrl.CancelMode();
                    CancelFrontlineMortar();
                    CancelHastyTrenchPlacement();
                    return;
                }
                if (!_resultModal.Visible)
                    OpenBattleModal(() => _pauseMenuModal.Open());
                return;
            }
            if (AnyBattleModalOpen) return;
            if (key.Keycode == Key.Space)
            {
                TogglePause();
                return;
            }
            if (key.Keycode == Key.Q)
            {
                ArmFrontlineMortar(SquadMortarKind.HighExplosive);
                return;
            }
            if (key.Keycode == Key.E)
            {
                ArmFrontlineMortar(SquadMortarKind.Smoke);
                return;
            }
            if (key.Keycode == Key.G)
            {
                ToggleSmokeAim();
                return;
            }
            if (key.Keycode == Key.T &&_sim.Setup.PlayerRole == BattleRole.Attacker)
            {
                ToggleHastyTrenchPlacement();
                return;
            }
            if (key.Keycode >= Key.Key1 && key.Keycode <= Key.Key9)
            {
                int num = (int)(key.Keycode - Key.Key0);
                _selection.HandleNumberKey(num, key.CtrlPressed, _sim, _rtsCam);
                return;
            }
        }

        if (AnyBattleModalOpen) return;

        if (@event is InputEventMouseButton mb)
        {
            if (mb.Pressed && GetViewport()?.GuiGetHoveredControl() is not null)
                return;

            if (mb.Pressed && _ordnancePicker.Visible)
                _ordnancePicker.Visible = false;

            if (_armedHastyTrench)
            {
                if (mb.ButtonIndex == MouseButton.Right && mb.Pressed)
                {
                    CancelHastyTrenchPlacement();
                    return;
                }
                if (mb.ButtonIndex == MouseButton.Left && mb.Pressed)
                {
                    var digger = GetSelectedHastyDigger();
                    var hit = TerrainRaycaster.RayGround(_rtsCam.Camera, mb.Position);
                    if (digger is not null && hit.HasValue)
                        _sim.TryOrderDigHastyTrench(digger.Id, hit.Value, out _);
                    CancelHastyTrenchPlacement();
                    return;
                }
            }

            if (_armedSmoke && mb.Pressed && mb.ButtonIndex is MouseButton.Left or MouseButton.Right)
            {
                if (mb.ButtonIndex == MouseButton.Left) ThrowSmokeAt(mb.Position);
                else _armedSmoke = false;
                return;
            }

            if (_armedMortar != SquadMortarKind.None)
            {
                if (mb.ButtonIndex == MouseButton.Right && mb.Pressed)
                {
                    CancelFrontlineMortar();
                    return;
                }
                if (mb.ButtonIndex == MouseButton.Left && mb.Pressed)
                {
                    var hit = TerrainRaycaster.RayGround(_rtsCam.Camera, mb.Position);
                    if (hit.HasValue)
                    {
                        foreach (var id in _selection.SelectedIds)
                            _sim.TryOrderSquadMortar(id, _armedMortar, hit.Value);
                    }
                    CancelFrontlineMortar();
                    return;
                }
            }

            if (_artilleryCtrl.HandleMouseButton(mb, _rtsCam.Camera))
                return;

            if (mb.ButtonIndex == MouseButton.Left)
            {
                if (mb.Pressed && _armedSpellId is not null)
                {
                    var hit = TerrainRaycaster.RayGround(_rtsCam.Camera, mb.Position);
                    if (hit is not null && _sim.TryCastSpell(_playerSide, _armedSpellId, hit.Value))
                    {
                        _armedSpellId = null;
                        _vfx.ShowReticle(false, default, 1f);
                    }
                    return;
                }
                if (mb.Pressed)
                {
                    _dragging = true;
                    _dragStart = mb.Position;
                    _dragEnd = mb.Position;
                }
                else if (_dragging)
                {
                    FinishSelection(mb.Position);
                }
            }
            else if (mb.ButtonIndex == MouseButton.Right)
            {
                if (mb.Pressed)
                {
                    if (_armedSpellId is not null) { _armedSpellId = null; _vfx.ShowReticle(false, default, 1f); return; }
                    var enemy = _selection.SelectedIds.Count == 0 ? null : PickEnemy(mb.Position);
                    if (enemy is null && PickFriendlyArtilleryAt(mb.Position) is { } hitArt)
                    {
                        OpenOrdnancePicker(hitArt.Id, mb.Position);
                        return;
                    }
                    if (_selection.SelectedIds.Count == 0) return;
                    if ((TerrainRaycaster.RayGround(_rtsCam.Camera, mb.Position) ?? enemy?.Position) is { } start)
                    {
                        _rightDragging = true;
                        _rightDragStart = mb.Position;
                        _rightDragStartGround = start;
                        _rightDragEnemyId = enemy?.Id;
                    }
                }
                else if (_rightDragging)
                {
                    OrderPlanner.Issue(_sim, PlanAt(mb.Position));
                    _rightDragging = false;
                    _orderPreview.HidePreview();
                }
            }
        }
        else if (@event is InputEventMouseMotion mm)
        {
            _artilleryCtrl.HandleMouseMotion(mm, _rtsCam.Camera);

            if (_armedHastyTrench)
            {
                var hit = TerrainRaycaster.RayGround(_rtsCam.Camera, mm.Position);
                if (hit.HasValue)
                {
                    bool valid = _sim.TryResolveHastyTrenchSpot(hit.Value, out var resolved, out _);
                    var p = valid ? resolved : hit.Value;
                    float gy = TerrainTextures.SampleHeight(p.X, p.Z);
                    _mortarReticle.Size = new Vector3(9.0f, 6f, 4.0f);
                    _mortarReticle.Position = new Vector3(p.X, gy + 0.28f, p.Z);
                    _mortarReticle.Modulate = valid
                        ? new Color(0.32f, 0.92f, 0.44f, 0.88f)
                        : new Color(0.95f, 0.28f, 0.24f, 0.88f);
                    _mortarReticle.Visible = true;
                }
            }
            if (_armedMortar != SquadMortarKind.None)
            {
                var hit = TerrainRaycaster.RayGround(_rtsCam.Camera, mm.Position);
                if (hit.HasValue)
                {
                    float gy = TerrainTextures.SampleHeight(hit.Value.X, hit.Value.Z);
                    _mortarReticle.Position = new Vector3(hit.Value.X, gy + 0.28f, hit.Value.Z);
                    _mortarReticle.Visible = true;
                }
            }
            if (_armedSpellId is not null)
            {
                var hit = TerrainRaycaster.RayGround(_rtsCam.Camera, mm.Position);
                if (hit is not null) _vfx.ShowReticle(true, hit.Value, SpellBook.Get(_armedSpellId).Radius);
            }
            if (_dragging)
            {
                _dragEnd = mm.Position;
                _boxOverlay.QueueRedraw();
            }
            if (_rightDragging)
            {
                var hit = TerrainRaycaster.RayGround(_rtsCam.Camera, mm.Position);
                if (hit is not null)
                {
                    var deltaGround = hit.Value - _rightDragStartGround;
                    if (IsRightDrag(mm.Position))
                    {
                        float spacing = OrderPlanner.LineSpacing(deltaGround.Length, _selection.SelectedIds.Count);
                        _orderPreview.ShowPreview(_rightDragStartGround, deltaGround.Normalized(), Math.Max(6f, _selection.SelectedIds.Count * spacing));
                    }
                    else
                        _orderPreview.HidePreview();
                }
            }
        }
    }

    private partial class BoxSelectOverlay : Control
    {
        private readonly BattleScreen _owner;
        public BoxSelectOverlay(BattleScreen owner) => _owner = owner;
        public override void _Draw()
        {
            if (!_owner._dragging) return;
            var rect = new Rect2(_owner._dragStart, _owner._dragEnd - _owner._dragStart).Abs();
            DrawRect(rect, new Color(0.9f, 0.8f, 0.4f, 0.18f), true);
            DrawRect(rect, new Color(0.95f, 0.85f, 0.45f, 0.9f), false, 2f);
        }
    }
}
