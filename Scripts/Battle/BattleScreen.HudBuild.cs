using Godot;
using OverTheVeil.App;
using OverTheVeil.Core;
using OverTheVeil.Magic;
using OverTheVeil.UI;

namespace OverTheVeil.Battle;

// Creates the battle HUD controls once, when the scene loads.
public partial class BattleScreen
{
    private static Button MakeBattleButton(string text, Action onPressed, int width, int height = 32, int fontSize = 12, UiIconId? icon = null, bool accent = false, string? tooltip = null)
    {
        var btn = icon.HasValue
            ? UiKit.MakeIconButton(icon.Value, text, onPressed, width, height, fontSize, accent, tooltip)
            : UiKit.MakeButton(text, onPressed, width);
        btn.CustomMinimumSize = new Vector2(width, height);
        btn.AddThemeFontSizeOverride("font_size", fontSize);
        btn.FocusMode = Control.FocusModeEnum.None; // Space always toggles Tactical Pause
        if (tooltip is not null) btn.TooltipText = tooltip;
        return btn;
    }

    private void BuildHud()
    {
        var hud = new CanvasLayer();
        AddChild(hud);

        _badges = new UnitBadgeOverlay(_sim, _rtsCam, _selection.SelectedIds, () => _clock.Alpha) { Name = "UnitBadgeOverlay" };
        hud.AddChild(_badges);
        _orderHint = new OrderHintOverlay(_sim, _rtsCam) { Name = "OrderHintOverlay" };
        hud.AddChild(_orderHint);

        _boxOverlay = new BoxSelectOverlay(this);
        _boxOverlay.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _boxOverlay.MouseFilter = Control.MouseFilterEnum.Ignore;
        hud.AddChild(_boxOverlay);

        // Top bar (unified 9-slice brass war-room bar)
        var topPanel = new PanelContainer { CustomMinimumSize = new Vector2(0, 72) };
        topPanel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide);
        UiKit.StylePanel(topPanel, WarRoomTheme.FrameKind.Brass, padH: 10, padV: 5);
        hud.AddChild(topPanel);

        var topCol = new VBoxContainer();
        topCol.AddThemeConstantOverride("separation", 3);
        topPanel.AddChild(topCol);

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        topCol.AddChild(row);

        bool playerAttacking = _sim.Setup.PlayerRole == BattleRole.Attacker;
        _roleBadge = UiKit.MakeLabel(
            playerAttacking ? "Attacking" : "Defending",
            14,
            playerAttacking ? new Color(1.0f, 0.72f, 0.42f) : new Color(0.64f, 0.84f, 1.0f));
        row.AddChild(_roleBadge);

        _topLabel = UiKit.MakeLabel("", 13, UiKit.Parchment, HorizontalAlignment.Left);
        row.AddChild(_topLabel);

        if (_sim.Setup.DateLabel.Length > 0)
            row.AddChild(UiKit.MakeLabel(_sim.Setup.DateLabel, 11, new Color(UiKit.Parchment, 0.65f), HorizontalAlignment.Left));

        _timerLabel = UiKit.MakeLabel("15:00", 14, UiKit.Parchment);
        row.AddChild(_timerLabel);

        var momBox = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        momBox.AddThemeConstantOverride("separation", 6);
        _momentumBar = new MeterBar(1f, WarRoomTheme.Brass, 140f, 9f) { SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        momBox.AddChild(_momentumBar);
        _momentumLabel = UiKit.MakeLabel("", 12, UiKit.Parchment, HorizontalAlignment.Left);
        momBox.AddChild(_momentumLabel);
        row.AddChild(momBox);

        var (mPill, mVal) = UiKit.MakeResourcePill(UiIconId.Munitions, "Shells your guns have left for this battle");
        _munitionsLabel = mVal;
        row.AddChild(mPill);

        _playPauseBtn = MakeBattleButton("Play", TogglePause, 96, 30, 12, UiIconId.Play, true, "Toggle Tactical Pause (Space)");
        row.AddChild(_playPauseBtn);
        row.AddChild(MakeBattleButton("1x", () => _sim.SetSpeed(1f), 52, 30, 12, UiIconId.Speed1x, false, "Normal battle speed"));
        row.AddChild(MakeBattleButton("2x", () => _sim.SetSpeed(2f), 52, 30, 12, UiIconId.Speed2x, false, "Fast battle speed"));
        row.AddChild(MakeBattleButton("", () => OpenBattleModal(() => _fieldManualModal.Open(3)), 36, 30, 12, UiIconId.Help, false, "Field Manual"));
        row.AddChild(MakeBattleButton("Menu", () => OpenBattleModal(() => _pauseMenuModal.Open()), 78, 30, 12, UiIconId.Menu, false, "Game Menu (Esc)"));
        row.AddChild(MakeBattleButton("Retreat", AskToRetreat, 86, 30, 12, UiIconId.Retreat, false, "Give up the battle"));

        // Second top row: live control & contested status for the 3 front sectors + Command Trench
        var sectorRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        sectorRow.AddThemeConstantOverride("separation", 34);
        topCol.AddChild(sectorRow);
        foreach (var obj in _sim.Objectives)
        {
            var lbl = UiKit.MakeLabel(obj.Kind == ObjectiveKind.CommandTrench ? "Command trench" : obj.Name, 13, UiKit.Parchment);
            sectorRow.AddChild(lbl);
            _sectorBadges[obj.Id] = lbl;
        }

        // Transient +15% Breakthrough Refund toast
        _refundToast = new PanelContainer { Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
        _refundToast.SetAnchorsPreset(Control.LayoutPreset.TopWide);
        _refundToast.AnchorLeft = 0.28f;
        _refundToast.AnchorRight = 0.72f;
        _refundToast.OffsetTop = 114;
        _refundToast.OffsetBottom = 148;
        UiKit.StylePanel(_refundToast, brassAccent: true, padH: 12, padV: 4);
        _refundToastLabel = UiKit.MakeLabel("", 15, new Color(1.0f, 0.88f, 0.36f));
        _refundToastLabel.MouseFilter = Control.MouseFilterEnum.Ignore;
        _refundToast.AddChild(_refundToastLabel);
        hud.AddChild(_refundToast);

        // Non-blocking Tactical Pause banner
        _pauseBanner = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        _pauseBanner.SetAnchorsPreset(Control.LayoutPreset.TopWide);
        _pauseBanner.AnchorLeft = 0.24f;
        _pauseBanner.AnchorRight = 0.76f;
        _pauseBanner.OffsetTop = 78;
        _pauseBanner.OffsetBottom = 108;
        UiKit.StylePanel(_pauseBanner, brassAccent: true, padH: 12, padV: 4);
        var pLbl = UiKit.MakeLabel("Paused. Give your orders, then press Space or Play", 14, UiKit.Parchment);
        pLbl.MouseFilter = Control.MouseFilterEnum.Ignore;
        _pauseBanner.AddChild(pLbl);
        hud.AddChild(_pauseBanner);

        // Danger zone warning banner
        _dangerLabel = UiKit.MakeLabel("Danger: your own troops are under the barrage!", 16, new Color(1f, 0.28f, 0.22f));
        _dangerLabel.SetAnchorsPreset(Control.LayoutPreset.TopWide);
        _dangerLabel.OffsetTop = 152;
        _dangerLabel.Visible = false;
        _dangerLabel.MouseFilter = Control.MouseFilterEnum.Ignore;
        hud.AddChild(_dangerLabel);

        // Top-right tactical minimap inside 9-slice brass bezel
        var minimapFrame = new PanelContainer();
        minimapFrame.SetAnchorsPreset(Control.LayoutPreset.TopRight);
        minimapFrame.OffsetLeft = -214;
        minimapFrame.OffsetRight = -14;
        minimapFrame.OffsetTop = 62;
        minimapFrame.OffsetBottom = 224;
        UiKit.StylePanel(minimapFrame, WarRoomTheme.FrameKind.Brass, padH: 6, padV: 6);
        hud.AddChild(minimapFrame);

        _minimap = new BattleMinimap(_sim, _rtsCam, _selection.SelectedIds);
        minimapFrame.AddChild(_minimap);

        // Bottom HUD: Unified 9-slice brass command dock (explicit offsets + GrowVertical.Begin so nothing clips)
        var botPanel = new PanelContainer { GrowVertical = Control.GrowDirection.Begin };
        botPanel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomWide);
        botPanel.OffsetLeft = 8;
        botPanel.OffsetRight = -8;
        botPanel.OffsetBottom = -4;
        botPanel.OffsetTop = -168;
        UiKit.StylePanel(botPanel, WarRoomTheme.FrameKind.Brass, padH: 10, padV: 6);
        hud.AddChild(botPanel);
        _rtsCam.Camera.AddChild(new HudMask(botPanel, _rtsCam.Camera) { Name = "HudMask" });

        _hoverCard = new UiKit.HoverTooltipCard { Name = "BattleHoverTooltip" };
        hud.AddChild(_hoverCard);

        var botCol = new VBoxContainer();
        botCol.AddThemeConstantOverride("separation", 4);
        botPanel.AddChild(botCol);

        var infoAndStanceRow = new HBoxContainer();
        infoAndStanceRow.AddThemeConstantOverride("separation", 6);
        botCol.AddChild(infoAndStanceRow);

        _cardLabel = UiKit.MakeLabel("Click or drag to select. Right-click to move or attack, with Shift to fight on the way.", 12, UiKit.Parchment, HorizontalAlignment.Left);
        _cardLabel.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _cardLabel.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis; // the unit card's tip has it in full
        infoAndStanceRow.AddChild(_cardLabel);

        var holdBtn = MakeBattleButton("Hold fire", () => _unitCtrl.ApplyStance(_sim, _selection.SelectedIds, UnitStance.HoldFire), 90, 28, 12, UiIconId.HoldFire);
        UiKit.BindHoverTip(holdBtn, _hoverCard, "Hold fire: the squads stop shooting.");
        infoAndStanceRow.AddChild(holdBtn);

        var dugBtn = MakeBattleButton("Dug in", () => _unitCtrl.ApplyStance(_sim, _selection.SelectedIds, UnitStance.DugIn), 80, 28, 12, UiIconId.DugIn);
        UiKit.BindHoverTip(dugBtn, _hoverCard, "Dug in: 35% less harm from fire while in cover, but half as fast.");
        infoAndStanceRow.AddChild(dugBtn);

        var chargeBtn = MakeBattleButton("Charge", () => _unitCtrl.ApplyStance(_sim, _selection.SelectedIds, UnitStance.Charge), 82, 28, 12, UiIconId.Charge);
        UiKit.BindHoverTip(chargeBtn, _hoverCard, "Charge: a quarter faster and 30% stronger hand to hand, but 15% more harm from fire.");
        infoAndStanceRow.AddChild(chargeBtn);

        var fallBtn = MakeBattleButton("Fall back", () => _unitCtrl.ApplyStance(_sim, _selection.SelectedIds, UnitStance.FallBack), 90, 28, 12, UiIconId.FallBack);
        UiKit.BindHoverTip(fallBtn, _hoverCard, "Fall back: the squads withdraw to your rear trench.");
        infoAndStanceRow.AddChild(fallBtn);

        bool isPlayerAttacker = _sim.Setup.PlayerRole == BattleRole.Attacker;
        var overTopBtn = MakeBattleButton("Over the top!", () => _unitCtrl.IssueOverTheTop(_sim, _playerSide, _selection.SelectedIds), 114, 28, 12, UiIconId.OverTheTop, isPlayerAttacker);
        UiKit.BindHoverTip(overTopBtn, _hoverCard, "Over the top! The squads leave the trench and charge into No Man's Land.");
        infoAndStanceRow.AddChild(overTopBtn);

        _digTrenchBtn = MakeBattleButton($"Dig trench, {_sim.HastyTrenchesAvailableToOrder} left [T]", ToggleHastyTrenchPlacement, 158, 28, 12, UiIconId.DugIn, false);
        _digTrenchBtn.Visible = isPlayerAttacker;
        UiKit.BindHoverTip(_digTrenchBtn, _hoverCard, $"Digs a trench in No Man's Land [T]. The squad lies open to fire for {_sim.Rules.HastyTrenchDigSeconds:0} seconds, then suffers {(1f - _sim.Rules.HastyTrenchRifleDamageMult) * 100f:0}% less from rifles and {(1f - _sim.Rules.HastyTrenchArtilleryDamageMult) * 100f:0}% less from shells.");
        infoAndStanceRow.AddChild(_digTrenchBtn);

        _throwSmokeBtn = MakeBattleButton("Throw smoke [G]", ToggleSmokeAim, 158, 28, 12, UiIconId.MortarSmoke);
        _throwSmokeBtn.Visible = isPlayerAttacker;
        UiKit.BindHoverTip(_throwSmokeBtn, _hoverCard, $"Smoke grenades [G], thrown up to {_sim.Rules.SquadSmokeRange:0} metres: for {_sim.Rules.SquadSmokeDuration:0} seconds defenders firing through the cloud do 80% less harm. A mortar's smoke covers more and lasts longer.");
        infoAndStanceRow.AddChild(_throwSmokeBtn);

        _heMortarBtn = MakeBattleButton("Mortar [Q]", () => ArmFrontlineMortar(SquadMortarKind.HighExplosive), 134, 28, 12, UiIconId.MortarHe);
        UiKit.BindHoverTip(_heMortarBtn, _hoverCard, "The squad's own mortar [Q]: explosive bombs that hurt and pin everyone near the blast.");
        infoAndStanceRow.AddChild(_heMortarBtn);

        _smokeMortarBtn = MakeBattleButton("Smoke [E]", () => ArmFrontlineMortar(SquadMortarKind.Smoke), 134, 28, 12, UiIconId.MortarSmoke);
        UiKit.BindHoverTip(_smokeMortarBtn, _hoverCard, "Smoke from the squad's own mortar [E]: men in the trenches cannot see through it.");
        infoAndStanceRow.AddChild(_smokeMortarBtn);

        // Row 2: Stacked GridContainers for Unit Cards (left) + Artillery & Veil Spells (right) — ZERO sliders
        var bottomGridRow = new HBoxContainer();
        bottomGridRow.AddThemeConstantOverride("separation", 12);
        botCol.AddChild(bottomGridRow);

        _cardsGrid = new GridContainer { Columns = 4, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _cardsGrid.AddThemeConstantOverride("h_separation", 6);
        _cardsGrid.AddThemeConstantOverride("v_separation", 4);
        bottomGridRow.AddChild(_cardsGrid);

        foreach (var sq in _sim.Squads.Where(s => s.Side == _playerSide && !s.Def.Has(UnitTrait.Artillery)))
        {
            var card = MakeUnitCard(sq);
            _cardsGrid.AddChild(card);
            _unitCards[sq.Id] = card;
        }

        var artBatteries = _sim.Squads.Where(s => s.Side == _playerSide && s.Def.Has(UnitTrait.Artillery)).ToList();
        foreach (var bat in artBatteries)
        {
            var batId = bat.Id;
            var card = new BattleUnitCard(bat.Def, bat.Def.Name, () =>
            {
                CancelFrontlineMortar();
                _armedSpellId = null;
                _artilleryCtrl.CancelMode();
                SelectSquads(new[] { batId });
            });
            card.GuiInput += ev =>
            {
                if (ev is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Right)
                {
                    OpenOrdnancePicker(batId, card.GetGlobalMousePosition());
                    card.AcceptEvent();
                }
            };
            UiKit.BindHoverTip(card, _hoverCard, () => DescribeArtilleryTip(batId));
            _cardsGrid.AddChild(card);
            _artilleryCards[batId] = card;
        }

        var rightCol = new VBoxContainer();
        rightCol.AddThemeConstantOverride("separation", 4);
        bottomGridRow.AddChild(rightCol);

        if (artBatteries.Count > 0)
        {
            var artRow = new HBoxContainer();
            artRow.AddThemeConstantOverride("separation", 4);
            rightCol.AddChild(artRow);
            var ptBtn = MakeBattleButton("One spot", () => ArmArtilleryMode(ArtilleryFireMode.PointBombardment), 116, 28, 12, UiIconId.PointFire);
            UiKit.BindHoverTip(ptBtn, _hoverCard, "The guns fire what they have loaded at one spot.");
            artRow.AddChild(ptBtn);
            var crBtn = MakeBattleButton("Creeping", () => ArmArtilleryMode(ArtilleryFireMode.CreepingBarrage), 116, 28, 12, UiIconId.Creeping);
            UiKit.BindHoverTip(crBtn, _hoverCard, "Creeping barrage: drag a lane, and the shells walk along it ahead of your men in 5 steps. Costs twice the shells.");
            artRow.AddChild(crBtn);
            var smBtn = MakeBattleButton("Smoke", () => ArmArtilleryMode(ArtilleryFireMode.SmokeBarrage), 116, 28, 12, UiIconId.MortarSmoke);
            UiKit.BindHoverTip(smBtn, _hoverCard, "Smoke barrage: drag a lane to hide your advance.");
            artRow.AddChild(smBtn);
        }

        var spellHeader = new HBoxContainer();
        spellHeader.AddThemeConstantOverride("separation", 6);
        rightCol.AddChild(spellHeader);
        _aetherLabel = UiKit.MakeLabel("Aether 25 of 100", 13, UiKit.Veil.Lightened(0.3f), HorizontalAlignment.Left);
        spellHeader.AddChild(_aetherLabel);

        var spellGrid = new GridContainer { Columns = 2 };
        spellGrid.AddThemeConstantOverride("h_separation", 6);
        spellGrid.AddThemeConstantOverride("v_separation", 4);
        rightCol.AddChild(spellGrid);

        foreach (var sp in SpellBook.ForAlliance(_playerSide))
        {
            var id = sp.Id;
            var btn = MakeBattleButton($"{sp.Name}, {sp.AetherCost:0} Aether", () =>
            {
                CancelFrontlineMortar();
                _artilleryCtrl.CancelMode();
                _armedSpellId = _armedSpellId == id ? null : id;
            }, 212, 28, 12, UiIconId.Aether);
            UiKit.StyleAetherButton(btn);
            UiKit.BindHoverTip(btn, _hoverCard, $"{sp.Name}: {sp.ShortDesc}. Costs {sp.AetherCost:0} Aether, then rests for {sp.Cooldown:0} seconds.");
            spellGrid.AddChild(btn);
            _spellButtons[id] = btn;
        }

        // Row 3: Behind-the-lines Reinforcements bar (hidden in Fixed-Army battles with no explicit reserves)
        var playerReserves = _sim.Reserves.Where(r => r.Side == _playerSide).ToList();
        var reserveRow = new HBoxContainer { Visible = playerReserves.Count > 0 };
        reserveRow.AddThemeConstantOverride("separation", 6);
        botCol.AddChild(reserveRow);
        reserveRow.AddChild(UiKit.MakeLabel("Reinforcements:", 12, UiKit.BorderBrass, HorizontalAlignment.Left));

        foreach (var res in playerReserves)
        {
            var resId = res.Id;
            var def = UnitRoster.Get(res.UnitId);
            var icon = def.IsSupernatural ? UiIconId.VeilUnit : UiIconId.Infantry;
            var rBtn = MakeBattleButton($"{def.Name}, {res.ModelCount} men", () =>
            {
                _sim.TryDeployReserve(_playerSide, resId);
                UpdateHud();
            }, 190, 28, 12, icon);
            UiKit.BindHoverTip(rBtn, _hoverCard, () =>
            {
                float cd = _sim.GetReserveCooldown(_playerSide);
                return cd > 0f
                    ? $"The next reserves are ready in {cd:0} seconds."
                    : $"Brings up {def.Name}, {res.ModelCount} men, from the rear. Works while paused.";
            });
            reserveRow.AddChild(rBtn);
            _reserveButtons[resId] = rBtn;
        }

        // Right-click Artillery Ordnance Picker popup
        _ordnancePicker = new PanelContainer { Visible = false, ZIndex = 110, CustomMinimumSize = new Vector2(180, 0) };
        UiKit.StylePanel(_ordnancePicker, brassAccent: true, padH: 8, padV: 8);
        hud.AddChild(_ordnancePicker);
        var ordBox = new VBoxContainer();
        ordBox.AddThemeConstantOverride("separation", 5);
        _ordnancePicker.AddChild(ordBox);
        _ordnanceTitle = UiKit.MakeLabel("Load the guns with", 12, UiKit.BorderBrass, HorizontalAlignment.Left);
        ordBox.AddChild(_ordnanceTitle);
        ordBox.AddChild(MakeBattleButton("Explosive shells", () => ApplyOrdnanceChoice(ArtilleryOrdnance.HighExplosive), 164, 28, 12, UiIconId.MortarHe));
        ordBox.AddChild(MakeBattleButton("Smoke shells", () => ApplyOrdnanceChoice(ArtilleryOrdnance.Smoke), 164, 28, 12, UiIconId.MortarSmoke));

        BuildCoach(hud);

        _resultModal = new BattleResultModal { Name = "BattleResultModal" };
        hud.AddChild(_resultModal);

        _fieldManualModal = new FieldManualModal { Name = "BattleFieldManualModal" };
        _fieldManualModal.Closed += OnBattleModalClosed;
        hud.AddChild(_fieldManualModal);

        _pauseMenuModal = new PauseMenuModal { Name = "BattlePauseMenuModal" };
        _pauseMenuModal.SetSaveVisible(false);
        _pauseMenuModal.Resumed += OnBattleModalClosed;
        _pauseMenuModal.FieldManualRequested += () => _fieldManualModal.Open(3);
        _pauseMenuModal.MainMenuRequested += AskToLeave;
        hud.AddChild(_pauseMenuModal);
        _pauseMenuModal.ShowGuideButton();
        _pauseMenuModal.GuideRequested += () =>
        {
            StartCoach();
            OnBattleModalClosed();
        };

        _confirmModal = new ConfirmModal { Name = "BattleConfirmModal" };
        _confirmModal.Closed += OnBattleModalClosed;
        hud.AddChild(_confirmModal);
    }
}
