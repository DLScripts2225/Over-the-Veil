using Godot;

namespace OverTheVeil.UI;

/// <summary>
/// Global war-room UI theme: dark slate panels with brass borders, aged-parchment buttons inked in
/// sepia, and a serif system font (Georgia / Book Antiqua / Cambria / Times, whichever the OS has).
/// Merged into the default theme at startup so every screen inherits it.
/// </summary>
public static class WarRoomTheme
{
    public static readonly Color SlateDark = new(0.10f, 0.11f, 0.12f, 0.94f);
    public static readonly Color SlateMid = new(0.17f, 0.18f, 0.19f, 0.96f);
    public static readonly Color Brass = new(0.72f, 0.56f, 0.28f);
    public static readonly Color BrassBright = new(0.90f, 0.74f, 0.40f);
    public static readonly Color ParchmentFill = new(0.80f, 0.72f, 0.55f);
    public static readonly Color Ink = new(0.16f, 0.11f, 0.07f);

    private static SystemFont? _serif;
    private static SystemFont? _serifBold;

    public static Font Serif(bool bold = false)
    {
        if (!bold && _serif is not null) return _serif;
        if (bold && _serifBold is not null) return _serifBold;
        var f = new SystemFont
        {
            FontNames = new[] { "Georgia", "Book Antiqua", "Palatino Linotype", "Cambria", "Times New Roman", "serif" },
            FontWeight = bold ? 700 : 400,
            Antialiasing = TextServer.FontAntialiasing.Gray,
        };
        if (bold) _serifBold = f;
        else _serif = f;
        return f;
    }

    private static StyleBoxFlat Box(Color bg, Color border, int borderW = 2, int radius = 3, int pad = 10)
    {
        var sb = new StyleBoxFlat
        {
            BgColor = bg,
            BorderColor = border,
            ShadowColor = new Color(0f, 0f, 0f, 0.45f),
            ShadowSize = 4,
            ContentMarginLeft = pad, ContentMarginRight = pad,
            ContentMarginTop = pad * 0.6f, ContentMarginBottom = pad * 0.6f,
        };
        sb.SetBorderWidthAll(borderW);
        sb.SetCornerRadiusAll(radius);
        return sb;
    }

    public static Theme Build()
    {
        var t = new Theme { DefaultFont = Serif(), DefaultFontSize = 18 };

        // Panels: slate with a brass frame (double rule effect via border + inner expand margin).
        var panel = Box(SlateDark, Brass, 2, 4, 12);
        t.SetStylebox("panel", "PanelContainer", panel);
        t.SetStylebox("panel", "Panel", panel);

        // Buttons: parchment slips edged in brass, inked text.
        t.SetStylebox("normal", "Button", Box(ParchmentFill, Brass, 2, 3, 12));
        t.SetStylebox("hover", "Button", Box(ParchmentFill.Lightened(0.12f), BrassBright, 2, 3, 12));
        t.SetStylebox("pressed", "Button", Box(ParchmentFill.Darkened(0.18f), BrassBright, 3, 3, 12));
        t.SetStylebox("disabled", "Button", Box(ParchmentFill.Darkened(0.4f), Brass.Darkened(0.4f), 2, 3, 12));
        var focus = Box(new Color(0, 0, 0, 0), BrassBright, 2, 3, 12);
        focus.ShadowSize = 0;
        t.SetStylebox("focus", "Button", focus);
        t.SetColor("font_color", "Button", Ink);
        t.SetColor("font_hover_color", "Button", Ink.Darkened(0.3f));
        t.SetColor("font_pressed_color", "Button", Ink);
        t.SetColor("font_focus_color", "Button", Ink);
        t.SetColor("font_disabled_color", "Button", Ink.Lightened(0.35f));
        t.SetFont("font", "Button", Serif(bold: true));

        t.SetColor("font_color", "Label", new Color(0.88f, 0.82f, 0.68f));
        t.SetColor("font_shadow_color", "Label", new Color(0f, 0f, 0f, 0.55f));
        t.SetConstant("shadow_offset_x", "Label", 1);
        t.SetConstant("shadow_offset_y", "Label", 1);

        // Tooltips and popups follow the slate look.
        t.SetStylebox("panel", "TooltipPanel", Box(SlateMid, Brass, 1, 2, 8));
        t.SetColor("font_color", "TooltipLabel", ParchmentFill);
        return t;
    }

    /// <summary>
    /// Merge into the engine default theme: HUDs live under CanvasLayers, which break theme inheritance
    /// from the root window, so the default theme is the only place every Control reliably sees.
    /// </summary>
    public static void Apply()
    {
        var theme = Build();
        ThemeDB.GetDefaultTheme().MergeWith(theme);
        ThemeDB.GetDefaultTheme().DefaultFont = theme.DefaultFont;
        ThemeDB.FallbackFont = theme.DefaultFont;
    }
}
