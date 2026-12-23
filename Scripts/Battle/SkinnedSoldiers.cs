using Godot;
using OverTheVeil.Core;

namespace OverTheVeil.Battle;

/// <summary>
/// Human soldier models with motion-captured movement (Assets/Models/Soldiers, made by Tools/AssetPipeline/soldiers).
/// Units without one keep their procedural model. Poses are blended in soldier_skinned.gdshader.
/// </summary>
public static class SkinnedSoldiers
{
    public const string Folder = "res://Assets/Models/Soldiers/";
    public const int DeathClips = 3; // for men on their feet; one more for a man hit while prone
    public const int Faces = 3;
    public const float StabFrom = 16f, StabSpan = 14f; // aim values from here on are a bayonet thrust (see the shader)
    private const float ProneFrom = 1.5f;
    private static readonly string[] FaceSuffix = { "", "_b", "_c" };
    private const string ShaderPath = "res://Assets/Shaders/soldier_skinned.gdshader";
    private const string MistShaderPath = "res://Assets/Shaders/soldier_skinned_mist.gdshader";
    private const int MaxBones = 96; // as in the shader; a rider and his horse have 76
    private const string ClipsMeta = "clips";
    private static readonly Dictionary<string, Mesh?> Cache = new();
    private static readonly Dictionary<string, Vector3[]> RestCache = new();

    /// <summary>Which model each unit wears (artillery: its crew), and what shines on it.</summary>
    private static Look? LookOf(UnitDefinition def) => def.VisualTag switch
    {
        "fr_poilu" or "fr_fieldgun" => new("poilu"),
        "fr_beret" => new("chasseur"),
        "fr_templar" => new("templar", new Color(1f, 0.72f, 0.28f), 1.9f),
        "fr_cuirassier" => new("cuirassier", new Color(1f, 0.76f, 0.34f), 3.0f),
        "gb_tommy" or "gb_mg" => new("tommy"),
        "gb_mistwalker" => new("mistwalker", new Color(0.55f, 0.85f, 0.95f), 1.6f, Mist: 1f),
        "gb_sapper" => new("sapper", new Color(0.35f, 0.65f, 1f), 2.2f),
        "de_infantry" or "de_mortar" => new("landser"),
        "de_sturm" => new("sturm"),
        "de_ironhex" => new("ironhex", new Color(0.45f, 1f, 0.35f), 2.6f),
        "de_alchemist" => new("alchemist", new Color(0.55f, 1f, 0.20f), 1.3f),
        "ah_landwehr" or "ah_siegemortar" => new("landwehr"),
        "ah_fez" => new("bosniak"),
        "ah_revenant" => new("muddead", new Color(0.55f, 0.95f, 0.75f), 1.8f),
        _ => null,
    };

    private sealed record Look(string Model, Color Glow = default, float GlowEnergy = 0f, float Mist = 0f);

    public static bool Has(UnitDefinition def) => MeshFor(def, 0) is not null;

    /// <summary>The unit's model with one of its faces; a face that was never made falls back to the first.</summary>
    public static Mesh? MeshFor(UnitDefinition def, int face)
    {
        if (LookOf(def) is not { } look) return null;
        string name = look.Model + FaceSuffix[face];
        if (!Cache.TryGetValue(name, out var mesh)) Cache[name] = mesh = Load(name, look);
        return mesh ?? (face > 0 ? MeshFor(def, 0) : null);
    }

    /// <summary>The same man with empty hands, for serving a gun.</summary>
    public static Mesh? CrewMeshFor(UnitDefinition def, int face)
    {
        if (LookOf(def) is not { } look || MeshFor(def, face) is not ArrayMesh armed) return null;
        string name = look.Model + FaceSuffix[face] + "#crew";
        if (Cache.TryGetValue(name, out var mesh)) return mesh;
        var empty = (ArrayMesh)armed.Duplicate();
        var mat = (ShaderMaterial)armed.SurfaceGetMaterial(0).Duplicate();
        mat.SetShaderParameter("hidden_bone", armed.GetMeta("weapon_bone").AsSingle());
        empty.SurfaceSetMaterial(0, mat);
        return Cache[name] = empty;
    }

    public static int FaceOf(uint seed, int soldier) => (int)(FormationLayout.Hash01(seed, soldier, 53) * Faces) % Faces;

    /// <summary>Shader values for a dying man: which way he goes down, and how far through the fall he is (0..1).</summary>
    public static Color DeathPose(int soldier, float progress, float down) =>
        new(progress, down > ProneFrom ? -(DeathClips + 1) : -(1 + Math.Abs(soldier) % DeathClips), 0f, 0f);

    /// <summary>A kneeling man is already partway down, so his fall starts later.</summary>
    public static float FallStart(float down) => down is > 0.5f and <= ProneFrom ? 0.3f : 0f;

    /// <summary>
    /// Shader values for a living man. Posture: 0..2 = standing, kneeling, prone; below 0 = crouching behind a parapet,
    /// from which he rises to fire. The jolt of a shot or near miss goes through the shoulders; his boots stay put.
    /// </summary>
    /// <paramref name="stab"/> (0..1) is how far he is through a bayonet thrust.
    public static Color LivingPose(in DrawnSoldier pose, in IndividualSoldier sol, float recoil, float flinch, float stab = 0f)
    {
        float posture = sol.DownWeight > 0.01f ? sol.DownWeight : -sol.CrouchWeight;
        if (stab > 0f) return new Color(Mathf.PosMod(pose.StridePhase, Mathf.Tau), pose.StepLength, 0f, StabFrom + stab * StabSpan);
        float jolt = Math.Clamp(MathF.Max(MathF.Sin(recoil * MathF.PI), 0.7f * MathF.Sin(flinch * MathF.PI)), 0f, 1f);
        return new Color(Mathf.PosMod(pose.StridePhase, Mathf.Tau), pose.StepLength, posture,
            MathF.Floor(jolt * 12f) + Math.Clamp(sol.AimWeight, 0f, 1f) * 0.5f);
    }

    /// <summary>Height of the rifle's muzzle for a man standing, kneeling or lying down.</summary>
    public static float MuzzleHeight(float down) => down <= 1f ? Mathf.Lerp(1.42f, 0.98f, down) : Mathf.Lerp(0.98f, 0.36f, down - 1f);

    /// <summary>
    /// Where a dying man lies: the clip moves his body, so his place stays put and only tilts with the ground as he lands.
    /// </summary>
    public static Transform3D FallenTransform(Vector3 at, float yaw, float height, float progress)
    {
        float lie = Mathf.SmoothStep(0.25f, 0.85f, progress);
        return new Transform3D((GroundTilt(at, lie) * Basis.FromEuler(new Vector3(0f, yaw, 0f))).Scaled(Vector3.One * height), at + Vector3.Up * 0.03f * lie);
    }

    /// <summary>A man lying in a shell hole lies along its side, and one who kneels leans into it a little.</summary>
    public static Basis LeanOnSlope(Vector3 at, float down) =>
        down < 0.05f ? Basis.Identity : GroundTilt(at, down > 1f ? Mathf.Lerp(0.35f, 1f, down - 1f) : 0.35f * down);

    /// <summary>Tilts something upright towards the slope it is on: 0 not at all, 1 flat against it.</summary>
    private static Basis GroundTilt(Vector3 at, float lie)
    {
        const float reach = 0.8f;
        float slopeX = (TerrainTextures.SampleHeight(at.X + reach, at.Z) - TerrainTextures.SampleHeight(at.X - reach, at.Z)) / (2f * reach);
        float slopeZ = (TerrainTextures.SampleHeight(at.X, at.Z + reach) - TerrainTextures.SampleHeight(at.X, at.Z - reach)) / (2f * reach);
        var normal = new Vector3(-Math.Clamp(slopeX, -0.7f, 0.7f) * lie, 1f, -Math.Clamp(slopeZ, -0.7f, 0.7f) * lie).Normalized();
        return normal.Y > 0.9999f ? Basis.Identity : new Basis(new Quaternion(Vector3.Up, normal));
    }

    /// <summary>Every unit that moves alike shares one texture of poses, named in the model.</summary>
    private static Mesh? Load(string model, Look look)
    {
        string mesh = $"{Folder}{model}_mesh.res";
        if (!ResourceLoader.Exists(mesh)) return null;
        var loaded = GD.Load<ArrayMesh>(mesh);
        string poses = $"{Folder}{loaded.GetMeta("moves").AsString()}_poses.res";
        if (!ResourceLoader.Exists(poses)) return null;
        var clips = loaded.GetMeta(ClipsMeta).AsGodotDictionary<string, Vector3>();
        var mat = new ShaderMaterial { Shader = GD.Load<Shader>(look.Mist > 0f ? MistShaderPath : ShaderPath) };
        mat.SetShaderParameter("poses", GD.Load<Texture2D>(poses));
        mat.SetShaderParameter("rest_joints", RestJoints(poses));
        foreach (var map in new[] { "colour", "normal", "orm" })
            mat.SetShaderParameter(map + "_map", GD.Load<Texture2D>($"{Folder}{model}_{map}.png"));
        static Vector2 Rows(Vector3 clip) => new(clip.X, clip.Y);
        foreach (var name in new[] { "idle", "walk", "run", "aim", "crouch", "down", "stab" })
            mat.SetShaderParameter("clip_" + name, Rows(clips[name]));
        mat.SetShaderParameter("clip_deaths", new[] { Rows(clips["death_front"]), Rows(clips["death_back"]), Rows(clips["death_rifle"]), Rows(clips["death_prone"]) });
        mat.SetShaderParameter("walk_step", clips["walk"].Z * 0.5f); // a cycle is two steps
        mat.SetShaderParameter("run_step", clips["run"].Z * 0.5f);
        mat.SetShaderParameter("upper_body_from", loaded.GetMeta("upper_body_from").AsSingle());
        mat.SetShaderParameter("glow_colour", look.Glow);
        mat.SetShaderParameter("glow_energy", look.GlowEnergy);
        if (look.Mist > 0f) mat.SetShaderParameter("mist", look.Mist);
        loaded.SurfaceSetMaterial(0, mat);
        return loaded;
    }

    /// <summary>Where each joint is at rest: the last row of the poses.</summary>
    private static Vector3[] RestJoints(string poses)
    {
        if (RestCache.TryGetValue(poses, out var joints)) return joints;
        joints = new Vector3[MaxBones];
        if (GD.Load<Texture2D>(poses).GetImage() is { } image && !image.IsEmpty()) // empty when nothing is drawn (headless)
        {
            int bones = image.GetWidth() / 2;
            if (bones > MaxBones) throw new InvalidDataException($"{poses} has {bones} bones; the soldier shader takes {MaxBones}.");
            for (int i = 0; i < bones; i++)
            {
                var c = image.GetPixel(i * 2 + 1, image.GetHeight() - 1);
                joints[i] = new Vector3(c.R, c.G, c.B);
            }
        }
        return RestCache[poses] = joints;
    }
}
