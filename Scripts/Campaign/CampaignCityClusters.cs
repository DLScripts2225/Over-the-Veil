using Godot;
using OverTheVeil.App;
using OverTheVeil.Battle;
using OverTheVeil.Core;

namespace OverTheVeil.Campaign;

/// <summary>
/// Builds living miniature 1914 European city clusters: brass-rimmed enamel plinths,
/// multi-building rooftops, cathedral/clocktower spires, industrial smokestacks, star bastions,
/// warm HDR emissive windows, and subtle drifting chimney smoke plumes.
/// </summary>
public static class CampaignCityClusters
{
    private static readonly Dictionary<string, Mesh> MeshCache = new();
    private static ImageTexture? _smokeTex;

    private static readonly StandardMaterial3D StoneMat = new() { AlbedoColor = new Color(0.64f, 0.60f, 0.52f), Roughness = 0.86f };
    private static readonly StandardMaterial3D BrickMat = new() { AlbedoColor = new Color(0.46f, 0.28f, 0.23f), Roughness = 0.88f };
    private static readonly StandardMaterial3D SlateRoofMat = new() { AlbedoColor = new Color(0.22f, 0.23f, 0.26f), Roughness = 0.72f };
    private static readonly StandardMaterial3D TerracottaMat = new() { AlbedoColor = new Color(0.56f, 0.31f, 0.22f), Roughness = 0.82f };
    private static readonly StandardMaterial3D IronMat = new() { AlbedoColor = new Color(0.24f, 0.26f, 0.29f), Metallic = 0.65f, Roughness = 0.50f };
    private static readonly StandardMaterial3D GoldRimMat = new()
    {
        AlbedoColor = new Color(0.95f, 0.78f, 0.38f),
        Metallic = 0.88f,
        Roughness = 0.22f,
    };
    private static readonly StandardMaterial3D WindowGlowMat = new()
    {
        AlbedoColor = new Color(1.0f, 0.82f, 0.44f),
        EmissionEnabled = true,
        Emission = new Color(1.0f, 0.74f, 0.30f),
        EmissionEnergyMultiplier = 1.65f,
        Roughness = 0.25f,
    };

    public static Node3D BuildCity(CityDef city, CampaignFaction faction, float skirtDepth = 0.14f)
    {
        var root = new Node3D { Name = $"Cluster_{city.Id}" };
        var fCol = FactionInfo.PoliticalColor(faction);

        // Grounded brass bezel + faction enamel plinth (scaled by SettlementTier)
        // Top sits cleanly at +0.06f above max terrain Y; brass skirt extends below min terrain Y.
        float plinthR = city.Tier switch
        {
            SettlementTier.Capital => 0.72f,
            SettlementTier.MajorCity => 0.56f,
            _ => 0.42f,
        };
        float skirt = MathF.Max(0.14f, skirtDepth);
        float brassH = skirt + 0.06f;
        float brassCenterY = 0.06f - brassH * 0.5f;
        root.AddChild(new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = plinthR, BottomRadius = plinthR + 0.08f, Height = brassH, RadialSegments = 24 },
            MaterialOverride = TabletopPieces.BrassMat,
            Position = new Vector3(0f, brassCenterY, 0f),
        });
        root.AddChild(new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = plinthR - 0.08f, BottomRadius = plinthR - 0.06f, Height = 0.065f, RadialSegments = 24 },
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = new Color(fCol.R, fCol.G, fCol.B),
                Roughness = 0.42f,
                Metallic = 0.22f,
            },
            Position = new Vector3(0f, 0.032f, 0f),
        });
        // Gleaming antique-gold outer strategic rim ring
        root.AddChild(new MeshInstance3D
        {
            Mesh = new TorusMesh { InnerRadius = plinthR - 0.065f, OuterRadius = plinthR + 0.055f, Rings = 28, RingSegments = 10 },
            MaterialOverride = GoldRimMat,
            Position = new Vector3(0f, 0.064f, 0f),
        });

        // Deterministic multi-building miniature cluster (compact towns scaled neatly)
        float tierScale = city.Tier switch
        {
            SettlementTier.Capital => 1.08f,
            SettlementTier.MajorCity => 0.98f,
            _ => 0.78f,
        };
        var clusterNode = new Node3D { Name = "Buildings", Position = new Vector3(0f, 0.062f, 0f), Scale = Vector3.One * tierScale };
        clusterNode.AddChild(new MeshInstance3D { Mesh = GetClusterMesh(city) });
        root.AddChild(clusterNode);

        // Miniature national tricolor/heraldic flag on a slender brass flagpole
        var flag = BuildCityFlag(faction, plinthR);
        root.AddChild(flag);

        // Subtle chimney / factory smoke for capitals and industrial hubs
        bool hasSmoke = city.IsCapital || city.Role == CityRole.Industrial;
        if (hasSmoke)
        {
            float pScale = GraphicsSettings.CurrentConfig.ParticleBudgetScale;
            int amt = Math.Max(4, (int)MathF.Round((city.Role == CityRole.Industrial ? 10 : 7) * pScale));
            var smoke = BuildChimneySmoke(amt, city.Role == CityRole.Industrial ? 0.48f : 0.42f);
            smoke.Position = city.Role == CityRole.Industrial
                ? new Vector3(0.24f, 0.56f, -0.14f)
                : new Vector3(-0.22f, 0.42f, -0.18f);
            clusterNode.AddChild(smoke);
        }

        return root;
    }

    private static Node3D BuildCityFlag(CampaignFaction faction, float plinthR)
    {
        var (c1, c2, c3) = faction switch
        {
            CampaignFaction.France => (new Color(0.12f, 0.28f, 0.68f), new Color(0.92f, 0.92f, 0.90f), new Color(0.78f, 0.18f, 0.20f)),
            CampaignFaction.UnitedKingdom => (new Color(0.72f, 0.14f, 0.18f), new Color(0.94f, 0.94f, 0.94f), new Color(0.14f, 0.24f, 0.56f)),
            CampaignFaction.Belgium => (new Color(0.12f, 0.12f, 0.12f), new Color(0.92f, 0.74f, 0.18f), new Color(0.76f, 0.16f, 0.18f)),
            CampaignFaction.Germany => (new Color(0.12f, 0.12f, 0.14f), new Color(0.90f, 0.90f, 0.88f), new Color(0.74f, 0.16f, 0.16f)),
            CampaignFaction.AustriaHungary => (new Color(0.86f, 0.66f, 0.18f), new Color(0.16f, 0.14f, 0.12f), new Color(0.86f, 0.66f, 0.18f)),
            _ => (new Color(0.55f, 0.55f, 0.52f), new Color(0.72f, 0.72f, 0.68f), new Color(0.55f, 0.55f, 0.52f)),
        };

        var node = new Node3D
        {
            Name = "NationalFlag",
            Position = new Vector3(plinthR * 0.68f, 0.06f, -plinthR * 0.55f),
            RotationDegrees = new Vector3(0f, -18f, 0f),
        };
        node.AddChild(new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = 0.018f, BottomRadius = 0.022f, Height = 0.84f, RadialSegments = 6 },
            MaterialOverride = GoldRimMat,
            Position = new Vector3(0f, 0.42f, 0f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
        // Three crisp vertical stripes forming miniature pennant/tricolor
        var stripeMesh = new BoxMesh { Size = new Vector3(0.135f, 0.26f, 0.022f) };
        node.AddChild(new MeshInstance3D
        {
            Mesh = stripeMesh,
            MaterialOverride = new StandardMaterial3D { AlbedoColor = c1, Roughness = 0.58f },
            Position = new Vector3(0.075f, 0.70f, 0f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
        node.AddChild(new MeshInstance3D
        {
            Mesh = stripeMesh,
            MaterialOverride = new StandardMaterial3D { AlbedoColor = c2, Roughness = 0.58f },
            Position = new Vector3(0.210f, 0.70f, 0f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
        node.AddChild(new MeshInstance3D
        {
            Mesh = stripeMesh,
            MaterialOverride = new StandardMaterial3D { AlbedoColor = c3, Roughness = 0.58f },
            Position = new Vector3(0.345f, 0.70f, 0f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
        return node;
    }

    private static Mesh GetClusterMesh(CityDef city)
    {
        if (MeshCache.TryGetValue(city.Id, out var cached)) return cached;

        uint seed = FnvHash(city.Id);
        var b = new MeshPartBuilder();
        var roofPrimary = (city.Z > 10f) ? TerracottaMat : SlateRoofMat;

        if (city.IsCapital)
        {
            // Civic hall & central cathedral/clocktower spire
            AddHouse(b, StoneMat, roofPrimary, Vector3.Zero, new Vector3(0.32f, 0.24f, 0.28f), 0.1f, true);
            b.AddBox(StoneMat, new Vector3(0.14f, 0.54f, 0.14f), new Vector3(-0.08f, 0.27f, -0.05f));
            b.AddCylinder(TabletopPieces.BrassMat, 0.01f, 0.08f, 0.24f, new Vector3(-0.08f, 0.65f, -0.05f), segs: 6);
            b.AddBox(WindowGlowMat, new Vector3(0.06f, 0.06f, 0.15f), new Vector3(-0.08f, 0.45f, -0.05f));

            // Surrounding dense capital blocks (6-7 townhouses)
            for (int i = 0; i < 7; i++)
            {
                float ang = i * (MathF.Tau / 7f) + Rand01(ref seed) * 0.3f;
                float rad = 0.28f + Rand01(ref seed) * 0.22f;
                var pos = new Vector3(MathF.Cos(ang) * rad, 0f, MathF.Sin(ang) * rad);
                var sz = new Vector3(0.16f + Rand01(ref seed) * 0.09f, 0.13f + Rand01(ref seed) * 0.12f, 0.14f + Rand01(ref seed) * 0.08f);
                var wall = (i % 3 == 0) ? BrickMat : StoneMat;
                var roof = (i % 2 == 0) ? roofPrimary : SlateRoofMat;
                AddHouse(b, wall, roof, pos, sz, ang + Rand01(ref seed) * 0.6f, i % 2 == 0);
            }
            // One small smokestack on outskirts
            b.AddCylinder(BrickMat, 0.025f, 0.036f, 0.38f, new Vector3(-0.22f, 0.19f, -0.18f), segs: 8);
        }
        else if (city.Role == CityRole.Industrial)
        {
            // Main brick factory hall + sawtooth roof + furnace glow
            AddHouse(b, BrickMat, SlateRoofMat, new Vector3(-0.06f, 0f, 0.06f), new Vector3(0.36f, 0.18f, 0.22f), 0.18f, true);
            b.AddBox(WindowGlowMat, new Vector3(0.28f, 0.045f, 0.23f), new Vector3(-0.06f, 0.085f, 0.06f), new Vector3(0f, 0.18f, 0f));

            // Twin/triple tall tapered smokestacks
            b.AddCylinder(BrickMat, 0.026f, 0.042f, 0.50f, new Vector3(0.24f, 0.25f, -0.14f), segs: 8);
            b.AddCylinder(IronMat, 0.030f, 0.030f, 0.04f, new Vector3(0.24f, 0.50f, -0.14f), segs: 8);
            b.AddCylinder(BrickMat, 0.022f, 0.036f, 0.40f, new Vector3(0.11f, 0.20f, -0.20f), segs: 8);

            // Worker tenements & warehouses
            for (int i = 0; i < 4; i++)
            {
                float ang = i * 1.55f + 0.4f;
                var pos = new Vector3(MathF.Cos(ang) * 0.27f, 0f, MathF.Sin(ang) * 0.26f);
                var sz = new Vector3(0.15f + Rand01(ref seed) * 0.07f, 0.11f + Rand01(ref seed) * 0.08f, 0.13f + Rand01(ref seed) * 0.06f);
                AddHouse(b, BrickMat, SlateRoofMat, pos, sz, ang, i % 2 == 0);
            }
        }
        else if (city.IsFortified || city.Role == CityRole.Fortress)
        {
            // Vauban star bastion walls + stone keep + corner watchtowers
            b.AddCylinder(StoneMat, 0.36f, 0.32f, 0.12f, new Vector3(0f, 0.06f, 0f), segs: 5);
            for (int i = 0; i < 5; i++)
            {
                float a = i * MathF.Tau / 5f;
                var dir = new Vector3(MathF.Cos(a), 0f, MathF.Sin(a));
                b.AddBox(StoneMat, new Vector3(0.17f, 0.12f, 0.17f), dir * 0.33f + new Vector3(0f, 0.06f, 0f), new Vector3(0f, -a + MathF.PI * 0.25f, 0f));
                if (i % 2 == 0)
                    b.AddCylinder(StoneMat, 0.045f, 0.05f, 0.24f, dir * 0.28f + new Vector3(0f, 0.12f, 0f), segs: 6);
            }
            AddHouse(b, StoneMat, SlateRoofMat, Vector3.Zero, new Vector3(0.20f, 0.22f, 0.20f), 0.25f, true);
            b.AddCylinder(IronMat, 0.01f, 0.065f, 0.18f, new Vector3(0f, 0.36f, 0f), segs: 6);
        }
        else if (city.Role == CityRole.Port)
        {
            // Stone quay, warehouses, and harbor lighthouse with warm beacon
            b.AddBox(StoneMat, new Vector3(0.56f, 0.06f, 0.18f), new Vector3(0f, 0.03f, 0.22f));
            AddHouse(b, StoneMat, roofPrimary, new Vector3(-0.14f, 0f, -0.06f), new Vector3(0.22f, 0.16f, 0.18f), 0.1f, true);
            AddHouse(b, BrickMat, SlateRoofMat, new Vector3(0.16f, 0f, -0.04f), new Vector3(0.18f, 0.13f, 0.16f), -0.3f, true);
            b.AddCylinder(StoneMat, 0.045f, 0.065f, 0.38f, new Vector3(0.24f, 0.19f, 0.18f), segs: 8);
            b.AddCylinder(WindowGlowMat, 0.04f, 0.04f, 0.06f, new Vector3(0.24f, 0.40f, 0.18f), segs: 8);
            b.AddCylinder(IronMat, 0.01f, 0.055f, 0.09f, new Vector3(0.24f, 0.47f, 0.18f), segs: 8);
        }
        else
        {
            // Farm / minor town: church spire + 4 pitched-roof townhouses
            b.AddBox(StoneMat, new Vector3(0.10f, 0.26f, 0.10f), new Vector3(0f, 0.13f, 0f));
            b.AddCylinder(roofPrimary, 0.01f, 0.065f, 0.18f, new Vector3(0f, 0.34f, 0f), segs: 6);
            for (int i = 0; i < 4; i++)
            {
                float ang = i * MathF.PI * 0.5f + Rand01(ref seed) * 0.4f;
                var pos = new Vector3(MathF.Cos(ang) * 0.24f, 0f, MathF.Sin(ang) * 0.22f);
                var sz = new Vector3(0.14f + Rand01(ref seed) * 0.06f, 0.10f + Rand01(ref seed) * 0.06f, 0.12f + Rand01(ref seed) * 0.05f);
                AddHouse(b, StoneMat, roofPrimary, pos, sz, ang, i % 2 == 0);
            }
        }

        var mesh = b.Commit();
        MeshCache[city.Id] = mesh;
        return mesh;
    }

    private static void AddHouse(MeshPartBuilder b, Material wall, Material roof, Vector3 pos, Vector3 size, float yaw, bool lit)
    {
        var rot = new Vector3(0f, yaw, 0f);
        b.AddBox(wall, size, pos + new Vector3(0f, size.Y * 0.5f, 0f), rot);
        float roofH = size.Y * 0.42f;
        var roofPos = pos + new Vector3(0f, size.Y + roofH * 0.32f, 0f);
        b.AddCylinder(roof, MathF.Max(size.X, size.Z) * 0.58f, MathF.Max(size.X, size.Z) * 0.58f, size.X * 1.02f, roofPos,
            new Vector3(MathF.PI * 0.5f, yaw, MathF.PI * 0.5f), segs: 3);
        if (lit)
        {
            b.AddBox(WindowGlowMat, new Vector3(size.X * 0.55f, size.Y * 0.18f, size.Z + 0.015f),
                pos + new Vector3(0f, size.Y * 0.52f, 0f), rot);
        }
    }

    private static GpuParticles3D BuildChimneySmoke(int amount, float heightScale)
    {
        if (_smokeTex is null)
        {
            var img = Image.CreateEmpty(32, 32, false, Image.Format.Rgba8);
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                {
                    float dx = (x - 15.5f) / 15.5f;
                    float dy = (y - 15.5f) / 15.5f;
                    float a = Math.Clamp(1f - MathF.Sqrt(dx * dx + dy * dy), 0f, 1f);
                    img.SetPixel(x, y, new Color(0.55f, 0.55f, 0.57f, a * a * 0.55f));
                }
            _smokeTex = ImageTexture.CreateFromImage(img);
        }

        var mat = new ParticleProcessMaterial
        {
            Direction = new Vector3(0.45f, 1f, 0.15f).Normalized(),
            Spread = 16f,
            InitialVelocityMin = 0.25f * heightScale,
            InitialVelocityMax = 0.55f * heightScale,
            Gravity = new Vector3(0.08f, 0.06f, 0f),
            ScaleMin = 0.14f,
            ScaleMax = 0.34f,
            Color = new Color(0.38f, 0.38f, 0.40f, 0.48f),
        };
        var quad = new QuadMesh
        {
            Size = new Vector2(0.45f, 0.45f),
            Material = new StandardMaterial3D
            {
                AlbedoTexture = _smokeTex,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled,
                DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled,
            },
        };
        return new GpuParticles3D
        {
            Amount = amount,
            Lifetime = 2.6,
            Preprocess = 1.6,
            ProcessMaterial = mat,
            DrawPass1 = quad,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
    }

    private static uint FnvHash(string s)
    {
        uint h = 2166136261u;
        foreach (char c in s)
        {
            h ^= c;
            h *= 16777619u;
        }
        return h;
    }

    private static float Rand01(ref uint s)
    {
        s = s * 1664525u + 1013904223u;
        return (s >> 8) / (float)(1u << 24);
    }
}
