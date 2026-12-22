using System.Runtime.InteropServices;
using Godot;

namespace OverTheVeil.Campaign;

/// <summary>
/// The ground of the campaign map as it is drawn: eroded mountains and fine coastlines baked by Tools/AssetPipeline/map.
/// Rules ask <see cref="EuropeMapData"/> instead, so the picture can change without moving a border or a movement cost.
/// </summary>
public static class MapRelief
{
    public const string ResourcePath = "res://Assets/Textures/Map/europe_relief.res";
    public const int Width = 1536, Height = 1024;
    private const float StepX = EuropeMapData.MapWidth / (Width - 1), StepZ = EuropeMapData.MapDepth / (Height - 1);

    private static float[]? _height, _coast, _water;

    public static float WorldX(int px) => px * StepX - EuropeMapData.HalfW;
    public static float WorldZ(int py) => py * StepZ - EuropeMapData.HalfD;

    /// <summary>Ground kept level under a town.</summary>
    public static float TownRadius(SettlementTier tier) => tier switch
    {
        SettlementTier.Capital => 0.78f,
        SettlementTier.MajorCity => 0.62f,
        _ => 0.48f,
    };

    public static float HeightAt(float x, float z) => Sample(Load()._height!, x, z);

    /// <summary>Distance to the drawn shore, positive on land.</summary>
    public static float CoastAt(float x, float z) => Sample(Load()._coast!, x, z);

    /// <summary>Slope across the map in x and z.</summary>
    public static Vector2 SlopeAt(float x, float z) => new(
        (HeightAt(x + StepX, z) - HeightAt(x - StepX, z)) / (2f * StepX),
        (HeightAt(x, z + StepZ) - HeightAt(x, z - StepZ)) / (2f * StepZ));

    /// <summary>For the terrain shader: slope in x and z, distance to the shore, and how much water gathers here (0..1).</summary>
    public static ImageTexture BuildTexture()
    {
        var (height, coast, water) = Load();
        var packed = new Half[Width * Height * 4];
        Parallel.For(0, Height, y =>
        {
            int up = Math.Max(0, y - 1) * Width, down = Math.Min(Height - 1, y + 1) * Width;
            for (int x = 0; x < Width; x++)
            {
                int i = y * Width + x, left = y * Width + Math.Max(0, x - 1), right = y * Width + Math.Min(Width - 1, x + 1);
                packed[i * 4] = (Half)((height![right] - height[left]) / (2f * StepX));
                packed[i * 4 + 1] = (Half)((height[down + x] - height[up + x]) / (2f * StepZ));
                packed[i * 4 + 2] = (Half)coast![i];
                packed[i * 4 + 3] = (Half)water![i];
            }
        });
        var image = Image.CreateFromData(Width, Height, false, Image.Format.Rgbah, MemoryMarshal.AsBytes<Half>(packed).ToArray());
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }

    private static (float[]? _height, float[]? _coast, float[]? _water) Load()
    {
        if (_height is not null) return (_height, _coast, _water);
        var image = GD.Load<Image>(ResourcePath) ?? throw new InvalidOperationException("The campaign relief was never imported.");
        var data = MemoryMarshal.Cast<byte, Half>(image.GetData());
        var height = new float[Width * Height];
        _coast = new float[Width * Height];
        _water = new float[Width * Height];
        for (int i = 0; i < height.Length; i++) (height[i], _coast[i], _water[i]) = ((float)data[i * 4], (float)data[i * 4 + 1], (float)data[i * 4 + 2]);
        _height = height;
        return (_height, _coast, _water);
    }

    private static float Sample(float[] grid, float x, float z)
    {
        float u = Math.Clamp((x + EuropeMapData.HalfW) / StepX, 0f, Width - 1.001f), v = Math.Clamp((z + EuropeMapData.HalfD) / StepZ, 0f, Height - 1.001f);
        int x0 = (int)u, z0 = (int)v, i = z0 * Width + x0;
        float tx = u - x0, tz = v - z0;
        return (grid[i] * (1f - tx) + grid[i + 1] * tx) * (1f - tz) + (grid[i + Width] * (1f - tx) + grid[i + Width + 1] * tx) * tz;
    }
}
