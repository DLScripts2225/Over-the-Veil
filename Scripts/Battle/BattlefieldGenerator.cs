using Godot;
using OverTheVeil.Core;
using OverTheVeil.UI;

namespace OverTheVeil.Battle;

/// <summary>Total War-style procedural WWI battlefield: displaced mud/grass terrain, sandbag trenches, wire, ruins, dead trees, stormy sky.</summary>
public partial class BattlefieldGenerator : Node3D
{
    private readonly List<(BattleObjective Obj, MeshInstance3D Ring, MeshInstance3D Flag, Label3D Label)> _objVisuals = new();

    public void Build(BattleSim sim)
    {
        BuildAtmosphere();
        BuildDisplacedTerrain();
        BuildTrenchesWithSandbags(sim.Trenches);
        BuildBarbedWireFrames();
        BuildShatteredTreesAndRuins(sim.Objectives);
        BuildBattlefieldSmoke();
        BuildObjectives(sim.Objectives);
    }

    private void BuildAtmosphere()
    {
        var skyMat = new ProceduralSkyMaterial
        {
            SkyTopColor = new Color(0.16f, 0.19f, 0.24f),
            SkyHorizonColor = new Color(0.58f, 0.45f, 0.34f),
            GroundBottomColor = new Color(0.10f, 0.08f, 0.07f),
            GroundHorizonColor = new Color(0.30f, 0.25f, 0.20f),
            SunAngleMax = 18f,
        };
        AddChild(new WorldEnvironment
        {
            Environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Sky,
                Sky = new Sky { SkyMaterial = skyMat },
                AmbientLightSource = Godot.Environment.AmbientSource.Sky,
                AmbientLightEnergy = 0.72f,
                TonemapMode = Godot.Environment.ToneMapper.Aces,
                SsaoEnabled = true,
                SsaoRadius = 1.4f,
                SsaoIntensity = 1.8f,
                GlowEnabled = true,
                GlowIntensity = 0.45f,
                GlowBloom = 0.25f,
                VolumetricFogEnabled = true,
                VolumetricFogDensity = 0.012f,
                VolumetricFogAlbedo = new Color(0.45f, 0.40f, 0.35f),
                FogEnabled = true,
                FogLightColor = new Color(0.42f, 0.37f, 0.32f),
                FogDensity = 0.0038f,
            }
        });

        AddChild(new DirectionalLight3D
        {
            LightColor = new Color(1.0f, 0.87f, 0.68f),
            LightEnergy = 1.65f,
            ShadowEnabled = true,
            RotationDegrees = new Vector3(-34f, 42f, 0f),
        });
    }

    private void BuildDisplacedTerrain()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        const int nx = 110, nz = 96;
        const float w = 136f, d = 116f;

        Vector3 Pos(int ix, int iz)
        {
            float x = ((float)ix / nx - 0.5f) * w;
            float z = ((float)iz / nz - 0.5f) * d;
            return new Vector3(x, TerrainTextures.SampleHeight(x, z), z);
        }

        void Emit(int ix, int iz)
        {
            var p = Pos(ix, iz);
            st.SetColor(TerrainTextures.SampleVertexColor(p.X, p.Z, p.Y));
            st.SetUV(new Vector2(p.X * 0.18f, p.Z * 0.18f));
            st.AddVertex(p);
        }

        for (int iz = 0; iz < nz; iz++)
            for (int ix = 0; ix < nx; ix++)
            {
                Emit(ix, iz); Emit(ix + 1, iz); Emit(ix + 1, iz + 1);
                Emit(ix, iz); Emit(ix + 1, iz + 1); Emit(ix, iz + 1);
            }

        st.GenerateNormals();
        st.GenerateTangents();

        var shader = GD.Load<Shader>("res://Assets/Shaders/battlefield_terrain.gdshader");
        var mat = new ShaderMaterial { Shader = shader };
        var pbrMudA = TryLoadPng("Assets/Textures/Terrain/mud_albedo.png");
        var pbrMudN = TryLoadPng("Assets/Textures/Terrain/mud_normal.png");
        var pbrGrassA = TryLoadPng("Assets/Textures/Terrain/grass_albedo.png");
        var pbrGrassN = TryLoadPng("Assets/Textures/Terrain/grass_normal.png");

        if (pbrMudA is not null && pbrMudN is not null && pbrGrassA is not null && pbrGrassN is not null)
        {
            mat.SetShaderParameter("use_pbr_textures", true);
            mat.SetShaderParameter("mud_albedo", pbrMudA);
            mat.SetShaderParameter("mud_normal", pbrMudN);
            mat.SetShaderParameter("grass_albedo", pbrGrassA);
            mat.SetShaderParameter("grass_normal", pbrGrassN);
        }
        else
        {
            var (albedo, normal) = TerrainTextures.BuildMudDetailTextures(256);
            mat.SetShaderParameter("use_pbr_textures", false);
            mat.SetShaderParameter("mud_albedo", albedo);
            mat.SetShaderParameter("mud_normal", normal);
        }
        AddChild(new MeshInstance3D { Mesh = st.Commit(), MaterialOverride = mat });
    }

    private void BuildBattlefieldSmoke()
    {
        var pMat = new ParticleProcessMaterial
        {
            EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box,
            EmissionBoxExtents = new Vector3(44f, 0.5f, 14f),
            Direction = new Vector3(0.35f, 1f, 0.1f),
            Spread = 25f,
            InitialVelocityMin = 0.8f,
            InitialVelocityMax = 1.8f,
            Gravity = new Vector3(0.15f, 0.1f, 0f),
            ScaleMin = 1.8f,
            ScaleMax = 4.2f,
            Color = new Color(0.34f, 0.31f, 0.28f, 0.22f),
        };
        var smokeMesh = new SphereMesh
        {
            Radius = 0.85f,
            Height = 1.7f,
            RadialSegments = 8,
            Rings = 4,
            Material = new StandardMaterial3D
            {
                AlbedoColor = new Color(0.32f, 0.30f, 0.27f, 0.20f),
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                Roughness = 1.0f,
            },
        };
        AddChild(new GpuParticles3D
        {
            Amount = 42,
            Lifetime = 6.5f,
            Preprocess = 4.0f,
            ProcessMaterial = pMat,
            DrawPass1 = smokeMesh,
            Position = new Vector3(0f, 0.5f, 0f),
        });
    }

    private static ImageTexture? TryLoadPng(string relPath)
    {
        string abs = ProjectSettings.GlobalizePath("res://" + relPath);
        if (!System.IO.File.Exists(abs)) return null;
        var img = new Image();
        if (img.Load(abs) != Error.Ok) return null;
        img.GenerateMipmaps();
        return ImageTexture.CreateFromImage(img);
    }

    private void BuildTrenchesWithSandbags(IReadOnlyList<TrenchSegment> trenches)
    {
        var woodMat = Mat(new Color(0.24f, 0.17f, 0.11f), 0.90f);
        var bagMat = Mat(new Color(0.46f, 0.40f, 0.30f), 0.94f);
        var bagTransforms = new List<Transform3D>();

        foreach (var tr in trenches)
        {
            float w = tr.HalfWidth * 2f;
            float zDir = tr.Side == Alliance.Entente ? 1f : -1f;
            float y = TerrainTextures.SampleHeight(tr.Center.X, tr.Center.Z);

            // Duckboard floor + revetment timber walls
            AddChild(new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(w, 0.08f, 2.3f) },
                MaterialOverride = woodMat,
                Position = new Vector3(tr.Center.X, y + 0.04f, tr.Center.Z),
            });
            AddChild(new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(w + 0.2f, 0.42f, 0.14f) },
                MaterialOverride = woodMat,
                Position = new Vector3(tr.Center.X, y + 0.22f, tr.Center.Z + zDir * 1.12f),
            });

            // Stacked sandbags along front parapet (2 staggered rows)
            for (int row = 0; row < 2; row++)
            {
                for (float x = -tr.HalfWidth; x <= tr.HalfWidth; x += 0.72f)
                {
                    float wx = tr.Center.X + x + row * 0.34f;
                    float wz = tr.Center.Z + zDir * (1.36f + row * 0.06f);
                    float wy = TerrainTextures.SampleHeight(wx, wz) + 0.16f + row * 0.24f;
                    bagTransforms.Add(new Transform3D(Basis.Identity, new Vector3(wx, wy, wz)));
                }
            }
        }

        // Render all sandbags in one MultiMeshInstance3D
        var mm = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = new BoxMesh { Size = new Vector3(0.68f, 0.24f, 0.42f) },
            InstanceCount = bagTransforms.Count,
        };
        for (int i = 0; i < bagTransforms.Count; i++) mm.SetInstanceTransform(i, bagTransforms[i]);
        AddChild(new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = bagMat });
    }

    private void BuildBarbedWireFrames()
    {
        var postMat = Mat(new Color(0.22f, 0.16f, 0.11f), 0.9f);
        var wireMat = Mat(new Color(0.30f, 0.29f, 0.28f), 0.55f, 0.65f);
        var posts = new List<Transform3D>();

        foreach (float z in new[] { -9.5f, 9.5f })
        {
            for (float x = -42f; x <= 42f; x += 5.5f)
            {
                float y = TerrainTextures.SampleHeight(x, z);
                // Crossed X-posts (cheval-de-frise)
                posts.Add(new Transform3D(Basis.FromEuler(new Vector3(0.55f, 0f, 0f)), new Vector3(x - 1.6f, y + 0.42f, z)));
                posts.Add(new Transform3D(Basis.FromEuler(new Vector3(-0.55f, 0f, 0f)), new Vector3(x - 1.6f, y + 0.42f, z)));
                posts.Add(new Transform3D(Basis.FromEuler(new Vector3(0.55f, 0f, 0f)), new Vector3(x + 1.6f, y + 0.42f, z)));
                posts.Add(new Transform3D(Basis.FromEuler(new Vector3(-0.55f, 0f, 0f)), new Vector3(x + 1.6f, y + 0.42f, z)));

                AddChild(new MeshInstance3D
                {
                    Mesh = new CylinderMesh { TopRadius = 0.08f, BottomRadius = 0.08f, Height = 3.8f, RadialSegments = 6 },
                    MaterialOverride = wireMat,
                    Position = new Vector3(x, y + 0.45f, z),
                    RotationDegrees = new Vector3(0f, 0f, 90f),
                });
            }
        }

        var mm = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = new BoxMesh { Size = new Vector3(0.10f, 1.15f, 0.10f) },
            InstanceCount = posts.Count,
        };
        for (int i = 0; i < posts.Count; i++) mm.SetInstanceTransform(i, posts[i]);
        AddChild(new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = postMat });
    }

    private void BuildShatteredTreesAndRuins(IReadOnlyList<BattleObjective> objectives)
    {
        var barkMat = Mat(new Color(0.20f, 0.16f, 0.13f), 0.95f);
        var stoneMat = Mat(new Color(0.42f, 0.39f, 0.35f), 0.92f);
        var rng = new Random(1916);

        // Shattered dead trees along flanks and ridges
        var trunks = new List<Transform3D>();
        for (int i = 0; i < 42; i++)
        {
            float side = i % 2 == 0 ? -1f : 1f;
            float x = side * (32f + (float)rng.NextDouble() * 24f);
            float z = (float)(rng.NextDouble() * 80.0 - 40.0);
            float h = 2.0f + (float)rng.NextDouble() * 3.8f;
            float y = TerrainTextures.SampleHeight(x, z);
            var basis = Basis.FromEuler(new Vector3((float)(rng.NextDouble() - 0.5) * 0.25f, (float)rng.NextDouble() * 6.28f, (float)(rng.NextDouble() - 0.5) * 0.25f))
                .Scaled(new Vector3(0.8f + (float)rng.NextDouble() * 0.5f, h / 3.0f, 0.8f + (float)rng.NextDouble() * 0.5f));
            trunks.Add(new Transform3D(basis, new Vector3(x, y + h * 0.45f, z)));
        }

        var mm = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = new CylinderMesh { TopRadius = 0.08f, BottomRadius = 0.28f, Height = 3.0f, RadialSegments = 7 },
            InstanceCount = trunks.Count,
        };
        for (int i = 0; i < trunks.Count; i++) mm.SetInstanceTransform(i, trunks[i]);
        AddChild(new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = barkMat });

        // Ruined stone walls / pillbox remnants near objectives
        foreach (var obj in objectives)
        {
            float y = TerrainTextures.SampleHeight(obj.Position.X, obj.Position.Z);
            AddChild(new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(3.6f, 1.45f, 0.45f) },
                MaterialOverride = stoneMat,
                Position = new Vector3(obj.Position.X - 4.2f, y + 0.65f, obj.Position.Z - 2.2f),
                RotationDegrees = new Vector3(0f, 14f, 0f),
            });
            AddChild(new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(0.45f, 1.15f, 2.8f) },
                MaterialOverride = stoneMat,
                Position = new Vector3(obj.Position.X - 5.6f, y + 0.50f, obj.Position.Z - 0.8f),
                RotationDegrees = new Vector3(0f, 14f, 0f),
            });
        }
    }

    private void BuildObjectives(IReadOnlyList<BattleObjective> objectives)
    {
        foreach (var obj in objectives)
        {
            float y = TerrainTextures.SampleHeight(obj.Position.X, obj.Position.Z);
            var ring = new MeshInstance3D
            {
                Mesh = new TorusMesh { InnerRadius = 3.2f, OuterRadius = 3.45f },
                MaterialOverride = Mat(UiKit.Parchment, 0.5f, 0f, emit: true),
                Position = new Vector3(obj.Position.X, y + 0.12f, obj.Position.Z),
            };
            AddChild(ring);

            AddChild(new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = 0.07f, BottomRadius = 0.09f, Height = 5.2f },
                MaterialOverride = Mat(new Color(0.45f, 0.36f, 0.24f), 0.7f),
                Position = new Vector3(obj.Position.X, y + 2.6f, obj.Position.Z),
            });

            var flag = new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(1.85f, 1.05f, 0.05f) },
                MaterialOverride = Mat(UiKit.Parchment, 0.7f),
                Position = new Vector3(obj.Position.X + 0.95f, y + 4.55f, obj.Position.Z),
            };
            AddChild(flag);

            var label = new Label3D
            {
                Text = obj.Name,
                Position = new Vector3(obj.Position.X, y + 5.75f, obj.Position.Z),
                Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
                FontSize = 30,
                PixelSize = 0.014f,
                Modulate = UiKit.Parchment,
                OutlineSize = 8,
            };
            AddChild(label);
            _objVisuals.Add((obj, ring, flag, label));
        }
    }

    public void UpdateObjectiveVisuals()
    {
        foreach (var (obj, ring, flag, label) in _objVisuals)
        {
            Color c = obj.Controller switch
            {
                Alliance.Entente => new Color(0.32f, 0.62f, 0.92f),
                Alliance.CentralPowers => new Color(0.86f, 0.30f, 0.26f),
                _ => UiKit.Parchment,
            };
            ((StandardMaterial3D)ring.MaterialOverride).AlbedoColor = c;
            ((StandardMaterial3D)ring.MaterialOverride).Emission = c;
            ((StandardMaterial3D)flag.MaterialOverride).AlbedoColor = c;
            label.Modulate = c;
        }
    }

    private static StandardMaterial3D Mat(Color c, float roughness = 0.85f, float metallic = 0f, bool emit = false) => new()
    {
        AlbedoColor = c,
        Roughness = roughness,
        Metallic = metallic,
        EmissionEnabled = emit,
        Emission = emit ? c : Colors.Black,
        EmissionEnergyMultiplier = emit ? 0.55f : 0f,
    };
}
