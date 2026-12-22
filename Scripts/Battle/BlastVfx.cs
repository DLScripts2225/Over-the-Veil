using Godot;

namespace OverTheVeil.Battle;

/// <summary>Shell bursts and falling masonry: a flash of fire, a column of thrown earth, then smoke and dust that drift off. One fixed pool.</summary>
public partial class BlastVfx : Node3D
{
    private const int PoolSize = 420;
    private static readonly Color Fire = new(1.0f, 0.42f, 0.10f, 0.95f), Earth = new(0.085f, 0.064f, 0.047f, 0.95f),
        Smoke = new(0.13f, 0.125f, 0.12f, 0.50f), Masonry = new(0.30f, 0.26f, 0.22f, 0.55f);

    private struct Puff
    {
        public Vector3 At, Speed;
        public float Age, Life, From, To, Fall, Drag, Glow, Seed, Spin;
        public Color Tint;
    }

    private readonly Puff[] _puffs = new Puff[PoolSize];
    private readonly Random _rng = new(1918);
    private MultiMesh _mesh = null!;
    private int _next;

    public override void _Ready()
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Assets/Shaders/blast_puff.gdshader") };
        material.SetShaderParameter("noise", new NoiseTexture2D
        {
            Width = 256, Height = 256, Seamless = true, GenerateMipmaps = true,
            Noise = new FastNoiseLite { Seed = 5, Frequency = 0.018f, FractalOctaves = 4 },
        });
        _mesh = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true,
            Mesh = new QuadMesh { Size = Vector2.One }, InstanceCount = PoolSize, VisibleInstanceCount = 0,
            CustomAabb = new Aabb(new Vector3(-90f, -10f, -90f), new Vector3(180f, 60f, 180f)),
        };
        AddChild(new MultiMeshInstance3D { Multimesh = _mesh, MaterialOverride = material, Layers = 2, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
    }

    /// <summary>A shell bursting in the ground; strength 1 is a field gun's.</summary>
    public void Burst(Vector3 at, float strength)
    {
        for (int i = 0; i < 5; i++)
            Add(at + Around(0.35f) * strength + Vector3.Up * Next(0.2f, 0.9f), Around(1.5f) + Vector3.Up * Next(1f, 4f), Next(0.12f, 0.24f), 0.7f * strength, 2.0f * strength, Fire, glow: 3f);
        for (int i = 0; i < 16; i++)
        {
            float rise = Next(0.35f, 1f);
            Add(at + Around(0.4f) + Vector3.Up * 0.2f, (Around(2.6f * (1.2f - rise * 0.6f)) + Vector3.Up * rise * 11.5f) * MathF.Sqrt(strength),
                Next(0.8f, 1.5f), 0.55f * strength, Next(1.6f, 2.8f) * strength, Earth, fall: 9.5f, drag: 0.7f);
        }
        for (int i = 0; i < 6; i++)
            Add(at + Around(0.9f) + Vector3.Up * Next(0.4f, 2.2f), Around(0.7f) + new Vector3(0.5f, Next(0.7f, 1.8f), 0f), Next(2.0f, 3.6f), 1.4f * strength, Next(3.2f, 4.6f) * strength, Smoke, drag: 0.7f);
    }

    /// <summary>Brick and mortar dust from something that has fallen.</summary>
    public void Dust(Vector3 at, float size)
    {
        for (int i = 0; i < 3; i++)
            Add(at + Around(0.5f), Around(1.4f) + new Vector3(0.4f, Next(0.3f, 1.3f), 0f), Next(1.6f, 3.4f), size * 0.55f, size * Next(1.1f, 1.6f), Masonry, drag: 0.9f);
    }

    public void Step(float dt)
    {
        int shown = 0;
        for (int i = 0; i < PoolSize; i++)
        {
            ref var p = ref _puffs[i];
            if (p.Life <= 0f) continue;
            p.Age += dt;
            if (p.Age >= p.Life) { p.Life = 0f; continue; }
            p.Speed = p.Speed * MathF.Max(0f, 1f - p.Drag * dt) + Vector3.Down * p.Fall * dt;
            p.At += p.Speed * dt;
            float t = p.Age / p.Life, size = Mathf.Lerp(p.From, p.To, 1f - (1f - t) * (1f - t));
            _mesh.SetInstanceTransform(shown, new Transform3D(Basis.FromScale(Vector3.One * size), p.At));
            _mesh.SetInstanceColor(shown, p.Tint with { A = p.Tint.A * MathF.Min(1f, p.Age / 0.06f) * (1f - t * t) });
            _mesh.SetInstanceCustomData(shown++, new Color(p.Seed, t, p.Glow * (1f - t), p.Spin));
        }
        _mesh.VisibleInstanceCount = shown;
    }

    private void Add(Vector3 at, Vector3 speed, float life, float from, float to, Color tint, float fall = 0f, float drag = 0.4f, float glow = 0f)
    {
        float shade = Next(0.8f, 1.2f);
        _puffs[_next++ % PoolSize] = new Puff
        {
            At = at, Speed = speed, Life = life, From = from, To = to, Fall = fall, Drag = drag, Glow = glow,
            Seed = (float)_rng.NextDouble(), Spin = Next(-0.8f, 0.8f), Tint = new Color(tint.R * shade, tint.G * shade, tint.B * shade, tint.A),
        };
    }

    private Vector3 Around(float reach)
    {
        float a = Next(0f, MathF.Tau), r = reach * MathF.Sqrt((float)_rng.NextDouble());
        return new Vector3(MathF.Cos(a) * r, 0f, MathF.Sin(a) * r);
    }

    private float Next(float a, float b) => a + (float)_rng.NextDouble() * (b - a);
}
