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

        var badgeOverlay = new UnitBadgeOverlay(_sim, _rtsCam, _selection.SelectedIds, () => _clock.Alpha) { Name = "UnitBadgeOverlay" };
        hud.AddChild(badgeOverlay);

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
        var rolePanel = new PanelContainer();
        UiKit.StylePanel(rolePanel, brassAccent: playerAttacking, padH: 8, padV: 2);
        _roleBadge = UiKit.MakeLabel(
            playerAttacking ? "ATTACKING" : "DEFENDING",
            12,
            playerAttacking ? new Color(1.0f, 0.72f, 0.42f) : new Color(0.64f, 0.84f, 1.0f));
        rolePanel.AddChild(_roleBadge);
        row.AddChild(rolePanel);

        _topLabel = UiKit.MakeLabel("", 13, UiKit.Parchment, HorizontalAlignment.Left);
        row.AddChild(_topLabel);

        if (_sim.Setup.DateLabel.Length > 0)
            row.AddChild(UiKit.MakeLabel(_sim.Setup.DateLabel, 11, new Color(UiKit.Parchment, 0.65f), HorizontalAlignment.Left));

        _timerLabel = UiKit.MakeLabel("15:00", 14, UiKit.Parchment);
        row.AddChild(_timerLabel);

        var momBox = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        momBox.AddThemeConstantOverride("separation", 6);
        _momentumBar = new ProgressBar
        {
            MinValue = 0,
            MaxValue = Math.Max(1f, _sim.StartingAssaultMomentum),
            Value = _sim.AssaultMomentum,
            ShowPercentage = false,
            CustomMinimumSize = new Vector2(140, 16),
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
        };
        momBox.AddChild(_momentumBar);
        _momentumLabel = UiKit.MakeLabel("", 12, UiKit.Parchment, HorizontalAlignment.Left);
        momBox.AddChild(_momentumLabel);
        row.AddChild(momBox);

        var (mPill, mVal) = UiKit.MakeResourcePill(UiIconId.Munitions, "Army Munitions stockpile for Artillery & Smoke");
        _munitionsLabel = mVal;
        row.AddChild(mPill);

        _playPauseBtn = MakeBattleButton("Play", TogglePause, 96, 30, 12, UiIconId.Play, true, "Toggle Tactical Pause (Space)");
        row.AddChild(_playPauseBtn);
        row.AddChild(MakeBattleButton("1x", () => _sim.SetSpeed(1f), 52, 30, 12, UiIconId.Speed1x, false, "Normal battle speed"));
        row.AddChild(MakeBattleButton("2x", () => _sim.SetSpeed(2f), 52, 30, 12, UiIconId.Speed2x, false, "Fast battle speed"));
        row.AddChild(MakeBattleButton("", () => OpenBattleModal(() => _fieldManualModal.Open(3)), 36, 30, 12, UiIconId.Help, false, "Field Manual"));
        row.AddChild(MakeBattleButton("Menu", () => OpenBattleModal(() => _pauseMenuModal.Open()), 78, 30, 12, UiIconId.Menu, false, "Game Menu (Esc)"));
        row.AddChild(MakeBattleButton("Retreat", () => FinishBattle(false), 86, 30, 12, UiIconId.Retreat, false, "Withdraw to Campaign"));

        // Second top row: live control & contested status for the 3 front sectors + Command Trench
        var sectorRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        sectorRow.AddThemeConstantOverride("separation", 10);
        topCol.AddChild(sectorRow);
        foreach (var obj in _sim.Objectives)
        {
            var pill = new PanelContainer();
            UiKit.StylePanel(pill, brassAccent: obj.Kind == ObjectiveKind.CommandTrench, padH: 8, padV: 2);
            var lbl = UiKit.MakeLabel(obj.Kind == ObjectiveKind.CommandTrench ? "CMD" : obj.Name, 11, UiKit.Parchment);
            pill.AddChild(lbl);
            sectorRow.AddChild(pill);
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
        var pLbl = UiKit.MakeLabel("TACTICAL PAUSE — Issue orders, then press SPACE or click PLAY", 14, UiKit.Parchment);
        pLbl.MouseFilter = Control.MouseFilterEnum.Ignore;
        _pauseBanner.AddChild(pLbl);
        hud.AddChild(_pauseBanner);

        // Danger zone warning banner
        _dangerLabel = UiKit.MakeLabel("⚠ DANGER: FRIENDLY TROOPS IN ACTIVE BARRAGE ZONE!", 16, new Color(1f, 0.28f, 0.22f));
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

        _hoverCard = new UiKit.HoverTooltipCard { Name = "BattleHoverTooltip" };
        hud.AddChild(_hoverCard);

        var botCol = new VBoxContainer();
        botCol.AddThemeConstantOverride("separation", 4);
        botPanel.AddChild(botCol);

        var infoAndStanceRow = new HBoxContainer();
        infoAndStanceRow.AddThemeConstantOverride("separation", 6);
        botCol.AddChild(infoAndStanceRow);

        _cardLabel = UiKit.MakeLabel("L-Click/Drag select • R-Click/Drag move & facing • Q/E Mortars • Space pause", 12, UiKit.Parchment, HorizontalAlignment.Left);
        _cardLabel.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        infoAndStanceRow.AddChild(_cardLabel);

        var holdBtn = MakeBattleButton("Hold", () => _unitCtrl.ApplyStance(_sim, _selection.SelectedIds, UnitStance.HoldFire), 70, 28, 11, UiIconId.HoldFire);
        UiKit.BindHoverTip(holdBtn, _hoverCard, "Hold Fire: Cease ranged fire to stay concealed or conserve discipline.");
        infoAndStanceRow.AddChild(holdBtn);

        var dugBtn = MakeBattleButton("Dug-In", () => _unitCtrl.ApplyStance(_sim, _selection.SelectedIds, UnitStance.DugIn), 78, 28, 11, UiIconId.DugIn);
        UiKit.BindHoverTip(dugBtn, _hoverCard, "Dug-In: Take -35% ranged damage in cover, at half movement speed.");
        infoAndStanceRow.AddChild(dugBtn);

        var chargeBtn = MakeBattleButton("Charge", () => _unitCtrl.ApplyStance(_sim, _selection.SelectedIds, UnitStance.Charge), 78, 28, 11, UiIconId.Charge);
        UiKit.BindHoverTip(chargeBtn, _hoverCard, "Charge: +25% speed & +30% melee damage, but +15% incoming fire.");
        infoAndStanceRow.AddChild(chargeBtn);

        var fallBtn = MakeBattleButton("Fall Back", () => _unitCtrl.ApplyStance(_sim, _selection.SelectedIds, UnitStance.FallBack), 84, 28, 11, UiIconId.FallBack);
        UiKit.BindHoverTip(fallBtn, _hoverCard, "Fall Back: Withdraw selected squads toward your rear trench line.");
        infoAndStanceRow.AddChild(fallBtn);

        bool isPlayerAttacker = _sim.Setup.PlayerRole == BattleRole.Attacker;
        var overTopBtn = MakeBattleButton("Over Top!", () => _unitCtrl.IssueOverTheTop(_sim, _playerSide, _selection.SelectedIds), 96, 28, 11, UiIconId.OverTheTop, isPlayerAttacker);
        UiKit.BindHoverTip(overTopBtn, _hoverCard, "Over the Top!: Order selected squads to charge forward into No Man's Land.");
        infoAndStanceRow.AddChild(overTopBtn);

        _digTrenchBtn = MakeBattleButton($"Dig Trench [T] ({_sim.HastyTrenchesAvailableToOrder}/{_sim.Rules.HastyTrenchMaxUses})", ToggleHastyTrenchPlacement, 148, 28, 11, UiIconId.DugIn, false);
        _digTrenchBtn.Visible = isPlayerAttacker;
        UiKit.BindHoverTip(_digTrenchBtn, _hoverCard, $"Dig Hasty Forward Trench [T]: {_sim.Rules.HastyTrenchDigSeconds:0}s exposed dig in No Man's Land. Solid rifle cover (-{(1f - _sim.Rules.HastyTrenchRifleDamageMult) * 100f:0}%), light artillery cover (-{(1f - _sim.Rules.HastyTrenchArtilleryDamageMult) * 100f:0}%).");
        infoAndStanceRow.AddChild(_digTrenchBtn);

        _heMortarBtn = MakeBattleButton("HE Mortar [Q]", () => ArmFrontlineMortar(SquadMortarKind.HighExplosive), 118, 28, 11, UiIconId.MortarHe);
        UiKit.BindHoverTip(_heMortarBtn, _hoverCard, "Frontline HE Mortar [Q]: Fires explosive shells (AoE damage + suppression).");
        infoAndStanceRow.AddChild(_heMortarBtn);

        _smokeMortarBtn = MakeBattleButton("Smoke [E]", () => ArmFrontlineMortar(SquadMortarKind.Smoke), 106, 28, 11, UiIconId.MortarSmoke);
        UiKit.BindHoverTip(_smokeMortarBtn, _hoverCard, "Frontline Smoke [E]: Drops smoke screen that blinds defending trenches.");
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
            var card = MakeUnitCardButton(sq);
            _cardsGrid.AddChild(card);
            _unitCards[sq.Id] = card;
        }

        var artBatteries = _sim.Squads.Where(s => s.Side == _playerSide && s.Def.Has(UnitTrait.Artillery)).ToList();
        foreach (var bat in artBatteries)
        {
            var batId = bat.Id;
            var card = new Button
            {
                Text = bat.Def.Name,
                Icon = IconFactory.GetUnitPortrait(bat.Def),
                CustomMinimumSize = new Vector2(182, 46),
                FocusMode = Control.FocusModeEnum.None,
                ExpandIcon = false,
                Alignment = HorizontalAlignment.Left,
            };
            card.AddThemeFontSizeOverride("font_size", 11);
            card.AddThemeConstantOverride("h_separation", 8);
            UiKit.StyleButton(card, accent: false);
            card.Pressed += () =>
            {
                Audio.AudioManager.PlayUi(Audio.SoundIds.UiClick);
                CancelFrontlineMortar();
                _armedSpellId = null;
                _artilleryCtrl.SelectBattery(batId, ArtilleryFireMode.PointBombardment);
            };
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
            var ptBtn = MakeBattleButton("Point", () => ArmArtilleryMode(ArtilleryFireMode.PointBombardment), 78, 28, 11, UiIconId.PointFire);
            UiKit.BindHoverTip(ptBtn, _hoverCard, "Point Bombardment: Fires loaded HE or Smoke shells on target point.");
            artRow.AddChild(ptBtn);
            var crBtn = MakeBattleButton("Creeping", () => ArmArtilleryMode(ArtilleryFireMode.CreepingBarrage), 88, 28, 11, UiIconId.Creeping);
            UiKit.BindHoverTip(crBtn, _hoverCard, "Creeping Barrage: Drag a corridor for 5 advancing HE lifts (2x Munitions).");
            artRow.AddChild(crBtn);
            var smBtn = MakeBattleButton("Smoke", () => ArmArtilleryMode(ArtilleryFireMode.SmokeBarrage), 78, 28, 11, UiIconId.MortarSmoke);
            UiKit.BindHoverTip(smBtn, _hoverCard, "Smoke Barrage: Drag a corridor to screen advancing infantry.");
            artRow.AddChild(smBtn);
        }

        var spellHeader = new HBoxContainer();
        spellHeader.AddThemeConstantOverride("separation", 6);
        rightCol.AddChild(spellHeader);
        _aetherLabel = UiKit.MakeLabel("Aether: 25/100", 13, UiKit.Veil.Lightened(0.3f), HorizontalAlignment.Left);
        spellHeader.AddChild(_aetherLabel);

        var spellGrid = new GridContainer { Columns = 2 };
        spellGrid.AddThemeConstantOverride("h_separation", 6);
        spellGrid.AddThemeConstantOverride("v_separation", 4);
        rightCol.AddChild(spellGrid);

        foreach (var sp in SpellBook.ForAlliance(_playerSide))
        {
            var id = sp.Id;
            var btn = MakeBattleButton($"{sp.Name} ({sp.AetherCost:0}Ae)", () =>
            {
                CancelFrontlineMortar();
                _artilleryCtrl.CancelMode();
                _armedSpellId = _armedSpellId == id ? null : id;
            }, 168, 28, 11, UiIconId.Aether);
            UiKit.StyleAetherButton(btn);
            UiKit.BindHoverTip(btn, _hoverCard, $"{sp.Name} ({sp.AetherCost:0} Aether): {sp.ShortDesc}");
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
            var rBtn = MakeBattleButton($"{def.Name} ({res.ModelCount})", () =>
            {
                _sim.TryDeployReserve(_playerSide, resId);
                UpdateHud();
            }, 148, 28, 11, icon);
            UiKit.BindHoverTip(rBtn, _hoverCard, () =>
            {
                float cd = _sim.GetReserveCooldown(_playerSide);
                return cd > 0f
                    ? $"Mobilizing reserves ({cd:0.0}s remaining)..."
                    : $"Deploy Reserve {def.Name} ({res.ModelCount} men) from rear staging area (works while paused).";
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
        _ordnanceTitle = UiKit.MakeLabel("Select Ordnance", 12, UiKit.BorderBrass, HorizontalAlignment.Left);
        ordBox.AddChild(_ordnanceTitle);
        ordBox.AddChild(MakeBattleButton("Explosive (HE)", () => ApplyOrdnanceChoice(ArtilleryOrdnance.HighExplosive), 164, 28, 11, UiIconId.MortarHe));
        ordBox.AddChild(MakeBattleButton("Smoke Shells", () => ApplyOrdnanceChoice(ArtilleryOrdnance.Smoke), 164, 28, 11, UiIconId.MortarSmoke));

        // End modal
        _endModal = new PanelContainer { Visible = false, CustomMinimumSize = new Vector2(420, 180) };
        _endModal.SetAnchorsPreset(Control.LayoutPreset.Center);
        _endModal.OffsetLeft = -210;
        _endModal.OffsetRight = 210;
        _endModal.OffsetTop = -90;
        _endModal.OffsetBottom = 90;
        hud.AddChild(_endModal);

        var endBox = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        endBox.AddThemeConstantOverride("separation", 16);
        _endModal.AddChild(endBox);
        _endTitle = UiKit.MakeLabel("", 28, UiKit.Parchment);
        endBox.AddChild(_endTitle);
        endBox.AddChild(MakeBattleButton("Return to Campaign", () => FinishBattle(true), 240, 44, 18));

        _fieldManualModal = new FieldManualModal { Name = "BattleFieldManualModal" };
        _fieldManualModal.Closed += OnBattleModalClosed;
        hud.AddChild(_fieldManualModal);

        _pauseMenuModal = new PauseMenuModal { Name = "BattlePauseMenuModal" };
        _pauseMenuModal.SetSaveVisible(false);
        _pauseMenuModal.Resumed += OnBattleModalClosed;
        _pauseMenuModal.FieldManualRequested += () => _fieldManualModal.Open(3);
        _pauseMenuModal.MainMenuRequested += () =>
        {
            GameStateNode.Instance.State.PendingBattle = null;
            GameStateNode.Instance.State.EndCampaign();
            SceneRouter.GoToMainMenu(this);
        };
        hud.AddChild(_pauseMenuModal);
    }
}
