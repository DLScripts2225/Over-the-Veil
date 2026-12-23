using Godot;
using OverTheVeil.App;
using OverTheVeil.Core;
using OverTheVeil.UI;

namespace OverTheVeil.Campaign;

/// <summary>
/// 1914 European Campaign screen: seamless strategic/tactical map, 5-resource + Aether HUD,
/// top-right minimap, free-roam army controller, bottom Province/City panel, and Battle Engagement modal.
/// </summary>
public partial class CampaignScreen : Node3D
{
    private CampaignSim _sim = null!;
    private CampaignView _view = null!;
    private CampaignArmyController _armyCtrl = null!;
    private CampaignMinimap _minimap = null!;
    private ProvincePanelHud _provinceHud = null!;
    private readonly CampaignSelectionState _selection = new();

    private Label _turnBadge = null!;
    private Label _treasuryVal = null!;
    private Label _foodVal = null!;
    private Label _coalVal = null!;
    private Label _munitionsVal = null!;
    private Label _manpowerVal = null!;
    private Label _aetherVal = null!;
    private Label _logLabel = null!;
    private ArmyPanelHud _armyPanel = null!;
    private BattleWindow _battleModal = null!;
    private CampaignEndModal _endCampaignModal = null!;
    private QuickStartModal _quickStartModal = null!;
    private PauseMenuModal _pauseMenuModal = null!;
    private FieldManualModal _fieldManualModal = null!;
    private AttackOddsCard _oddsCard = null!;
    private UiKit.HoverTooltipCard _hoverCard = null!;
    private (string ArmyId, SectorPoint Target)? _forecastFor;
    private AttackForecast? _forecast;

    private bool AnyModalOpen =>
        _quickStartModal.Visible ||
        _pauseMenuModal.Visible ||
        _fieldManualModal.Visible ||
        _battleModal.Visible ||
        _endCampaignModal.Visible;

    public override void _Ready()
    {
        _sim = GameStateNode.Instance.EnsureCampaign();
        Audio.AudioManager.PlayAmbient(Audio.SoundIds.AmbientWarRoom);

        _view = new CampaignView();
        _view.CityClicked += OnCityClicked;
        _view.ArmyClicked += OnArmyClicked;
        _view.EmptyTerrainClicked += OnEmptyTerrainClicked;
        _view.ArmyRightClicked += OnArmyRightClicked;
        _view.CityRightClicked += OnCityRightClicked;
        _view.TerrainHovered += OnTerrainHovered;
        _view.TerrainRightClicked += OnTerrainRightClicked;
        AddChild(_view);

        _armyCtrl = new CampaignArmyController { Name = "ArmyController" };
        _armyCtrl.Initialize(_view, _sim.Nav);
        _armyCtrl.SetSim(_sim);
        _view.OverlayRoot.AddChild(_armyCtrl);

        BuildHud();
        _provinceHud.Closed += OnProvinceClosed;
        _minimap.SetPoliticalTexture(_view.Terrain.PoliticalTexture);
        RefreshAll();

        var cmdArgs = OS.GetCmdlineUserArgs();
        bool isCaptureRun = cmdArgs.Contains("--capture-shots")
            || OS.GetCmdlineArgs().Contains("--capture-shots")
            || cmdArgs.Contains("--capture-screenshots")
            || cmdArgs.Contains("--capture-battle-video")
            || cmdArgs.Contains("--capture-showcase-video")
            || cmdArgs.Contains("--capture-playtest-review")
            || cmdArgs.Contains("--capture-extended-showcase")
            || cmdArgs.Contains("--capture-procedural-review")
            || cmdArgs.Contains("--capture-full-game-showcase")
            || App.TrailerShotRunner.RequestedShot() is not null;

        if (!GameStateNode.Instance.State.QuickStartShown && !isCaptureRun)
        {
            GameStateNode.Instance.State.QuickStartShown = true;
            _quickStartModal.Open();
        }
        SyncModalInputState();
    }

    private void SyncModalInputState()
    {
        bool blocked = AnyModalOpen;
        _view.InputBlocked = blocked;
        _view.CameraController.InputEnabled = !blocked;
        if (blocked)
        {
            _armyCtrl.ClearPreview();
            _oddsCard.Visible = false;
        }
    }

    public void ShowProvincePanel(string cityId)
    {
        _provinceHud.ShowCity(cityId, _sim, GameStateNode.Instance.State.PlayerAlliance, RefreshAll);
        SyncModalInputState();
    }

    public void HideProvincePanel()
    {
        _provinceHud.Visible = false;
        SyncModalInputState();
    }

    public void SetFieldManualVisible(bool open)
    {
        if (open) _fieldManualModal.Open(0);
        else _fieldManualModal.Close();
        SyncModalInputState();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventKey key && key.Pressed && !key.Echo && key.Keycode == Key.Escape)
        {
            if (_armyCtrl.IsAnimating)
            {
                HaltMarch();
                GetViewport().SetInputAsHandled();
                return;
            }
            if (!AnyModalOpen && _reportPanel.Visible)
            {
                _reportPanel.Put();
                GetViewport().SetInputAsHandled();
                return;
            }
            var action = _selection.HandleEscape(AnyModalOpen);
            switch (action)
            {
                case EscapeAction.CloseModal:
                    if (_fieldManualModal.Visible) _fieldManualModal.Close();
                    else if (_pauseMenuModal.Visible) _pauseMenuModal.Close();
                    else if (_quickStartModal.Visible) _quickStartModal.Close();
                    else if (_battleModal.Visible && _sim.CanCancelPendingClash) OnRetreatClash();
                    SyncModalInputState();
                    break;
                case EscapeAction.ClearSelection:
                    _armyCtrl.ClearPreview();
                    RefreshAll();
                    break;
                case EscapeAction.OpenPauseMenu:
                    _pauseMenuModal.Open();
                    SyncModalInputState();
                    break;
            }
            GetViewport().SetInputAsHandled();
        }
    }

    internal void OnArmyClicked(string armyId)
    {
        if (AnyModalOpen || _sim.PendingClash is not null || _armyCtrl.IsAnimating) return;
        var player = GameStateNode.Instance.State.PlayerAlliance;
        var result = _selection.LeftClickArmy(_sim, player, armyId);
        var army = _sim.ArmyById(armyId);
        if (army is null) return;

        if (result == ArmyClickResult.SelectedFriendly)
        {
            _view.CameraController.FocusOn(new Vector3(army.WorldPos.X, 0f, army.WorldPos.Z));
            RefreshAll();
        }
        else if (result == ArmyClickResult.InspectedEnemy)
        {
            _logLabel.Text = $"{army.Name}: {ArmySizes.Name(ArmySizes.Of(army))}, {army.Regiments.Count} regiments, {army.TotalModels} men — Right-click with a selected army to engage.";
        }
    }

    internal void OnCityClicked(string cityId)
    {
        if (AnyModalOpen || _sim.PendingClash is not null) return;
        var city = EuropeMapData.GetCity(cityId);
        _selection.LeftClickCity(cityId);
        _view.CameraController.FocusOn(new Vector3(city.X, 0f, city.Z));
        _armyCtrl.ClearPreview();
        RefreshAll();
    }

    private void OnEmptyTerrainClicked()
    {
        if (AnyModalOpen || _sim.PendingClash is not null) return;
        _selection.LeftClickEmptyTerrain();
        _armyCtrl.ClearPreview();
        RefreshAll();
    }

    private void OnProvinceClosed()
    {
        _selection.CloseCityPanel();
        RefreshAll();
    }

    internal void OnTerrainHovered(Vector3 worldPos)
    {
        if (AnyModalOpen || _sim.PendingClash is not null)
        {
            _oddsCard.Visible = false;
            return;
        }
        var sel = _selection.GetOrderableArmy(_sim, GameStateNode.Instance.State.PlayerAlliance);
        _armyCtrl.UpdateHoverPreview(sel, worldPos);
        UpdateHoverOddsCard(sel, worldPos);
    }

    private void UpdateHoverOddsCard(Army? sel, Vector3 worldPos)
    {
        if (sel is null || _armyCtrl.IsAnimating)
        {
            _oddsCard.Visible = false;
            return;
        }

        var pt = new SectorPoint(worldPos.X, worldPos.Z);
        var player = GameStateNode.Instance.State.PlayerAlliance;

        var enemyArmy = _sim.Armies
            .Where(a => a.Owner != player && a.WorldPos.DistanceTo(pt) <= 2.3f)
            .OrderBy(a => a.WorldPos.DistanceTo(pt))
            .FirstOrDefault();

        SectorPoint? target = enemyArmy?.WorldPos;
        if (enemyArmy is null)
        {
            var city = EuropeMapData.Cities
                .Where(c => new SectorPoint(c.X, c.Z).DistanceTo(pt) <= 2.0f)
                .OrderBy(c => new SectorPoint(c.X, c.Z).DistanceTo(pt))
                .FirstOrDefault();
            if (city is not null && _sim.Provinces.GetCity(city.Id).OwnerAlliance != player)
            {
                target = new SectorPoint(city.X, city.Z);
            }
        }

        if (target is null)
        {
            _oddsCard.Visible = false;
            return;
        }
        // Working out the march is slow, and the answer only changes with the target.
        if (_forecastFor != (sel.Id, target.Value))
        {
            _forecastFor = (sel.Id, target.Value);
            _forecast = _sim.ForecastAttack(sel, target.Value);
        }

        _oddsCard.ShowFor(sel, _forecast);
    }

    private void OnArmyRightClicked(string armyId)
    {
        if (AnyModalOpen || _sim.PendingClash is not null) return;
        if (_armyCtrl.IsAnimating) _armyCtrl.CancelCurrentMove();
        var sel = _selection.GetOrderableArmy(_sim, GameStateNode.Instance.State.PlayerAlliance);
        var target = _sim.ArmyById(armyId);
        if (sel is null || target is null || target.Id == sel.Id) return;
        IssueFreeRoamMove(sel, new Vector3(target.WorldPos.X, 0f, target.WorldPos.Z));
    }

    internal void OnCityRightClicked(string cityId)
    {
        if (AnyModalOpen || _sim.PendingClash is not null) return;
        if (_armyCtrl.IsAnimating) _armyCtrl.CancelCurrentMove();
        var sel = _selection.GetOrderableArmy(_sim, GameStateNode.Instance.State.PlayerAlliance);
        if (sel is null) return;
        var city = EuropeMapData.GetCity(cityId);
        IssueFreeRoamMove(sel, new Vector3(city.X, 0f, city.Z));
    }

    private void OnTerrainRightClicked(Vector3 worldPos)
    {
        if (AnyModalOpen || _sim.PendingClash is not null) return;
        if (_armyCtrl.IsAnimating) _armyCtrl.CancelCurrentMove();
        var sel = _selection.GetOrderableArmy(_sim, GameStateNode.Instance.State.PlayerAlliance);
        if (sel is null) return;
        IssueFreeRoamMove(sel, worldPos);
    }

    private void IssueFreeRoamMove(Army sel, Vector3 worldPos)
    {
        _oddsCard.Visible = false;
        var origin = sel.WorldPos;
        if (_armyCtrl.TryBeginMove(sel, worldPos, (army, dest, snappedCity) =>
        {
            _sim.CompleteFreeRoamMove(army, dest, snappedCity, origin);
            RefreshAll();
        }))
        {
            RefreshArmyPanel();
        }
    }

    private void RefreshArmyPanel()
    {
        // While a battle waits, the battle window shows the army and no other order counts.
        var army = _selection.SelectedArmyId is not null && _sim.PendingClash is null ? _sim.ArmyById(_selection.SelectedArmyId) : null;
        _armyPanel.Show(army, _sim, army is not null && _armyCtrl.IsAnimating && _armyCtrl.MovingArmy?.Id == army.Id);
    }

    private void HaltMarch()
    {
        _armyCtrl.CancelCurrentMove();
        _logLabel.Text = "March order canceled — army halted.";
        RefreshAll();
    }

    private void OnRetreatClash()
    {
        _sim.RetreatPendingClash();
        RefreshAll();
    }

    private void OnAutoResolve()
    {
        _sim.ResolvePendingAuto();
        RefreshAll();
    }

    private void OnCommandBattle()
    {
        GameStateNode.Instance.State.PendingBattle = _sim.CreateBattleSetup();
        SceneRouter.GoToBattle(this);
    }

    internal void RefreshAll()
    {
        _forecastFor = null;
        _oddsCard.Visible = false; // back with the next hover over the map
        var state = GameStateNode.Instance.State;
        var a = state.PlayerAlliance;
        var res = state.GetResources(a);
        var net = _sim.Economy.CalculateNetIncome(a, _sim.Provinces, _sim.Armies, res.Manpower, res.CoalSteel, state.Turn);

        static void SetPill(Label lbl, int val, int delta)
        {
            lbl.Text = delta >= 0 ? $"{val} (+{delta})" : $"{val} ({delta})";
            lbl.AddThemeColorOverride("font_color", delta < 0 ? new Color(0.96f, 0.45f, 0.40f) : UiKit.Parchment);
        }

        _turnBadge.Text = $"{NationInfo.DisplayName(a)} • Turn {state.Turn} • {WarCalendar.FromTurn(state.Turn).Label} • VP {_sim.EnemyVictoryPointsCapturedBy(a)}/{CampaignSim.VictoryPointsRequired}";
        SetPill(_treasuryVal, res.Treasury, net.Treasury);
        SetPill(_foodVal, res.Food, net.Food);
        SetPill(_coalVal, res.CoalSteel, net.CoalSteel);
        SetPill(_munitionsVal, res.Munitions, net.Munitions);
        SetPill(_manpowerVal, res.Manpower, net.Manpower);
        SetPill(_aetherVal, res.Aether, net.Aether);

        _logLabel.Text = _sim.LastLog;

        _selection.Validate(_sim);
        var selArmy = _selection.SelectedArmyId is not null ? _sim.ArmyById(_selection.SelectedArmyId) : null;
        _view.Refresh(_sim, _selection.SelectedArmyId);
        _armyCtrl.ShowMovementRing(selArmy);
        _minimap.QueueRedraw();
        _provinceHud.ShowCity(_selection.SelectedCityId, _sim, a, RefreshAll);
        RefreshArmyPanel();
        RefreshTurnFlow();
        _battleModal.Refresh(_sim);
        _endCampaignModal.Refresh(_sim);
        SyncModalInputState();
    }
}
