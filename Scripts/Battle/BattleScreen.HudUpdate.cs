using Godot;
using OverTheVeil.App;
using OverTheVeil.Core;
using OverTheVeil.Magic;
using OverTheVeil.UI;

namespace OverTheVeil.Battle;

// Per-frame HUD refresh, unit cards and hover tips.
public partial class BattleScreen
{
    private BattleUnitCard MakeUnitCard(SquadState sq)
    {
        var card = new BattleUnitCard(sq.Def, sq.Name, () => OnUnitCardClicked(sq.Id));
        UiKit.BindHoverTip(card, _hoverCard, () => DescribeSquadTip(sq.Id));
        return card;
    }

    private void OnUnitCardClicked(string squadId)
    {
        if (!Input.IsKeyPressed(Key.Shift)) _selection.SelectedIds.Clear();
        if (!_selection.SelectedIds.Add(squadId) && Input.IsKeyPressed(Key.Shift)) _selection.SelectedIds.Remove(squadId);
        var sq = _sim.GetSquad(squadId);
        if (sq is not null && sq.IsAlive) _rtsCam.PanTo(sq.Position.X, sq.Position.Z);
    }

    private void OnBreakthroughRefund(BattleObjective obj, float refund)
    {
        int pct = (int)MathF.Round(_sim.Rules.BreakthroughRefundRatio * 100f);
        _refundToastLabel.Text = $"Breakthrough! {obj.Name} is ours, and momentum rises by {refund:0} ({pct}%)";
        _refundToastTimer = 3.5f;
        _refundToast.Visible = true;
    }

    private void UpdateHud()
    {
        string spd = _sim.IsPaused ? "paused" : _sim.SpeedMultiplier > 1.5f ? "double speed" : "normal speed";
        _topLabel.Text = $"{_sim.Setup.SectorName}, {spd}";

        int secsLeft = (int)MathF.Ceiling(_sim.TimeRemaining);
        int mm = secsLeft / 60;
        int ss = secsLeft % 60;
        _timerLabel.Text = $"{mm:00}:{ss:00}";
        _timerLabel.Modulate = secsLeft <= 120 ? new Color(1.0f, 0.72f, 0.28f) : UiKit.Parchment;

        _momentumBar.Set(_sim.AssaultMomentum / Math.Max(1f, _sim.StartingAssaultMomentum), _refundToastTimer > 0f ? new Color(1.0f, 0.9f, 0.35f) : WarRoomTheme.Brass);
        _momentumLabel.Text = $"Momentum {_sim.AssaultMomentum:0} of {_sim.StartingAssaultMomentum:0}";

        foreach (var obj in _sim.Objectives)
        {
            if (!_sectorBadges.TryGetValue(obj.Id, out var lbl)) continue;
            string shortName = obj.Kind == ObjectiveKind.CommandTrench ? "Command trench" : obj.Name;
            string ownerTag = obj.Controller == _playerSide ? "ours" : "enemy";
            if (obj.CaptureState == ObjectiveCaptureState.Contested)
            {
                lbl.Text = $"{shortName}: contested";
                lbl.Modulate = new Color(1.0f, 0.78f, 0.24f);
            }
            else if (obj.CaptureState == ObjectiveCaptureState.Capturing)
            {
                lbl.Text = $"{shortName}: {obj.CaptureProgress * 100f:0}% taken";
                lbl.Modulate = new Color(1.0f, 0.85f, 0.45f);
            }
            else
            {
                lbl.Text = $"{shortName}: {ownerTag}";
                lbl.Modulate = obj.Controller == _playerSide
                    ? new Color(0.58f, 0.84f, 1.0f)
                    : new Color(0.95f, 0.56f, 0.48f);
            }
        }

        _munitionsLabel.Text = $"{_sim.Artillery.GetMunitions(_playerSide)}";
        _pauseBanner.Visible = _sim.IsPaused && !AnyBattleModalOpen;
        _playPauseBtn.Text = _sim.IsPaused ? "Play" : "Pause";
        _playPauseBtn.Icon = IconFactory.Get(_sim.IsPaused ? UiIconId.Play : UiIconId.Pause);
        _dangerLabel.Visible = _sim.Artillery.IsFriendlyInDangerZone(_sim, _playerSide);

        var mortarSq = GetSelectedMortarSquad();
        if (mortarSq is not null)
        {
            bool cd = mortarSq.MortarCooldown > 0f;
            _heMortarBtn.Disabled = cd || mortarSq.HeMortarAmmo <= 0;
            _smokeMortarBtn.Disabled = cd || mortarSq.SmokeMortarAmmo <= 0;
            _heMortarBtn.Text = cd ? $"Mortar in {mortarSq.MortarCooldown:0} s" : $"Mortar, {mortarSq.HeMortarAmmo} left [Q]";
            _smokeMortarBtn.Text = cd ? $"Smoke in {mortarSq.MortarCooldown:0} s" : $"Smoke, {mortarSq.SmokeMortarAmmo} left [E]";
        }
        else
        {
            _heMortarBtn.Disabled = true;
            _smokeMortarBtn.Disabled = true;
            _heMortarBtn.Text = "Mortar [Q]";
            _smokeMortarBtn.Text = "Smoke [E]";
        }

        UpdateThrowSmokeButton();
        if (_digTrenchBtn.Visible)
        {
            int avail = _sim.HastyTrenchesAvailableToOrder;
            bool canDig = avail > 0 && GetSelectedHastyDigger() is not null;
            _digTrenchBtn.Disabled = !canDig;
            _digTrenchBtn.Text = $"{(_armedHastyTrench ? "▶ " : "")}Dig trench, {avail} left [T]";
        }

        float ae = _sim.Aether.Get(_playerSide);
        _aetherLabel.Text = $"Aether {ae:0} of {AetherPool.MaxAether:0}";
        foreach (var (id, btn) in _spellButtons)
        {
            var sp = SpellBook.Get(id);
            float cd = _sim.SpellCooldown(_playerSide, id);
            btn.Disabled = cd > 0f || ae < sp.AetherCost;
            btn.Text = cd > 0f ? $"{sp.Name}, in {cd:0} s" : $"{(_armedSpellId == id ? "▶ " : "")}{sp.Name}, {sp.AetherCost:0} Aether";
        }

        if (_selection.SelectedIds.Count == 1)
        {
            var sq = _sim.GetSquad(_selection.SelectedIds.First());
            if (sq is not null)
            {
                bool guns = sq.Def.Has(UnitTrait.Artillery);
                string cover = guns ? "" : SquadText.Protection(sq, _sim.Rules);
                _cardLabel.Text = $"{sq.Name}{(sq.Stance == UnitStance.Standard ? "" : ", " + SquadText.Stance(sq.Stance))}. {SquadText.Status(sq)}{(cover.Length > 0 && !sq.IsRouted ? $": {cover}" : "")}.{(guns ? " To fire, press One spot, Creeping or Smoke." : "")}";
            }
        }
        else if (_selection.SelectedIds.Count > 1)
        {
            _cardLabel.Text = $"{_selection.SelectedIds.Count} squads selected. Right-click or drag to move them, or choose a stance.";
        }
        else _cardLabel.Text = "Click or drag to select. Right-click to move or attack, with Shift to fight on the way.";

        foreach (var (id, card) in _unitCards)
        {
            var sq = _sim.GetSquad(id);
            if (sq is null || !sq.IsAlive) { card.Visible = false; continue; }
            card.Visible = true;
            card.ShowSquad(sq, _selection.SelectedIds.Contains(id));
        }

        foreach (var (id, card) in _artilleryCards)
        {
            var sq = _sim.GetSquad(id);
            if (sq is null || !sq.IsAlive) { card.Visible = false; continue; }
            card.Visible = true;
            var spec = ArtillerySystem.SpecFor(sq.Def);
            card.ShowBattery(_sim.Artillery.GetBatteryState(id), _sim.Artillery.GetResupplyProgress(id),
                _sim.Artillery.GetLoadedOrdnance(id) == ArtilleryOrdnance.Smoke, spec.MunitionsPerSalvo, _artilleryCtrl.SelectedBatteryId == id);
        }

        float resCd = _sim.GetReserveCooldown(_playerSide);
        foreach (var (resId, btn) in _reserveButtons)
        {
            var entry = _sim.Reserves.FirstOrDefault(r => r.Id == resId);
            if (entry is null || entry.Deployed) { btn.Visible = false; continue; }
            btn.Visible = true;
            btn.Disabled = resCd > 0f;
            var def = UnitRoster.Get(entry.UnitId);
            btn.Text = resCd > 0f ? $"{def.Name}, in {resCd:0} s" : $"{def.Name}, {entry.ModelCount} men";
        }

        _minimap.QueueRedraw();
    }

    private string DescribeSquadTip(string squadId)
    {
        var sq = _sim.GetSquad(squadId);
        if (sq is null) return "";
        string cover = SquadText.Protection(sq, _sim.Rules);
        string nerve = sq.Def.IsUnbreakable ? "Never breaks." : $"Morale {sq.Morale:0} of {sq.Def.Morale:0} (blue bar), under fire {sq.Suppression:0}% (orange bar).";
        return $"{sq.Name}, {SquadText.Stance(sq.Stance)}: {SquadText.Men(sq)} left. {SquadText.Status(sq)}{(cover.Length > 0 ? $", {cover}" : "")}. {nerve}";
    }

    private string DescribeArtilleryTip(string batteryId)
    {
        var sq = _sim.GetSquad(batteryId);
        if (sq is null) return "";
        var spec = ArtillerySystem.SpecFor(sq.Def);
        string ord = _sim.Artillery.GetLoadedOrdnance(batteryId) == ArtilleryOrdnance.Smoke ? "smoke" : "explosive";
        return $"{spec.BatteryClass}, loaded with {ord} shells. Fires {spec.MinRange:0} to {spec.MaxRange:0} metres and uses {spec.MunitionsPerSalvo} shells a salvo. Click to select, then press a fire button to aim. Right-click to change shells. Salvos on the same spot grow more accurate.";
    }
}
