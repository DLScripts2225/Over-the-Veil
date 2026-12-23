using Godot;
using OverTheVeil.Core;

namespace OverTheVeil.Battle;

/// <summary>Smoke grenades: the canister in its arc, and the plume where it lands. All plumes are made beforehand and share one look.</summary>
public partial class SquadSmokeVfx : Node3D
{
    private const int MaxCanisters = 16;

    private struct Canister { public Vector3 From, To; public float Age, Flight; }
    private struct Plume { public GpuParticles3D Smoke; public float Remaining; }

    private readonly List<Canister> _canisters = new();
    private readonly Plume[] _plumes = new Plume[SmokeVisualConfig.MaxGrenadePlumes];
    private MultiMesh _shells = null!;

    /// <summary>0 while the battle is paused.</summary>
    public float TimeScale { get; set; } = 1f;

    public void Attach(BattleSim sim)
    {
        _shells = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = new CylinderMesh { TopRadius = 0.13f, BottomRadius = 0.13f, Height = 0.48f, RadialSegments = 8, Rings = 0 },
            InstanceCount = MaxCanisters,
            VisibleInstanceCount = 0,
        };
        AddChild(new MultiMeshInstance3D
        {
            Multimesh = _shells,
            Layers = 2,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.62f, 0.61f, 0.54f), Roughness = 0.7f },
        });
        MakePlumes(sim.Rules.SquadSmokeRadius);
        sim.SquadSmokeThrown += (from, to, flight) =>
        {
            if (_canisters.Count < MaxCanisters)
                _canisters.Add(new Canister { From = Ground(from, 1.5f), To = Ground(to, 0.1f), Flight = MathF.Max(0.1f, flight) });
        };
        sim.SquadSmokeLanded += (at, _, seconds) => Bloom(at, seconds);
    }

    private static Vector3 Ground(Vec2 at, float lift) => new(at.X, TerrainTextures.SampleHeight(at.X, at.Z) + lift, at.Z);

    private void MakePlumes(float radius)
    {
        var process = new ParticleProcessMaterial
        {
            EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box,
            EmissionBoxExtents = new Vector3(radius * SmokeVisualConfig.GrenadeSpread, 0.5f, radius * SmokeVisualConfig.GrenadeSpread),
            Direction = new Vector3(0.18f, 0.85f, 0.08f),
            Spread = 40f,
            InitialVelocityMin = SmokeVisualConfig.BarrageVelocityMin,
            InitialVelocityMax = SmokeVisualConfig.BarrageVelocityMax,
            Gravity = new Vector3(0.18f, SmokeVisualConfig.BarrageUpwardGravity, 0f),
            ScaleMin = SmokeVisualConfig.BarrageScaleMin,
            ScaleMax = SmokeVisualConfig.BarrageScaleMax,
            AngleMin = -180f,
            AngleMax = 180f,
            ColorRamp = BattleParticles.FadeRamp(SmokeVisualConfig.GrenadePeakAlpha),
            TurbulenceEnabled = true,
            TurbulenceNoiseStrength = 0.4f,
        };
        var puff = new QuadMesh
        {
            Size = Vector2.One * radius * SmokeVisualConfig.GrenadeQuadRadiusScale,
            Material = new StandardMaterial3D
            {
                AlbedoTexture = DecalTextures.SmokePuff(),
                AlbedoColor = new Color(0.80f, 0.80f, 0.78f, SmokeVisualConfig.GrenadeAlbedoAlpha),
                BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles,
                BillboardKeepScale = true,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled,
                ProximityFadeEnabled = true,
                ProximityFadeDistance = SmokeVisualConfig.BarrageProximityFadeDistance,
                VertexColorUseAsAlbedo = true,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.PerVertex,
                Roughness = 1f,
            },
        };
        for (int i = 0; i < _plumes.Length; i++)
        {
            var smoke = new GpuParticles3D
            {
                Amount = SmokeVisualConfig.GrenadeParticleAmount,
                Lifetime = SmokeVisualConfig.GrenadePuffSeconds,
                Explosiveness = 0.3f,
                DrawOrder = GpuParticles3D.DrawOrderEnum.ViewDepth,
                Layers = 2,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                ProcessMaterial = process,
                DrawPass1 = puff,
                VisibilityAabb = new Aabb(new Vector3(-radius * 1.6f, -2f, -radius * 1.6f), new Vector3(radius * 3.2f, 12f, radius * 3.2f)),
                Emitting = false,
                Visible = false,
            };
            AddChild(smoke);
            _plumes[i].Smoke = smoke;
        }
    }

    /// <summary>Uses the plume with the least left to show.</summary>
    private void Bloom(Vec2 at, float seconds)
    {
        int next = 0;
        for (int i = 1; i < _plumes.Length; i++) if (_plumes[i].Remaining < _plumes[next].Remaining) next = i;
        ref var plume = ref _plumes[next];
        plume.Remaining = seconds;
        plume.Smoke.Position = Ground(at, 0.5f);
        plume.Smoke.Visible = true;
        plume.Smoke.Restart();
        plume.Smoke.Emitting = true;
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta * TimeScale;
        int shown = 0;
        for (int i = _canisters.Count - 1; i >= 0; i--)
        {
            var c = _canisters[i];
            c.Age += dt;
            if (c.Age >= c.Flight) { _canisters.RemoveAt(i); continue; }
            _canisters[i] = c;
            float t = c.Age / c.Flight;
            float arc = Math.Clamp(c.From.DistanceTo(c.To) * 0.22f, 1.5f, 5f) * 4f * t * (1f - t);
            var spin = new Basis(Vector3.Right, c.Age * 11f);
            _shells.SetInstanceTransform(shown++, new Transform3D(spin, c.From.Lerp(c.To, t) + new Vector3(0f, arc, 0f)));
        }
        _shells.VisibleInstanceCount = shown;

        for (int i = 0; i < _plumes.Length; i++)
        {
            ref var plume = ref _plumes[i];
            if (plume.Remaining <= 0f) continue;
            plume.Remaining -= dt;
            plume.Smoke.SpeedScale = TimeScale;
            if (plume.Remaining < SmokeVisualConfig.GrenadePuffSeconds * 0.6f) plume.Smoke.Emitting = false; // the last puffs thin out with the cloud
            if (plume.Remaining <= 0f) plume.Smoke.Visible = false;
        }
    }
}
