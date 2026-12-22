using Godot;
using OverTheVeil.App;
using OverTheVeil.Core;

namespace OverTheVeil.Campaign;

/// <summary>
/// Renders Europe's 1914 railroad network (batched dark-timber ties & parallel steel rails via MultiMeshInstance3D)
/// and pulsing electric-violet Aether mist ribbons + sparks along active opposing-alliance frontlines.
/// </summary>
public partial class CampaignRailAndFrontBuilder : Node3D
{
    private const string FrontMistShaderCode = """
        shader_type spatial;
        render_mode blend_add, depth_draw_never, cull_disabled, unshaded;

        uniform float phase = 0.0;
        uniform vec3 mist_color : source_color = vec3(0.56, 0.28, 1.0);

        float hash21(vec2 p) {
            p = fract(p * vec2(127.1, 311.7));
            p += dot(p, p + 34.5);
            return fract(p.x * p.y);
        }

        float vnoise(vec2 p) {
            vec2 i = floor(p);
            vec2 f = fract(p);
            f = f * f * (3.0 - 2.0 * f);
            return mix(
                mix(hash21(i), hash21(i + vec2(1.0, 0.0)), f.x),
                mix(hash21(i + vec2(0.0, 1.0)), hash21(i + vec2(1.0, 1.0)), f.x),
                f.y
            );
        }

        void fragment() {
            float edge_x = sin(UV.x * 3.14159);
            float edge_y = sin(UV.y * 3.14159);
            float envelope = pow(max(edge_x * edge_y, 0.0), 1.35);
            float n1 = vnoise(vec2(UV.x * 5.0 + TIME * 0.28 + phase, UV.y * 3.2 - TIME * 0.14));
            float n2 = vnoise(vec2(UV.x * 9.5 - TIME * 0.18, UV.y * 6.0 + TIME * 0.22 + phase));
            float wisp = smoothstep(0.28, 0.85, n1 * 0.65 + n2 * 0.35);
            float pulse = 0.68 + 0.32 * sin(TIME * 2.1 + phase * 3.0);
            float alpha = envelope * wisp * pulse * 0.72;
            ALBEDO = mist_color * (1.45 + 0.55 * pulse);
            ALPHA = alpha;
        }
        """;

    private readonly Node3D _railRoot = new() { Name = "Railroads" };
    private readonly Node3D _frontRoot = new() { Name = "ActiveFronts" };
    private Shader? _mistShader;
    private ImageTexture? _sparkTex;

    public override void _Ready()
    {
        AddChild(_railRoot);
        AddChild(_frontRoot);
    }

    public void BuildRailroads(Func<float, float, float> sampleSurfaceY)
    {
        foreach (Node c in _railRoot.GetChildren()) c.QueueFree();

        var ballastTransforms = new List<Transform3D>();
        var tieTransforms = new List<Transform3D>();
        var railTransforms = new List<Transform3D>();

        static float PlinthRadius(CityDef c) => c.Tier switch
        {
            SettlementTier.Capital => 0.72f,
            SettlementTier.MajorCity => 0.56f,
            _ => 0.42f,
        };

        foreach (var (aId, bId) in EuropeMapData.RoadLinks)
        {
            var a = EuropeMapData.GetCity(aId);
            var b = EuropeMapData.GetCity(bId);
            float mx = (a.X + b.X) * 0.5f;
            float mz = (a.Z + b.Z) * 0.5f;
            if (a.IsPort && b.IsPort && !EuropeMapData.IsLand(mx, mz)) continue;

            var startFull = new Vector2(a.X, a.Z);
            var endFull = new Vector2(b.X, b.Z);
            float fullDist = startFull.DistanceTo(endFull);
            if (fullDist < 0.5f) continue;

            var dir2 = (endFull - startFull) / fullDist;
            float trimA = PlinthRadius(a) * 0.90f;
            float trimB = PlinthRadius(b) * 0.90f;
            if (trimA + trimB >= fullDist - 0.15f) continue;

            var start = startFull + dir2 * trimA;
            var end = endFull - dir2 * trimB;
            float dist = start.DistanceTo(end);
            int steps = Math.Max(6, (int)MathF.Ceiling(dist / 0.24f));

            var perp = new Vector2(-dir2.Y, dir2.X);
            float curveAmp = MathF.Min(0.36f, dist * 0.045f) * (((aId.GetHashCode() ^ bId.GetHashCode()) & 1) == 0 ? 1f : -1f);

            Vector3 prev = SampleRailPoint(start, end, perp, curveAmp, 0f, sampleSurfaceY);
            for (int i = 1; i <= steps; i++)
            {
                float t = (float)i / steps;
                Vector3 cur = SampleRailPoint(start, end, perp, curveAmp, t, sampleSurfaceY);
                if (!EuropeMapData.IsLand(cur.X, cur.Z))
                {
                    prev = cur;
                    continue;
                }

                Vector3 seg = cur - prev;
                float segLen = seg.Length();
                if (segLen > 0.02f)
                {
                    Vector3 fwd = seg / segLen;
                    Vector3 mid = (prev + cur) * 0.5f;

                    // Orient track basis to local mesh normal via finite differences
                    const float nEps = 0.18f;
                    float hx = sampleSurfaceY(mid.X + nEps, mid.Z) - sampleSurfaceY(mid.X - nEps, mid.Z);
                    float hz = sampleSurfaceY(mid.X, mid.Z + nEps) - sampleSurfaceY(mid.X, mid.Z - nEps);
                    Vector3 surfN = new Vector3(-hx, 2f * nEps, -hz).Normalized();
                    Vector3 side = surfN.Cross(fwd);
                    if (side.LengthSquared() < 1e-4f) side = Vector3.Up.Cross(fwd);
                    side = side.Normalized();
                    Vector3 up = fwd.Cross(side).Normalized();
                    var basis = new Basis(side, up, fwd);

                    float surfaceY = MathF.Max(sampleSurfaceY(mid.X, mid.Z),
                        MathF.Max(sampleSurfaceY(mid.X + side.X * 0.11f, mid.Z + side.Z * 0.11f),
                                  sampleSurfaceY(mid.X - side.X * 0.11f, mid.Z - side.Z * 0.11f)));
                    var anchor = new Vector3(mid.X, surfaceY, mid.Z);

                    // Gravel ballast bed
                    var ballastBasis = basis.ScaledLocal(new Vector3(1f, 1f, segLen * 1.12f));
                    ballastTransforms.Add(new Transform3D(ballastBasis, anchor + up * 0.022f));

                    // Wooden railroad tie
                    tieTransforms.Add(new Transform3D(basis, anchor + up * 0.036f));

                    // Parallel steel rails (left + right)
                    var railBasis = basis.ScaledLocal(new Vector3(1f, 1f, segLen * 1.08f));
                    railTransforms.Add(new Transform3D(railBasis, anchor + side * 0.040f + up * 0.056f));
                    railTransforms.Add(new Transform3D(railBasis, anchor - side * 0.040f + up * 0.056f));
                }
                prev = cur;
            }
        }

        if (ballastTransforms.Count > 0)
        {
            var ballastMm = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                Mesh = new BoxMesh { Size = new Vector3(0.17f, 0.018f, 1.0f) },
                InstanceCount = ballastTransforms.Count,
            };
            for (int i = 0; i < ballastTransforms.Count; i++)
                ballastMm.SetInstanceTransform(i, ballastTransforms[i]);
            _railRoot.AddChild(new MultiMeshInstance3D
            {
                Name = "RailBallast",
                Multimesh = ballastMm,
                MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.38f, 0.34f, 0.27f), Roughness = 0.90f },
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });
        }

        if (tieTransforms.Count > 0)
        {
            var tieMm = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                Mesh = new BoxMesh { Size = new Vector3(0.14f, 0.018f, 0.052f) },
                InstanceCount = tieTransforms.Count,
            };
            for (int i = 0; i < tieTransforms.Count; i++)
                tieMm.SetInstanceTransform(i, tieTransforms[i]);
            _railRoot.AddChild(new MultiMeshInstance3D
            {
                Name = "RailTies",
                Multimesh = tieMm,
                MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.36f, 0.27f, 0.18f), Roughness = 0.86f },
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });
        }

        if (railTransforms.Count > 0)
        {
            var railMm = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                Mesh = new BoxMesh { Size = new Vector3(0.016f, 0.018f, 1.0f) },
                InstanceCount = railTransforms.Count,
            };
            for (int i = 0; i < railTransforms.Count; i++)
                railMm.SetInstanceTransform(i, railTransforms[i]);
            _railRoot.AddChild(new MultiMeshInstance3D
            {
                Name = "SteelRails",
                Multimesh = railMm,
                MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.56f, 0.59f, 0.64f), Metallic = 0.85f, Roughness = 0.34f },
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });
        }
    }

    public void RefreshFronts(CampaignSim sim, Func<float, float, float> sampleSurfaceY)
    {
        foreach (Node c in _frontRoot.GetChildren()) c.QueueFree();
        _mistShader ??= new Shader { Code = FrontMistShaderCode };

        var owners = sim.Provinces.Cities.ToDictionary(c => c.Def.Id, c => c.OwnerAlliance);
        float pScale = GraphicsSettings.CurrentConfig.ParticleBudgetScale;
        int idx = 0;

        foreach (var (aId, bId) in EuropeMapData.RoadLinks)
        {
            if (!owners.TryGetValue(aId, out var oa) || !owners.TryGetValue(bId, out var ob)) continue;
            if (oa == ob) continue;

            var a = EuropeMapData.GetCity(aId);
            var b = EuropeMapData.GetCity(bId);
            float mx = (a.X + b.X) * 0.5f;
            float mz = (a.Z + b.Z) * 0.5f;
            if (!EuropeMapData.IsLand(mx, mz)) continue;

            float my = sampleSurfaceY(mx, mz);
            float yaw = MathF.Atan2(b.X - a.X, b.Z - a.Z) + MathF.PI * 0.5f;

            var node = new Node3D
            {
                Name = $"Front_{aId}_{bId}",
                Position = new Vector3(mx, my + 0.18f, mz),
                Rotation = new Vector3(0f, yaw, 0f),
            };
            _frontRoot.AddChild(node);

            var mat = new ShaderMaterial { Shader = _mistShader };
            mat.SetShaderParameter("phase", idx * 1.37f);
            mat.SetShaderParameter("mist_color", new Color(0.56f, 0.28f, 1.0f));

            // Dual intersecting soft mist ribbons hovering along the frontier
            node.AddChild(new MeshInstance3D
            {
                Mesh = new PlaneMesh { Size = new Vector2(3.6f, 1.3f) },
                MaterialOverride = mat,
                Position = new Vector3(0f, 0.08f, 0f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });
            node.AddChild(new MeshInstance3D
            {
                Mesh = new PlaneMesh { Size = new Vector2(3.0f, 0.72f) },
                MaterialOverride = mat,
                Position = new Vector3(0f, 0.26f, 0f),
                RotationDegrees = new Vector3(55f, 0f, 0f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });

            // Subtle pulsing violet glow illuminating nearby terrain & brass rings
            node.AddChild(new OmniLight3D
            {
                LightColor = new Color(0.62f, 0.34f, 1.0f),
                LightEnergy = 1.0f,
                OmniRange = 6.0f,
                Position = new Vector3(0f, 0.78f, 0f),
                ShadowEnabled = false,
            });

            // Rising Aether spark particles
            int count = Math.Max(4, (int)MathF.Round(10 * pScale));
            node.AddChild(CreateAetherSparks(count));
            idx++;
        }
    }

    private GpuParticles3D CreateAetherSparks(int amount)
    {
        if (_sparkTex is null)
        {
            var img = Image.CreateEmpty(16, 16, false, Image.Format.Rgba8);
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                {
                    float dx = (x - 7.5f) / 7.5f;
                    float dy = (y - 7.5f) / 7.5f;
                    float a = Math.Clamp(1f - MathF.Sqrt(dx * dx + dy * dy), 0f, 1f);
                    img.SetPixel(x, y, new Color(0.84f, 0.66f, 1.0f, a * a));
                }
            _sparkTex = ImageTexture.CreateFromImage(img);
        }

        var mat = new ParticleProcessMaterial
        {
            EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box,
            EmissionBoxExtents = new Vector3(1.5f, 0.12f, 0.35f),
            Direction = Vector3.Up,
            Spread = 18f,
            InitialVelocityMin = 0.28f,
            InitialVelocityMax = 0.65f,
            Gravity = new Vector3(0f, 0.08f, 0f),
            ScaleMin = 0.08f,
            ScaleMax = 0.18f,
            Color = new Color(0.76f, 0.50f, 1.0f, 0.90f),
        };
        var quad = new QuadMesh
        {
            Size = new Vector2(0.28f, 0.28f),
            Material = new StandardMaterial3D
            {
                AlbedoTexture = _sparkTex,
                EmissionEnabled = true,
                Emission = new Color(0.66f, 0.36f, 1.0f),
                EmissionEnergyMultiplier = 1.9f,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                BlendMode = BaseMaterial3D.BlendModeEnum.Add,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled,
                DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled,
            },
        };
        return new GpuParticles3D
        {
            Amount = amount,
            Lifetime = 2.0,
            Preprocess = 1.2,
            ProcessMaterial = mat,
            DrawPass1 = quad,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
    }

    private static Vector3 SampleRailPoint(Vector2 start, Vector2 end, Vector2 perp, float curveAmp, float t, Func<float, float, float> sampleSurfaceY)
    {
        Vector2 p = start.Lerp(end, t) + perp * (MathF.Sin(t * MathF.PI) * curveAmp);
        float y = sampleSurfaceY(p.X, p.Y) + 0.036f;
        return new Vector3(p.X, y, p.Y);
    }
}
