using Godot;
using OverTheVeil.App;
using OverTheVeil.Core;
using OverTheVeil.Magic;
using OverTheVeil.UI;

namespace OverTheVeil.Battle;

/// <summary>
/// Tactical trench battle controller: unit selection, stances, Over-the-Top assaults,
/// direct artillery batteries (Point, Creeping, Smoke), Aether spells, and Tactical Pause (Space).
/// This file holds setup, the frame loop and battle end; other parts are in BattleScreen.*.cs.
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
    private readonly Dictionary<string, BattleUnitCard> _unitCards = new();
    private readonly Dictionary<string, BattleUnitCard> _artilleryCards = new();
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
    private MeterBar _momentumBar = null!;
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
        _pauseMenuModal.Visible || _fieldManualModal.Visible || _confirmModal.Visible || _endModal.Visible;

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
        _sim.TreeFelled += _field.FellTree;
        _sim.WireHit += _field.TearWire;
        _sim.StructureBroken += _field.BreakStructure;
        _field.DirtBurst = at => _combatVfx.SpawnMudBurst(at, 7, 0.9f);
        _field.DustCloud = _combatVfx.SpawnDust;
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
            var card = MakeUnitCard(sq);
            _cardsGrid.AddChild(card);
            _unitCards[sq.Id] = card;
        }
        UpdateHud();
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

    /// <summary>How far drawing has moved from the previous simulation tick towards the current one (0..1).</summary>
    public float InterpAlpha => _clock.Alpha;

    private float _hudTimer;
    private void TogglePause() => _sim.IsPaused = !_sim.IsPaused;

    /// <summary>One simulation tick together with the soldiers drawn for it. Skipping ahead must use this too, or the men lag behind.</summary>
    public void Tick()
    {
        _sim.StepFixed(BattleClock.FixedTick);
        _soldierMotion.Tick(_sim);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        int ticks = _clock.Advance(dt, _sim.SpeedMultiplier, out float simDt);
        for (int i = 0; i < ticks; i++) Tick();

        float vfxScale = _sim.IsFinished ? 0f : _sim.SpeedMultiplier;
        _lightPool.TimeScale = vfxScale;
        _vfx.TimeScale = vfxScale;
        _combatVfx.UpdateFromSim(_sim, dt);
        float alpha = _clock.Alpha;
        float battleTime = _clock.VisualTime;
        foreach (var v in _views)
            v.Sync(_selection.SelectedIds.Contains(v.Squad.Id) || _artilleryCtrl.SelectedBatteryId == v.Squad.Id, simDt, battleTime, alpha);
        _orderOverlay.Sync(_sim, _playerSide, _selection.SelectedIds);
        _field.SyncDamage(simDt);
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
            string resultWord = _sim.Winner == _playerSide ? "Victory:" : "Defeat:";
            _endTitle.Text = $"{resultWord} {outcome.WinReason}\n" +
                $"Attackers: {atkAlive} of {atkStart} men left, {outcome.AttackerMunitionsRemaining} shells\n" +
                $"Defenders: {defAlive} of {defStart} men left, {outcome.DefenderMunitionsRemaining} shells";
            _endModal.Visible = true;
        }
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
}
