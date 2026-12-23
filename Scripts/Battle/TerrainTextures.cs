namespace OverTheVeil.Battle;

/// <summary>Cached ground heights and tileable noise shared by battlefield visuals.</summary>
public static class TerrainTextures
{
    private const int HeightGridSize = 256;
    private const float HeightHalfW = 70f;
    private const float HeightHalfD = 60f;
    private static float[]? _heightCache;
    private static int _heightsOf; // the TerrainField.LayoutVersion in the cache

    /// <summary>Fast O(1) bilinear cached ground height; falls back to TerrainField outside playfield.</summary>
    public static float SampleHeight(float x, float z)
    {
        if (MathF.Abs(x) > HeightHalfW || MathF.Abs(z) > HeightHalfD)
            return TerrainField.SampleHeight(x, z);

        if (_heightCache is null || _heightsOf != TerrainField.LayoutVersion)
        {
            _heightsOf = TerrainField.LayoutVersion;
            _heightCache = new float[HeightGridSize * HeightGridSize];
            for (int gz = 0; gz < HeightGridSize; gz++)
            {
                float wz = ((float)gz / (HeightGridSize - 1) * 2f - 1f) * HeightHalfD;
                for (int gx = 0; gx < HeightGridSize; gx++)
                {
                    float wx = ((float)gx / (HeightGridSize - 1) * 2f - 1f) * HeightHalfW;
                    _heightCache[gz * HeightGridSize + gx] = TerrainField.SampleHeight(wx, wz);
                }
            }
        }

        float fx = (x / HeightHalfW * 0.5f + 0.5f) * (HeightGridSize - 1);
        float fz = (z / HeightHalfD * 0.5f + 0.5f) * (HeightGridSize - 1);
        int ix = Math.Clamp((int)fx, 0, HeightGridSize - 2);
        int iz = Math.Clamp((int)fz, 0, HeightGridSize - 2);
        float tx = fx - ix;
        float tz = fz - iz;
        float h00 = _heightCache[iz * HeightGridSize + ix];
        float h10 = _heightCache[iz * HeightGridSize + ix + 1];
        float h01 = _heightCache[(iz + 1) * HeightGridSize + ix];
        float h11 = _heightCache[(iz + 1) * HeightGridSize + ix + 1];
        return (h00 + (h10 - h00) * tx) + ((h01 + (h11 - h01) * tx) - (h00 + (h10 - h00) * tx)) * tz;
    }

    public static float PeriodicNoise(float x, float y, int period)
    {
        int xi = (int)MathF.Floor(x), yi = (int)MathF.Floor(y);
        float xf = x - xi, yf = y - yi;
        float u = xf * xf * (3f - 2f * xf);
        float v = yf * yf * (3f - 2f * yf);
        int x0 = ((xi % period) + period) % period, x1 = (x0 + 1) % period;
        int y0 = ((yi % period) + period) % period, y1 = (y0 + 1) % period;
        float a = Hash(x0, y0), b = Hash(x1, y0), c = Hash(x0, y1), d = Hash(x1, y1);
        return (a + (b - a) * u) + ((c + (d - c) * u) - (a + (b - a) * u)) * v;
    }

    private static float Hash(int x, int y)
    {
        int n = x * 374761393 + y * 668265263;
        n = (n ^ (n >> 13)) * 1274126177;
        return ((n ^ (n >> 16)) & 0xFFFF) / 65535f;
    }
}
