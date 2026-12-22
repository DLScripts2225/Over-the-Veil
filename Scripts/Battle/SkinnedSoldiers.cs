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
    private const float ProneFrom = 1.5f;
    private static readonly string[] FaceSuffix = { "", "_b", "_c" };
    private const string ShaderPath = "res://Assets/Shaders/soldier_skinned.gdshader";
    private const string ClipsMeta = "clips";
    private static readonly Dictionary<string, Mesh?> Cache = new();

    /// <summary>Which model each unit wears, by visual tag.</summary>
    private static string? ModelFor(UnitDefinition def) => def.VisualTag switch
    {
        "fr_poilu" => "poilu",
        "de_infantry" => "landser",
        _ => null,
    };

    public static bool Has(UnitDefinition def) => MeshFor(def, 0) is not null;

    /// <summary>The unit's model with one of its faces; a face that was never made falls back to the first.</summary>
    public static Mesh? MeshFor(UnitDefinition def, int face)
    {
        if (ModelFor(def) is not { } model) return null;
        string name = model + FaceSuffix[face];
        if (!Cache.TryGetValue(name, out var mesh)) Cache[name] = mesh = Load(name, model);
        return mesh ?? (face > 0 ? MeshFor(def, 0) : null);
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
    public static Color LivingPose(in DrawnSoldier pose, in IndividualSoldier sol, float recoil, float flinch)
    {
        float posture = sol.DownWeight > 0.01f ? sol.DownWeight : -sol.CrouchWeight;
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
        const float reach = 0.8f;
        float lie = Mathf.SmoothStep(0.25f, 0.85f, progress);
        float slopeX = (TerrainTextures.SampleHeight(at.X + reach, at.Z) - TerrainTextures.SampleHeight(at.X - reach, at.Z)) / (2f * reach);
        float slopeZ = (TerrainTextures.SampleHeight(at.X, at.Z + reach) - TerrainTextures.SampleHeight(at.X, at.Z - reach)) / (2f * reach);
        var normal = new Vector3(-Math.Clamp(slopeX, -0.7f, 0.7f) * lie, 1f, -Math.Clamp(slopeZ, -0.7f, 0.7f) * lie).Normalized();
        var tilt = normal.Y > 0.9999f ? Basis.Identity : new Basis(new Quaternion(Vector3.Up, normal));
        return new Transform3D((tilt * Basis.FromEuler(new Vector3(0f, yaw, 0f))).Scaled(Vector3.One * height), at + Vector3.Up * 0.03f * lie);
    }

    /// <summary>All faces of a unit share the first one's movements.</summary>
    private static Mesh? Load(string model, string posesOf)
    {
        string mesh = $"{Folder}{model}_mesh.res", poses = $"{Folder}{posesOf}_poses.res";
        if (!ResourceLoader.Exists(mesh) || !ResourceLoader.Exists(poses)) return null;
        var loaded = GD.Load<ArrayMesh>(mesh);
        var clips = loaded.GetMeta(ClipsMeta).AsGodotDictionary<string, Vector3>();
        var mat = new ShaderMaterial { Shader = GD.Load<Shader>(ShaderPath) };
        mat.SetShaderParameter("poses", GD.Load<Texture2D>(poses));
        foreach (var map in new[] { "colour", "normal", "orm" })
            mat.SetShaderParameter(map + "_map", GD.Load<Texture2D>($"{Folder}{model}_{map}.png"));
        static Vector2 Rows(Vector3 clip) => new(clip.X, clip.Y);
        foreach (var name in new[] { "idle", "walk", "run", "aim", "crouch", "down" })
            mat.SetShaderParameter("clip_" + name, Rows(clips[name]));
        mat.SetShaderParameter("clip_deaths", new[] { Rows(clips["death_front"]), Rows(clips["death_back"]), Rows(clips["death_rifle"]), Rows(clips["death_prone"]) });
        mat.SetShaderParameter("walk_step", clips["walk"].Z * 0.5f); // a cycle is two steps
        mat.SetShaderParameter("run_step", clips["run"].Z * 0.5f);
        mat.SetShaderParameter("upper_body_from", loaded.GetMeta("upper_body_from").AsSingle());
        loaded.SurfaceSetMaterial(0, mat);
        return loaded;
    }
}
