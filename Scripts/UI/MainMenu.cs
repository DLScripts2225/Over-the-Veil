using Godot;
using OverTheVeil.App;
using OverTheVeil.Campaign;
using OverTheVeil.Core;

namespace OverTheVeil.UI;

/// <summary>
/// 1914 WWI-occult Title Screen: painted trench & Aether storm backdrop with drifting ash/embers,
/// embossed gunmetal/brass title lockup, and sculpted Entente & Central Powers crest buttons.
/// </summary>
public partial class MainMenu : Control
{
    private readonly SaveSlotsModal _slots = new() { Name = "SaveSlotsModal" };
    private readonly SettingsModal _settings = new() { Name = "SettingsModal" };
    private readonly ConfirmModal _confirm = new() { Name = "ConfirmModal" };

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape }) return;
        if (_confirm.Visible) _confirm.Close();
        else if (_settings.Visible) _settings.Close();
        else _slots.Close();
    }

    public override void _Ready()
    {
        Audio.AudioManager.PlayAmbient(Audio.SoundIds.AmbientWarRoom);
        Audio.AudioManager.PlayMusic(Audio.MusicMood.Campaign);
        AddChild(new TitleBackdropView { Name = "TitleBackdropView" });

        var root = new VBoxContainer();
        root.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        root.Alignment = BoxContainer.AlignmentMode.Center;
        root.AddThemeConstantOverride("separation", 18);
        AddChild(root);

        // Ornamental title lockup
        var titleBox = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        titleBox.AddThemeConstantOverride("separation", 8);
        root.AddChild(titleBox);

        titleBox.AddChild(MakeOrnamentRule(440f));

        var title = new Label
        {
            Text = "OVER THE VEIL",
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        title.AddThemeFontOverride("font", WarRoomTheme.Serif(bold: true));
        title.AddThemeFontSizeOverride("font_size", 74);
        title.AddThemeColorOverride("font_color", new Color(0.95f, 0.87f, 0.68f));
        title.AddThemeColorOverride("font_outline_color", new Color(0.08f, 0.06f, 0.04f, 0.96f));
        title.AddThemeConstantOverride("outline_size", 8);
        title.AddThemeColorOverride("font_shadow_color", new Color(0.02f, 0.01f, 0.04f, 0.90f));
        title.AddThemeConstantOverride("shadow_offset_x", 0);
        title.AddThemeConstantOverride("shadow_offset_y", 5);
        titleBox.AddChild(title);

        var subtitle = new Label
        {
            Text = "Europe, 1914 — where the trenches bleed Aether",
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        subtitle.AddThemeFontOverride("font", WarRoomTheme.Serif(bold: false));
        subtitle.AddThemeFontSizeOverride("font_size", 22);
        subtitle.AddThemeColorOverride("font_color", new Color(0.76f, 0.63f, 1.0f));
        subtitle.AddThemeColorOverride("font_outline_color", new Color(0.07f, 0.04f, 0.14f, 0.92f));
        subtitle.AddThemeConstantOverride("outline_size", 5);
        titleBox.AddChild(subtitle);

        titleBox.AddChild(MakeOrnamentRule(360f));

        root.AddChild(new Control { CustomMinimumSize = new Vector2(0, 14) });

        // War-room brass-framed alliance selector
        var center = new CenterContainer();
        root.AddChild(center);

        var card = new PanelContainer { CustomMinimumSize = new Vector2(640, 0) };
        UiKit.StylePanel(card, WarRoomTheme.FrameKind.Brass, padH: 26, padV: 22);
        center.AddChild(card);

        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 12);
        card.AddChild(column);

        var choose = UiKit.MakeLabel("CHOOSE YOUR ALLIANCE", 16, WarRoomTheme.BrassBright);
        choose.AddThemeFontOverride("font", WarRoomTheme.Serif(bold: true));
        column.AddChild(choose);

        var saves = GameStateNode.Instance.Saves;
        if (saves.Newest() is { } newest)
        {
            var cont = UiKit.MakeButton($"Continue: {SaveSlotsModal.Describe(newest)}", () => LoadCampaign(newest), 580);
            cont.CustomMinimumSize = new Vector2(580, 52);
            UiKit.StyleButton(cont, accent: true);
            column.AddChild(cont);
        }
        if (saves.All().Any())
        {
            var load = UiKit.MakeButton("Load Campaign", () => _slots.OpenToLoad(saves, LoadCampaign), 580);
            load.CustomMinimumSize = new Vector2(580, 44);
            load.AddThemeFontSizeOverride("font_size", 17);
            column.AddChild(load);
        }

        foreach (Alliance alliance in Enum.GetValues<Alliance>())
        {
            var a = alliance;
            var btn = new Button
            {
                Name = $"Start{a}",
                Text = $"  {NationInfo.DisplayName(a)}  —  {UiKit.AllianceNations(a)}",
                Icon = IconFactory.GetFactionCrest(a),
                CustomMinimumSize = new Vector2(580, 68),
                Alignment = HorizontalAlignment.Left,
                ExpandIcon = false,
                FocusMode = FocusModeEnum.None,
            };
            btn.AddThemeFontOverride("font", WarRoomTheme.Serif(bold: true));
            btn.AddThemeFontSizeOverride("font_size", 21);
            btn.AddThemeConstantOverride("h_separation", 12);
            UiKit.StyleButton(btn, accent: a == Alliance.Entente);
            btn.Pressed += () =>
            {
                Audio.AudioManager.PlayUi(Audio.SoundIds.UiClick);
                StartCampaign(a);
            };
            column.AddChild(btn);
        }

        column.AddChild(new Control { CustomMinimumSize = new Vector2(0, 6) });

        var settingsBtn = UiKit.MakeButton("Settings", _settings.Open, 580);
        settingsBtn.CustomMinimumSize = new Vector2(580, 44);
        settingsBtn.AddThemeFontSizeOverride("font_size", 17);
        column.AddChild(settingsBtn);

        var quitBtn = UiKit.MakeButton("Quit to Desktop", () => GetTree().Quit(), 580);
        quitBtn.CustomMinimumSize = new Vector2(580, 44);
        quitBtn.AddThemeFontSizeOverride("font_size", 17);
        column.AddChild(quitBtn);

        AddChild(_slots);
        AddChild(_settings);
        AddChild(_confirm);
    }

    private void LoadCampaign(SaveInfo save)
    {
        if (GameStateNode.Instance.LoadCampaign(save.Slot)) SceneRouter.GoToCampaign(this);
        else _confirm.Ask("THIS SAVE CANNOT BE LOADED", $"{SaveSlotsModal.SlotName(save.Slot)} is damaged. Another save may still work.",
            "Choose another", () => _slots.OpenToLoad(GameStateNode.Instance.Saves, LoadCampaign));
    }

    private static Control MakeOrnamentRule(float width)
    {
        var wrap = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        wrap.AddChild(new BrassRuleOrnament(width));
        return wrap;
    }

    private void StartCampaign(Alliance alliance)
    {
        GameStateNode.Instance.StartNewCampaign(alliance);
        SceneRouter.GoToCampaign(this);
    }

    private sealed partial class BrassRuleOrnament : Control
    {
        public BrassRuleOrnament(float width)
        {
            CustomMinimumSize = new Vector2(width, 14);
            MouseFilter = MouseFilterEnum.Ignore;
        }

        public override void _Draw()
        {
            float cy = Size.Y * 0.5f;
            float cx = Size.X * 0.5f;
            var brass = WarRoomTheme.Brass;
            var brassSoft = new Color(brass.R, brass.G, brass.B, 0.25f);
            var violet = new Color(0.76f, 0.58f, 1.0f, 0.95f);

            DrawLine(new Vector2(0f, cy), new Vector2(cx - 22f, cy), brassSoft, 1.5f);
            DrawLine(new Vector2(cx * 0.35f, cy), new Vector2(cx - 14f, cy), brass, 2.0f);
            DrawLine(new Vector2(cx + 14f, cy), new Vector2(Size.X - cx * 0.35f, cy), brass, 2.0f);
            DrawLine(new Vector2(cx + 22f, cy), new Vector2(Size.X, cy), brassSoft, 1.5f);

            var diamond = new[]
            {
                new Vector2(cx, cy - 6f),
                new Vector2(cx + 7f, cy),
                new Vector2(cx, cy + 6f),
                new Vector2(cx - 7f, cy),
            };
            DrawColoredPolygon(diamond, brass);
            var inner = new[]
            {
                new Vector2(cx, cy - 3.2f),
                new Vector2(cx + 3.6f, cy),
                new Vector2(cx, cy + 3.2f),
                new Vector2(cx - 3.6f, cy),
            };
            DrawColoredPolygon(inner, violet);
        }
    }
}
