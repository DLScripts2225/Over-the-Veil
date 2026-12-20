using Godot;
using OverTheVeil.Core;

namespace OverTheVeil.Battle;

/// <summary>
/// Shared PBR materials for unit meshes. Cloth is the mud-hemmed wool shader; metal and leather are
/// StandardMaterial3D with triplanar noise textures for wear, so primitives need no authored UVs.
/// </summary>
public static class UnitMaterials
{
    private static readonly Dictionary<string, Material> Cache = new();

    private static T Cached<T>(string key, Func<T> make) where T : Material
    {
        if (!Cache.TryGetValue(key, out var m)) Cache[key] = m = make();
        return (T)m;
    }

    /// <summary>Period-accurate dye for each army's field uniform (deliberately muted, not UI colours).</summary>
    public static Color UniformDye(Nation n) => n switch
    {
        Nation.France => new Color(0.40f, 0.49f, 0.59f),         // bleu horizon
        Nation.Britain => new Color(0.47f, 0.41f, 0.27f),        // khaki serge
        Nation.Germany => new Color(0.40f, 0.41f, 0.36f),        // feldgrau
        _ => new Color(0.49f, 0.52f, 0.54f),                     // hechtgrau
    };

    public static ShaderMaterial Wool(Color dye, float mudHeight = 0.55f, string tag = "") =>
        Cached($"wool{dye.ToHtml()}{mudHeight}{tag}", () =>
        {
            var m = new ShaderMaterial { Shader = GD.Load<Shader>("res://Assets/Shaders/uniform_wool.gdshader") };
            m.SetShaderParameter("wool_color", dye);
            m.SetShaderParameter("mud_height", mudHeight);
            return m;
        });

    /// <summary>Painted steel helmet worn back to bare metal in patches (strong contrast vs matte wool).</summary>
    public static StandardMaterial3D WornHelmet(Color paint) =>
        Cached($"helm{paint.ToHtml()}", () => Textured(paint, NoiseTex(11, 6f, 0.34f, 1.08f), RoughTex(12, 0.22f, 0.62f), 0.78f, 1f, 3.2f));

    /// <summary>Burnished antique brass trim (Templar accents, tank headlamp/mantlets).</summary>
    public static StandardMaterial3D AntiqueBrass() =>
        Cached("antique_brass", () => Textured(new Color(0.78f, 0.60f, 0.28f), NoiseTex(51, 6f, 0.80f, 1.08f), RoughTex(52, 0.18f, 0.44f), 0.90f, 1f, 3.0f));

    /// <summary>Weathered, scuffed leather (pouches, belts, packs, boots).</summary>
    public static StandardMaterial3D Leather(Color c) =>
        Cached($"lea{c.ToHtml()}", () => Textured(c, NoiseTex(21, 9f, 0.70f, 1.05f), RoughTex(22, 0.45f, 0.85f), 0f, 1f, 5f));

    /// <summary>Riveted plate steel: high metallic with a roughness map of polish, scale and pitting.</summary>
    public static StandardMaterial3D PlateSteel() =>
        Cached("plate", () => Textured(new Color(0.62f, 0.63f, 0.64f), NoiseTex(31, 5f, 0.78f, 1f), RoughTex(32, 0.18f, 0.62f), 0.94f, 1f, 2.6f));

    /// <summary>Heavily rusted wrought iron (golem bands, grate).</summary>
    public static StandardMaterial3D RustIron() =>
        Cached("rust", () =>
        {
            var ramp = new Gradient();
            ramp.SetColor(0, new Color(0.16f, 0.09f, 0.06f));
            ramp.SetColor(1, new Color(0.55f, 0.27f, 0.12f));
            ramp.AddPoint(0.5f, new Color(0.33f, 0.17f, 0.09f));
            return Textured(Colors.White, NoiseTex(41, 7f, 0f, 1f, ramp), RoughTex(42, 0.6f, 0.95f), 0.45f, 1f, 3.5f);
        });

    /// <summary>Thin recessed rune inlay. Energy stays above the glow HDR threshold (1.25) so it blooms faintly.</summary>
    public static StandardMaterial3D Rune(Color glow, float energy = 2.0f) =>
        Cached($"rune{glow.ToHtml()}{energy}", () => new StandardMaterial3D
        {
            AlbedoColor = glow.Darkened(0.6f),
            Roughness = 0.4f,
            EmissionEnabled = true,
            Emission = glow,
            EmissionEnergyMultiplier = energy,
        });

    public static ShaderMaterial GolemClay() =>
        Cached("clay", () => new ShaderMaterial { Shader = GD.Load<Shader>("res://Assets/Shaders/golem_clay.gdshader") });

    public static StandardMaterial3D Plain(Color c, float rough, float metal = 0f) =>
        Cached($"plain{c.ToHtml()}{rough}{metal}", () => MeshPartBuilder.Mat(c, rough, metal));

    // The walking shader has no texture maps; these stand in for the average of the worn-steel ones.
    private const float PolishedRoughness = 0.42f, PolishedWear = 0.85f;

    private static readonly Dictionary<(Material, bool), Material> AnimPartCache = new();
    private static readonly Dictionary<Mesh, Mesh> AnimMeshCache = new();

    /// <summary>
    /// Clones an infantry ArrayMesh surface table so StandardMaterial3D parts (helmet, rifle, hands, kit)
    /// use soldier_part.gdshader and animate in lockstep with uniform_wool.gdshader via INSTANCE_CUSTOM.
    /// Armoured men pass <paramref name="polished"/> so their plate shines instead of turning chalk white.
    /// </summary>
    public static Mesh AnimatedInfantryMesh(Mesh source, bool polished = false)
    {
        if (source is not ArrayMesh am) return source;
        if (AnimMeshCache.TryGetValue(source, out var cached)) return cached;
        var partShader = GD.Load<Shader>("res://Assets/Shaders/soldier_part.gdshader");
        var clone = (ArrayMesh)am.Duplicate(false);
        int surfCount = clone.GetSurfaceCount();
        for (int s = 0; s < surfCount; s++)
        {
            var mat = clone.SurfaceGetMaterial(s);
            if (mat is not StandardMaterial3D std) continue;
            if (!AnimPartCache.TryGetValue((std, polished), out var animMat))
            {
                var sm = new ShaderMaterial { Shader = partShader };
                bool worn = polished && std.RoughnessTexture is not null;
                sm.SetShaderParameter("albedo_color", worn ? std.AlbedoColor * new Color(PolishedWear, PolishedWear, PolishedWear) : std.AlbedoColor);
                sm.SetShaderParameter("roughness_val", worn ? PolishedRoughness : std.Roughness);
                sm.SetShaderParameter("metallic_val", std.Metallic);
                sm.SetShaderParameter("emission_color", std.EmissionEnabled ? std.Emission : Colors.Black);
                sm.SetShaderParameter("emission_energy", std.EmissionEnabled ? std.EmissionEnergyMultiplier : 0f);
                animMat = sm;
                AnimPartCache[(std, polished)] = animMat;
            }
            clone.SurfaceSetMaterial(s, animMat);
        }
        AnimMeshCache[source] = clone;
        return clone;
    }

    private static StandardMaterial3D Textured(Color tint, Texture2D albedo, Texture2D rough, float metallic, float roughMul, float uvScale) => new()
    {
        AlbedoColor = tint,
        AlbedoTexture = albedo,
        Metallic = metallic,
        Roughness = roughMul,
        RoughnessTexture = rough,
        RoughnessTextureChannel = BaseMaterial3D.TextureChannel.Red,
        Uv1Triplanar = true,
        Uv1TriplanarSharpness = 2f,
        Uv1Scale = new Vector3(uvScale, uvScale, uvScale),
        TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic,
    };

    /// <summary>Greyscale (or ramped) wear/mottle texture: lo..hi brightness multiplier around the tint.</summary>
    private static NoiseTexture2D NoiseTex(int seed, float freqScale, float lo, float hi, Gradient? ramp = null)
    {
        if (ramp is null)
        {
            ramp = new Gradient();
            ramp.SetColor(0, new Color(lo, lo, lo));
            ramp.SetColor(1, new Color(hi, hi, hi));
        }
        return new NoiseTexture2D
        {
            Width = 256, Height = 256, Seamless = true, GenerateMipmaps = true, ColorRamp = ramp,
            Noise = new FastNoiseLite { Seed = seed, Frequency = 0.004f * freqScale, FractalOctaves = 4, NoiseType = FastNoiseLite.NoiseTypeEnum.SimplexSmooth },
        };
    }

    private static NoiseTexture2D RoughTex(int seed, float lo, float hi) => NoiseTex(seed, 9f, lo, hi);
}
