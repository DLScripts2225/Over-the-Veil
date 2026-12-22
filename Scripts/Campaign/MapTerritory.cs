using Godot;
using OverTheVeil.Core;

namespace OverTheVeil.Campaign;

/// <summary>
/// Who holds which ground, as two pictures for the terrain shader. Every point belongs to its nearest city.
/// Political: the owner's colour, and the atlas sea. Borders: R = line between nations, G = band along it inside the border,
/// B = the front, 0.5 on the line itself and rising on the Entente's side, A = river valleys.
/// </summary>
public static class MapTerritory
{
    public const int Width = 1024, Height = 682;
    /// <summary>How far from the front, in map units of difference between the two nearest cities, its value still changes.</summary>
    private const float FrontReach = 1.6f;

    private static readonly Color SeaDeep = new(0.08f, 0.16f, 0.23f), SeaMid = new(0.13f, 0.26f, 0.34f), SeaShallow = new(0.24f, 0.42f, 0.48f);
    private static readonly Color ShoreInk = new(0.10f, 0.14f, 0.17f);

    public static (Image Political, Image Borders) Paint(IReadOnlyDictionary<string, CampaignFaction> owners)
    {
        var cities = EuropeMapData.Cities.Select(c =>
        {
            var faction = owners.TryGetValue(c.Id, out var f) ? f : c.DefaultFaction;
            return new Holder(c.X, c.Z, c.ProvinceId, faction, FactionInfo.AllianceOf(faction));
        }).ToArray();
        var political = new byte[Width * Height * 3];
        var borders = new byte[Width * Height * 4];
        MapRelief.HeightAt(0f, 0f); // loads the relief before the threads ask for it
        Parallel.For(0, Height, y =>
        {
            for (int x = 0; x < Width; x++)
            {
                var (land, border) = PaintPoint(x, y, cities);
                int p = (y * Width + x) * 3, b = (y * Width + x) * 4;
                (political[p], political[p + 1], political[p + 2]) = (Byte(land.R), Byte(land.G), Byte(land.B));
                (borders[b], borders[b + 1], borders[b + 2], borders[b + 3]) = (Byte(border.R), Byte(border.G), Byte(border.B), Byte(border.A));
            }
        });
        var images = (Image.CreateFromData(Width, Height, false, Image.Format.Rgb8, political), Image.CreateFromData(Width, Height, false, Image.Format.Rgba8, borders));
        images.Item1.GenerateMipmaps();
        images.Item2.GenerateMipmaps();
        return images;
    }

    private readonly record struct Holder(float X, float Z, string Province, CampaignFaction Faction, Alliance? Side);

    private static byte Byte(float v) => (byte)Math.Clamp(v * 255f + 0.5f, 0f, 255f);

    private static float SmoothStep(float from, float to, float x)
    {
        float t = Math.Clamp((x - from) / (to - from), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    private static (Color Land, Color Border) PaintPoint(int px, int py, Holder[] cities)
    {
        float wx = ((float)px / (Width - 1) - 0.5f) * EuropeMapData.MapWidth, wz = ((float)py / (Height - 1) - 0.5f) * EuropeMapData.MapDepth;
        float shore = MapRelief.CoastAt(wx, wz);

        Span<float> distance = stackalloc float[cities.Length];
        int nearest = 0;
        float entente = 1e6f, central = 1e6f;
        for (int i = 0; i < cities.Length; i++)
        {
            float dx = wx - cities[i].X, dz = wz - cities[i].Z;
            distance[i] = MathF.Sqrt(dx * dx + dz * dz);
            if (distance[i] < distance[nearest]) nearest = i;
            if (cities[i].Side == Alliance.Entente) entente = Math.Min(entente, distance[i]);
            else if (cities[i].Side == Alliance.CentralPowers) central = Math.Min(central, distance[i]);
        }
        float front = 0.5f + 0.5f * Math.Clamp((central - entente) / FrontReach, -1f, 1f); // the sea has it too, so the line runs clean to the shore

        if (shore <= -0.25f) return (Sea(wx, wz, shore), new Color(0f, 0f, front, 0f)); // land runs on a little under the water; the shader draws the exact shore

        var owner = cities[nearest];
        bool neutral = IsNeutralRim(wx, wz);
        var rgb = FactionInfo.PoliticalColor(neutral ? CampaignFaction.Neutral : owner.Faction);
        float paper = 0.96f + 0.04f * MathF.Sin(px * 0.21f) * MathF.Cos(py * 0.21f);
        var colour = new Color(rgb.R * paper, rgb.G * paper, rgb.B * paper).Lerp(ShoreInk, (1f - SmoothStep(0f, 0.14f, shore)) * 0.14f);

        float line = 0f, band = 0f;
        if (!neutral)
        {
            float foreign = 1e6f, province = 1e6f;
            for (int i = 0; i < cities.Length; i++)
            {
                if (cities[i].Faction != owner.Faction) foreign = Math.Min(foreign, distance[i]);
                else if (cities[i].Province != owner.Province) province = Math.Min(province, distance[i]);
            }
            foreign -= distance[nearest];
            province -= distance[nearest];
            line = 1f - SmoothStep(0.03f, 0.14f, foreign);
            band = 1f - SmoothStep(0f, 1.2f, foreign);
            if ((px + py) / 5 % 2 == 0) line = Math.Max(line, 0.3f * (1f - SmoothStep(0.08f, 0.22f, province)));
        }
        return (colour, new Color(line, band * band, front, EuropeMapData.SampleRiverChannelMask(wx, wz)));
    }

    private static Color Sea(float x, float z, float shore)
    {
        float depth = EuropeMapData.SampleBathymetry(x, z);
        var sea = depth < 0.45f ? SeaDeep.Lerp(SeaMid, depth / 0.45f) : SeaMid.Lerp(SeaShallow, (depth - 0.45f) / 0.55f);
        float contours = (1f - SmoothStep(0f, 0.03f, MathF.Abs(depth - 0.32f))) * 0.24f + (1f - SmoothStep(0f, 0.025f, MathF.Abs(depth - 0.65f))) * 0.28f;
        return sea.Lerp(SeaShallow * 1.18f, contours).Lerp(SeaShallow * 1.12f, (1f - SmoothStep(0f, 0.42f, -shore)) * 0.34f);
    }

    /// <summary>Countries outside the war, by longitude and latitude.</summary>
    private static bool IsNeutralRim(float x, float z)
    {
        float lon = x / EuropeMapData.DegLonToX + EuropeMapData.CenterLon, lat = EuropeMapData.CenterLat - z / EuropeMapData.DegLatToZ;
        // Borders wander as on a real map
        lon += 0.30f * MathF.Sin(lat * 3.1f) + 0.14f * MathF.Sin(lat * 7.7f + 1f);
        lat += 0.22f * MathF.Sin(lon * 2.3f) + 0.10f * MathF.Sin(lon * 6.1f + 2f);
        return lon > 25.5f
            || (lon < -1.8f && lat < 43.2f)
            || (lat < 42.6f && lon < 6.0f)
            || (lat < 45.9f && lon > 7.1f && lon < 13.0f) // Italy, still neutral in 1914
            || (lat > 54.7f && lon > 7.5f && lon < 13.0f)
            || (lat > 55.5f && lon > 4.0f);
    }
}
