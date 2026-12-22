using Godot;

namespace OverTheVeil.Battle;

/// <summary>
/// Sculpted guns, the landship's hull and the Golem's limbs (Assets/Models/Machines, made by
/// Tools/AssetPipeline/soldiers/props.py). Each machine is one texture set shared by one mesh per moving piece.
/// </summary>
public static class MachineModels
{
    public const string Folder = "res://Assets/Models/Machines/";
    private const string ShaderPath = "res://Assets/Shaders/machine.gdshader", TrenchShaderPath = "res://Assets/Shaders/trench_kit.gdshader";
    private static readonly Dictionary<string, Mesh?> Pieces = new();
    private static readonly Dictionary<string, ShaderMaterial> Materials = new();

    /// <summary>One piece with its material, or null if it was never made.</summary>
    public static Mesh? Piece(string machine, string piece)
    {
        string key = $"{machine}_{piece}";
        if (Pieces.TryGetValue(key, out var mesh)) return mesh;
        string file = $"{Folder}{key}.res";
        if (ResourceLoader.Exists(file))
        {
            var loaded = GD.Load<ArrayMesh>(file);
            loaded.SurfaceSetMaterial(0, MaterialOf(machine));
            mesh = loaded;
        }
        return Pieces[key] = mesh;
    }

    private static ShaderMaterial MaterialOf(string machine)
    {
        if (Materials.TryGetValue(machine, out var mat)) return mat;
        mat = new ShaderMaterial { Shader = GD.Load<Shader>(machine is "trench" or "tree" ? TrenchShaderPath : ShaderPath) };
        foreach (var map in new[] { "colour", "normal", "orm" })
            mat.SetShaderParameter(map + "_map", GD.Load<Texture2D>($"{Folder}{machine}_{map}.png"));
        if (machine == "golem")
        {
            mat.SetShaderParameter("glow_colour", new Color(0.62f, 0.28f, 1f));
            mat.SetShaderParameter("glow_energy", 3.0f);
        }
        return Materials[machine] = mat;
    }
}
