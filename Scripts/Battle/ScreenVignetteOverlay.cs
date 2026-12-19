using Godot;

namespace OverTheVeil.Battle;

/// <summary>
/// Subtle procedural radial vignette drawn above the 3D scene (Layer 0) and behind HUD CanvasLayers.
/// Strength is driven by GraphicsPresets so Low/Medium/High/Ultra all frame the grimdark palette cleanly.
/// </summary>
public partial class ScreenVignetteOverlay : CanvasLayer
{
    private static ImageTexture? _cachedTex;
    private TextureRect _rect = null!;
    private float _strength = 0.28f;

    public override void _Ready()
    {
        Layer = 0;
        _rect = new TextureRect
        {
            Name = "VignetteRect",
            Texture = GetVignetteTexture(),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _rect.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_rect);
        SetStrength(_strength);
    }

    public void SetStrength(float strength)
    {
        _strength = Math.Clamp(strength, 0f, 0.7f);
        if (_rect is not null)
            _rect.Modulate = new Color(1f, 1f, 1f, _strength);
    }

    private static ImageTexture GetVignetteTexture()
    {
        if (_cachedTex is not null) return _cachedTex;

        const int size = 128;
        var img = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        for (int y = 0; y < size; y++)
        {
            float ny = (y + 0.5f) / size * 2f - 1f;
            for (int x = 0; x < size; x++)
            {
                float nx = (x + 0.5f) / size * 2f - 1f;
                float r = MathF.Sqrt(nx * nx * 0.92f + ny * ny * 1.10f);
                float t = Math.Clamp((r - 0.52f) / 0.85f, 0f, 1f);
                float alpha = t * t * (3f - 2f * t);
                img.SetPixel(x, y, new Color(0.03f, 0.035f, 0.045f, alpha));
            }
        }
        _cachedTex = ImageTexture.CreateFromImage(img);
        return _cachedTex;
    }
}
