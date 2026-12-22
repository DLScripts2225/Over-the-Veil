using System.Text;
using System.Text.Json;
using Godot;
using OverTheVeil.Battle;

namespace OverTheVeil.App;

/// <summary>
/// Turns a machine written by Tools/AssetPipeline/soldiers/props.py into game resources:
/// `--headless --path . -- --import-machine=path/to/canon75.prop`. Saves one NAME_PIECE.res per moving piece in
/// Assets/Models/Machines; the textures are ordinary PNG files next to them.
/// </summary>
public static class MachineModelImporter
{
    private const string ArgPrefix = "--import-machine=";
    private const int FloatsPerVertex = 12;

    private sealed record Piece(string name, int vertices, int indices);
    private sealed record Header(Piece[] pieces);

    public static string? Requested() =>
        OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith(ArgPrefix))?[ArgPrefix.Length..];

    public static void Run(GameStateNode game, string path)
    {
        try
        {
            Import(path);
        }
        catch (Exception ex)
        {
            GD.PushError($"[Machine] import failed: {ex}");
        }
        game.GetTree().Quit();
    }

    private static void Import(string path)
    {
        using var reader = new BinaryReader(File.OpenRead(path));
        var header = JsonSerializer.Deserialize<Header>(Encoding.UTF8.GetString(reader.ReadBytes(reader.ReadInt32())))!;
        string name = Path.GetFileNameWithoutExtension(path);
        DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath(MachineModels.Folder));
        foreach (var piece in header.pieces)
        {
            var vertices = new float[piece.vertices * FloatsPerVertex];
            Buffer.BlockCopy(reader.ReadBytes(vertices.Length * 4), 0, vertices, 0, vertices.Length * 4);
            var indices = new int[piece.indices];
            Buffer.BlockCopy(reader.ReadBytes(indices.Length * 4), 0, indices, 0, indices.Length * 4);
            string file = $"{MachineModels.Folder}{name}_{piece.name}.res";
            var error = ResourceSaver.Save(BuildMesh(vertices, indices), file, ResourceSaver.SaverFlags.Compress);
            if (error != Error.Ok) throw new IOException($"Could not save {file}: {error}");
            GD.Print($"[Machine] imported {name} {piece.name}: {piece.indices / 3} triangles");
        }
    }

    private static ArrayMesh BuildMesh(float[] data, int[] indices)
    {
        int count = data.Length / FloatsPerVertex;
        var points = new Vector3[count];
        var normals = new Vector3[count];
        var tangents = new float[count * 4];
        var uvs = new Vector2[count];
        for (int i = 0; i < count; i++)
        {
            var v = data.AsSpan(i * FloatsPerVertex, FloatsPerVertex);
            points[i] = new Vector3(v[0], v[1], v[2]);
            normals[i] = new Vector3(v[3], v[4], v[5]);
            v.Slice(6, 4).CopyTo(tangents.AsSpan(i * 4));
            uvs[i] = new Vector2(v[10], v[11]);
        }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = points;
        arrays[(int)Mesh.ArrayType.Normal] = normals;
        arrays[(int)Mesh.ArrayType.Tangent] = tangents;
        arrays[(int)Mesh.ArrayType.TexUV] = uvs;
        arrays[(int)Mesh.ArrayType.Index] = indices;
        var importer = new ImporterMesh();
        importer.AddSurface(Mesh.PrimitiveType.Triangles, arrays);
        importer.GenerateLods(60f, 25f, new Godot.Collections.Array());
        return importer.GetMesh();
    }
}
