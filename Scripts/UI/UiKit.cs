using Godot;
using OverTheVeil.Core;

namespace OverTheVeil.UI;

/// <summary>Modern strategy-game UI helpers: dark slate panels, brass/steel borders, icon buttons, and resource pills.</summary>
public static partial class UiKit
{
    public static readonly Color Background = new(0.08f, 0.10f, 0.13f, 0.92f);
    public static readonly Color PanelBg = new(0.078f, 0.098f, 0.125f, 0.92f); // #141920 @ ~92%
    public static readonly Color BorderSteel = new(0.35f, 0.40f, 0.46f, 0.95f); // #5A6675
    public static readonly Color BorderBrass = new(0.77f, 0.64f, 0.40f, 0.95f); // #C4A265
    public static readonly Color Parchment = new(0.88f, 0.83f, 0.72f);
    public static readonly Color Veil = new(0.55f, 0.42f, 1.0f);

    public static Color ToColor((float R, float G, float B) c) => new(c.R, c.G, c.B);

    private static readonly Dictionary<(bool, int, int, int), StyleBoxFlat> PanelStyleCache = new();
    private static (StyleBoxFlat N, StyleBoxFlat H, StyleBoxFlat P, StyleBoxFlat D)? _btnNormal;
    private static (StyleBoxFlat N, StyleBoxFlat H, StyleBoxFlat P, StyleBoxFlat D)? _btnAccent;

    public static StyleBoxFlat MakePanelStyle(bool brassAccent = false, int radius = 6, int padH = 10, int padV = 6)
    {
        var key = (brassAccent, radius, padH, padV);
        if (PanelStyleCache.TryGetValue(key, out var cached)) return cached;
        var sb = new StyleBoxFlat
        {
            BgColor = PanelBg,
            BorderColor = brassAccent ? BorderBrass : BorderSteel,
            CornerRadiusTopLeft = radius,
            CornerRadiusTopRight = radius,
            CornerRadiusBottomLeft = radius,
            CornerRadiusBottomRight = radius,
            ContentMarginLeft = padH,
            ContentMarginRight = padH,
            ContentMarginTop = padV,
            ContentMarginBottom = padV,
        };
        sb.SetBorderWidthAll(1);
        PanelStyleCache[key] = sb;
        return sb;
    }

    public static void StylePanel(PanelContainer panel, bool brassAccent = false, int padH = 10, int padV = 6) =>
        panel.AddThemeStyleboxOverride("panel", MakePanelStyle(brassAccent, 6, padH, padV));

    public static void StyleButton(Button btn, bool accent = false)
    {
        ref var cache = ref (accent ? ref _btnAccent : ref _btnNormal);
        if (cache is null)
        {
            var normal = new StyleBoxFlat
            {
                BgColor = accent ? new Color(0.20f, 0.17f, 0.11f, 0.95f) : new Color(0.12f, 0.15f, 0.19f, 0.94f),
                BorderColor = accent ? BorderBrass : BorderSteel,
                CornerRadiusTopLeft = 5,
                CornerRadiusTopRight = 5,
                CornerRadiusBottomLeft = 5,
                CornerRadiusBottomRight = 5,
                ContentMarginLeft = 8,
                ContentMarginRight = 8,
                ContentMarginTop = 4,
                ContentMarginBottom = 4,
            };
            normal.SetBorderWidthAll(1);

            var hover = (StyleBoxFlat)normal.Duplicate();
            hover.BgColor = accent ? new Color(0.29f, 0.24f, 0.14f, 0.98f) : new Color(0.18f, 0.23f, 0.29f, 0.98f);
            hover.BorderColor = BorderBrass;

            var pressed = (StyleBoxFlat)normal.Duplicate();
            pressed.BgColor = new Color(0.10f, 0.12f, 0.16f, 1.0f);

            var disabled = (StyleBoxFlat)normal.Duplicate();
            disabled.BgColor = new Color(0.08f, 0.10f, 0.12f, 0.65f);
            disabled.BorderColor = new Color(0.25f, 0.28f, 0.32f, 0.55f);

            cache = (normal, hover, pressed, disabled);
        }

        var (n, h, p, d) = cache.Value;
        btn.AddThemeStyleboxOverride("normal", n);
        btn.AddThemeStyleboxOverride("hover", h);
        btn.AddThemeStyleboxOverride("pressed", p);
        btn.AddThemeStyleboxOverride("disabled", d);
        btn.AddThemeColorOverride("font_color", Parchment);
        btn.AddThemeColorOverride("font_hover_color", Colors.White);
        btn.AddThemeColorOverride("font_disabled_color", new Color(0.55f, 0.57f, 0.60f));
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
        button.AddThemeFontSizeOverride("font_size", 22);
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

    public static (PanelContainer Pill, Label ValueLabel) MakeResourcePill(UiIconId icon, string tooltip)
    {
        var pill = new PanelContainer
        {
            CustomMinimumSize = new Vector2(0, 34),
            TooltipText = tooltip,
        };
        StylePanel(pill, false, 8, 4);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 5);
        pill.AddChild(row);
        row.AddChild(new TextureRect
        {
            Texture = IconFactory.Get(icon),
            StretchMode = TextureRect.StretchModeEnum.KeepCentered,
            CustomMinimumSize = new Vector2(20, 20),
        });
        var lbl = MakeLabel("0", 13, Parchment, HorizontalAlignment.Left);
        row.AddChild(lbl);
        return (pill, lbl);
    }

    public static void AddBackground(Control parent)
    {
        var bg = new ColorRect { Color = new Color(0.09f, 0.10f, 0.11f), MouseFilter = Control.MouseFilterEnum.Ignore };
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

    /// <summary>Compact dark-slate hover card positioned cleanly above bottom menus without clipping.</summary>
    public sealed partial class HoverTooltipCard : PanelContainer
    {
        private readonly Label _label;

        public HoverTooltipCard()
        {
            Visible = false;
            MouseFilter = MouseFilterEnum.Ignore;
            ZIndex = 120;
            CustomMinimumSize = new Vector2(180, 0);
            StylePanel(this, brassAccent: true, padH: 10, padV: 6);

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
