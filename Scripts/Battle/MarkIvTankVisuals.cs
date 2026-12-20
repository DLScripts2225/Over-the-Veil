using Godot;
using OverTheVeil.App;

namespace OverTheVeil.Battle;

/// <summary>
/// Detailed WWI Mark IV Landship builder and dynamic visual controller:
/// riveted mud-splattered rhomboid steel hull, twin wrap-around caterpillar tracks with cleats,
/// beveled male sponsons with 6-pounder barrels, unditching beam, commander cupola, exhaust smoke
/// GPUParticles3D, pooled terrain tread Decals, and 4-corner terrain pitch/roll conformance.
/// </summary>
public static class MarkIvTankVisuals
{
    private const string TankSteelPath = "res://materials/unit_tank_steel.tres";

    public static void BuildMesh(MeshPartBuilder b)
    {
        var armor = LoadTankSteel();
        var trackMat = UnitMaterials.Leather(new Color(0.11f, 0.095f, 0.08f));
        var cleatMat = UnitMaterials.RustIron();
        var gunMetal = UnitMaterials.Plain(new Color(0.18f, 0.19f, 0.21f), 0.34f, 0.85f);
        var brass = UnitMaterials.AntiqueBrass();
        var darkSlit = UnitMaterials.Plain(new Color(0.04f, 0.04f, 0.05f), 0.95f);

        // Main armored hull body (sloped front glacis & rear climb deck)
        b.AddBox(armor, new Vector3(1.98f, 1.18f, 3.0f), new Vector3(0f, 0.96f, 0.05f));
        b.AddBox(armor, new Vector3(1.96f, 0.82f, 1.35f), new Vector3(0f, 1.02f, 1.52f), new Vector3(-0.48f, 0f, 0f)); // front glacis
        b.AddBox(armor, new Vector3(1.96f, 0.72f, 1.25f), new Vector3(0f, 0.90f, -1.48f), new Vector3(0.42f, 0f, 0f)); // rear slope

        // Armored roof deck & commander's cab cupola with dark observation slits
        b.AddBox(armor, new Vector3(1.90f, 0.56f, 1.35f), new Vector3(0f, 1.62f, 0.48f));
        b.AddBox(darkSlit, new Vector3(1.50f, 0.12f, 1.40f), new Vector3(0f, 1.72f, 0.48f));
        b.AddBox(brass, new Vector3(0.32f, 0.08f, 0.32f), new Vector3(0f, 1.93f, 0.50f)); // roof hatch bezel

        // Unditching timber/iron beam & roof steel rails
        var beam = UnitMaterials.Plain(new Color(0.24f, 0.17f, 0.11f), 0.85f);
        b.AddBox(beam, new Vector3(2.85f, 0.22f, 0.24f), new Vector3(0f, 1.74f, -0.78f));
        foreach (float sx in new[] { -0.95f, 0.95f })
            b.AddBox(gunMetal, new Vector3(0.08f, 0.08f, 2.35f), new Vector3(sx, 1.60f, -0.55f));

        // Rear exhaust silencer box + twin exhaust stacks
        b.AddBox(cleatMat, new Vector3(0.95f, 0.22f, 0.34f), new Vector3(0f, 1.62f, -1.05f));
        foreach (float sx in new[] { -0.26f, 0.26f })
            b.AddCylinder(gunMetal, 0.055f, 0.065f, 0.56f, new Vector3(sx, 1.88f, -1.08f), new Vector3(-0.22f, 0f, 0f), 8);

        // Brass hull headlamp housing + rivet trim strip
        b.AddCylinder(brass, 0.09f, 0.08f, 0.14f, new Vector3(0f, 1.44f, 1.42f), new Vector3(Mathf.Pi * 0.5f, 0f, 0f), 10);

        // Twin rhomboid wrap-around caterpillar track frames & cleats
        foreach (float sx in new[] { -1.24f, 1.24f })
        {
            b.AddBox(trackMat, new Vector3(0.56f, 1.12f, 3.65f), new Vector3(sx, 0.64f, 0f));
            b.AddBox(trackMat, new Vector3(0.57f, 0.82f, 1.42f), new Vector3(sx, 0.96f, 1.88f), new Vector3(-0.56f, 0f, 0f)); // front horn
            b.AddBox(trackMat, new Vector3(0.57f, 0.72f, 1.22f), new Vector3(sx, 0.84f, -1.86f), new Vector3(0.48f, 0f, 0f)); // rear horn

            // Steel armored side skirts flanking inner tracks
            b.AddBox(armor, new Vector3(0.10f, 0.92f, 3.20f), new Vector3(sx + MathF.Sign(sx) * 0.30f, 0.82f, 0.04f));

            // Top-run cleats are drawn by MarkIvTankEffects so they can roll with the track.
            for (int c = 0; c < 4; c++)
                b.AddBox(cleatMat, new Vector3(0.60f, 0.06f, 0.11f), new Vector3(sx, 0.92f + c * 0.16f, 1.42f + c * 0.28f), new Vector3(-0.56f, 0f, 0f));

            // Male side sponson with beveled armor plates & 6-pounder QF cannon
            float spX = sx + MathF.Sign(sx) * 0.42f;
            b.AddBox(armor, new Vector3(0.68f, 0.76f, 1.28f), new Vector3(spX, 0.92f, 0.26f));
            b.AddBox(armor, new Vector3(0.56f, 0.64f, 0.42f), new Vector3(spX, 0.92f, 0.88f), new Vector3(0f, MathF.Sign(sx) * -0.28f, 0f));
            b.AddCylinder(brass, 0.11f, 0.11f, 0.18f, new Vector3(spX + MathF.Sign(sx) * 0.08f, 0.94f, 0.96f), new Vector3(Mathf.Pi * 0.5f, 0f, 0f), 10);
            b.AddCylinder(gunMetal, 0.055f, 0.045f, 1.32f, new Vector3(spX + MathF.Sign(sx) * 0.08f, 0.94f, 1.48f), new Vector3(Mathf.Pi * 0.5f, 0f, 0f), 10);
            b.AddBox(darkSlit, new Vector3(0.18f, 0.10f, 0.42f), new Vector3(spX + MathF.Sign(sx) * 0.30f, 1.04f, 0.26f));
        }
    }

    public static (float Pitch, float Roll) ComputeTerrainPitchRoll(float x, float z, float yawRad)
    {
        float cos = MathF.Cos(yawRad);
        float sin = MathF.Sin(yawRad);
        Vector2 Rot(float lx, float lz) => new(lx * cos + lz * sin, -lx * sin + lz * cos);

        var f = Rot(0f, 1.95f);
        var bk = Rot(0f, -1.95f);
        var l = Rot(-1.25f, 0f);
        var r = Rot(1.25f, 0f);

        float hf = TerrainTextures.SampleHeight(x + f.X, z + f.Y);
        float hb = TerrainTextures.SampleHeight(x + bk.X, z + bk.Y);
        float hl = TerrainTextures.SampleHeight(x + l.X, z + l.Y);
        float hr = TerrainTextures.SampleHeight(x + r.X, z + r.Y);

        float pitch = Math.Clamp(MathF.Atan2(hb - hf, 3.9f), -0.38f, 0.38f);
        float roll = Math.Clamp(MathF.Atan2(hl - hr, 2.5f), -0.32f, 0.32f);
        return (pitch, roll);
    }

    private static Material LoadTankSteel()
    {
        if (ResourceLoader.Exists(TankSteelPath))
        {
            var m = GD.Load<Material>(TankSteelPath);
            if (m is not null) return m;
        }
        return UnitMaterials.Plain(new Color(0.28f, 0.29f, 0.24f), 0.56f, 0.65f);
    }
}

/// <summary>Attached to each Mark IV tank: rear exhaust smoke plumes and pooled muddy tread Decals.</summary>
public partial class MarkIvTankEffects : Node3D
{
    private const int TreadPoolSize = 48;
    private readonly List<Decal> _treads = new(TreadPoolSize);
    private int _treadCursor;
    private Vector3 _lastStampPos;
    private bool _stampInit;
    private GpuParticles3D _exhaust = null!;
    private MultiMeshInstance3D _cleats = null!;
    private const int CleatsPerSide = 11;
    private const float CleatPitch = 0.34f, TrackX = 1.24f, TrackTop = 1.22f;
    private static ImageTexture? _smokeTex;
    private static ImageTexture? _treadTex;

    public override void _Ready()
    {
        _exhaust = BuildExhaustSmoke();
        AddChild(_exhaust);
        var cleatMesh = new BoxMesh { Size = new Vector3(0.60f, 0.06f, 0.11f), Material = UnitMaterials.RustIron() };
        _cleats = new MultiMeshInstance3D
        {
            Name = "TrackCleats",
            TopLevel = true,
            Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = cleatMesh, InstanceCount = CleatsPerSide * 2 },
        };
        AddChild(_cleats);

        var treadTex = GetTreadTexture();
        for (int i = 0; i < TreadPoolSize; i++)
        {
            var d = new Decal
            {
                TextureAlbedo = treadTex,
                AlbedoMix = 0.80f,
                CullMask = 1,
                Size = new Vector3(0.68f, 1.8f, 0.92f),
                Modulate = new Color(0.06f, 0.045f, 0.035f, 0.72f),
                TopLevel = true,
                Visible = false,
            };
            AddChild(d);
            _treads.Add(d);
        }
    }

    /// <param name="trackTravel">Metres the tracks have rolled; the top-run cleats slide forward with it.</param>
    /// <param name="speed">Ground speed, m/s: the exhaust thickens as the engine works.</param>
    public void SyncTank(Transform3D tankXf, float yawRad, bool alive, float trackTravel = 0f, float speed = 0f)
    {
        _exhaust.Emitting = alive;
        _exhaust.SpeedScale = 1f + Math.Clamp(speed, 0f, 2.5f) * 0.35f;
        _exhaust.AmountRatio = Math.Clamp(0.45f + speed * 0.3f, 0.45f, 1f);
        SyncCleats(tankXf, trackTravel);
        _exhaust.GlobalTransform = new Transform3D(tankXf.Basis.Orthonormalized(), tankXf * new Vector3(0f, 2.08f, -1.16f));
        if (!alive) return;

        Vector3 pos = tankXf.Origin;
        if (!_stampInit)
        {
            _lastStampPos = pos;
            _stampInit = true;
            return;
        }

        if (pos.DistanceTo(_lastStampPos) >= 0.72f)
        {
            var side = tankXf.Basis.X.Normalized() * 1.24f;
            StampTread(pos - side, yawRad);
            StampTread(pos + side, yawRad);
            _lastStampPos = pos;
        }
    }

    private void SyncCleats(Transform3D tankXf, float travel)
    {
        float span = CleatsPerSide * CleatPitch;
        float shift = travel % CleatPitch;
        var mm = _cleats.Multimesh;
        for (int side = 0; side < 2; side++)
            for (int c = 0; c < CleatsPerSide; c++)
            {
                float z = (c + 0.5f) * CleatPitch - span * 0.5f + shift;
                if (z > span * 0.5f) z -= span;
                var local = new Transform3D(Basis.Identity, new Vector3(side == 0 ? -TrackX : TrackX, TrackTop, z));
                mm.SetInstanceTransform(side * CleatsPerSide + c, tankXf * local);
            }
    }

    private void StampTread(Vector3 wp, float yawRad)
    {
        var d = _treads[_treadCursor];
        _treadCursor = (_treadCursor + 1) % _treads.Count;
        float y = TerrainTextures.SampleHeight(wp.X, wp.Z);
        d.GlobalPosition = new Vector3(wp.X, y + 0.14f, wp.Z);
        d.Rotation = new Vector3(0f, yawRad, 0f);
        d.Visible = true;
    }

    private static GpuParticles3D BuildExhaustSmoke()
    {
        int amount = Math.Max(6, (int)MathF.Round(18 * GraphicsSettings.CurrentConfig.ParticleBudgetScale));
        var mat = new ParticleProcessMaterial
        {
            Direction = new Vector3(0f, 1f, -0.35f).Normalized(),
            Spread = 18f,
            InitialVelocityMin = 0.85f,
            InitialVelocityMax = 1.65f,
            Gravity = new Vector3(0.25f, 0.45f, 0f),
            ScaleMin = 0.35f,
            ScaleMax = 0.92f,
            Color = new Color(0.36f, 0.35f, 0.34f, 0.62f),
        };
        var quad = new QuadMesh
        {
            Size = new Vector2(0.75f, 0.75f),
            Material = new StandardMaterial3D
            {
                AlbedoTexture = GetSmokeTexture(),
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled,
                DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled,
            },
        };
        return new GpuParticles3D
        {
            Name = "MarkIvExhaust",
            Amount = amount,
            Lifetime = 2.0,
            Preprocess = 1.2,
            ProcessMaterial = mat,
            DrawPass1 = quad,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
    }

    private static ImageTexture GetSmokeTexture()
    {
        if (_smokeTex is not null) return _smokeTex;
        var img = Image.CreateEmpty(32, 32, false, Image.Format.Rgba8);
        for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x++)
            {
                float dx = (x - 15.5f) / 15.5f;
                float dy = (y - 15.5f) / 15.5f;
                float a = Math.Clamp(1f - MathF.Sqrt(dx * dx + dy * dy), 0f, 1f);
                img.SetPixel(x, y, new Color(0.28f, 0.27f, 0.25f, a * a * 0.72f));
            }
        _smokeTex = ImageTexture.CreateFromImage(img);
        return _smokeTex;
    }

    private static ImageTexture GetTreadTexture()
    {
        if (_treadTex is not null) return _treadTex;
        var img = Image.CreateEmpty(24, 32, false, Image.Format.Rgba8);
        for (int y = 0; y < 32; y++)
        {
            bool cleat = (y % 6) < 3;
            for (int x = 0; x < 24; x++)
            {
                float edge = Math.Clamp(1f - MathF.Abs(x - 11.5f) / 11.5f, 0f, 1f);
                float a = (cleat ? 0.85f : 0.22f) * MathF.Pow(edge, 0.45f);
                img.SetPixel(x, y, new Color(0.08f, 0.06f, 0.045f, a));
            }
        }
        _treadTex = ImageTexture.CreateFromImage(img);
        return _treadTex;
    }
}
