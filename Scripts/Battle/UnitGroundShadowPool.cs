using Godot;

namespace OverTheVeil.Battle;

/// <summary>
/// Pooled terrain-culled (CullMask = 1) contact shadow Decal manager so every infantryman,
/// gun crew, golem, and Mark IV Landship sits grounded on the mud with zero shadow bleed onto units (Layers = 2).
/// </summary>
public partial class UnitGroundShadowPool : Node3D
{
    private const int PoolSize = 200;
    private readonly List<Decal> _pool = new(PoolSize);
    private int _cursor;
    private int _prevActiveCount;
    private ImageTexture? _shadowTex;

    public override void _Ready()
    {
        _shadowTex = BuildShadowTexture();
        for (int i = 0; i < PoolSize; i++)
        {
            var d = new Decal
            {
                TextureAlbedo = _shadowTex,
                AlbedoMix = 0.85f,
                CullMask = 1,
                UpperFade = 0.45f,
                LowerFade = 0.45f,
                Visible = false,
            };
            AddChild(d);
            _pool.Add(d);
        }
    }

    public void BeginFrame() => _cursor = 0;

    public void PlaceShadow(Vector3 worldPos, float radiusX, float radiusZ, float yawRad = 0f, float alpha = 0.72f)
    {
        if (_cursor >= _pool.Count) return;
        var d = _pool[_cursor++];
        d.Position = new Vector3(worldPos.X, worldPos.Y + 0.16f, worldPos.Z);
        d.Size = new Vector3(radiusX * 2f, 2.4f, radiusZ * 2f);
        d.Rotation = new Vector3(0f, yawRad, 0f);
        d.Modulate = new Color(0.03f, 0.025f, 0.02f, alpha);
        d.Visible = true;
    }

    public void EndFrame()
    {
        for (int i = _cursor; i < _prevActiveCount && i < _pool.Count; i++)
            _pool[i].Visible = false;
        _prevActiveCount = _cursor;
    }

    private static ImageTexture BuildShadowTexture()
    {
        const int sz = 48;
        var img = Image.CreateEmpty(sz, sz, false, Image.Format.Rgba8);
        float half = (sz - 1) * 0.5f;
        for (int y = 0; y < sz; y++)
            for (int x = 0; x < sz; x++)
            {
                float dx = (x - half) / half;
                float dy = (y - half) / half;
                float d = MathF.Sqrt(dx * dx + dy * dy);
                float a = Math.Clamp(1f - d, 0f, 1f);
                a = a * a * (3f - 2f * a);
                img.SetPixel(x, y, new Color(0.02f, 0.018f, 0.015f, a));
            }
        return ImageTexture.CreateFromImage(img);
    }
}
