using Godot;
using OverTheVeil.App;
using OverTheVeil.Core;
using OverTheVeil.Magic;
using OverTheVeil.UI;

namespace OverTheVeil.Battle;

// Arming and placing artillery, mortars, hasty trenches and shell types.
public partial class BattleScreen
{
    private void ArmArtilleryMode(ArtilleryFireMode mode)
    {
        CancelFrontlineMortar();
        _armedSpellId = null;
        string? batId = _sim.Squads.Where(s => s.Side == _playerSide && s.Def.Has(UnitTrait.Artillery) && s.IsCombatEffective)
            .OrderBy(s => s.Id == _artilleryCtrl.SelectedBatteryId ? 0 : _selection.SelectedIds.Contains(s.Id) ? 1 : 2).FirstOrDefault()?.Id;
        if (batId is not null)
            _artilleryCtrl.ArmBattery(batId, mode);
    }

    private SquadState? GetSelectedMortarSquad() => _selection.SelectedIds
        .Select(id => _sim.GetSquad(id))
        .FirstOrDefault(s => s is not null && s.IsCombatEffective && s.HasFrontlineMortar);

    private void ArmFrontlineMortar(SquadMortarKind kind)
    {
        var sq = GetSelectedMortarSquad();
        if (sq is null) return;
        CancelHastyTrenchPlacement();
        _armedSpellId = null;
        _artilleryCtrl.CancelMode();
        _armedMortar = _armedMortar == kind ? SquadMortarKind.None : kind;
        UpdateMortarRangeRing(sq);
    }

    private SquadState? GetSelectedHastyDigger()
    {
        if (_sim.Setup.PlayerRole != BattleRole.Attacker) return null;
        foreach (var id in _selection.SelectedIds)
        {
            var sq = _sim.GetSquad(id);
            if (sq is not null && sq.Side == _playerSide && sq.IsCombatEffective && sq.CanDigHastyTrench && !sq.IsDiggingHastyTrench)
                return sq;
        }
        return null;
    }

    private void ToggleHastyTrenchPlacement()
    {
        if (_sim.Setup.PlayerRole != BattleRole.Attacker) return;
        if (_armedHastyTrench) { CancelHastyTrenchPlacement(); return; }
        if (_sim.HastyTrenchesAvailableToOrder <= 0 || GetSelectedHastyDigger() is null) return;
        _armedSpellId = null;
        _artilleryCtrl.CancelMode();
        CancelFrontlineMortar();
        _armedHastyTrench = true;
    }

    private void CancelHastyTrenchPlacement()
    {
        _armedHastyTrench = false;
        _mortarReticle.Visible = false;
        _mortarReticle.Modulate = new Color(1.0f, 0.56f, 0.22f, 0.86f);
        _mortarReticle.Size = new Vector3(10.0f, 6f, 10.0f);
    }

    private void CancelFrontlineMortar()
    {
        _armedMortar = SquadMortarKind.None;
        _mortarRangeRing.Visible = false;
        _mortarReticle.Visible = false;
    }

    private void UpdateMortarRangeRing(SquadState? sq)
    {
        if (_armedMortar == SquadMortarKind.None || sq is null)
        {
            _mortarRangeRing.Visible = false;
            _mortarReticle.Visible = false;
            return;
        }
        float gy = TerrainTextures.SampleHeight(sq.Position.X, sq.Position.Z);
        _mortarRangeRing.Size = new Vector3(BattleSim.FrontlineMortarRange * 2f, 8f, BattleSim.FrontlineMortarRange * 2f);
        _mortarRangeRing.Position = new Vector3(sq.Position.X, gy + 0.15f, sq.Position.Z);
        _mortarRangeRing.Visible = true;
    }

    private SquadState? PickFriendlyArtilleryAt(Vector2 screenPos)
    {
        var hit = TerrainRaycaster.RayGround(_rtsCam.Camera, screenPos);
        foreach (var sq in _sim.Squads)
        {
            if (sq.Side != _playerSide || !sq.IsCombatEffective || !sq.Def.Has(UnitTrait.Artillery)) continue;
            var wp = new Vector3(sq.Position.X, TerrainTextures.SampleHeight(sq.Position.X, sq.Position.Z) + 0.8f, sq.Position.Z);
            if (!_rtsCam.Camera.IsPositionBehind(wp) && _rtsCam.Camera.UnprojectPosition(wp).DistanceTo(screenPos) <= 34f)
                return sq;
            if (hit.HasValue && sq.Position.DistanceTo(hit.Value) <= 3.5f)
                return sq;
        }
        return null;
    }

    private void OpenOrdnancePicker(string batteryId, Vector2 screenPos)
    {
        var sq = _sim.GetSquad(batteryId);
        if (sq is null || !sq.IsCombatEffective) return;
        _ordnanceTargetBatteryId = batteryId;
        var ord = _sim.Artillery.GetLoadedOrdnance(batteryId);
        _ordnanceTitle.Text = $"{sq.Def.Name}, loaded with {(ord == ArtilleryOrdnance.Smoke ? "smoke" : "explosives")}";
        _ordnancePicker.ResetSize();
        var vp = GetViewport().GetVisibleRect().Size;
        float x = Math.Clamp(screenPos.X + 8f, 8f, MathF.Max(8f, vp.X - _ordnancePicker.Size.X - 8f));
        float y = Math.Clamp(screenPos.Y - _ordnancePicker.Size.Y - 8f, 8f, MathF.Max(8f, vp.Y - _ordnancePicker.Size.Y - 8f));
        _ordnancePicker.Position = new Vector2(x, y);
        _ordnancePicker.Visible = true;
    }

    private void ApplyOrdnanceChoice(ArtilleryOrdnance ord)
    {
        if (_ordnanceTargetBatteryId is not null)
        {
            _sim.Artillery.SetLoadedOrdnance(_ordnanceTargetBatteryId, ord);
            _sim.Artillery.SyncBatteryStatusTags(_sim);
        }
        _ordnancePicker.Visible = false;
        UpdateHud();
    }
}
