using Godot;
using OverTheVeil.Battle;

namespace OverTheVeil.Campaign;

/// <summary>
/// Cached miniature meshes for the war table: brass-rimmed sector rings, star forts, rail hubs,
/// cast pewter infantry and field-gun figurines, and cloth banners (shared flag_cloth shader).
/// Sizes are in map units; a figurine stands ~1.1 units tall.
/// </summary>
public static class TabletopPieces
{
    private static readonly Dictionary<string, Mesh> Cache = new();

    public static readonly StandardMaterial3D Pewter = new() { AlbedoColor = new Color(0.68f, 0.68f, 0.70f), Metallic = 0.6f, Roughness = 0.5f };
    public static readonly StandardMaterial3D DarkPewter = new() { AlbedoColor = new Color(0.42f, 0.42f, 0.44f), Metallic = 0.6f, Roughness = 0.6f };
    public static readonly StandardMaterial3D BrassMat = new()
    {
        AlbedoColor = new Color(0.78f, 0.60f, 0.30f),
        Metallic = 0.92f,
        Roughness = 0.32f,
    };
    public static readonly StandardMaterial3D Stone = new() { AlbedoColor = new Color(0.66f, 0.62f, 0.54f), Roughness = 0.85f };
    public static readonly StandardMaterial3D Slate = new() { AlbedoColor = new Color(0.22f, 0.20f, 0.19f), Roughness = 0.7f };

    private static Mesh Cached(string key, Func<Mesh> build)
    {
        if (!Cache.TryGetValue(key, out var m)) Cache[key] = m = build();
        return m;
    }

    /// <summary>Brass bezel around an enamel plate; enamel colour comes from the caller's material.</summary>
    public static Mesh BrassRing() => Cached("ring", () =>
    {
        var b = new MeshPartBuilder();
        b.AddCylinder(BrassMat, 1.22f, 1.16f, 0.09f, new Vector3(0f, 0.045f, 0f), segs: 40);
        b.AddCylinder(BrassMat, 0.12f, 0.12f, 0.02f, new Vector3(0f, 0.1f, 0f), segs: 6); // centre rivet (hidden by pieces)
        return b.Commit();
    });

    public static Mesh EnamelInset() => Cached("enamel", () => new CylinderMesh { TopRadius = 1.02f, BottomRadius = 1.02f, Height = 0.1f, RadialSegments = 40 });

    /// <summary>Vauban-style star fort: five-pointed earthwork, stone curtain and a squat keep.</summary>
    public static Mesh Fort() => Cached("fort", () =>
    {
        var b = new MeshPartBuilder();
        b.AddCylinder(Stone, 0.62f, 0.52f, 0.16f, new Vector3(0f, 0.08f, 0f), segs: 5);
        for (int i = 0; i < 5; i++)
        {
            float a = i * MathF.Tau / 5f;
            var dir = new Vector3(MathF.Cos(a), 0f, MathF.Sin(a));
            b.AddBox(Stone, new Vector3(0.26f, 0.15f, 0.26f), dir * 0.6f + new Vector3(0f, 0.075f, 0f), new Vector3(0f, -a + MathF.PI / 4f, 0f));
        }
        b.AddBox(Slate, new Vector3(0.3f, 0.26f, 0.3f), new Vector3(0f, 0.28f, 0f));
        b.AddCylinder(Slate, 0.05f, 0.05f, 0.18f, new Vector3(0.08f, 0.5f, 0.08f), segs: 6);
        return b.Commit();
    });

    /// <summary>Railway junction: station house with a pitched roof, crossing rails and a water tower.</summary>
    public static Mesh RailHub() => Cached("rail", () =>
    {
        var b = new MeshPartBuilder();
        b.AddBox(DarkPewter, new Vector3(1.9f, 0.025f, 0.05f), new Vector3(0f, 0.02f, 0.08f));
        b.AddBox(DarkPewter, new Vector3(1.9f, 0.025f, 0.05f), new Vector3(0f, 0.02f, -0.08f));
        b.AddBox(DarkPewter, new Vector3(1.6f, 0.025f, 0.05f), new Vector3(0f, 0.02f, 0.08f), new Vector3(0f, 1.0f, 0f));
        b.AddBox(DarkPewter, new Vector3(1.6f, 0.025f, 0.05f), new Vector3(0f, 0.02f, -0.08f), new Vector3(0f, 1.0f, 0f));
        b.AddBox(Stone, new Vector3(0.62f, 0.24f, 0.32f), new Vector3(-0.1f, 0.15f, 0.4f));
        b.AddCylinder(Slate, 0.2f, 0.2f, 0.68f, new Vector3(-0.1f, 0.33f, 0.4f), new Vector3(MathF.PI / 2f, 0f, MathF.PI / 2f), segs: 3); // pitched roof prism
        b.AddCylinder(DarkPewter, 0.11f, 0.11f, 0.18f, new Vector3(0.45f, 0.38f, -0.4f), segs: 10);
        foreach (float sx in new[] { -0.07f, 0.07f })
            foreach (float sz in new[] { -0.07f, 0.07f })
                b.AddBox(DarkPewter, new Vector3(0.025f, 0.3f, 0.025f), new Vector3(0.45f + sx, 0.15f, -0.4f + sz));
        return b.Commit();
    });

    /// <summary>Cast-metal rifleman on a round base: greatcoat, pack, helmet with brim, slung rifle.</summary>
    public static Mesh Infantry(bool brass) => Cached(brass ? "inf_b" : "inf_p", () =>
    {
        var m = brass ? BrassMat : Pewter;
        var b = new MeshPartBuilder();
        b.AddCylinder(DarkPewter, 0.3f, 0.28f, 0.06f, new Vector3(0f, 0.03f, 0f), segs: 18);
        b.AddCylinder(m, 0.055f, 0.05f, 0.36f, new Vector3(-0.07f, 0.24f, 0f), new Vector3(0f, 0f, 0.06f), segs: 8);
        b.AddCylinder(m, 0.055f, 0.05f, 0.36f, new Vector3(0.07f, 0.24f, 0.04f), new Vector3(-0.25f, 0f, -0.06f), segs: 8);
        b.AddCylinder(m, 0.2f, 0.13f, 0.42f, new Vector3(0f, 0.56f, 0f), segs: 12);           // greatcoat skirt + torso
        b.AddBox(m, new Vector3(0.2f, 0.22f, 0.1f), new Vector3(0f, 0.66f, -0.14f));           // pack
        b.AddSphere(m, 0.09f, new Vector3(0f, 0.86f, 0.01f));                                 // head
        b.AddSphere(m, 0.105f, new Vector3(0f, 0.92f, 0.01f), new Vector3(1f, 0.55f, 1f));    // helmet dome
        b.AddCylinder(m, 0.15f, 0.15f, 0.015f, new Vector3(0f, 0.9f, 0.01f), segs: 14);       // brim
        b.AddCylinder(m, 0.035f, 0.035f, 0.32f, new Vector3(-0.15f, 0.58f, 0.05f), new Vector3(0.2f, 0f, 0.35f), segs: 6); // arm
        b.AddBox(DarkPewter, new Vector3(0.03f, 0.78f, 0.035f), new Vector3(0.15f, 0.62f, 0.08f), new Vector3(0.25f, 0f, -0.35f)); // rifle
        return b.Commit();
    });

    /// <summary>Cast field gun: spoked-wheel discs, shield, barrel and trail.</summary>
    public static Mesh FieldGun() => Cached("gun", () =>
    {
        var b = new MeshPartBuilder();
        b.AddBox(DarkPewter, new Vector3(0.75f, 0.04f, 0.5f), new Vector3(0f, 0.02f, 0f));
        foreach (float sz in new[] { -0.2f, 0.2f })
            b.AddCylinder(Pewter, 0.17f, 0.17f, 0.04f, new Vector3(0.05f, 0.2f, sz), new Vector3(MathF.PI / 2f, 0f, 0f), segs: 16);
        b.AddCylinder(Pewter, 0.035f, 0.035f, 0.44f, new Vector3(0.05f, 0.2f, 0f), new Vector3(MathF.PI / 2f, 0f, 0f), segs: 6);
        b.AddBox(Pewter, new Vector3(0.04f, 0.28f, 0.42f), new Vector3(0.16f, 0.34f, 0f));             // gun shield
        b.AddCylinder(DarkPewter, 0.045f, 0.035f, 0.62f, new Vector3(0.36f, 0.34f, 0f), new Vector3(0f, 0f, -MathF.PI / 2f + 0.12f), segs: 10); // barrel
        b.AddBox(Pewter, new Vector3(0.5f, 0.05f, 0.07f), new Vector3(-0.22f, 0.13f, 0f), new Vector3(0f, 0f, 0.35f));     // trail
        return b.Commit();
    });

    /// <summary>A small cloth banner on a brass pole, animated by the shared flag shader.</summary>
    public static Node3D Banner(Color cloth, Color stripe, float phase)
    {
        var root = new Node3D();
        root.AddChild(new MeshInstance3D
        {
            Mesh = Cached("pole", () => new CylinderMesh { TopRadius = 0.018f, BottomRadius = 0.022f, Height = 1.5f, RadialSegments = 6 }),
            MaterialOverride = BrassMat,
            Position = new Vector3(0f, 0.75f, 0f),
        });
        root.AddChild(new MeshInstance3D
        {
            Mesh = Cached("finial", () => new SphereMesh { Radius = 0.045f, Height = 0.09f, RadialSegments = 8, Rings = 4 }),
            MaterialOverride = BrassMat,
            Position = new Vector3(0f, 1.52f, 0f),
        });
        const float len = 0.62f, h = 0.38f;
        var mat = new ShaderMaterial { Shader = GD.Load<Shader>("res://Assets/Shaders/flag_cloth.gdshader") };
        mat.SetShaderParameter("flag_color", cloth);
        mat.SetShaderParameter("stripe_color", stripe);
        mat.SetShaderParameter("flag_length", len);
        mat.SetShaderParameter("amplitude", 0.045f);
        mat.SetShaderParameter("wave_freq", 11f);
        mat.SetShaderParameter("wave_speed", 2.2f);
        mat.SetShaderParameter("sag", 0.04f);
        mat.SetShaderParameter("tatter", 0.12f);
        mat.SetShaderParameter("grime", 0.25f);
        mat.SetShaderParameter("phase", phase);
        mat.SetShaderParameter("noise_tex", FlagNoise);
        root.AddChild(new MeshInstance3D
        {
            Mesh = Cached("bannercloth", () => new PlaneMesh { Size = new Vector2(len, h), Orientation = PlaneMesh.OrientationEnum.Z, SubdivideWidth = 14, SubdivideDepth = 5 }),
            MaterialOverride = mat,
            Position = new Vector3(len * 0.5f + 0.02f, 1.3f, 0f),
        });
        return root;
    }

    private static readonly NoiseTexture2D FlagNoise = new()
    {
        Width = 128, Height = 128, Seamless = true, GenerateMipmaps = true,
        Noise = new FastNoiseLite { Frequency = 0.05f, FractalOctaves = 3, Seed = 1914 },
    };

    /// <summary>Brass push-pin: domed head on a short shank.</summary>
    public static Mesh Tack() => Cached("tack", () =>
    {
        var b = new MeshPartBuilder();
        b.AddCylinder(BrassMat, 0.012f, 0.012f, 0.1f, new Vector3(0f, 0.03f, 0f), segs: 5);
        b.AddSphere(BrassMat, 0.075f, new Vector3(0f, 0.09f, 0f), new Vector3(1f, 0.55f, 1f));
        return b.Commit();
    });

    /// <summary>Sculpted antique-brass tabletop base ring that grounds an army miniature firmly on terrain.</summary>
    public static Mesh ArmyBrassBase() => Cached("army_base", () =>
    {
        var b = new MeshPartBuilder();
        b.AddCylinder(BrassMat, 0.52f, 0.58f, 0.09f, new Vector3(0f, 0.045f, 0f), segs: 28);
        b.AddCylinder(DarkPewter, 0.44f, 0.44f, 0.095f, new Vector3(0f, 0.048f, 0f), segs: 24);
        return b.Commit();
    });

    public static Mesh ArmyEnamelDisc() => Cached("army_enamel", () =>
        new CylinderMesh { TopRadius = 0.41f, BottomRadius = 0.42f, Height = 0.10f, RadialSegments = 24 });
}
