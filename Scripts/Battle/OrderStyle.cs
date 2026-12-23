using Godot;

namespace OverTheVeil.Battle;

/// <summary>Colours and ground textures of the order markers. The front of every texture points along the marker's +Z.</summary>
public static class OrderStyle
{
    public static readonly Color Parchment = new(0.84f, 0.77f, 0.60f), AntiqueBrass = new(0.80f, 0.58f, 0.26f),
        Amber = new(0.93f, 0.50f, 0.12f), Crimson = new(0.78f, 0.15f, 0.11f), Ember = new(0.90f, 0.28f, 0.10f);

    public static Color Colour(OrderMark mark) => mark switch
    {
        OrderMark.Cover => AntiqueBrass,
        OrderMark.Stage => Amber,
        OrderMark.Focus => Crimson,
        OrderMark.Charge => Ember,
        _ => Parchment,
    };

    public static Texture2D Texture(OrderMark mark) => mark switch
    {
        OrderMark.Cover => CoverBracket(),
        OrderMark.Stage => AimBracket(),
        OrderMark.Focus => Crosshair(),
        OrderMark.Charge => ChargeMark(),
        _ => MoveRing(),
    };

    private static Color Ink(float a)
    {
        a = Math.Clamp(a, 0f, 1f);
        return new Color(a, a, a, a);
    }

    /// <summary>Strength of a line from a to b at a point.</summary>
    private static float Stroke(float u, float v, float ax, float ay, float bx, float by, float half)
    {
        float dx = bx - ax, dy = by - ay;
        float t = Math.Clamp(((u - ax) * dx + (v - ay) * dy) / (dx * dx + dy * dy), 0f, 1f);
        float ex = u - ax - dx * t, ey = v - ay - dy * t;
        return 1f - TerrainField.SmoothStep(half * 0.6f, half, MathF.Sqrt(ex * ex + ey * ey));
    }

    private static float Ring(float u, float v, float radius, float half) =>
        DecalTextures.Band(MathF.Sqrt(u * u + v * v), radius, half, half * 0.6f);

    private static Texture2D MoveRing() => DecalTextures.Make("order_move", 256, (u, v) =>
    {
        float m = MathF.Abs(u); // mirrored halves
        float chevrons = MathF.Max(Stroke(m, v, 0f, 0.42f, 0.34f, 0.10f, 0.055f), Stroke(m, v, 0f, 0.10f, 0.34f, -0.22f, 0.055f) * 0.6f);
        return Ink(MathF.Max(Ring(u, v, 0.90f, 0.04f) * 0.85f, chevrons));
    });

    /// <summary>A sandbagged parapet in front and brackets round the sides.</summary>
    private static Texture2D CoverBracket() => DecalTextures.Make("order_cover", 256, (u, v) =>
    {
        float m = MathF.Abs(u);
        float side = Stroke(m, v, 0.93f, 0.80f, 0.93f, 0.25f, 0.045f);
        float back = MathF.Max(Stroke(m, v, 0.93f, -0.86f, 0.93f, -0.40f, 0.045f), Stroke(m, v, 0.93f, -0.86f, 0.62f, -0.86f, 0.045f));
        float bags = m < 0.96f && MathF.Abs(v - 0.84f) < 0.09f && MathF.Abs(MathF.Sin(u * 9f * MathF.PI)) > 0.22f ? 1f : 0f;
        return Ink(MathF.Max(MathF.Max(side, back), bags));
    });

    private static Texture2D AimBracket() => DecalTextures.Make("order_stage", 256, (u, v) =>
    {
        float m = MathF.Abs(u), n = MathF.Abs(v);
        float corner = MathF.Max(Stroke(m, n, 0.88f, 0.88f, 0.88f, 0.48f, 0.05f), Stroke(m, n, 0.88f, 0.88f, 0.48f, 0.88f, 0.05f));
        float forward = Stroke(m, v, 0f, 0.62f, 0.26f, 0.32f, 0.06f);
        return Ink(MathF.Max(MathF.Max(corner, forward), Stroke(u, v, 0f, -0.30f, 0f, 0.30f, 0.045f)));
    });

    private static Texture2D Crosshair() => DecalTextures.Make("order_focus", 256, (u, v) =>
    {
        float m = MathF.Abs(u), n = MathF.Abs(v);
        float ring = MathF.Min(m, n) > 0.16f ? Ring(u, v, 0.70f, 0.05f) : 0f;
        float ticks = MathF.Max(Stroke(m, v, 0.48f, 0f, 0.94f, 0f, 0.05f), Stroke(u, n, 0f, 0.48f, 0f, 0.94f, 0.05f));
        return Ink(MathF.Max(MathF.Max(ring, ticks), Stroke(u, v, 0f, 0f, 0.001f, 0f, 0.09f)));
    });

    /// <summary>Crossed blades in a full ring.</summary>
    private static Texture2D ChargeMark() => DecalTextures.Make("order_charge", 256, (u, v) =>
    {
        float m = MathF.Abs(u);
        float blades = MathF.Max(Stroke(m, v, 0f, 0f, 0.56f, 0.56f, 0.06f), Stroke(m, v, 0f, 0f, 0.42f, -0.42f, 0.06f));
        float guards = Stroke(m, v, 0.18f, -0.42f, 0.42f, -0.18f, 0.05f);
        return Ink(MathF.Max(MathF.Max(blades, guards), Ring(u, v, 0.88f, 0.07f)));
    });

    /// <summary>Field of fire ahead of the middle: a faint fan, brighter at the greatest range, with a tick there.</summary>
    public static Texture2D FiringArc() => DecalTextures.Make("order_arc", 512, (u, v) =>
    {
        float r = MathF.Sqrt(u * u + v * v), off = MathF.Abs(MathF.Atan2(u, v));
        const float half = 0.55f;
        if (off > half || r > 0.99f) return Ink(0f);
        float edge = off > half - 0.012f / MathF.Max(r, 0.05f) && r > 0.15f ? 0.35f : 0f;
        float limit = DecalTextures.Band(r, 0.97f, 0.012f, 0.006f) * (MathF.Sin(off * 90f) > -0.2f ? 0.9f : 0.15f);
        float tick = off * r < 0.006f && r > 0.90f ? 0.9f : 0f;
        return Ink(MathF.Max(MathF.Max(edge, limit), MathF.Max(tick, 0.05f * r)));
    });

    /// <summary>A plain solid circle for a throwing range.</summary>
    public static Texture2D RangeCircle() => DecalTextures.Make("order_range", 512, (u, v) => Ink(Ring(u, v, 0.985f, 0.006f)));

    /// <summary>Soft disc with a clear edge: the ground a smoke cloud will hide.</summary>
    public static Texture2D SmokeDisc() => DecalTextures.Make("order_smoke", 256, (u, v) =>
    {
        float r = MathF.Sqrt(u * u + v * v);
        return Ink(MathF.Max(Ring(u, v, 0.95f, 0.035f) * 0.9f, r < 0.95f ? 0.16f + 0.14f * r : 0f));
    });
}
