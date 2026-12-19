using Godot;
using OverTheVeil.Core;

namespace OverTheVeil.UI;

public enum UiIconId
{
    Treasury,
    Food,
    CoalSteel,
    Munitions,
    Manpower,
    Aether,
    EndTurn,
    Menu,
    Help,
    Play,
    Pause,
    Speed1x,
    Speed2x,
    Retreat,
    Barracks,
    Factory,
    Fort,
    Farm,
    Mine,
    Rail,
    Hospital,
    Sanctum,
    Infantry,
    Artillery,
    VeilUnit,
    HoldFire,
    DugIn,
    Charge,
    FallBack,
    OverTheTop,
    MortarHe,
    MortarSmoke,
    PointFire,
    Creeping,
}

/// <summary>
/// Cached 24x24 procedural icon generator paired with high-resolution War-Room PNG assets
/// for sculpted faction crests, thematic building icons, and unit portraits.
/// </summary>
public static class IconFactory
{
    private const int Size = 24;
    private static readonly Dictionary<UiIconId, ImageTexture> Cache = new();
    private static readonly Dictionary<string, Texture2D?> AssetCache = new();

    public static Texture2D? GetFactionCrest(Alliance alliance) =>
        LoadScaled(alliance == Alliance.Entente
            ? "res://ui/textures/crest_entente.png"
            : "res://ui/textures/crest_central.png", 44);

    public static Texture2D GetUnitPortrait(UnitDefinition def)
    {
        string? resPath = def.Id switch
        {
            "fr_poilu" => "res://ui/textures/portrait_poilu.png",
            "fr_templars" => "res://ui/textures/portrait_templars.png",
            "gb_markiv" => "res://ui/textures/portrait_markiv.png",
            "de_ironhex" => "res://ui/textures/portrait_ironhex.png",
            "ah_muddead" => "res://ui/textures/portrait_muddead.png",
            _ => null,
        };
        if (resPath is not null)
        {
            var tex = LoadScaled(resPath, 32);
            if (tex is not null) return tex;
        }
        return Get(def.Has(UnitTrait.Artillery) ? UiIconId.Artillery : (def.IsSupernatural ? UiIconId.VeilUnit : UiIconId.Infantry));
    }

    private static Texture2D? LoadScaled(string resPath, int targetSize)
    {
        string key = $"{resPath}@{targetSize}";
        if (AssetCache.TryGetValue(key, out var cached)) return cached;

        var raw = WarRoomTheme.LoadTexture(resPath);
        if (raw is null)
        {
            AssetCache[key] = null;
            return null;
        }
        var img = raw.GetImage();
        if (img is not null && !img.IsEmpty() && (img.GetWidth() != targetSize || img.GetHeight() != targetSize))
        {
            img.Resize(targetSize, targetSize, Image.Interpolation.Lanczos);
            var scaled = ImageTexture.CreateFromImage(img);
            AssetCache[key] = scaled;
            return scaled;
        }
        AssetCache[key] = raw;
        return raw;
    }

    public static ImageTexture Get(UiIconId id)
    {
        if (Cache.TryGetValue(id, out var tex)) return tex;

        string? overridePath = id switch
        {
            UiIconId.Sanctum => "res://ui/textures/icon_aether_sanctum.png",
            UiIconId.Factory => "res://ui/textures/icon_munitions_plant.png",
            UiIconId.Rail => "res://ui/textures/icon_rail_hub.png",
            _ => null,
        };
        if (overridePath is not null && LoadScaled(overridePath, Size) is ImageTexture imgTex)
        {
            Cache[id] = imgTex;
            return imgTex;
        }

        var img = Image.CreateEmpty(Size, Size, false, Image.Format.Rgba8);
        img.Fill(Colors.Transparent);
        DrawIcon(img, id);
        tex = ImageTexture.CreateFromImage(img);
        Cache[id] = tex;
        return tex;
    }

    private static void DrawIcon(Image img, UiIconId id)
    {
        var gold = new Color(0.92f, 0.78f, 0.40f);
        var green = new Color(0.45f, 0.86f, 0.48f);
        var steel = new Color(0.68f, 0.75f, 0.84f);
        var amber = new Color(0.95f, 0.62f, 0.25f);
        var red = new Color(0.94f, 0.36f, 0.32f);
        var veil = new Color(0.68f, 0.54f, 1.0f);
        var pale = new Color(0.90f, 0.88f, 0.82f);
        var smoke = new Color(0.76f, 0.82f, 0.88f);

        switch (id)
        {
            case UiIconId.Treasury:
                Disc(img, 12, 12, 8f, gold);
                Disc(img, 12, 12, 5.5f, new Color(0.65f, 0.50f, 0.18f));
                Rect(img, 11, 7, 2, 10, gold);
                break;
            case UiIconId.Food:
                Disc(img, 12, 15, 4.5f, green);
                Disc(img, 12, 10, 4.0f, gold);
                Rect(img, 11, 6, 2, 13, gold);
                break;
            case UiIconId.CoalSteel:
                Disc(img, 12, 12, 6.5f, steel);
                Disc(img, 12, 12, 2.5f, Colors.Transparent);
                Rect(img, 4, 15, 16, 4, new Color(0.42f, 0.46f, 0.52f));
                break;
            case UiIconId.Munitions:
                Rect(img, 9, 8, 6, 12, amber);
                Disc(img, 12, 8, 3.0f, gold);
                Rect(img, 8, 18, 8, 2, gold);
                break;
            case UiIconId.Manpower:
                Disc(img, 12, 12, 7.0f, steel);
                Rect(img, 4, 13, 16, 3, steel);
                Rect(img, 8, 16, 8, 3, pale);
                break;
            case UiIconId.Aether:
                Diamond(img, 12, 12, 8, veil);
                Diamond(img, 12, 12, 4, new Color(0.88f, 0.80f, 1.0f));
                break;
            case UiIconId.EndTurn:
                Rect(img, 6, 4, 12, 2, gold);
                Rect(img, 6, 18, 12, 2, gold);
                TriRight(img, 7, 7, 10, gold);
                break;
            case UiIconId.Menu:
                Rect(img, 4, 6, 16, 2, pale);
                Rect(img, 4, 11, 16, 2, pale);
                Rect(img, 4, 16, 16, 2, pale);
                break;
            case UiIconId.Help:
                Disc(img, 12, 12, 9f, steel);
                Disc(img, 12, 12, 7f, new Color(0.12f, 0.16f, 0.22f));
                Rect(img, 11, 7, 2, 6, pale);
                Rect(img, 11, 15, 2, 2, pale);
                break;
            case UiIconId.Play:
                TriRight(img, 7, 5, 14, green);
                break;
            case UiIconId.Pause:
                Rect(img, 7, 5, 4, 14, gold);
                Rect(img, 13, 5, 4, 14, gold);
                break;
            case UiIconId.Speed1x:
                TriRight(img, 8, 6, 12, pale);
                break;
            case UiIconId.Speed2x:
                TriRight(img, 4, 6, 12, gold);
                TriRight(img, 12, 6, 12, gold);
                break;
            case UiIconId.Retreat:
                Rect(img, 6, 4, 2, 16, pale);
                Rect(img, 8, 5, 10, 7, red);
                break;
            case UiIconId.Barracks:
                Rect(img, 5, 10, 14, 10, steel);
                TriUp(img, 12, 4, 8, red);
                break;
            case UiIconId.Factory:
                Rect(img, 4, 11, 16, 9, steel);
                Rect(img, 6, 5, 3, 6, amber);
                Rect(img, 12, 5, 3, 6, amber);
                break;
            case UiIconId.Fort:
                Rect(img, 5, 9, 14, 11, pale);
                Rect(img, 5, 6, 3, 3, pale);
                Rect(img, 10, 6, 4, 3, pale);
                Rect(img, 16, 6, 3, 3, pale);
                break;
            case UiIconId.Farm:
                Rect(img, 4, 15, 16, 5, green);
                Rect(img, 7, 8, 10, 7, amber);
                break;
            case UiIconId.Mine:
                TriUp(img, 12, 6, 9, steel);
                Rect(img, 9, 13, 6, 7, new Color(0.15f, 0.16f, 0.18f));
                break;
            case UiIconId.Rail:
                Rect(img, 6, 4, 2, 16, steel);
                Rect(img, 16, 4, 2, 16, steel);
                Rect(img, 4, 8, 16, 2, amber);
                Rect(img, 4, 14, 16, 2, amber);
                break;
            case UiIconId.Hospital:
                Disc(img, 12, 12, 9f, pale);
                Rect(img, 10, 6, 4, 12, red);
                Rect(img, 6, 10, 12, 4, red);
                break;
            case UiIconId.Sanctum:
                Diamond(img, 12, 12, 9, veil);
                Disc(img, 12, 12, 3.5f, gold);
                break;
            case UiIconId.Infantry:
                Line(img, 5, 19, 19, 5, steel);
                Rect(img, 15, 5, 4, 4, gold);
                break;
            case UiIconId.Artillery:
                Disc(img, 9, 16, 4.5f, gold);
                Line(img, 8, 14, 19, 7, steel);
                break;
            case UiIconId.VeilUnit:
                Diamond(img, 12, 11, 7, veil);
                Rect(img, 11, 4, 2, 16, gold);
                break;
            case UiIconId.HoldFire:
                Disc(img, 12, 12, 8f, red);
                Rect(img, 7, 11, 10, 2, pale);
                break;
            case UiIconId.DugIn:
                Rect(img, 5, 13, 14, 6, steel);
                Rect(img, 7, 7, 10, 6, green);
                break;
            case UiIconId.Charge:
                Line(img, 4, 18, 18, 6, red);
                TriRight(img, 13, 4, 8, amber);
                break;
            case UiIconId.FallBack:
                Rect(img, 16, 4, 2, 16, pale);
                Rect(img, 6, 5, 10, 7, amber);
                break;
            case UiIconId.OverTheTop:
                TriUp(img, 12, 4, 9, amber);
                Rect(img, 10, 12, 4, 8, red);
                break;
            case UiIconId.MortarHe:
                Disc(img, 12, 13, 6.5f, amber);
                Disc(img, 12, 13, 3.5f, red);
                TriUp(img, 12, 4, 5, gold);
                break;
            case UiIconId.MortarSmoke:
                Disc(img, 9, 14, 4.8f, smoke);
                Disc(img, 15, 14, 4.8f, smoke);
                Disc(img, 12, 10, 5.2f, pale);
                break;
            case UiIconId.PointFire:
                Disc(img, 12, 12, 7.5f, red);
                Disc(img, 12, 12, 4.5f, new Color(0.12f, 0.14f, 0.18f));
                Disc(img, 12, 12, 2.0f, gold);
                break;
            case UiIconId.Creeping:
                Disc(img, 6, 15, 3f, amber);
                Disc(img, 12, 12, 3f, amber);
                Disc(img, 18, 9, 3f, red);
                break;
        }
    }

    private static void SetSafe(Image img, int x, int y, Color c)
    {
        if (x >= 0 && x < Size && y >= 0 && y < Size) img.SetPixel(x, y, c);
    }

    private static void Rect(Image img, int x, int y, int w, int h, Color c)
    {
        for (int py = y; py < y + h; py++)
            for (int px = x; px < x + w; px++)
                SetSafe(img, px, py, c);
    }

    private static void Disc(Image img, float cx, float cy, float r, Color c)
    {
        float r2 = r * r;
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
                if ((x - cx) * (x - cx) + (y - cy) * (y - cy) <= r2)
                    img.SetPixel(x, y, c);
    }

    private static void Diamond(Image img, int cx, int cy, int r, Color c)
    {
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
                if (Math.Abs(x - cx) + Math.Abs(y - cy) <= r)
                    img.SetPixel(x, y, c);
    }

    private static void TriRight(Image img, int x0, int y0, int h, Color c)
    {
        int half = Math.Max(1, h / 2);
        for (int dy = 0; dy < h; dy++)
        {
            int span = Math.Max(1, (half - Math.Abs(dy - half)) * 2);
            for (int dx = 0; dx < span; dx++)
                SetSafe(img, x0 + dx, y0 + dy, c);
        }
    }

    private static void TriUp(Image img, int cx, int topY, int h, Color c)
    {
        for (int dy = 0; dy < h; dy++)
            for (int dx = -dy; dx <= dy; dx++)
                SetSafe(img, cx + dx, topY + dy, c);
    }

    private static void Line(Image img, int x0, int y0, int x1, int y1, Color c)
    {
        int steps = Math.Max(Math.Abs(x1 - x0), Math.Abs(y1 - y0)) * 2;
        for (int i = 0; i <= steps; i++)
        {
            float t = steps == 0 ? 0f : (float)i / steps;
            int x = (int)MathF.Round(x0 + (x1 - x0) * t);
            int y = (int)MathF.Round(y0 + (y1 - y0) * t);
            SetSafe(img, x, y, c);
            SetSafe(img, x + 1, y, c);
        }
    }
}
