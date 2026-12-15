using Godot;
using OverTheVeil.App;
using OverTheVeil.Core;
using OverTheVeil.Magic;
using OverTheVeil.UI;

namespace OverTheVeil.Battle;

/// <summary>Phase 3/4 tactical trench battle controller, input handler, spell bar, and HUD.</summary>
public partial class BattleScreen : Node3D
{
    private BattleSim _sim = null!;
    private BattlefieldGenerator _field = null!;
    private RtsCamera _rtsCam = null!;
    private SpellVfx _vfx = null!;
    private readonly List<RegimentView> _views = new();
    private readonly HashSet<string> _selectedIds = new();
    private readonly Dictionary<string, Button> _spellButtons = new();
    private string? _armedSpellId;

    private Alliance _playerSide = Alliance.Entente;
    private bool _dragging;
    private Vector2 _dragStart;
    private Vector2 _dragEnd;
    private Control _boxOverlay = null!;

    private Label _topLabel = null!;
    private Label _aetherLabel = null!;
    private Label _cardLabel = null!;
    private PanelContainer _endModal = null!;
    private Label _endTitle = null!;

    public override void _Ready()
    {
        var state = GameStateNode.Instance.State;
        _playerSide = state.PlayerAlliance;
        var setup = state.PendingBattle ?? CreateFallbackSetup();

        _sim = new BattleSim(setup);
        _field = new BattlefieldGenerator();
        AddChild(_field);
        _field.Build(_sim);

        _rtsCam = new RtsCamera();
        AddChild(_rtsCam);

        _vfx = new SpellVfx();
        AddChild(_vfx);
        _sim.SpellCast += _vfx.SpawnEffect;

        foreach (var sq in _sim.Squads)
        {
            var view = new RegimentView(sq);
            AddChild(view);
            _views.Add(view);
        }

        BuildHud();
        UpdateHud();
    }

    public RtsCamera GetRtsCamera() => _rtsCam;
    public IReadOnlyList<RegimentView> Views => _views;
    public BattleSim GetSim() => _sim;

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

    private void BuildHud()
    {
        var hud = new CanvasLayer();
        AddChild(hud);

        _boxOverlay = new BoxSelectOverlay(this);
        _boxOverlay.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _boxOverlay.MouseFilter = Control.MouseFilterEnum.Ignore;
        hud.AddChild(_boxOverlay);

        // Top bar
        var topPanel = new PanelContainer { CustomMinimumSize = new Vector2(0, 52) };
        topPanel.SetAnchorsPreset(Control.LayoutPreset.TopWide);
        hud.AddChild(topPanel);

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 12);
        topPanel.AddChild(row);

        _topLabel = UiKit.MakeLabel("", 18, UiKit.Parchment, HorizontalAlignment.Left);
        _topLabel.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        row.AddChild(_topLabel);

        row.AddChild(UiKit.MakeButton("Pause", () => _sim.SpeedMultiplier = 0f, 95));
        row.AddChild(UiKit.MakeButton("1x", () => _sim.SpeedMultiplier = 1f, 70));
        row.AddChild(UiKit.MakeButton("2x", () => _sim.SpeedMultiplier = 2f, 70));
        row.AddChild(UiKit.MakeButton("Retreat", () => FinishBattle(false), 120));

        // Bottom HUD: unit card + Aether spell bar
        var botPanel = new PanelContainer { CustomMinimumSize = new Vector2(0, 86) };
        botPanel.SetAnchorsPreset(Control.LayoutPreset.BottomWide);
        hud.AddChild(botPanel);

        var botCol = new VBoxContainer();
        botCol.AddThemeConstantOverride("separation", 4);
        botPanel.AddChild(botCol);

        _cardLabel = UiKit.MakeLabel("Left-click/drag to select • Right-click to move/attack/garrison • Click a spell then left-click map to cast", 15, UiKit.Parchment);
        botCol.AddChild(_cardLabel);

        var spellRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        spellRow.AddThemeConstantOverride("separation", 10);
        botCol.AddChild(spellRow);

        _aetherLabel = UiKit.MakeLabel("Aether: 25/100", 17, UiKit.Veil.Lightened(0.3f), HorizontalAlignment.Left);
        spellRow.AddChild(_aetherLabel);

        foreach (var sp in SpellBook.ForAlliance(_playerSide))
        {
            var id = sp.Id;
            var btn = UiKit.MakeButton($"{sp.Name} ({sp.AetherCost:0}Ae)", () => _armedSpellId = _armedSpellId == id ? null : id, 220);
            btn.CustomMinimumSize = new Vector2(220, 36);
            btn.AddThemeFontSizeOverride("font_size", 14);
            btn.TooltipText = sp.ShortDesc;
            spellRow.AddChild(btn);
            _spellButtons[id] = btn;
        }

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
        endBox.AddChild(UiKit.MakeButton("Return to Campaign", () => FinishBattle(true), 260));
    }

    public override void _Process(double delta)
    {
        _sim.Step((float)delta);
        foreach (var v in _views)
            v.Sync(_selectedIds.Contains(v.Squad.Id));
        _field.UpdateObjectiveVisuals();
        UpdateHud();

        if (_sim.IsFinished && !_endModal.Visible)
        {
            _endTitle.Text = _sim.Winner == _playerSide ? "Victory!" : "Defeat!";
            _endModal.Visible = true;
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton mb)
        {
            if (mb.ButtonIndex == MouseButton.Left)
            {
                if (mb.Pressed && _armedSpellId is not null)
                {
                    var hit = RayGround(mb.Position);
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
                    HandleLeftSelect();
                }
            }
            else if (mb.ButtonIndex == MouseButton.Right && mb.Pressed)
            {
                if (_armedSpellId is not null) { _armedSpellId = null; _vfx.ShowReticle(false, default, 1f); return; }
                HandleRightOrder(mb.Position);
            }
        }
        else if (@event is InputEventMouseMotion mm)
        {
            if (_armedSpellId is not null)
            {
                var hit = RayGround(mm.Position);
                if (hit is not null) _vfx.ShowReticle(true, hit.Value, SpellBook.Get(_armedSpellId).Radius);
            }
            if (_dragging)
            {
                _dragEnd = mm.Position;
                _boxOverlay.QueueRedraw();
            }
        }
    }

    private void HandleLeftSelect()
    {
        _selectedIds.Clear();
        bool isBox = _dragStart.DistanceTo(_dragEnd) > 12f;
        var rect = new Rect2(_dragStart, _dragEnd - _dragStart).Abs();

        if (isBox)
        {
            foreach (var sq in _sim.Squads.Where(s => s.Side == _playerSide && s.IsCombatEffective))
            {
                var wp = new Vector3(sq.Position.X, 0.8f, sq.Position.Z);
                if (!_rtsCam.Camera.IsPositionBehind(wp) && rect.HasPoint(_rtsCam.Camera.UnprojectPosition(wp)))
                    _selectedIds.Add(sq.Id);
            }
        }
        else
        {
            var hit = RayGround(_dragEnd);
            if (hit is not null)
            {
                var best = _sim.Squads
                    .Where(s => s.Side == _playerSide && s.IsCombatEffective && s.Position.DistanceTo(hit.Value) < 5.5f)
                    .OrderBy(s => s.Position.DistanceTo(hit.Value))
                    .FirstOrDefault();
                if (best is not null) _selectedIds.Add(best.Id);
            }
        }
    }

    private void HandleRightOrder(Vector2 screenPos)
    {
        if (_selectedIds.Count == 0) return;
        var hit = RayGround(screenPos);
        if (hit is null) return;

        var enemy = _sim.Squads
            .Where(s => s.Side != _playerSide && s.IsAlive && s.Position.DistanceTo(hit.Value) < 5.5f)
            .OrderBy(s => s.Position.DistanceTo(hit.Value))
            .FirstOrDefault();
        if (enemy is not null)
        {
            foreach (var id in _selectedIds) _sim.IssueAttack(id, enemy.Id);
            return;
        }

        var trench = _sim.Trenches
            .Where(t => MathF.Abs(t.Center.X - hit.Value.X) <= t.HalfWidth && MathF.Abs(t.Center.Z - hit.Value.Z) < 2.6f)
            .FirstOrDefault();
        if (trench is not null && _selectedIds.Count == 1)
        {
            _sim.IssueGarrison(_selectedIds.First(), trench.Id);
            return;
        }

        int i = 0;
        foreach (var id in _selectedIds)
        {
            float offset = (i++ - (_selectedIds.Count - 1) * 0.5f) * 8f;
            _sim.IssueMove(id, new Vec2(hit.Value.X + offset, hit.Value.Z));
        }
    }

    private Vec2? RayGround(Vector2 screenPos)
    {
        var origin = _rtsCam.Camera.ProjectRayOrigin(screenPos);
        var dir = _rtsCam.Camera.ProjectRayNormal(screenPos);
        var hit = new Plane(Vector3.Up, 0f).IntersectsRay(origin, dir);
        return hit is null ? null : new Vec2(hit.Value.X, hit.Value.Z);
    }

    private void UpdateHud()
    {
        string spd = _sim.SpeedMultiplier == 0f ? "PAUSED" : $"{_sim.SpeedMultiplier:0}x";
        int entObj = _sim.Objectives.Count(o => o.Controller == Alliance.Entente);
        int cpObj = _sim.Objectives.Count(o => o.Controller == Alliance.CentralPowers);
        _topLabel.Text = $"  {_sim.Setup.SectorName}  |  Time {_sim.ElapsedTime:0}s ({spd})  |  Objectives: Entente {entObj} - {cpObj} Central Powers";
        float ae = _sim.Aether.Get(_playerSide);
        _aetherLabel.Text = $"Aether: {ae:0}/{AetherPool.MaxAether:0}";
        foreach (var (id, btn) in _spellButtons)
        {
            var sp = SpellBook.Get(id);
            float cd = _sim.SpellCooldown(_playerSide, id);
            btn.Disabled = cd > 0f || ae < sp.AetherCost;
            btn.Text = cd > 0f ? $"{sp.Name} ({cd:0}s)" : $"{(_armedSpellId == id ? "▶ " : "")}{sp.Name} ({sp.AetherCost:0}Ae)";
        }

        if (_selectedIds.Count == 1)
        {
            var sq = _sim.GetSquad(_selectedIds.First());
            if (sq is not null)
                _cardLabel.Text = $"{sq.Def.Name}  |  Models {sq.AliveModels}/{sq.Def.ModelCount}  |  HP {sq.TotalHp:0}  |  Morale {sq.Morale:0}/{sq.Def.Morale}  |  Suppression {sq.Suppression:0}%";
        }
        else if (_selectedIds.Count > 1)
        {
            _cardLabel.Text = $"{_selectedIds.Count} regiments selected — Right-click to move or attack";
        }
    }

    private void FinishBattle(bool useWinner)
    {
        var state = GameStateNode.Instance.State;
        if (state.PendingBattle?.OnCompleted is not null)
        {
            var outcome = useWinner
                ? _sim.BuildOutcome()
                : _sim.BuildOutcome() with { AttackerWon = _sim.Setup.AttackerAlliance != _playerSide };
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
