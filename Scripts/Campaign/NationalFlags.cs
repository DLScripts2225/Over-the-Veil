using Godot;
using OverTheVeil.Core;

namespace OverTheVeil.Campaign;

/// <summary>The flags of 1914 flown over the cities, painted once per nation and moved by the wind in the shader.</summary>
public static class NationalFlags
{
    private const int Width = 144, Height = 96, Samples = 3;
    private static readonly Dictionary<CampaignFaction, ShaderMaterial> Materials = new();
    private static readonly Dictionary<CampaignFaction, ImageTexture> Pictures = new();
    private static readonly Color Black = new(0.07f, 0.07f, 0.08f), White = new(0.93f, 0.92f, 0.88f), Red = new(0.74f, 0.10f, 0.13f);
    private static readonly Color FrenchBlue = new(0.08f, 0.20f, 0.56f), NavyBlue = new(0.05f, 0.12f, 0.36f), Gold = new(0.96f, 0.73f, 0.12f);
    private static PlaneMesh? _cloth;

    /// <summary>A flag with its pole's edge at the origin, flying towards +X.</summary>
    public static MeshInstance3D Create(CampaignFaction faction, float length)
    {
        _cloth ??= new PlaneMesh { Size = new Vector2(1f, 2f / 3f), Orientation = PlaneMesh.OrientationEnum.Z, SubdivideWidth = 10, SubdivideDepth = 2, CenterOffset = new Vector3(0.5f, 0f, 0f) };
        return new MeshInstance3D
        {
            Name = "Cloth",
            Mesh = _cloth,
            MaterialOverride = MaterialOf(faction),
            Scale = Vector3.One * length,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
    }

    private static ShaderMaterial MaterialOf(CampaignFaction faction)
    {
        if (Materials.TryGetValue(faction, out var known)) return known;
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Assets/Shaders/map_flag.gdshader") };
        material.SetShaderParameter("design", Picture(faction));
        return Materials[faction] = material;
    }

    /// <summary>The flag laid flat, for the panels.</summary>
    public static ImageTexture Picture(CampaignFaction faction)
    {
        if (Pictures.TryGetValue(faction, out var known)) return known;
        var image = Image.CreateEmpty(Width, Height, false, Image.Format.Rgb8);
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
            {
                var sum = new Color(0f, 0f, 0f);
                for (int s = 0; s < Samples * Samples; s++)
                    sum += Design(faction, (x + (s % Samples + 0.5f) / Samples) / Width, (y + (s / Samples + 0.5f) / Samples) / Height);
                image.SetPixel(x, y, sum / (Samples * Samples));
            }
        image.GenerateMipmaps();
        return Pictures[faction] = ImageTexture.CreateFromImage(image);
    }

    /// <summary>Colour at a point of the flag: u from the pole outwards, v from the top down, both 0 to 1.</summary>
    private static Color Design(CampaignFaction faction, float u, float v) => faction switch
    {
        CampaignFaction.France => Third(u, FrenchBlue, White, Red),
        CampaignFaction.Belgium => Third(u, Black, Gold, Red),
        CampaignFaction.Germany => Third(v, Black, White, Red),
        CampaignFaction.AustriaHungary => v < 0.5f ? Black : Gold, // the Habsburg colours
        CampaignFaction.UnitedKingdom => UnionJack((u * 2f - 1f) * 1.5f, v * 2f - 1f),
        _ => Third(v, new Color(0.55f, 0.55f, 0.52f), new Color(0.75f, 0.75f, 0.71f), new Color(0.55f, 0.55f, 0.52f)),
    };

    private static Color Third(float t, Color first, Color second, Color third) => t < 1f / 3f ? first : t < 2f / 3f ? second : third;

    /// <summary>Simplified to stay readable at a few pixels: the crosses are centred and a little broad.</summary>
    private static Color UnionJack(float x, float y)
    {
        float upright = Math.Min(MathF.Abs(x), MathF.Abs(y));
        float diagonal = Math.Min(MathF.Abs(x - 1.5f * y), MathF.Abs(x + 1.5f * y)) / 1.803f;
        return upright < 0.20f ? Red : upright < 0.34f ? White : diagonal < 0.08f ? Red : diagonal < 0.21f ? White : NavyBlue;
    }
}
