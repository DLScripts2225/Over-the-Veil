using Godot;
using OverTheVeil.Core;

namespace OverTheVeil.UI;

/// <summary>Small helpers for building procedural UI in code.</summary>
public static class UiKit
{
    public static readonly Color Background = new(0.09f, 0.10f, 0.11f); // dark slate
    public static readonly Color Parchment = new(0.86f, 0.80f, 0.66f);
    public static readonly Color Veil = new(0.55f, 0.42f, 1.0f);

    public static Color ToColor((float R, float G, float B) c) => new(c.R, c.G, c.B);

    public static Label MakeLabel(string text, int size, Color color, HorizontalAlignment align = HorizontalAlignment.Center)
    {
        var label = new Label { Text = text, HorizontalAlignment = align };
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color);
        return label;
    }

    public static Button MakeButton(string text, Action onPressed, int minWidth = 320)
    {
        var button = new Button { Text = text, CustomMinimumSize = new Vector2(minWidth, 52) };
        button.AddThemeFontSizeOverride("font_size", 22);
        button.Pressed += () =>
        {
            Audio.AudioManager.PlayUi(Audio.SoundIds.UiClick);
            onPressed();
        };
        return button;
    }

    public static void AddBackground(Control parent)
    {
        var bg = new ColorRect { Color = Background, MouseFilter = Control.MouseFilterEnum.Ignore };
        bg.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        parent.AddChild(bg);
    }

    public static string AllianceNations(Alliance a) =>
        string.Join(" & ", NationInfo.NationsOf(a).Select(NationInfo.DisplayName));
}
