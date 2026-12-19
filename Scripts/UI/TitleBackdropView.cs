using Godot;

namespace OverTheVeil.UI;

/// <summary>
/// Full-rect layered Title Screen backdrop: painted 1914 WWI-occult key art,
/// soft atmospheric scrim for UI contrast, and drifting ash/ember/Aether spark particles.
/// </summary>
public partial class TitleBackdropView : Control
{
    private const string BackdropPath = "res://ui/textures/title_backdrop_1914.png";
    private const int ParticleCount = 80;

    private struct EmberParticle
    {
        public Vector2 Pos; // normalized 0..1
        public Vector2 Vel; // normalized / sec
        public float Radius;
        public float Phase;
        public float BaseAlpha;
        public int Kind; // 0 = ash, 1 = artillery ember, 2 = violet aether spark
    }

    private readonly EmberParticle[] _particles = new EmberParticle[ParticleCount];
    private float _time;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;

        var tex = WarRoomTheme.LoadTexture(BackdropPath);
        if (tex is not null)
        {
            var art = new TextureRect
            {
                Texture = tex,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            art.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            AddChild(art);
        }
        else
        {
            var fallback = new ColorRect
            {
                Color = new Color(0.06f, 0.06f, 0.09f),
                MouseFilter = MouseFilterEnum.Ignore,
            };
            fallback.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            AddChild(fallback);
        }

        // Subtle vertical gradient scrim (light over upper storm, darker behind center-lower buttons)
        var grad = new Gradient
        {
            Offsets = new[] { 0.0f, 0.30f, 0.56f, 0.85f, 1.0f },
            Colors = new[]
            {
                new Color(0.05f, 0.04f, 0.08f, 0.28f),
                new Color(0.04f, 0.04f, 0.07f, 0.14f),
                new Color(0.04f, 0.04f, 0.06f, 0.48f),
                new Color(0.03f, 0.03f, 0.05f, 0.68f),
                new Color(0.02f, 0.02f, 0.03f, 0.82f),
            },
        };
        var gradTex = new GradientTexture2D
        {
            Gradient = grad,
            Fill = GradientTexture2D.FillEnum.Linear,
            FillFrom = new Vector2(0.5f, 0.0f),
            FillTo = new Vector2(0.5f, 1.0f),
            Width = 8,
            Height = 256,
        };
        var scrim = new TextureRect
        {
            Texture = gradTex,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        scrim.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(scrim);

        // Deterministic seeded particle field so frame 12 captures are immediately alive
        var rng = new RandomNumberGenerator { Seed = 19140804 };
        for (int i = 0; i < ParticleCount; i++)
        {
            float roll = rng.Randf();
            int kind = roll < 0.46f ? 0 : (roll < 0.72f ? 1 : 2);
            _particles[i] = new EmberParticle
            {
                Pos = new Vector2(rng.Randf(), rng.Randf()),
                Vel = kind switch
                {
                    0 => new Vector2(rng.RandfRange(0.006f, 0.018f), rng.RandfRange(0.008f, 0.026f)),
                    1 => new Vector2(rng.RandfRange(-0.008f, 0.018f), rng.RandfRange(-0.045f, -0.018f)),
                    _ => new Vector2(rng.RandfRange(-0.012f, 0.012f), rng.RandfRange(-0.032f, -0.012f)),
                },
                Radius = kind == 0 ? rng.RandfRange(1.2f, 2.6f) : rng.RandfRange(1.6f, 3.2f),
                Phase = rng.RandfRange(0f, Mathf.Tau),
                BaseAlpha = kind == 0 ? rng.RandfRange(0.18f, 0.40f) : rng.RandfRange(0.45f, 0.85f),
                Kind = kind,
            };
        }

        // Dedicated overlay child so particles render on top of the gradient scrim
        var fx = new ParticleLayer(this);
        AddChild(fx);
        CallDeferred(MethodName.EnsureFullRect);
    }

    private void EnsureFullRect()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        foreach (Node c in GetChildren())
            if (c is Control ctrl)
                ctrl.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    }

    public override void _Process(double delta)
    {
        float dt = (float)Math.Min(0.05, delta);
        _time += dt;
        for (int i = 0; i < ParticleCount; i++)
        {
            ref var p = ref _particles[i];
            p.Pos += p.Vel * dt;
            p.Pos.X += MathF.Sin(_time * 1.1f + p.Phase) * 0.004f * dt;
            if (p.Pos.Y < -0.04f) { p.Pos.Y = 1.04f; p.Pos.X = (p.Pos.X + 0.37f) % 1f; }
            if (p.Pos.Y > 1.04f) { p.Pos.Y = -0.04f; p.Pos.X = (p.Pos.X + 0.29f) % 1f; }
            if (p.Pos.X < -0.04f) p.Pos.X = 1.04f;
            if (p.Pos.X > 1.04f) p.Pos.X = -0.04f;
        }
    }

    private sealed partial class ParticleLayer : Control
    {
        private readonly TitleBackdropView _owner;

        public ParticleLayer(TitleBackdropView owner)
        {
            _owner = owner;
            SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            MouseFilter = MouseFilterEnum.Ignore;
        }

        public override void _Process(double delta) => QueueRedraw();

        public override void _Draw()
        {
            Vector2 sz = Size;
            if (sz.X <= 1f || sz.Y <= 1f) return;
            float t = _owner._time;

            for (int i = 0; i < ParticleCount; i++)
            {
                ref readonly var p = ref _owner._particles[i];
                float flicker = 0.72f + 0.28f * MathF.Sin(t * 3.4f + p.Phase);
                float a = p.BaseAlpha * flicker;
                var pos = new Vector2(p.Pos.X * sz.X, p.Pos.Y * sz.Y);

                if (p.Kind == 0)
                {
                    DrawCircle(pos, p.Radius, new Color(0.68f, 0.67f, 0.65f, a));
                }
                else if (p.Kind == 1)
                {
                    DrawCircle(pos, p.Radius * 2.2f, new Color(1.0f, 0.42f, 0.14f, a * 0.22f));
                    DrawCircle(pos, p.Radius, new Color(1.0f, 0.74f, 0.34f, a));
                }
                else
                {
                    DrawCircle(pos, p.Radius * 2.5f, new Color(0.56f, 0.34f, 1.0f, a * 0.24f));
                    DrawCircle(pos, p.Radius * 0.88f, new Color(0.82f, 0.72f, 1.0f, a));
                }
            }
        }
    }
}
