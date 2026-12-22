using Godot;
using OverTheVeil.Battle;

namespace OverTheVeil.App;

/// <summary>
/// Packs the surfaces and models written by Tools/AssetPipeline/structures into game resources:
/// `--headless --path . -- --import-structures=path/to/folder`.
/// </summary>
public static class StructureModelImporter
{
    private const string ArgPrefix = "--import-structures=";
    private const int FloatsPerCorner = 10; // position, normal, light, surface, uv
    private const float BrightestLight = 1.25f;

    public static string? Requested() =>
        OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith(ArgPrefix))?[ArgPrefix.Length..];

    public static void Run(GameStateNode game, string folder)
    {
        try
        {
            GroundTileImporter.Pack(folder, StructureModels.Surfaces, StructureModels.SurfacePath);
            DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath(StructureModels.Folder));
            foreach (string file in Directory.GetFiles(folder, "*.solid")) ImportModel(file);
        }
        catch (Exception ex)
        {
            GD.PushError($"[Structures] import failed: {ex}");
        }
        game.GetTree().Quit();
    }

    private static void ImportModel(string file)
    {
        var raw = File.ReadAllBytes(file);
        int count = BitConverter.ToInt32(raw, 0);
        var data = new float[count * FloatsPerCorner];
        Buffer.BlockCopy(raw, 4, data, 0, data.Length * sizeof(float));
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        for (int i = 0; i < count; i++)
        {
            int corner = i - i % 3 + (3 - i % 3) % 3; // Godot winds its faces clockwise
            var v = data.AsSpan(corner * FloatsPerCorner, FloatsPerCorner);
            st.SetNormal(new Vector3(v[3], v[4], v[5]));
            st.SetColor(new Color(Math.Clamp(v[6] / BrightestLight, 0f, 1f), (v[7] + 0.5f) / 16f, 0f));
            st.SetUV(new Vector2(v[8], v[9]));
            st.AddVertex(new Vector3(v[0], v[1], v[2]));
        }
        st.Index();
        st.GenerateTangents();
        string target = $"{StructureModels.Folder}{Path.GetFileNameWithoutExtension(file)}.res";
        var error = ResourceSaver.Save(st.Commit(), target, ResourceSaver.SaverFlags.Compress);
        if (error != Error.Ok) throw new IOException($"Could not save {target}: {error}");
        GD.Print($"[Structures] imported {Path.GetFileNameWithoutExtension(file)}: {count / 3} triangles");
    }
}
