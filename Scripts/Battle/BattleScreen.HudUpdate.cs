using Godot;
using OverTheVeil.App;
using OverTheVeil.Core;
using OverTheVeil.Magic;
using OverTheVeil.UI;

namespace OverTheVeil.Battle;

// Per-frame HUD refresh, unit cards and hover tips.
public partial class BattleScreen
{
    private Button MakeUnitCardButton(SquadState sq)
    {
        var sqId = sq.Id;
        var card = new Button
        {
            Text = sq.Def.Name,
            Icon = IconFactory.GetUnitPortrait(sq.Def),
            CustomMinimumSize = new Vector2(188, 46),
            FocusMode = Control.FocusModeEnum.None,
            ExpandIcon = false,
            Alignment = HorizontalAlignment.Left,
        };
        card.AddThemeFontSizeOverride("font_size", 11);
        card.AddThemeConstantOverride("h_separation", 8);
        if (sq.Def.IsSupernatural)
            UiKit.StyleAetherButton(card);
        else
            UiKit.StyleButton(card, accent: false);
        card.Pressed += () =>
        {
            Audio.AudioManager.PlayUi(Audio.SoundIds.UiClick);
            OnUnitCardClicked(sqId);
        };
        UiKit.BindHoverTip(card, _hoverCard, () => DescribeSquadTip(sqId));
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
        _refundToastLabel.Text = $"BREAKTHROUGH! {obj.Name} captured — +{pct}% Assault Momentum (+{refund:0})";
        _refundToastTimer = 3.5f;
        _refundToast.Visible = true;
    }

    private void UpdateHud()
    {
        string spd = _sim.IsPaused ? "PAUSED" : $"{_sim.SpeedMultiplier:0}x";
        _topLabel.Text = $"{_sim.Setup.SectorName} ({spd})";

        int secsLeft = (int)MathF.Ceiling(_sim.TimeRemaining);
        int mm = secsLeft / 60;
        int ss = secsLeft % 60;
        _timerLabel.Text = $"{mm:00}:{ss:00}";
        _timerLabel.Modulate = secsLeft <= 120 ? new Color(1.0f, 0.72f, 0.28f) : UiKit.Parchment;

        _momentumBar.MaxValue = Math.Max(1f, _sim.StartingAssaultMomentum);
        _momentumBar.Value = _sim.AssaultMomentum;
        _momentumBar.Modulate = _refundToastTimer > 0f ? new Color(1.0f, 0.9f, 0.35f) : Colors.White;
        _momentumLabel.Text = $"Momentum {_sim.AssaultMomentum:0}/{_sim.StartingAssaultMomentum:0}";

        foreach (var obj in _sim.Objectives)
        {
            if (!_sectorBadges.TryGetValue(obj.Id, out var lbl)) continue;
            string shortName = obj.Kind == ObjectiveKind.CommandTrench ? "CMD" : obj.Name;
            string ownerTag = obj.Controller == _playerSide ? "OURS" : "ENEMY";
            if (obj.CaptureState == ObjectiveCaptureState.Contested)
            {
                lbl.Text = $"{shortName}: CONTESTED";
                lbl.Modulate = new Color(1.0f, 0.78f, 0.24f);
            }
            else if (obj.CaptureState == ObjectiveCaptureState.Capturing)
            {
                lbl.Text = $"{shortName}: {obj.CaptureProgress * 100f:0}%";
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
            _heMortarBtn.Text = cd ? $"HE ({mortarSq.MortarCooldown:0}s)" : $"HE [Q] ({mortarSq.HeMortarAmmo})";
            _smokeMortarBtn.Text = cd ? $"Smoke ({mortarSq.MortarCooldown:0}s)" : $"Smoke [E] ({mortarSq.SmokeMortarAmmo})";
        }
        else
        {
            _heMortarBtn.Disabled = true;
            _smokeMortarBtn.Disabled = true;
            _heMortarBtn.Text = "HE Mortar [Q]";
            _smokeMortarBtn.Text = "Smoke [E]";
        }

        if (_digTrenchBtn.Visible)
        {
            int avail = _sim.HastyTrenchesAvailableToOrder;
            bool canDig = avail > 0 && GetSelectedHastyDigger() is not null;
            _digTrenchBtn.Disabled = !canDig;
            _digTrenchBtn.Text = $"{(_armedHastyTrench ? "▶ " : "")}Dig Trench [T] ({avail}/{_sim.Rules.HastyTrenchMaxUses})";
        }

        float ae = _sim.Aether.Get(_playerSide);
        _aetherLabel.Text = $"Aether: {ae:0}/{AetherPool.MaxAether:0}";
        foreach (var (id, btn) in _spellButtons)
        {
            var sp = SpellBook.Get(id);
            float cd = _sim.SpellCooldown(_playerSide, id);
            btn.Disabled = cd > 0f || ae < sp.AetherCost;
            btn.Text = cd > 0f ? $"{sp.Name} ({cd:0}s)" : $"{(_armedSpellId == id ? "▶ " : "")}{sp.Name} ({sp.AetherCost:0}Ae)";
        }

        if (_selection.SelectedIds.Count == 1)
        {
            var sq = _sim.GetSquad(_selection.SelectedIds.First());
            if (sq is not null)
            {
                string coverTag = sq.IsDiggingHastyTrench
                    ? $" | DIGGING {sq.DigProgress * 100f:0}% (EXPOSED)"
                    : sq.CurrentCover switch
                    {
                        CoverState.Pillbox => " | IN PILLBOX (-78% Rifle / -92% Arty)",
                        CoverState.BreachedPillbox => " | PILLBOX BREACHED (-65% Rifle / -75% Arty)",
                        CoverState.Trench => " | IN TRENCH (-70% Arty)",
                        CoverState.HastyTrench => $" | HASTY TRENCH (-{(1f - _sim.Rules.HastyTrenchRifleDamageMult) * 100f:0}% Rifle / -{(1f - _sim.Rules.HastyTrenchArtilleryDamageMult) * 100f:0}% Arty)",
                        CoverState.Crater => " | CRATER COVER (-50% Arty)",
                        _ when sq.IsByWalls && !sq.IsInWoods && !sq.IsGoneToGround => $" | BY WALLS (-{(1f - _sim.Rules.WoodsRifleDamageMult) * 100f:0}% Rifle)",
                        _ when sq.IsInWoods && !sq.IsGoneToGround => $" | IN WOODS (-{(1f - _sim.Rules.WoodsRifleDamageMult) * 100f:0}% Rifle)",
                        _ when sq.IsGoneToGround => $"{(sq.IsInWoods ? " | WOODS" : sq.IsByWalls ? " | WALLS" : "")} | DOWN (-{(1f - _sim.Rules.GroundRifleDamageMult) * 100f:0}% Rifle / -{(1f - _sim.Rules.GroundArtilleryDamageMult) * 100f:0}% Arty)",
                        _ => "",
                    };
                _cardLabel.Text = $"{sq.Def.Name} [{sq.Stance}] | {sq.AliveModels}/{sq.Def.ModelCount} | HP {sq.TotalHp:0} | Mor {sq.Morale:0} | Sup {sq.Suppression:0}%{coverTag}";
            }
        }
        else if (_selection.SelectedIds.Count > 1)
        {
            _cardLabel.Text = $"{_selection.SelectedIds.Count} squads selected — R-click/drag to move, or choose stance";
        }

        foreach (var (id, card) in _unitCards)
        {
            var sq = _sim.GetSquad(id);
            if (sq is null || !sq.IsAlive) { card.Visible = false; continue; }
            card.Visible = true;
            bool isSel = _selection.SelectedIds.Contains(id);
            if (isSel)
                UiKit.StyleButton(card, accent: true);
            else if (sq.Def.IsSupernatural)
                UiKit.StyleAetherButton(card);
            else
                UiKit.StyleButton(card, accent: false);
            string mark = isSel ? "▶ " : "";
            string cov = sq.IsDiggingHastyTrench
                ? $" [DIG {sq.DigProgress * 100f:0}%]"
                : sq.CurrentCover switch
                {
                    CoverState.Pillbox or CoverState.BreachedPillbox => " [PILLBOX]",
                    CoverState.Trench => " [TRENCH]",
                    CoverState.HastyTrench => " [HASTY]",
                    CoverState.Crater => " [CRATER]",
                    _ when sq.IsGoneToGround => " [DOWN]",
                    _ when sq.IsInWoods => " [WOODS]",
                    _ => "",
                };
            card.Text = $"{mark}{sq.Def.Name}{cov}\n{sq.AliveModels}/{sq.Def.ModelCount} | M {sq.Morale:0} | S {sq.Suppression:0}%";
        }

        foreach (var (id, card) in _artilleryCards)
        {
            var sq = _sim.GetSquad(id);
            if (sq is null || !sq.IsAlive) { card.Visible = false; continue; }
            card.Visible = true;
            var spec = ArtillerySystem.SpecFor(sq.Def);
            var st = _sim.Artillery.GetBatteryState(id);
            string ord = _sim.Artillery.GetLoadedOrdnance(id) == ArtilleryOrdnance.Smoke ? "SMOKE" : "HE";
            string mark = _artilleryCtrl.SelectedBatteryId == id ? "▶ " : "";
            string status = st switch
            {
                ArtilleryBatteryState.Ready => $"READY ({spec.MunitionsPerSalvo}M)",
                ArtilleryBatteryState.Firing => "FIRING...",
                ArtilleryBatteryState.AwaitingResupply => $"RESUPPLYING {_sim.Artillery.GetResupplyProgress(id) * 100f:0}%",
                ArtilleryBatteryState.Reloading => $"RELOADING {_sim.Artillery.GetResupplyProgress(id) * 100f:0}%",
                _ => "READY",
            };
            card.Text = $"{mark}{spec.BatteryClass} [{ord}]\n{status}";
        }

        float resCd = _sim.GetReserveCooldown(_playerSide);
        foreach (var (resId, btn) in _reserveButtons)
        {
            var entry = _sim.Reserves.FirstOrDefault(r => r.Id == resId);
            if (entry is null || entry.Deployed) { btn.Visible = false; continue; }
            btn.Visible = true;
            btn.Disabled = resCd > 0f;
            var def = UnitRoster.Get(entry.UnitId);
            btn.Text = resCd > 0f ? $"{def.Name} ({resCd:0}s)" : $"+ {def.Name} ({entry.ModelCount})";
        }

        _minimap.QueueRedraw();
    }

    private string DescribeSquadTip(string squadId)
    {
        var sq = _sim.GetSquad(squadId);
        if (sq is null) return "";
        string cov = sq.CurrentCover switch
        {
            CoverState.Pillbox => "In Pillbox (safe from all sides; only heavy guns can break it)",
            CoverState.BreachedPillbox => "In a breached Pillbox (little better than a trench, and close to collapse)",
            CoverState.Trench => "In Trench (-70% artillery dmg, -50% suppression)",
            CoverState.Crater => "Crater Cover (-50% artillery dmg, -35% suppression)",
            _ when sq.IsByWalls && !sq.IsInWoods => $"By Walls (-{(1f - _sim.Rules.WoodsRifleDamageMult) * 100f:0}% rifle dmg while they stand)",
            _ when sq.IsInWoods => $"In Woods (-{(1f - _sim.Rules.WoodsRifleDamageMult) * 100f:0}% rifle dmg while the trees stand)",
            _ => "Open Ground (100% artillery exposure)",
        };
        return $"{sq.Def.Name} [{sq.Stance}] — {sq.AliveModels}/{sq.Def.ModelCount} men. {cov}.";
    }

    private string DescribeArtilleryTip(string batteryId)
    {
        var sq = _sim.GetSquad(batteryId);
        if (sq is null) return "";
        var spec = ArtillerySystem.SpecFor(sq.Def);
        string ord = _sim.Artillery.GetLoadedOrdnance(batteryId) == ArtilleryOrdnance.Smoke ? "Smoke" : "Explosive (HE)";
        return $"{spec.BatteryClass} [{ord}] — Range {spec.MinRange:0}–{spec.MaxRange:0}m. L-Click to aim, R-Click to switch HE/Smoke. Repeat salvos on one spot to zero in.";
    }
}
