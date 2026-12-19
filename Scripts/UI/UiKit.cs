using Godot;
using OverTheVeil.Core;

namespace OverTheVeil.UI;

/// <summary>
/// Unified 1914 war-room UI helpers backed by 9-slice StyleBoxTexture frames
/// (riveted iron, antique brass trim, aged parchment, and glowing Aether glass).
/// </summary>
public static partial class UiKit
{
    public static readonly Color Background = new(0.08f, 0.10f, 0.13f, 0.92f);
    public static readonly Color PanelBg = new(0.078f, 0.098f, 0.125f, 0.92f);
    public static readonly Color BorderSteel = new(0.35f, 0.40f, 0.46f, 0.95f);
    public static readonly Color BorderBrass = new(0.77f, 0.64f, 0.40f, 0.95f);
    public static readonly Color Parchment = new(0.90f, 0.85f, 0.74f);
    public static readonly Color Veil = new(0.62f, 0.48f, 1.0f);

    public static Color ToColor((float R, float G, float B) c) => new(c.R, c.G, c.B);

    public static StyleBox MakePanelStyle(bool brassAccent = false, int radius = 6, int padH = 10, int padV = 6) =>
        WarRoomTheme.GetFrameStyle(brassAccent ? WarRoomTheme.FrameKind.Brass : WarRoomTheme.FrameKind.Iron, padH, padV);

    public static void StylePanel(PanelContainer panel, bool brassAccent = false, int padH = 10, int padV = 6) =>
        StylePanel(panel, brassAccent ? WarRoomTheme.FrameKind.Brass : WarRoomTheme.FrameKind.Iron, padH, padV);

    public static void StylePanel(PanelContainer panel, WarRoomTheme.FrameKind kind, int padH = 10, int padV = 6) =>
        panel.AddThemeStyleboxOverride("panel", WarRoomTheme.GetFrameStyle(kind, padH, padV));

    public static void StyleButton(Button btn, bool accent = false)
    {
        var baseKind = accent ? WarRoomTheme.FrameKind.Brass : WarRoomTheme.FrameKind.Iron;
        btn.AddThemeStyleboxOverride("normal", WarRoomTheme.GetFrameStyle(baseKind, 12, 5));
        btn.AddThemeStyleboxOverride("hover", WarRoomTheme.GetFrameStyle(WarRoomTheme.FrameKind.Brass, 12, 5, new Color(1.08f, 1.04f, 0.96f)));
        btn.AddThemeStyleboxOverride("pressed", WarRoomTheme.GetFrameStyle(baseKind, 12, 5, new Color(0.74f, 0.74f, 0.78f)));
        btn.AddThemeStyleboxOverride("disabled", WarRoomTheme.GetFrameStyle(WarRoomTheme.FrameKind.Iron, 12, 5, new Color(0.55f, 0.58f, 0.62f, 0.65f)));
        btn.AddThemeColorOverride("font_color", accent ? WarRoomTheme.BrassBright : Parchment);
        btn.AddThemeColorOverride("font_hover_color", Colors.White);
        btn.AddThemeColorOverride("font_pressed_color", Parchment);
        btn.AddThemeColorOverride("font_disabled_color", new Color(0.52f, 0.54f, 0.58f));
    }

    public static void StyleAetherButton(Button btn)
    {
        btn.AddThemeStyleboxOverride("normal", WarRoomTheme.GetFrameStyle(WarRoomTheme.FrameKind.Aether, 12, 5));
        btn.AddThemeStyleboxOverride("hover", WarRoomTheme.GetFrameStyle(WarRoomTheme.FrameKind.Aether, 12, 5, new Color(1.18f, 1.10f, 1.28f)));
        btn.AddThemeStyleboxOverride("pressed", WarRoomTheme.GetFrameStyle(WarRoomTheme.FrameKind.Aether, 12, 5, new Color(0.78f, 0.72f, 0.92f)));
        btn.AddThemeStyleboxOverride("disabled", WarRoomTheme.GetFrameStyle(WarRoomTheme.FrameKind.Iron, 12, 5, new Color(0.55f, 0.54f, 0.62f, 0.65f)));
        btn.AddThemeColorOverride("font_color", new Color(0.90f, 0.85f, 1.0f));
        btn.AddThemeColorOverride("font_hover_color", Colors.White);
        btn.AddThemeColorOverride("font_pressed_color", new Color(0.84f, 0.76f, 1.0f));
        btn.AddThemeColorOverride("font_disabled_color", new Color(0.52f, 0.50f, 0.60f));
    }

    public static void StyleParchmentButton(Button btn, bool active = true)
    {
        if (active)
        {
            btn.AddThemeStyleboxOverride("normal", WarRoomTheme.GetFrameStyle(WarRoomTheme.FrameKind.Parchment, 10, 5));
            btn.AddThemeStyleboxOverride("hover", WarRoomTheme.GetFrameStyle(WarRoomTheme.FrameKind.Parchment, 10, 5, new Color(1.06f, 1.04f, 0.98f)));
            btn.AddThemeStyleboxOverride("pressed", WarRoomTheme.GetFrameStyle(WarRoomTheme.FrameKind.Parchment, 10, 5, new Color(0.86f, 0.82f, 0.76f)));
            btn.AddThemeStyleboxOverride("disabled", WarRoomTheme.GetFrameStyle(WarRoomTheme.FrameKind.Parchment, 10, 5, new Color(0.85f, 0.82f, 0.76f, 0.9f)));
            btn.AddThemeColorOverride("font_color", WarRoomTheme.Ink);
            btn.AddThemeColorOverride("font_hover_color", Colors.Black);
            btn.AddThemeColorOverride("font_pressed_color", WarRoomTheme.Ink);
            btn.AddThemeColorOverride("font_disabled_color", WarRoomTheme.Ink);
        }
        else
        {
            StyleButton(btn, accent: false);
        }
    }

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
        button.AddThemeFontSizeOverride("font_size", 20);
        StyleButton(button);
        button.Pressed += () =>
        {
            Audio.AudioManager.PlayUi(Audio.SoundIds.UiClick);
            onPressed();
        };
        return button;
    }

    public static Button MakeIconButton(
        UiIconId icon,
        string text,
        Action onPressed,
        int minWidth = 120,
        int height = 34,
        int fontSize = 12,
        bool accent = false,
        string? tooltip = null)
    {
        var btn = new Button
        {
            Text = text,
            Icon = IconFactory.Get(icon),
            CustomMinimumSize = new Vector2(minWidth, height),
            FocusMode = Control.FocusModeEnum.None,
            TooltipText = tooltip ?? "",
            ExpandIcon = false,
        };
        btn.AddThemeFontSizeOverride("font_size", fontSize);
        StyleButton(btn, accent);
        btn.Pressed += () =>
        {
            Audio.AudioManager.PlayUi(Audio.SoundIds.UiClick);
            onPressed();
        };
        return btn;
    }

    public static (PanelContainer Pill, Label ValueLabel) MakeResourcePill(UiIconId icon, string tooltip, bool aether = false)
    {
        var pill = new PanelContainer
        {
            CustomMinimumSize = new Vector2(0, 34),
            TooltipText = tooltip,
        };
        StylePanel(pill, aether ? WarRoomTheme.FrameKind.Aether : WarRoomTheme.FrameKind.Iron, 8, 4);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 5);
        pill.AddChild(row);
        row.AddChild(new TextureRect
        {
            Texture = IconFactory.Get(icon),
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            CustomMinimumSize = new Vector2(20, 20),
        });
        var lbl = MakeLabel("0", 13, aether ? new Color(0.88f, 0.80f, 1.0f) : Parchment, HorizontalAlignment.Left);
        row.AddChild(lbl);
        return (pill, lbl);
    }

    public static void AddBackground(Control parent)
    {
        var bg = new ColorRect { Color = new Color(0.07f, 0.08f, 0.10f), MouseFilter = Control.MouseFilterEnum.Ignore };
        bg.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        parent.AddChild(bg);
    }

    public static string AllianceNations(Alliance a) =>
        string.Join(" & ", NationInfo.NationsOf(a).Select(NationInfo.DisplayName));

    public static void BindHoverTip(Control ctrl, HoverTooltipCard card, string text) =>
        BindHoverTip(ctrl, card, () => text);

    public static void BindHoverTip(Control ctrl, HoverTooltipCard card, Func<string> textProvider)
    {
        ctrl.MouseEntered += () =>
        {
            string txt = textProvider();
            if (!string.IsNullOrWhiteSpace(txt))
                card.ShowFor(ctrl, txt);
        };
        ctrl.MouseExited += card.HideCard;
        ctrl.TreeExited += card.HideCard;
    }

    /// <summary>Compact antique-brass hover card positioned cleanly above bottom menus without clipping.</summary>
    public sealed partial class HoverTooltipCard : PanelContainer
    {
        private readonly Label _label;

        public HoverTooltipCard()
        {
            Visible = false;
            MouseFilter = MouseFilterEnum.Ignore;
            ZIndex = 120;
            CustomMinimumSize = new Vector2(180, 0);
            StylePanel(this, WarRoomTheme.FrameKind.Brass, padH: 10, padV: 6);

            _label = MakeLabel("", 12, Parchment, HorizontalAlignment.Left);
            _label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            _label.CustomMinimumSize = new Vector2(160, 0);
            _label.MouseFilter = MouseFilterEnum.Ignore;
            AddChild(_label);
        }

        public void ShowFor(Control anchor, string text)
        {
            _label.Text = text;
            Size = Vector2.Zero;
            var vp = GetViewportRect().Size;
            float maxW = MathF.Min(330f, MathF.Max(200f, vp.X - 24f));
            _label.CustomMinimumSize = new Vector2(MathF.Min(maxW - 20f, MathF.Max(160f, text.Length * 6.5f)), 0);
            ResetSize();

            var rect = anchor.GetGlobalRect();
            var sz = Size;
            float x = rect.Position.X + (rect.Size.X - sz.X) * 0.5f;
            float y = rect.Position.Y - sz.Y - 8f;
            if (y < 8f) y = rect.Position.Y + rect.Size.Y + 8f;
            x = Math.Clamp(x, 8f, MathF.Max(8f, vp.X - sz.X - 8f));
            y = Math.Clamp(y, 8f, MathF.Max(8f, vp.Y - sz.Y - 8f));
            GlobalPosition = new Vector2(x, y);
            Visible = true;
        }

        public void HideCard() => Visible = false;
    }
}
