using Godot;
using OverTheVeil.App;
using OverTheVeil.Audio;
using OverTheVeil.Core;

namespace OverTheVeil.UI;

/// <summary>Sound and display settings, the same window in the main menu and in the game menu. Every change counts at once and is kept.</summary>
public partial class SettingsModal : ModalCard
{
    private const float LabelWidth = 190f, ControlWidth = 270f;

    public SettingsModal() => Closed += PlayerSettings.Save;

    public void Open()
    {
        if (AudioManager.Instance?.Mixer is not { } mixer) return;
        Clear();
        Box.AddChild(UiKit.MakeLabel("SETTINGS", 24, UiKit.Parchment));

        Box.AddChild(UiParts.Heading("Sound"));
        AddVolume("Everything", mixer.MasterVolume, AudioManager.SetMasterVolume);
        AddVolume("Music", mixer.MusicVolume, AudioManager.SetMusicVolume);
        AddVolume("Effects", mixer.SfxVolume, AudioManager.SetSfxVolume);
        AddVolume("Surroundings", mixer.AmbientVolume, AudioManager.SetAmbientVolume);
        AddSwitch("Mute", mixer.Muted, on =>
        {
            AudioManager.SetMuted(on);
            PlayerSettings.Save();
        });

        Box.AddChild(UiParts.Heading("Display"));
        var window = GetWindow();
        var screen = DisplayServer.ScreenGetSize(window.CurrentScreen);
        var sizes = DisplayChoices.Fitting(screen.X, screen.Y);
        var current = PlayerSettings.WindowSize.X > 0 ? PlayerSettings.WindowSize : window.Size;
        OptionButton size = null!;
        AddSwitch("Full screen", PlayerSettings.Fullscreen, on =>
        {
            PlayerSettings.SetFullscreen(on, window);
            size.Disabled = on;
        });
        size = AddChoice("Window size", sizes.Select(s => $"{s.Width} × {s.Height}").ToList(), sizes.ToList().IndexOf((current.X, current.Y)),
            i => PlayerSettings.SetWindowSize(new Vector2I(sizes[i].Width, sizes[i].Height), window));
        size.Disabled = PlayerSettings.Fullscreen;
        size.TooltipText = "Counts when the game is not in full screen.";
        var scales = DisplayChoices.InterfaceScales;
        AddChoice("Text and buttons", scales.Select(s => $"{s * 100f:0}%").ToList(), scales.ToList().IndexOf(PlayerSettings.InterfaceScale),
            i => PlayerSettings.SetInterfaceScale(scales[i], window));
        var qualities = Enum.GetValues<GraphicsQuality>();
        AddChoice("Graphics", qualities.Select(q => q.ToString()).ToList(), Array.IndexOf(qualities, GraphicsSettings.Current),
            i => GraphicsSettings.SetQuality(qualities[i], GetTree()));

        AddButton("Done", Close, accent: true);
        Appear();
    }

    private void AddRow(string name, Control control)
    {
        var label = UiParts.Text(name, 16);
        label.CustomMinimumSize = new Vector2(LabelWidth, 34f);
        control.CustomMinimumSize = new Vector2(ControlWidth, 34f);
        control.FocusMode = FocusModeEnum.None;
        Box.AddChild(UiParts.Row(0, label, control));
    }

    private void AddVolume(string name, float value, Action<float> set)
    {
        var slider = new HSlider { MinValue = 0, MaxValue = 100, Step = 1, Value = Mathf.Round(value * 100f), SizeFlagsVertical = SizeFlags.Fill };
        slider.AddThemeStyleboxOverride("slider", Track(new Color(0.24f, 0.25f, 0.28f)));
        slider.AddThemeStyleboxOverride("grabber_area", Track(WarRoomTheme.Brass));
        slider.AddThemeStyleboxOverride("grabber_area_highlight", Track(WarRoomTheme.BrassBright));
        var label = UiParts.Text($"{slider.Value:0}", 16);
        label.HorizontalAlignment = HorizontalAlignment.Right;
        label.CustomMinimumSize = new Vector2(40f, 0f);
        slider.ValueChanged += v =>
        {
            label.Text = $"{v:0}";
            set((float)v / 100f);
        };
        slider.DragEnded += _ =>
        {
            AudioManager.PlayUi(SoundIds.UiClick);
            PlayerSettings.Save();
        };
        slider.CustomMinimumSize = new Vector2(ControlWidth - 48f, 0f);
        AddRow(name, UiParts.Row(8, slider, label));
    }

    private static StyleBoxFlat Track(Color colour) => new() { BgColor = colour, ContentMarginTop = 3f, ContentMarginBottom = 3f };

    private void AddSwitch(string name, bool on, Action<bool> set)
    {
        var button = new Button { ToggleMode = true, ButtonPressed = on, Text = on ? "On" : "Off" };
        UiKit.StyleButton(button, accent: on);
        button.Toggled += now =>
        {
            button.Text = now ? "On" : "Off";
            UiKit.StyleButton(button, accent: now);
            set(now);
        };
        AddRow(name, button);
    }

    private OptionButton AddChoice(string name, IReadOnlyList<string> choices, int selected, Action<int> set)
    {
        var button = new OptionButton();
        foreach (string choice in choices) button.AddItem(choice);
        button.Selected = selected; // -1 shows nothing, for a window that was dragged to a size of its own
        button.ItemSelected += i => set((int)i);
        UiKit.StyleButton(button);
        AddRow(name, button);
        return button;
    }
}
