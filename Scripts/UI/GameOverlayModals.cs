using Godot;

namespace OverTheVeil.UI;

/// <summary>
/// First-launch Quick-Start Guide card shown over a lightly dimmed backdrop.
/// Blocks map clicks only while open; sets MouseFilter=Ignore when dismissed.
/// </summary>
public partial class QuickStartModal : Control
{
    public event Action? StartCampaignPressed;
    public event Action? FullManualPressed;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Visible = false;
        MouseFilter = MouseFilterEnum.Ignore;

        var backdrop = new ColorRect
        {
            Color = new Color(0.03f, 0.04f, 0.06f, 0.62f),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        backdrop.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(backdrop);

        var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        center.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(center);

        var panel = new PanelContainer { CustomMinimumSize = new Vector2(680, 0) };
        center.AddChild(panel);

        var root = new VBoxContainer();
        root.AddThemeConstantOverride("separation", 12);
        panel.AddChild(root);

        root.AddChild(UiKit.MakeLabel("1914 CAMPAIGN — QUICK-START GUIDE", 24, UiKit.Parchment));

        var scroll = new ScrollContainer
        {
            CustomMinimumSize = new Vector2(640, 320),
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
        };
        root.AddChild(scroll);

        var bodyBox = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        bodyBox.AddThemeConstantOverride("separation", 8);
        scroll.AddChild(bodyBox);

        AddBullet(bodyBox, "Goal:", "Build your 1914 war economy, maneuver armies across Europe, and command real-time trench battles.");
        AddBullet(bodyBox, "Camera:", "WASD to pan, Scroll to zoom smoothly between Strategic Europe and 3D terrain, Q / E to rotate.");
        AddBullet(bodyBox, "Select:", "Left-click cities to construct/recruit, Left-click armies to command, Left-click empty ground or press Esc to deselect.");
        AddBullet(bodyBox, "Move & Attack:", "Select an army, then Right-click terrain or enemy forces to march and engage.");
        AddBullet(bodyBox, "First Turn Checklist:", "1) Click a city to queue a building,  2) Move an army toward the front,  3) Click End turn.");
        AddBullet(bodyBox, "Keys:", "Tab next army, Space back to the selection, Enter end turn, F1 field manual.");

        var btnRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        btnRow.AddThemeConstantOverride("separation", 16);
        root.AddChild(btnRow);

        var manualBtn = UiKit.MakeButton("Full Field Manual", () =>
        {
            Close();
            FullManualPressed?.Invoke();
        }, 220);
        manualBtn.CustomMinimumSize = new Vector2(220, 42);
        manualBtn.AddThemeFontSizeOverride("font_size", 16);
        manualBtn.FocusMode = FocusModeEnum.None;
        btnRow.AddChild(manualBtn);

        var startBtn = UiKit.MakeButton("Start Campaign", () =>
        {
            Close();
            StartCampaignPressed?.Invoke();
        }, 220);
        startBtn.CustomMinimumSize = new Vector2(220, 42);
        startBtn.AddThemeFontSizeOverride("font_size", 16);
        startBtn.FocusMode = FocusModeEnum.None;
        btnRow.AddChild(startBtn);
    }

    private static void AddBullet(VBoxContainer parent, string heading, string text)
    {
        var h = UiKit.MakeLabel(heading, 16, UiKit.Veil.Lightened(0.35f), HorizontalAlignment.Left);
        parent.AddChild(h);
        var b = UiKit.MakeLabel(text, 15, UiKit.Parchment, HorizontalAlignment.Left);
        b.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        parent.AddChild(b);
    }

    public void Open()
    {
        Visible = true;
        MouseFilter = MouseFilterEnum.Stop;
    }

    public void Close()
    {
        Visible = false;
        MouseFilter = MouseFilterEnum.Ignore;
    }
}

/// <summary>
/// Pause / Game Menu modal opened via top-bar Menu button or Esc with nothing selected.
/// </summary>
public partial class PauseMenuModal : Control
{
    public event Action? Resumed;
    public event Action? FieldManualRequested;
    public event Action? SaveRequested;
    public event Action? LoadRequested;
    public event Action? MainMenuRequested;

    private Button? _saveBtn;
    private Button? _loadBtn;
    private Button? _muteBtn;
    private Button? _graphicsBtn;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Visible = false;
        MouseFilter = MouseFilterEnum.Ignore;

        var backdrop = new ColorRect
        {
            Color = new Color(0.03f, 0.04f, 0.06f, 0.68f),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        backdrop.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(backdrop);

        var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        center.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(center);

        var panel = new PanelContainer { CustomMinimumSize = new Vector2(360, 0) };
        UiKit.StylePanel(panel, brassAccent: true, padH: 18, padV: 16);
        center.AddChild(panel);

        var box = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        box.AddThemeConstantOverride("separation", 10);
        panel.AddChild(box);

        box.AddChild(UiKit.MakeLabel("GAME MENU", 24, UiKit.Parchment));

        box.AddChild(MakeMenuBtn("Resume", () =>
        {
            Close();
            Resumed?.Invoke();
        }));
        box.AddChild(MakeMenuBtn("Field Manual (Full Tutorial)", () =>
        {
            Close();
            FieldManualRequested?.Invoke();
        }));
        _saveBtn = MakeMenuBtn("Save Campaign", () => SaveRequested?.Invoke());
        box.AddChild(_saveBtn);
        _loadBtn = MakeMenuBtn("Load Campaign", () => LoadRequested?.Invoke());
        box.AddChild(_loadBtn);
        _muteBtn = MakeMenuBtn(Audio.AudioManager.Instance?.Mixer.Muted == true ? "Unmute Audio" : "Mute Audio", () =>
        {
            bool muted = Audio.AudioManager.ToggleMute();
            if (_muteBtn is not null) _muteBtn.Text = muted ? "Unmute Audio" : "Mute Audio";
        });
        box.AddChild(_muteBtn);
        _graphicsBtn = MakeMenuBtn($"Graphics: {App.GraphicsSettings.Current}", () =>
        {
            var next = App.GraphicsSettings.Cycle(GetTree());
            if (_graphicsBtn is not null) _graphicsBtn.Text = $"Graphics: {next}";
        });
        box.AddChild(_graphicsBtn);
        box.AddChild(MakeMenuBtn("Return to Main Menu", () =>
        {
            Close();
            MainMenuRequested?.Invoke();
        }));
    }

    private static Button MakeMenuBtn(string text, Action onPressed)
    {
        var btn = UiKit.MakeButton(text, onPressed, 300);
        btn.CustomMinimumSize = new Vector2(300, 42);
        btn.AddThemeFontSizeOverride("font_size", 16);
        btn.FocusMode = FocusModeEnum.None;
        return btn;
    }

    public void SetSaveVisible(bool visible)
    {
        if (_saveBtn is not null) _saveBtn.Visible = visible;
        if (_loadBtn is not null) _loadBtn.Visible = visible;
    }

    public void Open()
    {
        if (_muteBtn is not null)
            _muteBtn.Text = Audio.AudioManager.Instance?.Mixer.Muted == true ? "Unmute Audio" : "Mute Audio";
        if (_graphicsBtn is not null)
            _graphicsBtn.Text = $"Graphics: {App.GraphicsSettings.Current}";
        Visible = true;
        MouseFilter = MouseFilterEnum.Stop;
    }

    public void Close()
    {
        Visible = false;
        MouseFilter = MouseFilterEnum.Ignore;
    }
}
