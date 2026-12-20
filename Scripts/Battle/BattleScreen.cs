using Godot;
using OverTheVeil.App;
using OverTheVeil.Core;
using OverTheVeil.Magic;
using OverTheVeil.UI;

namespace OverTheVeil.Battle;

/// <summary>
/// Tactical trench battle controller: unit selection, stances, Over-the-Top assaults,
/// direct artillery batteries (Point, Creeping, Smoke), Aether spells, and Tactical Pause (Space).
/// </summary>
public partial class BattleScreen : Node3D
{
    [Export(PropertyHint.Range, "10,15,0.5")] public float FrontSectorCaptureSeconds { get; set; } = 12f;
    [Export(PropertyHint.Range, "10,20,0.5")] public float CommandTrenchCaptureSeconds { get; set; } = 15f;
    [Export(PropertyHint.Range, "0.05,0.35,0.01")] public float BreakthroughRefundRatio { get; set; } = 0.15f;
    [Export] public float MomentumPerRegiment { get; set; } = 25f;
    [Export] public float CasualtyDrainMultiplier { get; set; } = 1.0f;
    [Export] public float StalemateTimerSeconds { get; set; } = 900f;
    [Export(PropertyHint.Range, "1,6,1")] public int HastyTrenchMaxUses { get; set; } = 3;
    [Export(PropertyHint.Range, "10,15,0.5")] public float HastyTrenchDigSeconds { get; set; } = 12f;
    [Export(PropertyHint.Range, "0.35,0.75,0.05")] public float HastyTrenchRifleDamageMult { get; set; } = 0.50f;
    [Export(PropertyHint.Range, "0.60,1.00,0.05")] public float HastyTrenchArtilleryDamageMult { get; set; } = 0.80f;

    private BattleSim _sim = null!;
    private BattlefieldGenerator _field = null!;
    private RtsCamera _rtsCam = null!;
    private SpellVfx _vfx = null!;
    private CombatVfx _combatVfx = null!;
    private OrderPreviewArrow _orderPreview = null!;
    private BattleOrderOverlay _orderOverlay = null!;
    private BattleMinimap _minimap = null!;
    private ArtilleryController _artilleryCtrl = null!;
    private UnitGroundShadowPool _shadowPool = null!;
    private CombatLightPool _lightPool = null!;

    private readonly BattleSelectionManager _selection = new();
    private readonly UnitController _unitCtrl = new();
    private readonly BattleClock _clock = new();
    private readonly SoldierMotion _soldierMotion = new();
    private readonly List<RegimentView> _views = new();
    private readonly Dictionary<string, RegimentView> _viewsById = new();
    private readonly Dictionary<string, Button> _spellButtons = new();
    private readonly Dictionary<string, Button> _unitCards = new();
    private readonly Dictionary<string, Button> _artilleryCards = new();
    private readonly Dictionary<string, Button> _reserveButtons = new();
    private GridContainer _cardsGrid = null!;
    private UiKit.HoverTooltipCard _hoverCard = null!;
    private PanelContainer _ordnancePicker = null!;
    private Label _ordnanceTitle = null!;
    private string? _ordnanceTargetBatteryId;
    private string? _armedSpellId;
    private SquadMortarKind _armedMortar = SquadMortarKind.None;
    private bool _armedHastyTrench;
    private Decal _mortarRangeRing = null!;
    private Decal _mortarReticle = null!;

    private Alliance _playerSide = Alliance.Entente;
    private bool _dragging;
    private Vector2 _dragStart;
    private Vector2 _dragEnd;
    private bool _rightDragging;
    private Vec2 _rightDragStartGround;
    private Vec2 _rightDragCurrentGround;
    private Control _boxOverlay = null!;

    private Label _topLabel = null!;
    private Label _roleBadge = null!;
    private Label _timerLabel = null!;
    private Label _momentumLabel = null!;
    private ProgressBar _momentumBar = null!;
    private PanelContainer _refundToast = null!;
    private Label _refundToastLabel = null!;
    private float _refundToastTimer;
    private readonly Dictionary<string, Label> _sectorBadges = new();
    private Label _munitionsLabel = null!;
    private PanelContainer _pauseBanner = null!;
    private Button _playPauseBtn = null!;
    private Button _heMortarBtn = null!;
    private Button _smokeMortarBtn = null!;
    private Button _digTrenchBtn = null!;
    private Label _dangerLabel = null!;
    private Label _aetherLabel = null!;
    private Label _cardLabel = null!;
    private PanelContainer _endModal = null!;
    private Label _endTitle = null!;
    private PauseMenuModal _pauseMenuModal = null!;
    private FieldManualModal _fieldManualModal = null!;
    private float _preModalSpeed = 1f;
    private bool _pausedByModal;

    private bool AnyBattleModalOpen =>
        _pauseMenuModal.Visible || _fieldManualModal.Visible || _endModal.Visible;

    public override void _Ready()
    {
        var state = GameStateNode.Instance.State;
        var setup = state.PendingBattle ?? CreateFallbackSetup();
        if (setup.Rules is null)
        {
            setup = setup with
            {
                Rules = new BattleRulesConfig(
                    FrontSectorCaptureSeconds: FrontSectorCaptureSeconds,
                    CommandTrenchCaptureSeconds: CommandTrenchCaptureSeconds,
                    CaptureZoneRadius: 8.5f,
                    BreakthroughRefundRatio: BreakthroughRefundRatio,
                    StalemateTimerSeconds: StalemateTimerSeconds,
                    MomentumPerRegiment: MomentumPerRegiment,
                    MinStartingMomentum: 50f,
                    CasualtyDrainMultiplier: CasualtyDrainMultiplier,
                    AllowSyntheticReserves: false,
                    HastyTrenchMaxUses: HastyTrenchMaxUses,
                    HastyTrenchDigSeconds: HastyTrenchDigSeconds,
                    HastyTrenchRifleDamageMult: HastyTrenchRifleDamageMult,
                    HastyTrenchArtilleryDamageMult: HastyTrenchArtilleryDamageMult),
            };
        }
        _playerSide = setup.PlayerSide;

        _sim = new BattleSim(setup, startPaused: true);
        _sim.BreakthroughRefundTriggered += OnBreakthroughRefund;
        _sim.HastyTrenchConstructed += tr => _field.SpawnHastyTrench(tr);
        Playtest.PlaytestWatch.Attach(_sim);
        _field = new BattlefieldGenerator();
        AddChild(_field);
        _field.Build(_sim);

        _rtsCam = new RtsCamera();
        AddChild(_rtsCam);
        float playerSign = _playerSide == Alliance.Entente ? -1f : 1f;
        float initialYaw = _playerSide == Alliance.Entente ? 180f : 0f;
        _rtsCam.SetView(new Vector3(0f, 0f, playerSign * 18f), 46f, 44f, initialYaw);

        _lightPool = new CombatLightPool { Name = "CombatLights" };
        AddChild(_lightPool);

        _vfx = new SpellVfx();
        _vfx.SetLightPool(_lightPool);
        AddChild(_vfx);
        _sim.SpellCast += _vfx.SpawnEffect;

        _combatVfx = new CombatVfx();
        _combatVfx.SetLightPool(_lightPool);
        AddChild(_combatVfx);
        _sim.CraterSpawned += (cx, cz, r, _) => _field.SpawnCrater(new Vector3(cx, TerrainTextures.SampleHeight(cx, cz), cz), r);
        _sim.SquadMortarFired += (from, to, kind) =>
        {
            var muzzle = new Vector3(from.X, TerrainTextures.SampleHeight(from.X, from.Z) + 0.9f, from.Z);
            var impact = new Vector3(to.X, TerrainTextures.SampleHeight(to.X, to.Z) + 0.15f, to.Z);
            _combatVfx.SpawnManualArtilleryShell(muzzle, impact, 1.35f, kind == SquadMortarKind.Smoke);
        };

        _orderPreview = new OrderPreviewArrow();
        AddChild(_orderPreview);

        _orderOverlay = new BattleOrderOverlay();
        AddChild(_orderOverlay);

        _mortarRangeRing = new Decal
        {
            TextureAlbedo = DecalTextures.Reticle(),
            TextureEmission = DecalTextures.Reticle(),
            Modulate = new Color(0.92f, 0.72f, 0.32f, 0.70f),
            AlbedoMix = 0.68f,
            EmissionEnergy = 0.45f,
            UpperFade = 0.35f,
            LowerFade = 0.35f,
            CullMask = 1,
            Visible = false,
        };
        AddChild(_mortarRangeRing);

        _mortarReticle = new Decal
        {
            TextureAlbedo = DecalTextures.Reticle(),
            TextureEmission = DecalTextures.Reticle(),
            Modulate = new Color(1.0f, 0.56f, 0.22f, 0.86f),
            AlbedoMix = 0.72f,
            EmissionEnergy = 0.65f,
            Size = new Vector3(10.0f, 6f, 10.0f),
            UpperFade = 0.35f,
            LowerFade = 0.35f,
            CullMask = 1,
            Visible = false,
        };
        AddChild(_mortarReticle);

        _artilleryCtrl = new ArtilleryController { Name = "ArtilleryController" };
        AddChild(_artilleryCtrl);
        _artilleryCtrl.Initialize(_sim, _combatVfx, _playerSide);

        _shadowPool = new UnitGroundShadowPool { Name = "UnitGroundShadows" };
        AddChild(_shadowPool);
        int totalModels = 0;
        foreach (var sq in _sim.Squads) totalModels += sq.Def.ModelCount;
        _shadowPool.EnsureCapacity(totalModels + 32);

        foreach (var sq in _sim.Squads)
        {
            var view = new RegimentView(sq, _sim, _soldierMotion, pos => _combatVfx.SpawnMudBurst(pos, 6, 0.9f), _shadowPool)
            { Footfall = (p, s) => _combatVfx.SpawnMudBurst(p, 3, 0.35f + 0.35f * s) };
            AddChild(view);
            _views.Add(view);
            _viewsById[sq.Id] = view;
        }
        _combatVfx.SetSquadViewLookup(id => _viewsById.TryGetValue(id, out var v) ? v : null);
        _sim.ReinforcementDeployed += OnReinforcementDeployed;

        BuildHud();
        UpdateHud();
        Audio.AudioManager.PlayAmbient(Audio.SoundIds.AmbientTrench);
    }

    private void OnReinforcementDeployed(SquadState sq)
    {
        var view = new RegimentView(sq, _sim, _soldierMotion, pos => _combatVfx.SpawnMudBurst(pos, 6, 0.9f), _shadowPool)
            { Footfall = (p, s) => _combatVfx.SpawnMudBurst(p, 3, 0.35f + 0.35f * s) };
        AddChild(view);
        _views.Add(view);
        _viewsById[sq.Id] = view;

        if (sq.Side == _playerSide && !_unitCards.ContainsKey(sq.Id))
        {
            var card = MakeUnitCardButton(sq);
            _cardsGrid.AddChild(card);
            _unitCards[sq.Id] = card;
        }
        UpdateHud();
    }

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

    public RtsCamera GetRtsCamera() => _rtsCam;
    public IReadOnlyList<RegimentView> Views => _views;
    public BattleSim GetSim() => _sim;
    public CombatVfx GetCombatVfx() => _combatVfx;
    public SpellVfx GetSpellVfx() => _vfx;

    public void SelectSquads(IEnumerable<string> ids)
    {
        _selection.SelectedIds.Clear();
        foreach (var id in ids)
        {
            var sq = _sim.GetSquad(id);
            if (sq is not null && sq.IsCombatEffective)
                _selection.SelectedIds.Add(id);
        }
    }

    private static BattleSetup CreateFallbackSetup() => new(
        "verdun",
        "Verdun",
        Alliance.Entente,
        Alliance.CentralPowers,
        new BattleRegimentSpec[]
        {
            new("fr_poilu", 28),
            new("fr_templars", 12),
            new("gb_markiv", 1),
            new("fr_canon75", 4),
        },
        new BattleRegimentSpec[]
        {
            new("de_infanterie", 28),
            new("de_ironhex", 12),
            new("ah_golem", 1),
            new("ah_skoda", 4),
        },
        null);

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

    private void OpenBattleModal(Action openAction)
    {
        if (!_pausedByModal)
        {
            _preModalSpeed = _sim.SpeedMultiplier;
            _sim.SpeedMultiplier = 0f;
            _pausedByModal = true;
        }
        openAction();
    }

    private void OnBattleModalClosed()
    {
        if (!AnyBattleModalOpen && _pausedByModal)
        {
            _sim.SpeedMultiplier = _preModalSpeed;
            _pausedByModal = false;
        }
    }

    private void ArmArtilleryMode(ArtilleryFireMode mode)
    {
        CancelFrontlineMortar();
        _armedSpellId = null;
        string? batId = _artilleryCtrl.SelectedBatteryId
            ?? _sim.Squads.FirstOrDefault(s => s.Side == _playerSide && s.Def.Has(UnitTrait.Artillery) && s.IsCombatEffective)?.Id;
        if (batId is not null)
            _artilleryCtrl.SelectBattery(batId, mode);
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

    /// <summary>How far drawing has moved from the previous simulation tick towards the current one (0..1).</summary>
    public float InterpAlpha => _clock.Alpha;

    private float _hudTimer;
    private void TogglePause() => _sim.IsPaused = !_sim.IsPaused;

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        int ticks = _clock.Advance(dt, _sim.SpeedMultiplier, out float simDt);
        for (int i = 0; i < ticks; i++)
        {
            _sim.StepFixed(BattleClock.FixedTick);
            _soldierMotion.Tick(_sim);
        }

        float vfxScale = _sim.IsFinished ? 0f : _sim.SpeedMultiplier;
        _lightPool.TimeScale = vfxScale;
        _vfx.TimeScale = vfxScale;
        _combatVfx.UpdateFromSim(_sim, dt);
        float alpha = _clock.Alpha;
        float battleTime = _clock.VisualTime;
        foreach (var v in _views)
            v.Sync(_selection.SelectedIds.Contains(v.Squad.Id) || _artilleryCtrl.SelectedBatteryId == v.Squad.Id, simDt, battleTime, alpha);
        _orderOverlay.Sync(_sim, _playerSide, _selection.SelectedIds);
        _field.SyncHastyTrenches(_sim);
        _field.UpdateObjectiveVisuals(battleTime);

        if (_refundToastTimer > 0f)
        {
            _refundToastTimer = Math.Max(0f, _refundToastTimer - dt);
            _refundToast.Visible = _refundToastTimer > 0f;
            _refundToast.Modulate = new Color(1f, 1f, 1f, Math.Clamp(_refundToastTimer, 0f, 1f));
        }

        _hudTimer += dt;
        if (_hudTimer >= 0.1f || _sim.IsPaused)
        {
            _hudTimer = 0f;
            UpdateHud();
        }

        if (_sim.IsFinished && !_endModal.Visible)
        {
            var outcome = _sim.BuildOutcome();
            int atkAlive = outcome.AttackerSurvivingModels.Sum();
            int defAlive = outcome.DefenderSurvivingModels.Sum();
            int atkStart = _sim.Setup.AttackerRegiments.Sum(r => r.ModelCount);
            int defStart = _sim.Setup.DefenderRegiments.Sum(r => r.ModelCount);
            string resultWord = _sim.Winner == _playerSide ? "Victory!" : "Defeat!";
            _endTitle.Text = $"{resultWord} ({outcome.WinReason})\n" +
                $"Attacker: {atkAlive}/{atkStart} men • {outcome.AttackerMunitionsRemaining} Mun  |  " +
                $"Defender: {defAlive}/{defStart} men • {outcome.DefenderMunitionsRemaining} Mun";
            _endModal.Visible = true;
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventKey key && key.Pressed && !key.Echo)
        {
            if (key.Keycode == Key.Escape)
            {
                if (_fieldManualModal.Visible)
                {
                    _fieldManualModal.Close();
                    return;
                }
                if (_pauseMenuModal.Visible)
                {
                    _pauseMenuModal.Close();
                    OnBattleModalClosed();
                    return;
                }
                if (_ordnancePicker.Visible)
                {
                    _ordnancePicker.Visible = false;
                    return;
                }
                if (_armedSpellId is not null || _artilleryCtrl.ArmedMode != ArtilleryFireMode.None || _armedMortar != SquadMortarKind.None || _armedHastyTrench)
                {
                    _armedSpellId = null;
                    _vfx.ShowReticle(false, default, 1f);
                    _artilleryCtrl.CancelMode();
                    CancelFrontlineMortar();
                    CancelHastyTrenchPlacement();
                    return;
                }
                if (!_endModal.Visible)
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
            if (key.Keycode == Key.T && _sim.Setup.PlayerRole == BattleRole.Attacker)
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
                    _dragging = false;
                    _dragEnd = mb.Position;
                    _boxOverlay.QueueRedraw();
                    _selection.HandleClickOrBox(_sim, _playerSide, _rtsCam.Camera, _dragStart, _dragEnd, Input.IsKeyPressed(Key.Shift));

                    // If an artillery battery was clicked, also focus it in ArtilleryController
                    if (_selection.SelectedIds.Count == 1)
                    {
                        var sq = _sim.GetSquad(_selection.SelectedIds.First());
                        if (sq is not null && sq.Def.Has(UnitTrait.Artillery))
                            _artilleryCtrl.SelectBattery(sq.Id, ArtilleryFireMode.PointBombardment);
                    }
                }
            }
            else if (mb.ButtonIndex == MouseButton.Right)
            {
                if (mb.Pressed)
                {
                    if (_armedSpellId is not null) { _armedSpellId = null; _vfx.ShowReticle(false, default, 1f); return; }
                    var hitArt = PickFriendlyArtilleryAt(mb.Position);
                    if (hitArt is not null)
                    {
                        OpenOrdnancePicker(hitArt.Id, mb.Position);
                        return;
                    }
                    if (_selection.SelectedIds.Count == 0) return;
                    var hit = TerrainRaycaster.RayGround(_rtsCam.Camera, mb.Position);
                    if (hit is not null)
                    {
                        _rightDragging = true;
                        _rightDragStartGround = hit.Value;
                        _rightDragCurrentGround = hit.Value;
                    }
                }
                else if (_rightDragging)
                {
                    _rightDragging = false;
                    _orderPreview.HidePreview();
                    var deltaGround = _rightDragCurrentGround - _rightDragStartGround;
                    if (deltaGround.Length > 1.2f)
                        _unitCtrl.IssueFormationDrag(_sim, _selection.SelectedIds, _rightDragStartGround, _rightDragCurrentGround);
                    else
                        _unitCtrl.IssueRightClickOrder(_sim, _playerSide, _rtsCam.Camera, mb.Position, _selection.SelectedIds);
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
                    _rightDragCurrentGround = hit.Value;
                    var deltaGround = _rightDragCurrentGround - _rightDragStartGround;
                    if (deltaGround.Length > 1.2f)
                    {
                        float spacing = UnitController.ComputeFormationSpacing(deltaGround.Length, _selection.SelectedIds.Count);
                        _orderPreview.ShowPreview(_rightDragStartGround, deltaGround.Normalized(), Math.Max(6f, _selection.SelectedIds.Count * spacing));
                    }
                    else
                        _orderPreview.HidePreview();
                }
            }
        }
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
                        CoverState.Trench => " | IN TRENCH (-70% Arty)",
                        CoverState.HastyTrench => $" | HASTY TRENCH (-{(1f - _sim.Rules.HastyTrenchRifleDamageMult) * 100f:0}% Rifle / -{(1f - _sim.Rules.HastyTrenchArtilleryDamageMult) * 100f:0}% Arty)",
                        CoverState.Crater => " | CRATER COVER (-50% Arty)",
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
                    CoverState.Trench => " [TRENCH]",
                    CoverState.HastyTrench => " [HASTY]",
                    CoverState.Crater => " [CRATER]",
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
        _ordnanceTitle.Text = $"{sq.Def.Name} ({(ord == ArtilleryOrdnance.Smoke ? "Smoke" : "HE")})";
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

    private string DescribeSquadTip(string squadId)
    {
        var sq = _sim.GetSquad(squadId);
        if (sq is null) return "";
        string cov = sq.CurrentCover switch
        {
            CoverState.Trench => "In Trench (-70% artillery dmg, -50% suppression)",
            CoverState.Crater => "Crater Cover (-50% artillery dmg, -35% suppression)",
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
        return $"{spec.BatteryClass} [{ord}] — Range {spec.MinRange:0}–{spec.MaxRange:0}m. L-Click to aim, R-Click to switch HE/Smoke.";
    }

    private void FinishBattle(bool useWinner)
    {
        var state = GameStateNode.Instance.State;
        if (state.PendingBattle?.OnCompleted is not null)
        {
            var outcome = useWinner
                ? _sim.BuildOutcome()
                : _sim.BuildOutcome() with
                {
                    AttackerWon = _sim.Setup.AttackerAlliance != _playerSide,
                    WinReason = "Tactical Withdrawal",
                };
            state.PendingBattle.OnCompleted(outcome);
            state.PendingBattle = null;
            SceneRouter.GoToCampaign(this);
        }
        else
        {
            state.PendingBattle = null;
            SceneRouter.GoToMainMenu(this);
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
