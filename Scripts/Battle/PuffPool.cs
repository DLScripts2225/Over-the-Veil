using Godot;

namespace OverTheVeil.Battle;

/// <summary>A fixed pool of soft drifting puffs (fire, earth, smoke, mist), all drawn in one batch.</summary>
public partial class PuffPool(int size, int seed) : Node3D
{
    private static NoiseTexture2D? _noise;

    /// <summary>The cloudy noise shared by the puffs and the spells' marks on the ground.</summary>
    public static NoiseTexture2D Noise => _noise ??= new NoiseTexture2D
    {
        Width = 256, Height = 256, Seamless = true, GenerateMipmaps = true,
        Noise = new FastNoiseLite { Seed = 5, Frequency = 0.018f, FractalOctaves = 4 },
    };

    private struct Puff
    {
        public Vector3 At, Speed;
        public float Age, Life, From, To, Fall, Drag, Glow, FadeIn, Seed, Spin;
        public Color Tint;
    }

    private readonly Puff[] _puffs = new Puff[size];
    private readonly Random _rng = new(seed);
    private MultiMesh _mesh = null!;
    private int _next;

    public override void _Ready()
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Assets/Shaders/blast_puff.gdshader") };
        material.SetShaderParameter("noise", Noise);
        _mesh = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true,
            Mesh = new QuadMesh { Size = Vector2.One }, InstanceCount = size, VisibleInstanceCount = 0,
            CustomAabb = new Aabb(new Vector3(-90f, -10f, -90f), new Vector3(180f, 60f, 180f)),
        };
        AddChild(new MultiMeshInstance3D { Multimesh = _mesh, MaterialOverride = material, Layers = 2, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
    }

    public void Step(float dt)
    {
        int shown = 0;
        for (int i = 0; i < size; i++)
        {
            ref var p = ref _puffs[i];
            if (p.Life <= 0f) continue;
            p.Age += dt;
            if (p.Age >= p.Life) { p.Life = 0f; continue; }
            p.Speed = p.Speed * MathF.Max(0f, 1f - p.Drag * dt) + Vector3.Down * p.Fall * dt;
            p.At += p.Speed * dt;
            float t = p.Age / p.Life, across = Mathf.Lerp(p.From, p.To, 1f - (1f - t) * (1f - t));
            _mesh.SetInstanceTransform(shown, new Transform3D(Basis.FromScale(Vector3.One * across), p.At));
            _mesh.SetInstanceColor(shown, p.Tint with { A = p.Tint.A * MathF.Min(1f, p.Age / p.FadeIn) * (1f - t * t) });
            _mesh.SetInstanceCustomData(shown++, new Color(p.Seed, t, p.Glow * (1f - t), p.Spin));
        }
        _mesh.VisibleInstanceCount = shown;
    }

    /// <summary>One more puff; the oldest gives way when the pool is full.</summary>
    public void Add(Vector3 at, Vector3 speed, float life, float from, float to, Color tint, float fall = 0f, float drag = 0.4f, float glow = 0f, float fadeIn = 0.06f)
    {
        float shade = Next(0.8f, 1.2f);
        _puffs[_next++ % size] = new Puff
        {
            At = at, Speed = speed, Life = life, From = from, To = to, Fall = fall, Drag = drag, Glow = glow, FadeIn = fadeIn,
            Seed = (float)_rng.NextDouble(), Spin = Next(-0.8f, 0.8f), Tint = new Color(tint.R * shade, tint.G * shade, tint.B * shade, tint.A),
        };
    }

    /// <summary>A random step sideways, up to this far.</summary>
    public Vector3 Around(float reach)
    {
        float a = Next(0f, MathF.Tau), r = reach * MathF.Sqrt((float)_rng.NextDouble());
        return new Vector3(MathF.Cos(a) * r, 0f, MathF.Sin(a) * r);
    }

    public float Next(float a, float b) => a + (float)_rng.NextDouble() * (b - a);
}
