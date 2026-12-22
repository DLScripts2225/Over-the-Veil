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
    private PanelContainer _armyPanel = null!;
    private VBoxContainer _armyBox = null!;
    private PanelContainer _battleModal = null!;
    private Label _battleTitle = null!;
    private Label _battleInfo = null!;
    private Button _cancelBattleBtn = null!;
    private PanelContainer _endCampaignModal = null!;
    private Label _endCampaignTitle = null!;
    private Label _endCampaignSummary = null!;
    private QuickStartModal _quickStartModal = null!;
    private PauseMenuModal _pauseMenuModal = null!;
    private FieldManualModal _fieldManualModal = null!;
    private PanelContainer _oddsCard = null!;
    private Label _oddsTitle = null!;
    private Label _oddsDetail = null!;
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

    private void BuildHud()
    {
        var hud = new CanvasLayer();
        AddChild(hud);

        // Top bar: Faction Crest + Nation/Turn + 6 Icon Resource Pills (Aether in glass chrome) + Help / Menu / End Turn
        var topPanel = new PanelContainer { CustomMinimumSize = new Vector2(0, 54) };
        topPanel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide);
        UiKit.StylePanel(topPanel, WarRoomTheme.FrameKind.Brass, padH: 10, padV: 6);
        hud.AddChild(topPanel);

        var topRow = new HBoxContainer();
        topRow.AddThemeConstantOverride("separation", 8);
        topPanel.AddChild(topRow);

        var crestTex = IconFactory.GetFactionCrest(GameStateNode.Instance.State.PlayerAlliance);
        if (crestTex is not null)
        {
            topRow.AddChild(new TextureRect
            {
                Texture = crestTex,
                CustomMinimumSize = new Vector2(30, 30),
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            });
        }

        _turnBadge = UiKit.MakeLabel("", 14, WarRoomTheme.BrassBright, HorizontalAlignment.Left);
        _turnBadge.CustomMinimumSize = new Vector2(142, 0);
        topRow.AddChild(_turnBadge);

        var (tPill, tVal) = UiKit.MakeResourcePill(UiIconId.Treasury, "Treasury: Construction, recruitment, and tiered army upkeep (+25% in hostile territory)");
        _treasuryVal = tVal; topRow.AddChild(tPill);
        var (fPill, fVal) = UiKit.MakeResourcePill(UiIconId.Food, "Food: Tiered army upkeep (+25% hostile; CP blockaded from Turn 8). Deficit causes 8% attrition.");
        _foodVal = fVal; topRow.AddChild(fPill);
        var (cPill, cVal) = UiKit.MakeResourcePill(UiIconId.CoalSteel, "Coal & Steel: Industry, heavy upkeep, and Munitions conversion (50 Coal -> 45 Mun)");
        _coalVal = cVal; topRow.AddChild(cPill);
        var (muPill, muVal) = UiKit.MakeResourcePill(UiIconId.Munitions, "Munitions: Resupplies armies in friendly territory for battle artillery");
        _munitionsVal = muVal; topRow.AddChild(muPill);
        var (mpPill, mpVal) = UiKit.MakeResourcePill(UiIconId.Manpower, "Manpower: Recruitment pool. Below 250 reduces industry to 75%.");
        _manpowerVal = mpVal; topRow.AddChild(mpPill);
        var (aePill, aeVal) = UiKit.MakeResourcePill(UiIconId.Aether, "Aether: Arcane energy for mythic upkeep, Sanctums, Edicts, and battle infusion", aether: true);
        _aetherVal = aeVal; topRow.AddChild(aePill);

        var spacer = new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore };
        topRow.AddChild(spacer);

        topRow.AddChild(UiKit.MakeIconButton(UiIconId.Help, "", () =>
        {
            _fieldManualModal.Open(0);
            SyncModalInputState();
        }, 38, 34, 13, false, "Open Field Manual"));
        topRow.AddChild(UiKit.MakeIconButton(UiIconId.Menu, "Menu", () =>
        {
            _pauseMenuModal.Open();
            SyncModalInputState();
        }, 90, 34, 13, false, "Open Game Menu (Save / Load / Audio / Manual)"));
        topRow.AddChild(UiKit.MakeIconButton(UiIconId.EndTurn, "End Turn", OnEndTurn, 118, 34, 13, true, "End Turn: Collect income, advance queues, rest armies"));

        // Top-right docked Strategic Minimap inside 9-slice brass bezel
        var minimapFrame = new PanelContainer();
        minimapFrame.SetAnchorsPreset(Control.LayoutPreset.TopRight);
        minimapFrame.OffsetLeft = -246;
        minimapFrame.OffsetRight = -14;
        minimapFrame.OffsetTop = 62;
        minimapFrame.OffsetBottom = 220;
        UiKit.StylePanel(minimapFrame, WarRoomTheme.FrameKind.Brass, padH: 6, padV: 6);
        hud.AddChild(minimapFrame);

        _minimap = new CampaignMinimap(_sim, _view.CameraController, () => _selection.SelectedArmyId);
        minimapFrame.AddChild(_minimap);

        // Bottom log bar (explicit offsets so it anchors cleanly at bottom edge)
        var botPanel = new PanelContainer { CustomMinimumSize = new Vector2(0, 36) };
        botPanel.SetAnchorsPreset(Control.LayoutPreset.BottomWide);
        botPanel.OffsetTop = -38;
        botPanel.OffsetBottom = 0;
        UiKit.StylePanel(botPanel, WarRoomTheme.FrameKind.Iron, padH: 12, padV: 5);
        hud.AddChild(botPanel);
        _logLabel = UiKit.MakeLabel("", 14, UiKit.Parchment, HorizontalAlignment.Center);
        botPanel.AddChild(_logLabel);

        // Bottom Province & City Panel
        _provinceHud = new ProvincePanelHud();
        hud.AddChild(_provinceHud);

        _hoverCard = new UiKit.HoverTooltipCard { Name = "CampaignHoverTooltip" };
        hud.AddChild(_hoverCard);
        _provinceHud.SetHoverCard(_hoverCard);

        // Floating Combat Odds Preview card near cursor when hovering enemy targets
        _oddsCard = new PanelContainer
        {
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            ZIndex = 95,
            CustomMinimumSize = new Vector2(260, 0),
        };
        UiKit.StylePanel(_oddsCard, brassAccent: true, padH: 10, padV: 7);
        var oddsBox = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        oddsBox.AddThemeConstantOverride("separation", 3);
        _oddsCard.AddChild(oddsBox);
        _oddsTitle = UiKit.MakeLabel("", 14, UiKit.Parchment, HorizontalAlignment.Left);
        _oddsTitle.MouseFilter = Control.MouseFilterEnum.Ignore;
        _oddsDetail = UiKit.MakeLabel("", 12, UiKit.Parchment.Darkened(0.08f), HorizontalAlignment.Left);
        _oddsDetail.MouseFilter = Control.MouseFilterEnum.Ignore;
        oddsBox.AddChild(_oddsTitle);
        oddsBox.AddChild(_oddsDetail);
        hud.AddChild(_oddsCard);

        // Left army & recruit panel
        _armyPanel = new PanelContainer { Position = new Vector2(16, 66), CustomMinimumSize = new Vector2(290, 0) };
        UiKit.StylePanel(_armyPanel, false, 10, 8);
        hud.AddChild(_armyPanel);
        _armyBox = new VBoxContainer();
        _armyBox.AddThemeConstantOverride("separation", 5);
        _armyPanel.AddChild(_armyBox);

        // Pre-battle Engagement Modal (Fight / Auto-Resolve / Retreat)
        _battleModal = new PanelContainer { Visible = false, CustomMinimumSize = new Vector2(580, 270) };
        UiKit.StylePanel(_battleModal, WarRoomTheme.FrameKind.Brass, padH: 20, padV: 16);
        _battleModal.SetAnchorsPreset(Control.LayoutPreset.Center);
        _battleModal.OffsetLeft = -290;
        _battleModal.OffsetRight = 290;
        _battleModal.OffsetTop = -135;
        _battleModal.OffsetBottom = 135;
        hud.AddChild(_battleModal);

        var modalBox = new VBoxContainer();
        modalBox.AddThemeConstantOverride("separation", 14);
        _battleModal.AddChild(modalBox);

        _battleTitle = UiKit.MakeLabel("Battle Imminent", 26, UiKit.Parchment);
        _battleInfo = UiKit.MakeLabel("", 17, UiKit.Parchment.Darkened(0.1f));
        modalBox.AddChild(_battleTitle);
        modalBox.AddChild(_battleInfo);

        var btnRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        btnRow.AddThemeConstantOverride("separation", 12);
        _cancelBattleBtn = UiKit.MakeButton("Cancel / Hold Position", OnRetreatClash, 210);
        _cancelBattleBtn.CustomMinimumSize = new Vector2(210, 46);
        _cancelBattleBtn.AddThemeFontSizeOverride("font_size", 16);
        _cancelBattleBtn.TooltipText = "Call off the attack and hold position safely without penalty";
        btnRow.AddChild(_cancelBattleBtn);
        btnRow.AddChild(UiKit.MakeButton("Auto-Resolve", OnAutoResolve, 165));
        btnRow.AddChild(UiKit.MakeButton("Fight Real-Time", OnCommandBattle, 195));
        modalBox.AddChild(btnRow);

        // End-of-Campaign Summary Modal
        _endCampaignModal = new PanelContainer { Visible = false, CustomMinimumSize = new Vector2(540, 310) };
        UiKit.StylePanel(_endCampaignModal, WarRoomTheme.FrameKind.Brass, padH: 20, padV: 16);
        _endCampaignModal.SetAnchorsPreset(Control.LayoutPreset.Center);
        _endCampaignModal.OffsetLeft = -270;
        _endCampaignModal.OffsetRight = 270;
        _endCampaignModal.OffsetTop = -155;
        _endCampaignModal.OffsetBottom = 155;
        hud.AddChild(_endCampaignModal);

        var endBox = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        endBox.AddThemeConstantOverride("separation", 14);
        _endCampaignModal.AddChild(endBox);
        _endCampaignTitle = UiKit.MakeLabel("", 30, UiKit.Parchment);
        _endCampaignSummary = UiKit.MakeLabel("", 18, UiKit.Parchment.Darkened(0.1f));
        endBox.AddChild(_endCampaignTitle);
        endBox.AddChild(_endCampaignSummary);
        endBox.AddChild(UiKit.MakeButton("Return to Main Menu", () =>
        {
            GameStateNode.Instance.State.EndCampaign();
            SceneRouter.GoToMainMenu(this);
        }, 280));

        // Quick-Start Guide, Pause Menu & Field Manual overlays (rendered above HUD)
        _fieldManualModal = new FieldManualModal { Name = "FieldManualModal" };
        _fieldManualModal.Closed += SyncModalInputState;
        hud.AddChild(_fieldManualModal);

        _pauseMenuModal = new PauseMenuModal { Name = "PauseMenuModal" };
        _pauseMenuModal.Resumed += SyncModalInputState;
        _pauseMenuModal.FieldManualRequested += () =>
        {
            _fieldManualModal.Open(0);
            SyncModalInputState();
        };
        _pauseMenuModal.SaveRequested += () =>
        {
            GameStateNode.Instance.SaveCurrentCampaign();
            _logLabel.Text = "Campaign saved.";
            _pauseMenuModal.Close();
            SyncModalInputState();
        };
        _pauseMenuModal.LoadRequested += () =>
        {
            if (GameStateNode.Instance.LoadSavedCampaign())
            {
                _sim = GameStateNode.Instance.Campaign!;
                _selection.ClearAll();
                _armyCtrl.ClearPreview();
                _pauseMenuModal.Close();
                RefreshAll();
                _logLabel.Text = "Campaign loaded.";
            }
            else
            {
                _logLabel.Text = "No saved campaign found.";
            }
        };
        _pauseMenuModal.MainMenuRequested += () =>
        {
            GameStateNode.Instance.State.EndCampaign();
            SceneRouter.GoToMainMenu(this);
        };
        hud.AddChild(_pauseMenuModal);

        _quickStartModal = new QuickStartModal { Name = "QuickStartModal" };
        _quickStartModal.StartCampaignPressed += SyncModalInputState;
        _quickStartModal.FullManualPressed += () =>
        {
            _fieldManualModal.Open(0);
            SyncModalInputState();
        };
        hud.AddChild(_quickStartModal);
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
                _armyCtrl.CancelCurrentMove();
                _logLabel.Text = "March order canceled — army halted.";
                RefreshAll();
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

        if (_forecast is { } attack)
        {
            var odds = attack.Odds;
            _oddsTitle.Text = $"Win Chance: {odds.WinChancePercent}% ({odds.Rating})";
            _oddsTitle.AddThemeColorOverride("font_color",
                odds.WinChancePercent >= 58 ? new Color(0.55f, 0.94f, 0.62f)
                : odds.WinChancePercent >= 43 ? new Color(0.98f, 0.80f, 0.40f)
                : new Color(1.0f, 0.44f, 0.36f));

            string bonus = odds.FortLevel > 0
                ? $"\nDefender Bonus: Fort Lv{odds.FortLevel}, {odds.TerrainName}"
                : $"\nTerrain: {odds.TerrainName}";
            _oddsDetail.Text =
                $"{sel.Name}: {odds.AttackerSquads} regiments, {odds.AttackerModels} men\n" +
                $"{attack.Defender.Name}: {odds.DefenderSquads} regiments, {odds.DefenderModels} men{bonus}" +
                (attack.ArrivesThisTurn ? "" : "\nToo far to attack this turn.");
            PositionOddsCard();
            return;
        }

        _oddsTitle.Text = "Nobody defends this place";
        _oddsTitle.AddThemeColorOverride("font_color", new Color(0.55f, 0.94f, 0.62f));
        _oddsDetail.Text = "Marching in takes it without a battle.";
        PositionOddsCard();
    }

    private void PositionOddsCard()
    {
        _oddsCard.ResetSize();
        var vp = GetViewport().GetVisibleRect().Size;
        var mp = GetViewport().GetMousePosition();
        float x = Math.Clamp(mp.X + 18f, 8f, MathF.Max(8f, vp.X - _oddsCard.Size.X - 8f));
        float y = Math.Clamp(mp.Y - _oddsCard.Size.Y - 14f, 60f, MathF.Max(60f, vp.Y - _oddsCard.Size.Y - 44f));
        _oddsCard.Position = new Vector2(x, y);
        _oddsCard.Visible = true;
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

    private void OnEndTurn()
    {
        if (_armyCtrl.IsAnimating) return;
        _sim.EndTurn();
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
        RefreshBattleModal();
        RefreshEndCampaignModal();
        SyncModalInputState();
    }

    private void RefreshArmyPanel()
    {
        foreach (Node c in _armyBox.GetChildren()) c.QueueFree();
        var army = _selection.SelectedArmyId is not null ? _sim.ArmyById(_selection.SelectedArmyId) : null;
        _armyPanel.Visible = army is not null;
        if (army is null) return;

        string fatigueTag = army.CanMove ? $"{army.Fatigue}" : "Exhausted";
        _armyBox.AddChild(UiKit.MakeLabel(army.Name, 17, UiKit.Parchment, HorizontalAlignment.Left));
        int year = WarCalendar.FromTurn(GameStateNode.Instance.State.Turn).WarYear;
        _armyBox.AddChild(UiKit.MakeLabel(
            $"{ArmySizes.Name(ArmySizes.Of(army))} • Strength {ArmySizes.StrengthShown(army, year)} • Men {ArmySizes.Health(army) * 100f:0}%",
            14, WarRoomTheme.BrassBright, HorizontalAlignment.Left));
        _armyBox.AddChild(UiKit.MakeLabel(
            $"Movement {army.FreeMp:0}/{army.MaxFreeMp:0} ({fatigueTag}) • Shells {army.CarriedMunitions}",
            13, army.CanMove ? UiKit.Parchment : new Color(1.0f, 0.55f, 0.42f), HorizontalAlignment.Left));

        if (_armyCtrl.IsAnimating && _armyCtrl.MovingArmy?.Id == army.Id)
        {
            var cancelMoveBtn = UiKit.MakeIconButton(UiIconId.Retreat, "Cancel Move (Esc)", () =>
            {
                _armyCtrl.CancelCurrentMove();
                _logLabel.Text = "March order canceled — army halted.";
                RefreshAll();
            }, 270, 32, 13, accent: true, "Halt army immediately before engaging");
            UiKit.BindHoverTip(cancelMoveBtn, _hoverCard, "Cancel Move: Halt this army immediately before reaching the target.");
            _armyBox.AddChild(cancelMoveBtn);
        }

        foreach (var r in army.Regiments)
            _armyBox.AddChild(UiKit.MakeLabel($"  • {r.Definition.Name} [{r.CurrentModels}/{r.Definition.ModelCount}]", 14, UiKit.Parchment.Darkened(0.1f), HorizontalAlignment.Left));

        bool inFriendly = _sim.Provinces.GetCity(army.SectorId).OwnerAlliance == army.Owner;
        if (inFriendly && _sim.HasRegimentToReinforce(army))
        {
            var rBtn = UiKit.MakeButton("Reinforce Damaged Regiments", () =>
            {
                _sim.TryReinforceArmy(army.Id);
                RefreshAll();
            }, 270);
            rBtn.CustomMinimumSize = new Vector2(270, 30);
            rBtn.AddThemeFontSizeOverride("font_size", 13);
            UiKit.BindHoverTip(rBtn, _hoverCard, $"Each damaged regiment regains up to 1/{CampaignSim.TurnsToRebuildRegiment} of its full strength, once per turn.");
            _armyBox.AddChild(rBtn);
        }

        if (army.CanMove && !army.IsEntrenched)
        {
            var entrenchBtn = UiKit.MakeButton("Dig In / Entrench (+1 Fort)", () =>
            {
                _sim.TryEntrench(army.Id);
                RefreshAll();
            }, 270);
            entrenchBtn.CustomMinimumSize = new Vector2(270, 30);
            entrenchBtn.AddThemeFontSizeOverride("font_size", 13);
            UiKit.BindHoverTip(entrenchBtn, _hoverCard, "Spend remaining MP to dig fieldworks (+1 effective Fort level until moving).");
            _armyBox.AddChild(entrenchBtn);
        }

        if (army.FreeMp > 0.4f)
        {
            var mergeTargets = _sim.Armies
                .Where(o => o.Owner == army.Owner && o.Id != army.Id && o.WorldPos.DistanceTo(army.WorldPos) <= 6.5f)
                .ToList();
            foreach (var target in mergeTargets)
            {
                var tId = target.Id;
                var mBtn = UiKit.MakeButton($"Merge into {target.Name}", () =>
                {
                    _sim.TryMergeArmies(army.Id, tId);
                    RefreshAll();
                }, 270);
                mBtn.CustomMinimumSize = new Vector2(270, 30);
                mBtn.AddThemeFontSizeOverride("font_size", 13);
                _armyBox.AddChild(mBtn);
            }
        }

        _armyBox.AddChild(UiKit.MakeLabel(inFriendly ? "Field Recruit:" : "Field Recruit (Friendly Territory Only):", 15, UiKit.Veil.Lightened(0.3f), HorizontalAlignment.Left));
        foreach (var u in UnitRoster.ForNation(army.PrimaryNation))
        {
            var cost = _sim.RecruitCost(army, u);
            string? obstacle = _sim.RecruitObstacle(army, u);
            var btn = UiKit.MakeButton($"+ {u.Name} ({cost.Treasury}T {cost.Manpower}M)", () =>
            {
                _sim.TryRecruit(army.Id, u.Id);
                RefreshAll();
            }, 270);
            btn.CustomMinimumSize = new Vector2(270, 30);
            btn.AddThemeFontSizeOverride("font_size", 13);
            btn.Disabled = obstacle is not null;
            UiKit.BindHoverTip(btn, _hoverCard, $"Costs {cost.InWords()}. {obstacle}");
            _armyBox.AddChild(btn);
        }
    }

    private void RefreshBattleModal()
    {
        var clash = _sim.PendingClash;
        _battleModal.Visible = clash is not null;
        if (clash is null) return;

        var atk = _sim.ArmyById(clash.AttackerArmyId)!;
        var def = _sim.ArmyById(clash.DefenderArmyId)!;
        var city = EuropeMapData.GetCity(clash.SectorId);
        var odds = _sim.EstimatePendingOdds();
        var player = GameStateNode.Instance.State.PlayerAlliance;
        bool playerAttacking = atk.Owner == player;
        string rolePrefix = playerAttacking ? "ATTACKING" : "DEFENDING";
        string clashType = clash.IsCityAssault ? " (City Assault)" : "";
        int playerWinChance = playerAttacking ? odds.WinChancePercent : 100 - odds.WinChancePercent;
        string fortTag = odds.FortLevel > 0 ? $" • Fort Lv{odds.FortLevel}" : "";
        _battleTitle.Text = $"{rolePrefix}: {city.Name}{clashType}";
        _battleInfo.Text =
            $"Your Win Chance: {playerWinChance}% ({AutoResolve.RatingOf(playerWinChance)})  •  Terrain: {odds.TerrainName}{fortTag}\n\n" +
            $"Attacker: {atk.Name} ({atk.Regiments.Count} sqd, {atk.TotalModels} men, {atk.CarriedMunitions} Munitions)\n" +
            $"vs\n" +
            $"Defender: {def.Name} ({def.Regiments.Count} sqd, {def.TotalModels} men, {def.CarriedMunitions} Munitions)";
        _cancelBattleBtn.Visible = _sim.CanCancelPendingClash;
    }

    private void RefreshEndCampaignModal()
    {
        _endCampaignModal.Visible = _sim.IsCampaignOver;
        if (!_sim.IsCampaignOver) return;

        var player = GameStateNode.Instance.State.PlayerAlliance;
        int turn = GameStateNode.Instance.State.Turn;
        bool won = _sim.Winner == player;
        int held = _sim.Provinces.Cities.Count(c => c.OwnerAlliance == player);
        int captured = _sim.EnemyStartingCitiesCapturedBy(player);
        int required = CampaignSim.EnemyCitiesRequiredToWin(player);
        int vp = _sim.EnemyVictoryPointsCapturedBy(player);
        int caps = _sim.EnemyCapitalsCapturedBy(player);
        int regs = _sim.Armies.Where(a => a.Owner == player).Sum(a => a.Regiments.Count);
        int models = _sim.Armies.Where(a => a.Owner == player).Sum(a => a.TotalModels);

        _endCampaignTitle.Text = won ? "CAMPAIGN VICTORY" : "CAMPAIGN DEFEAT";
        _endCampaignSummary.Text =
            $"Alliance: {NationInfo.DisplayName(player)}\n" +
            $"Turns Elapsed: {turn} ({WarCalendar.FromTurn(turn).Label})\n" +
            $"Cities Held: {held} / {_sim.Provinces.Cities.Count}\n" +
            $"Victory Points Captured: {vp} / {CampaignSim.VictoryPointsRequired}\n" +
            $"Enemy Capitals Captured: {caps} / {CampaignSim.EnemyCapitalsRequired}\n" +
            $"Enemy Cities Captured: {captured} / {required}\n" +
            $"Battles Won: {_sim.BattlesWonByPlayer} / {_sim.BattlesFought}\n" +
            $"Surviving Forces: {regs} regiments ({models} soldiers)";
    }
}
