using Godot;

namespace OverTheVeil.UI;

/// <summary>
/// Global 1914 war-room UI theme: riveted iron, antique brass trim, aged parchment, and
/// glowing Aether glass 9-slice StyleBoxTexture chrome loaded from res://ui/war_room_theme.tres,
/// paired with a serif system font. Merged into the default theme at startup so every Control inherits it.
/// </summary>
public static class WarRoomTheme
{
    public enum FrameKind
    {
        Iron,
        Brass,
        Parchment,
        Aether,
    }

    public const string ThemeResourcePath = "res://ui/war_room_theme.tres";

    public static readonly Color SlateDark = new(0.08f, 0.10f, 0.13f, 0.94f);
    public static readonly Color SlateMid = new(0.15f, 0.17f, 0.20f, 0.96f);
    public static readonly Color Brass = new(0.77f, 0.64f, 0.40f);
    public static readonly Color BrassBright = new(0.92f, 0.78f, 0.46f);
    public static readonly Color ParchmentFill = new(0.84f, 0.77f, 0.61f);
    public static readonly Color Ink = new(0.16f, 0.11f, 0.07f);
    public static readonly Color AetherRim = new(0.64f, 0.48f, 1.0f);

    private static SystemFont? _serif;
    private static SystemFont? _serifBold;
    private static readonly Dictionary<string, Texture2D?> TexCache = new();
    private static readonly Dictionary<(FrameKind, int, int, uint), StyleBox> FrameStyleCache = new();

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

    public static Texture2D? LoadTexture(string resPath)
    {
        if (TexCache.TryGetValue(resPath, out var cached)) return cached;
        Texture2D? tex = null;
        if (ResourceLoader.Exists(resPath))
            tex = GD.Load<Texture2D>(resPath);
        if (tex is null)
        {
            string absPath = ProjectSettings.GlobalizePath(resPath);
            if (File.Exists(absPath))
            {
                var img = Image.LoadFromFile(absPath);
                if (img is not null && !img.IsEmpty())
                    tex = ImageTexture.CreateFromImage(img);
            }
        }
        TexCache[resPath] = tex;
        return tex;
    }

    public static string FrameTexturePath(FrameKind kind) => kind switch
    {
        FrameKind.Brass => "res://ui/textures/frame_brass.png",
        FrameKind.Parchment => "res://ui/textures/frame_parchment.png",
        FrameKind.Aether => "res://ui/textures/frame_aether.png",
        _ => "res://ui/textures/frame_iron.png",
    };

    public static StyleBox GetFrameStyle(FrameKind kind, int padH = 10, int padV = 6, Color? modulate = null)
    {
        Color mod = modulate ?? Colors.White;
        var key = (kind, padH, padV, mod.ToRgba32());
        if (FrameStyleCache.TryGetValue(key, out var cached)) return cached;

        var tex = LoadTexture(FrameTexturePath(kind));
        StyleBox sb;
        if (tex is not null)
        {
            sb = new StyleBoxTexture
            {
                Texture = tex,
                TextureMarginLeft = 16f,
                TextureMarginRight = 16f,
                TextureMarginTop = 16f,
                TextureMarginBottom = 16f,
                ContentMarginLeft = padH,
                ContentMarginRight = padH,
                ContentMarginTop = padV,
                ContentMarginBottom = padV,
                ModulateColor = mod,
            };
        }
        else
        {
            Color bg = kind switch
            {
                FrameKind.Parchment => ParchmentFill,
                FrameKind.Aether => new Color(0.08f, 0.06f, 0.14f, 0.92f),
                _ => SlateDark,
            };
            Color border = kind switch
            {
                FrameKind.Brass or FrameKind.Parchment => Brass,
                FrameKind.Aether => AetherRim,
                _ => new Color(0.35f, 0.40f, 0.46f, 0.95f),
            };
            var flat = new StyleBoxFlat
            {
                BgColor = bg * mod,
                BorderColor = border * mod,
                ShadowColor = new Color(0f, 0f, 0f, 0.45f),
                ShadowSize = 3,
                ContentMarginLeft = padH,
                ContentMarginRight = padH,
                ContentMarginTop = padV,
                ContentMarginBottom = padV,
            };
            flat.SetBorderWidthAll(kind == FrameKind.Brass ? 2 : 1);
            flat.SetCornerRadiusAll(4);
            sb = flat;
        }

        FrameStyleCache[key] = sb;
        return sb;
    }

    public static Theme Build()
    {
        Theme? t = null;
        if (ResourceLoader.Exists(ThemeResourcePath))
            t = GD.Load<Theme>(ThemeResourcePath);

        if (t is null)
        {
            t = new Theme();
            var panel = GetFrameStyle(FrameKind.Iron, 12, 8);
            t.SetStylebox("panel", "PanelContainer", panel);
            t.SetStylebox("panel", "Panel", panel);
            t.SetStylebox("normal", "Button", GetFrameStyle(FrameKind.Iron, 10, 6));
            t.SetStylebox("hover", "Button", GetFrameStyle(FrameKind.Brass, 10, 6, new Color(1.08f, 1.04f, 0.96f)));
            t.SetStylebox("pressed", "Button", GetFrameStyle(FrameKind.Iron, 10, 6, new Color(0.72f, 0.72f, 0.76f)));
            t.SetStylebox("disabled", "Button", GetFrameStyle(FrameKind.Iron, 10, 6, new Color(0.58f, 0.60f, 0.64f, 0.68f)));
            t.SetStylebox("panel", "TooltipPanel", GetFrameStyle(FrameKind.Brass, 10, 6));
            t.SetColor("font_color", "Label", new Color(0.89f, 0.84f, 0.72f));
            t.SetColor("font_shadow_color", "Label", new Color(0f, 0f, 0f, 0.65f));
            t.SetConstant("shadow_offset_x", "Label", 1);
            t.SetConstant("shadow_offset_y", "Label", 1);
            t.SetColor("font_color", "TooltipLabel", ParchmentFill);
        }

        var serif = Serif();
        var serifBold = Serif(bold: true);
        t.DefaultFont = serif;
        t.DefaultFontSize = 16;
        t.SetFont("font", "Button", serifBold);
        t.SetFont("font", "Label", serif);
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
