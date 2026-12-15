using Godot;
using OverTheVeil.App;
using OverTheVeil.Core;
using OverTheVeil.UI;

namespace OverTheVeil.Campaign;

/// <summary>Phase 2 campaign screen: 3D war-room map + HUD, recruitment, and pre-battle modal.</summary>
public partial class CampaignScreen : Node3D
{
    private CampaignSim _sim = null!;
    private CampaignView _view = null!;
    private string? _selectedArmyId;

    private Label _resourceLabel = null!;
    private Label _logLabel = null!;
    private PanelContainer _armyPanel = null!;
    private VBoxContainer _armyBox = null!;
    private PanelContainer _battleModal = null!;
    private Label _battleTitle = null!;
    private Label _battleInfo = null!;
    private PanelContainer _endCampaignModal = null!;
    private Label _endCampaignTitle = null!;
    private Label _endCampaignSummary = null!;

    public override void _Ready()
    {
        _sim = GameStateNode.Instance.EnsureCampaign();
        _selectedArmyId = _sim.Armies.FirstOrDefault(a => a.Owner == GameStateNode.Instance.State.PlayerAlliance)?.Id;
        Audio.AudioManager.PlayAmbient(Audio.SoundIds.AmbientWarRoom);

        _view = new CampaignView();
        _view.SectorClicked += OnSectorClicked;
        AddChild(_view);

        BuildHud();
        RefreshAll();
    }

    private void BuildHud()
    {
        var hud = new CanvasLayer();
        AddChild(hud);

        // Top bar
        var topPanel = new PanelContainer { CustomMinimumSize = new Vector2(0, 56) };
        topPanel.SetAnchorsPreset(Control.LayoutPreset.TopWide);
        hud.AddChild(topPanel);

        var topRow = new HBoxContainer();
        topRow.AddThemeConstantOverride("separation", 18);
        topPanel.AddChild(topRow);

        _resourceLabel = UiKit.MakeLabel("", 20, UiKit.Parchment, HorizontalAlignment.Left);
        _resourceLabel.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        topRow.AddChild(_resourceLabel);

        topRow.AddChild(UiKit.MakeButton("End Turn", OnEndTurn, 160));
        topRow.AddChild(UiKit.MakeButton("Save", () =>
        {
            GameStateNode.Instance.SaveCurrentCampaign();
            _logLabel.Text = "Campaign saved.";
        }, 95));
        topRow.AddChild(UiKit.MakeButton("Load", () =>
        {
            if (GameStateNode.Instance.LoadSavedCampaign())
            {
                _sim = GameStateNode.Instance.Campaign!;
                _selectedArmyId = _sim.Armies.FirstOrDefault(a => a.Owner == GameStateNode.Instance.State.PlayerAlliance)?.Id;
                RefreshAll();
                _logLabel.Text = "Campaign loaded.";
            }
        }, 95));
        Button? muteBtn = null;
        muteBtn = UiKit.MakeButton(Audio.AudioManager.Instance?.Mixer.Muted == true ? "Unmute" : "Mute", () =>
        {
            bool muted = Audio.AudioManager.ToggleMute();
            if (muteBtn is not null) muteBtn.Text = muted ? "Unmute" : "Mute";
        }, 105);
        topRow.AddChild(muteBtn);
        topRow.AddChild(UiKit.MakeButton("Menu", () =>
        {
            GameStateNode.Instance.State.EndCampaign();
            SceneRouter.GoToMainMenu(this);
        }, 120));

        // Bottom log bar
        var botPanel = new PanelContainer { CustomMinimumSize = new Vector2(0, 40) };
        botPanel.SetAnchorsPreset(Control.LayoutPreset.BottomWide);
        hud.AddChild(botPanel);
        _logLabel = UiKit.MakeLabel("", 17, UiKit.Veil.Lightened(0.3f), HorizontalAlignment.Center);
        botPanel.AddChild(_logLabel);

        // Left army & recruit panel
        _armyPanel = new PanelContainer { Position = new Vector2(16, 72), CustomMinimumSize = new Vector2(310, 0) };
        hud.AddChild(_armyPanel);
        _armyBox = new VBoxContainer();
        _armyBox.AddThemeConstantOverride("separation", 6);
        _armyPanel.AddChild(_armyBox);

        // Pre-battle modal
        _battleModal = new PanelContainer { Visible = false, CustomMinimumSize = new Vector2(520, 260) };
        _battleModal.SetAnchorsPreset(Control.LayoutPreset.Center);
        _battleModal.OffsetLeft = -260;
        _battleModal.OffsetRight = 260;
        _battleModal.OffsetTop = -130;
        _battleModal.OffsetBottom = 130;
        hud.AddChild(_battleModal);

        var modalBox = new VBoxContainer();
        modalBox.AddThemeConstantOverride("separation", 14);
        _battleModal.AddChild(modalBox);

        _battleTitle = UiKit.MakeLabel("Battle Imminent", 28, UiKit.Parchment);
        _battleInfo = UiKit.MakeLabel("", 18, UiKit.Parchment.Darkened(0.1f));
        modalBox.AddChild(_battleTitle);
        modalBox.AddChild(_battleInfo);

        var btnRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        btnRow.AddThemeConstantOverride("separation", 16);
        btnRow.AddChild(UiKit.MakeButton("Auto-Resolve", OnAutoResolve, 210));
        btnRow.AddChild(UiKit.MakeButton("Command Trench Battle", OnCommandBattle, 250));
        modalBox.AddChild(btnRow);

        // End-of-Campaign Summary Modal
        _endCampaignModal = new PanelContainer { Visible = false, CustomMinimumSize = new Vector2(540, 310) };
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
    }

    private void OnSectorClicked(string sectorId)
    {
        if (_sim.PendingClash is not null) return;
        var player = GameStateNode.Instance.State.PlayerAlliance;
        var clickedArmy = _sim.ArmyAtSector(sectorId);

        if (clickedArmy is not null && clickedArmy.Owner == player)
        {
            _selectedArmyId = clickedArmy.Id;
            RefreshAll();
            return;
        }

        if (_selectedArmyId is not null)
        {
            _sim.TryMoveArmy(_selectedArmyId, sectorId);
            RefreshAll();
        }
    }

    private void OnEndTurn()
    {
        _sim.EndTurn();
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

    private void RefreshAll()
    {
        var state = GameStateNode.Instance.State;
        var a = state.PlayerAlliance;
        _resourceLabel.Text = $"  {NationInfo.DisplayName(a)}  |  Turn {state.Turn}  |  Requisition: {state.Requisition(a)}  |  Aether: {state.Aether(a)}";
        _logLabel.Text = _sim.LastLog;

        if (_selectedArmyId is not null && _sim.ArmyById(_selectedArmyId) is null)
            _selectedArmyId = _sim.Armies.FirstOrDefault(x => x.Owner == a)?.Id;

        _view.Refresh(_sim, _selectedArmyId);
        RefreshArmyPanel();
        RefreshBattleModal();
        RefreshEndCampaignModal();
    }

    private void RefreshArmyPanel()
    {
        foreach (Node c in _armyBox.GetChildren()) c.QueueFree();
        var army = _selectedArmyId is not null ? _sim.ArmyById(_selectedArmyId) : null;
        _armyPanel.Visible = army is not null;
        if (army is null) return;

        _armyBox.AddChild(UiKit.MakeLabel($"{army.Name} (MP {army.MovementPoints})", 20, UiKit.Parchment, HorizontalAlignment.Left));
        foreach (var r in army.Regiments)
            _armyBox.AddChild(UiKit.MakeLabel($"  • {r.Definition.Name}  [{r.CurrentModels}/{r.Definition.ModelCount}]", 15, UiKit.Parchment.Darkened(0.1f), HorizontalAlignment.Left));

        bool inFriendly = _sim.Sectors.Get(army.SectorId).Owner == army.Owner;
        bool hasDamaged = army.Regiments.Any(r => r.CurrentModels < r.Definition.ModelCount);
        if (inFriendly && hasDamaged)
        {
            var rBtn = UiKit.MakeButton("Reinforce Damaged Regiments", () =>
            {
                _sim.TryReinforceArmy(army.Id);
                RefreshAll();
            }, 280);
            rBtn.CustomMinimumSize = new Vector2(280, 32);
            rBtn.AddThemeFontSizeOverride("font_size", 14);
            _armyBox.AddChild(rBtn);
        }

        if (army.MovementPoints > 0)
        {
            var mergeTargets = _sim.Armies.Where(o => o.Owner == army.Owner && o.Id != army.Id
                && (o.SectorId == army.SectorId || _sim.Sectors.AreConnected(army.SectorId, o.SectorId))).ToList();
            foreach (var target in mergeTargets)
            {
                var tId = target.Id;
                var mBtn = UiKit.MakeButton($"Merge into {target.Name}", () =>
                {
                    _sim.TryMergeArmies(army.Id, tId);
                    RefreshAll();
                }, 280);
                mBtn.CustomMinimumSize = new Vector2(280, 32);
                mBtn.AddThemeFontSizeOverride("font_size", 14);
                _armyBox.AddChild(mBtn);
            }
        }

        _armyBox.AddChild(UiKit.MakeLabel("Recruit into Army:", 17, UiKit.Veil.Lightened(0.3f), HorizontalAlignment.Left));
        foreach (var u in UnitRoster.ForNation(army.PrimaryNation).Take(5))
        {
            string cost = u.AetherCost > 0 ? $"{u.ReqCost}R+{u.AetherCost}Ae" : $"{u.ReqCost}R";
            var btn = UiKit.MakeButton($"+ {u.Name} ({cost})", () =>
            {
                _sim.TryRecruit(army.Id, u.Id);
                RefreshAll();
            }, 280);
            btn.CustomMinimumSize = new Vector2(280, 32);
            btn.AddThemeFontSizeOverride("font_size", 14);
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
        _battleTitle.Text = $"Battle for {_sim.Sectors.Get(clash.SectorId).Name}";
        _battleInfo.Text = $"{atk.Name} ({atk.Regiments.Count} reg, {atk.TotalModels} models)\nvs\n{def.Name} ({def.Regiments.Count} reg, {def.TotalModels} models)";
    }

    private void RefreshEndCampaignModal()
    {
        _endCampaignModal.Visible = _sim.IsCampaignOver;
        if (!_sim.IsCampaignOver) return;

        var player = GameStateNode.Instance.State.PlayerAlliance;
        bool won = _sim.Winner == player;
        int held = _sim.Sectors.All.Count(s => s.Owner == player);
        int regs = _sim.Armies.Where(a => a.Owner == player).Sum(a => a.Regiments.Count);
        int models = _sim.Armies.Where(a => a.Owner == player).Sum(a => a.TotalModels);

        _endCampaignTitle.Text = won ? "CAMPAIGN VICTORY" : "CAMPAIGN DEFEAT";
        _endCampaignSummary.Text =
            $"Alliance: {NationInfo.DisplayName(player)}\n" +
            $"Turns Elapsed: {GameStateNode.Instance.State.Turn}\n" +
            $"Sectors Held: {held} / {_sim.Sectors.All.Count}\n" +
            $"Battles Won: {_sim.BattlesWonByPlayer} / {_sim.BattlesFought}\n" +
            $"Surviving Forces: {regs} regiments ({models} soldiers)";
    }
}
