using Godot;
using OverTheVeil.Battle;
using OverTheVeil.Core;
using OverTheVeil.UI;

namespace OverTheVeil.Magic;

/// <summary>Procedural 3D spell VFX (emissive arcane rings + GPU particles) and targeting reticle.</summary>
public partial class SpellVfx : Node3D
{
    private readonly List<(Node3D Root, float Remaining)> _effects = new();
    private MeshInstance3D _reticle = null!;

    public override void _Ready()
    {
        _reticle = new MeshInstance3D
        {
            Mesh = new TorusMesh { InnerRadius = 0.92f, OuterRadius = 1.0f },
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = UiKit.Veil,
                EmissionEnabled = true,
                Emission = UiKit.Veil,
                EmissionEnergyMultiplier = 1.4f,
            },
            Visible = false,
        };
        AddChild(_reticle);
    }

    public void ShowReticle(bool visible, Vec2 pos, float radius)
    {
        _reticle.Visible = visible;
        if (!visible) return;
        float y = TerrainTextures.SampleHeight(pos.X, pos.Z);
        _reticle.Position = new Vector3(pos.X, y + 0.25f, pos.Z);
        _reticle.Scale = new Vector3(radius, 1f, radius);
    }

    public void SpawnEffect(ActiveSpellZone zone)
    {
        var def = SpellBook.Get(zone.SpellId);
        var color = UiKit.ToColor(NationInfo.AccentColor(def.Nation));
        float y = TerrainTextures.SampleHeight(zone.Center.X, zone.Center.Z);

        var root = new Node3D { Position = new Vector3(zone.Center.X, y + 0.2f, zone.Center.Z) };
        AddChild(root);

        // Glowing ground sigil ring
        root.AddChild(new MeshInstance3D
        {
            Mesh = new TorusMesh { InnerRadius = zone.Radius * 0.88f, OuterRadius = zone.Radius },
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = color,
                EmissionEnabled = true,
                Emission = color,
                EmissionEnergyMultiplier = 1.8f,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            },
        });

        // Translucent arcane dome / column
        root.AddChild(new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = zone.Radius * 0.75f, BottomRadius = zone.Radius * 0.9f, Height = 3.2f, RadialSegments = 18 },
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = new Color(color.R, color.G, color.B, 0.16f),
                EmissionEnabled = true,
                Emission = color,
                EmissionEnergyMultiplier = 0.9f,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            },
            Position = new Vector3(0f, 1.6f, 0f),
        });

        // Rising GPU particle burst
        var pMat = new ParticleProcessMaterial
        {
            EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Sphere,
            EmissionSphereRadius = zone.Radius * 0.65f,
            Direction = new Vector3(0f, 1f, 0f),
            InitialVelocityMin = 2.0f,
            InitialVelocityMax = 5.5f,
            Gravity = new Vector3(0f, 0.5f, 0f),
            Color = color,
        };
        var particles = new GpuParticles3D
        {
            Amount = 48,
            Lifetime = 1.4f,
            ProcessMaterial = pMat,
            DrawPass1 = new SphereMesh
            {
                Radius = 0.16f,
                Height = 0.32f,
                Material = new StandardMaterial3D { AlbedoColor = color, EmissionEnabled = true, Emission = color, EmissionEnergyMultiplier = 2.0f },
            },
        };
        root.AddChild(particles);

        _effects.Add((root, Math.Max(2.2f, zone.Remaining)));
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        for (int i = _effects.Count - 1; i >= 0; i--)
        {
            var (root, rem) = _effects[i];
            rem -= dt;
            if (rem <= 0f)
            {
                root.QueueFree();
                _effects.RemoveAt(i);
            }
            else
            {
                root.RotateY(dt * 0.7f);
                _effects[i] = (root, rem);
            }
        }
    }
}
