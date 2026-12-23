using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Godot;

namespace OverTheVeil.Battle;

/// <summary>
/// The three slow noises of passchendaele_mud_water.gdshader, worked out once while the battle loads instead of for every pixel
/// of every frame: R = broad patches of soil, G = puddles, B = rubble and grass. The sums must stay those of fbm() in the shader,
/// which still serves the far ground.
/// </summary>
public static class GroundNoise
{
    public const float HalfSize = 96f; // metres from the middle of the field
    private const int Texels = 2048;
    private static readonly Dictionary<float, ImageTexture> Cache = new();

    public static ImageTexture For(float worldScale)
    {
        if (Cache.TryGetValue(worldScale, out var texture)) return texture;
        var data = new Half[Texels * Texels * 4];
        Parallel.For(0, Texels, row =>
        {
            float z = ((row + 0.5f) / Texels * 2f - 1f) * HalfSize;
            for (int column = 0; column < Texels; column++)
            {
                float x = ((column + 0.5f) / Texels * 2f - 1f) * HalfSize;
                int at = (row * Texels + column) * 4;
                data[at] = (Half)Fbm(x * worldScale * 0.25f, z * worldScale * 0.25f);
                data[at + 1] = (Half)Fbm(x * worldScale, z * worldScale);
                data[at + 2] = (Half)Fbm(x * 0.11f + 71f, z * 0.11f + 13f);
                data[at + 3] = Half.One;
            }
        });
        var bytes = MemoryMarshal.AsBytes(data.AsSpan()).ToArray();
        return Cache[worldScale] = ImageTexture.CreateFromImage(Image.CreateFromData(Texels, Texels, false, Image.Format.Rgbah, bytes));
    }

    private static float Fbm(float x, float y)
    {
        float sum = 0f, amplitude = 0.5f;
        for (int i = 0; i < 4; i++)
        {
            sum += amplitude * ValueNoise(x, y);
            (x, y) = ((0.8f * x + 0.6f * y) * 2.03f + 17.1f, (-0.6f * x + 0.8f * y) * 2.03f + 31.7f);
            amplitude *= 0.5f;
        }
        return sum;
    }

    private static float ValueNoise(float x, float y)
    {
        float fx = MathF.Floor(x), fy = MathF.Floor(y);
        int ix = (int)fx, iy = (int)fy;
        float u = x - fx, v = y - fy;
        u = u * u * (3f - 2f * u);
        v = v * v * (3f - 2f * v);
        float a = Hash(ix, iy), b = Hash(ix + 1, iy), c = Hash(ix, iy + 1), d = Hash(ix + 1, iy + 1);
        float near = a + (b - a) * u, far = c + (d - c) * u;
        return near + (far - near) * v;
    }

    private static float Hash(int x, int y)
    {
        unchecked
        {
            uint n = (uint)x * 1597334677u ^ (uint)y * 3812015801u;
            n = (n ^ (n >> 15)) * 2246822519u;
            n = (n ^ (n >> 13)) * 3266489917u;
            return ((n ^ (n >> 16)) & 65535u) / 65535f;
        }
    }
}
