using Godot;
using OverTheVeil.Core;
using OverTheVeil.UI;

namespace OverTheVeil.Battle;

/// <summary>Generates the procedural WWI trench battlefield: mud terrain, trenches, wire, craters, objectives.</summary>
public partial class BattlefieldGenerator : Node3D
{
    private readonly List<(BattleObjective Obj, MeshInstance3D Ring, Label3D Label)> _objVisuals = new();

    public void Build(BattleSim sim)
    {
        BuildLighting();
        BuildMudTerrain();
        BuildTrenches(sim.Trenches);
        BuildBarbedWire();
        BuildCraters();
        BuildObjectives(sim.Objectives);
    }

    private void BuildLighting()
    {
        AddChild(new WorldEnvironment
        {
            Environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Color,
                BackgroundColor = new Color(0.16f, 0.15f, 0.14f),
                AmbientLightSource = Godot.Environment.AmbientSource.Color,
                AmbientLightColor = new Color(0.45f, 0.42f, 0.40f),
                AmbientLightEnergy = 0.95f,
                FogEnabled = true,
                FogLightColor = new Color(0.24f, 0.22f, 0.20f),
                FogDensity = 0.0055f,
            }
        });

        AddChild(new DirectionalLight3D
        {
            LightColor = new Color(1.0f, 0.90f, 0.76f),
            LightEnergy = 1.45f,
            ShadowEnabled = true,
            RotationDegrees = new Vector3(-48f, 35f, 0f),
        });
    }

    private void BuildMudTerrain()
    {
        var mud = new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(130f, 0.5f, 110f) },
            MaterialOverride = Mat(new Color(0.20f, 0.16f, 0.12f)),
            Position = new Vector3(0f, -0.26f, 0f),
        };
        AddChild(mud);

        // Muddy No Man's Land strip
        var nml = new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(115f, 0.06f, 22f) },
            MaterialOverride = Mat(new Color(0.15f, 0.12f, 0.09f)),
            Position = new Vector3(0f, 0.01f, 0f),
        };
        AddChild(nml);
    }

    private void BuildTrenches(IReadOnlyList<TrenchSegment> trenches)
    {
        var sandbagMat = Mat(new Color(0.38f, 0.33f, 0.24f));
        var duckboardMat = Mat(new Color(0.25f, 0.18f, 0.11f));

        foreach (var tr in trenches)
        {
            float w = tr.HalfWidth * 2f;
            float zDir = tr.Side == Alliance.Entente ? 1f : -1f;

            // Duckboard floor
            AddChild(new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(w, 0.06f, 2.4f) },
                MaterialOverride = duckboardMat,
                Position = new Vector3(tr.Center.X, 0.03f, tr.Center.Z),
            });

            // Front sandbag parapet
            AddChild(new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(w + 0.6f, 0.65f, 0.75f) },
                MaterialOverride = sandbagMat,
                Position = new Vector3(tr.Center.X, 0.32f, tr.Center.Z + zDir * 1.35f),
            });

            // Rear parapet
            AddChild(new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(w + 0.4f, 0.45f, 0.55f) },
                MaterialOverride = sandbagMat,
                Position = new Vector3(tr.Center.X, 0.22f, tr.Center.Z - zDir * 1.35f),
            });
        }
    }

    private void BuildBarbedWire()
    {
        var wireMat = Mat(new Color(0.28f, 0.28f, 0.30f), metallic: 0.6f);
        foreach (float z in new[] { -10f, 10f })
        {
            for (float x = -38f; x <= 38f; x += 6f)
            {
                AddChild(new MeshInstance3D
                {
                    Mesh = new CylinderMesh { TopRadius = 0.28f, BottomRadius = 0.28f, Height = 4.5f, RadialSegments = 6 },
                    MaterialOverride = wireMat,
                    Position = new Vector3(x, 0.28f, z),
                    RotationDegrees = new Vector3(0f, 0f, 90f),
                });
            }
        }
    }

    private void BuildCraters()
    {
        var rng = new Random(1917);
        var craterMat = Mat(new Color(0.11f, 0.09f, 0.07f));
        for (int i = 0; i < 24; i++)
        {
            float x = (float)(rng.NextDouble() * 90.0 - 45.0);
            float z = (float)(rng.NextDouble() * 34.0 - 17.0);
            float r = (float)(1.1 + rng.NextDouble() * 1.8);
            AddChild(new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = r, BottomRadius = r * 1.25f, Height = 0.14f, RadialSegments = 10 },
                MaterialOverride = craterMat,
                Position = new Vector3(x, 0.04f, z),
            });
        }
    }

    private void BuildObjectives(IReadOnlyList<BattleObjective> objectives)
    {
        foreach (var obj in objectives)
        {
            var ring = new MeshInstance3D
            {
                Mesh = new TorusMesh { InnerRadius = 3.2f, OuterRadius = 3.55f },
                MaterialOverride = Mat(UiKit.Parchment, emit: true),
                Position = new Vector3(obj.Position.X, 0.08f, obj.Position.Z),
            };
            AddChild(ring);

            var pole = new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = 0.08f, BottomRadius = 0.1f, Height = 4.2f },
                MaterialOverride = Mat(new Color(0.55f, 0.45f, 0.30f)),
                Position = new Vector3(obj.Position.X, 2.1f, obj.Position.Z),
            };
            AddChild(pole);

            var label = new Label3D
            {
                Text = obj.Name,
                Position = new Vector3(obj.Position.X, 4.6f, obj.Position.Z),
                Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
                FontSize = 36,
                PixelSize = 0.015f,
                Modulate = UiKit.Parchment,
                OutlineSize = 6,
            };
            AddChild(label);
            _objVisuals.Add((obj, ring, label));
        }
    }

    public void UpdateObjectiveVisuals()
    {
        foreach (var (obj, ring, label) in _objVisuals)
        {
            Color c = obj.Controller switch
            {
                Alliance.Entente => new Color(0.35f, 0.65f, 0.95f),
                Alliance.CentralPowers => new Color(0.90f, 0.32f, 0.28f),
                _ => UiKit.Parchment,
            };
            ((StandardMaterial3D)ring.MaterialOverride).AlbedoColor = c;
            ((StandardMaterial3D)ring.MaterialOverride).Emission = c;
            label.Modulate = c;
        }
    }

    private static StandardMaterial3D Mat(Color c, bool emit = false, float metallic = 0f) => new()
    {
        AlbedoColor = c,
        Roughness = 0.85f,
        Metallic = metallic,
        EmissionEnabled = emit,
        Emission = emit ? c : Colors.Black,
        EmissionEnergyMultiplier = emit ? 0.6f : 0f,
    };
}
