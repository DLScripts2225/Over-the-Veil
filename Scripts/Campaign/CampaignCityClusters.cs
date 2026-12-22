using Godot;
using OverTheVeil.App;
using OverTheVeil.Battle;
using OverTheVeil.Core;

namespace OverTheVeil.Campaign;

/// <summary>
/// Sets each city on the map: a brass-rimmed plinth in its owner's colour, its baked miniature (MapModels),
/// the national flag, and drifting chimney smoke.
/// </summary>
public static class CampaignCityClusters
{
    private const float Tallness = 1.3f; // seen from high above, buildings need the extra height
    private static ImageTexture? _smokeTex;

    private static readonly StandardMaterial3D GoldRimMat = new()
    {
        AlbedoColor = new Color(0.95f, 0.78f, 0.38f),
        Metallic = 0.88f,
        Roughness = 0.22f,
    };

    public static Node3D BuildCity(CityDef city, CampaignFaction faction, float skirtDepth = 0.14f, bool ruined = false)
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

        // Sits just proud of the enamel, which stays visible as a ring in the owner's colour.
        var clusterNode = new Node3D { Name = "Buildings", Position = new Vector3(0f, 0.070f, 0f), Scale = new Vector3(1.04f, Tallness, 1.04f) };
        clusterNode.AddChild(new MeshInstance3D { Mesh = MapModels.City(city.Id, ruined) });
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
                ? new Vector3(-0.12f, city.Tier == SettlementTier.Town ? 0.34f : 0.46f, city.Tier == SettlementTier.Town ? -0.29f : -0.38f)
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
}
