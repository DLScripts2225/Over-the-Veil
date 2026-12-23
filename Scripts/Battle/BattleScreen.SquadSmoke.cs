using Godot;
using OverTheVeil.Core;

namespace OverTheVeil.Battle;

// Aiming and throwing the smoke grenades of the selected squads, and their button.
public partial class BattleScreen
{
    private OrderReticles _smokeAim = null!;
    private Button _throwSmokeBtn = null!;
    private bool _armedSmoke;

    private bool SelectionCanThrowSmoke()
    {
        foreach (var id in _selection.SelectedIds)
            if (_sim.GetSquad(id) is { } s && BattleSim.IsReadyToThrowSmoke(s)) return true;
        return false;
    }

    private void ToggleSmokeAim()
    {
        bool arm = !_armedSmoke && SelectionCanThrowSmoke();
        CancelHastyTrenchPlacement();
        CancelFrontlineMortar(); // puts smoke away too
        _artilleryCtrl.CancelMode();
        _armedSpellId = null;
        _vfx.ShowReticle(false, default, 1f);
        _armedSmoke = arm;
    }

    /// <summary>One click, one canister, from the nearest squad that has one ready. Out of reach, the aim stays up.</summary>
    private void ThrowSmokeAt(Vector2 cursor)
    {
        if (TerrainRaycaster.RayGround(_rtsCam.Camera, cursor) is { } at && _sim.SmokeThrowerFor(_selection.SelectedIds, at) is { } squad
            && _sim.OrderThrowSmoke(squad.Id, at)) _armedSmoke = false;
    }

    private void ShowSmokeAim(Vector2 cursor)
    {
        if (_armedSmoke && !SelectionCanThrowSmoke()) _armedSmoke = false;
        _smokeAim.Begin();
        if (_armedSmoke && !AnyBattleModalOpen)
        {
            var at = GetViewport().GuiGetHoveredControl() is null || PointerOverride is not null ? TerrainRaycaster.RayGround(_rtsCam.Camera, cursor) : null;
            var thrower = at is null ? null : _sim.SmokeThrowerFor(_selection.SelectedIds, at.Value);
            float range = _sim.Rules.SquadSmokeRange, radius = _sim.Rules.SquadSmokeRadius;
            var front = new Vec2(0f, 1f);
            foreach (var id in _selection.SelectedIds)
                if (_sim.GetSquad(id) is { } s && BattleSim.IsReadyToThrowSmoke(s))
                    _smokeAim.Place(OrderStyle.RangeCircle(), new Color(OrderStyle.Parchment, s == thrower || at is null ? 0.8f : 0.35f), s.Position, front, range, range);
            if (at is { } target)
            {
                _smokeAim.Place(OrderStyle.SmokeDisc(), thrower is null ? new Color(OrderStyle.Crimson, 0.7f) : new Color(OrderStyle.Parchment, 0.85f), target, front, radius, radius);
                _orderHint.Note(thrower is null ? "Too far to throw smoke" : "Throw smoke",
                    thrower is null ? "" : thrower.Position.DistanceTo(target) > range ? "The squad walks closer first" : $"Hides {radius * 2f:0} metres for {_sim.Rules.SquadSmokeDuration:0} seconds", cursor);
            }
        }
        _smokeAim.End();
    }

    private void UpdateThrowSmokeButton()
    {
        if (!_throwSmokeBtn.Visible) return;
        int left = 0;
        float wait = float.MaxValue;
        foreach (var id in _selection.SelectedIds)
        {
            if (_sim.GetSquad(id) is not { IsCombatEffective: true, SmokeCharges: > 0 } s) continue;
            left += s.SmokeCharges;
            wait = MathF.Min(wait, s.SmokeCooldown);
        }
        _throwSmokeBtn.Disabled = !SelectionCanThrowSmoke();
        _throwSmokeBtn.Text = left > 0 && wait > 0f ? $"Grenade in {MathF.Ceiling(wait):0} s, {left} left"
            : $"{(_armedSmoke ? "▶ " : "")}Throw smoke, {left} left [G]";
    }
}
