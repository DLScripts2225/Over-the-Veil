using System.Text;
using System.Text.Json;
using Godot;
using OverTheVeil.Battle;

namespace OverTheVeil.App;

/// <summary>
/// Turns a soldier written by Tools/AssetPipeline/soldiers/make.py into game resources:
/// `--headless --path . -- --import-soldier=path/to/poilu.soldier`. Saves NAME_mesh.res (with lighter versions for
/// distance) and MOVES_poses.res, shared by every unit that moves alike, in Assets/Models/Soldiers; the textures are ordinary PNG files next to them.
/// </summary>
public static class SoldierModelImporter
{
    private const string ArgPrefix = "--import-soldier=";
    private const int FloatsPerVertex = 20, FloatsPerBone = 8;

    private sealed record Clip(int start, int frames, bool loop, float stride);
    private sealed record Header(int vertices, int indices, string[] bones, string moves, int rows, Dictionary<string, Clip> clips, float[][] rest);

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
            GD.PushError($"[Soldier] import failed: {ex}");
        }
        game.GetTree().Quit();
    }

    private static void Import(string path)
    {
        using var reader = new BinaryReader(File.OpenRead(path));
        var header = JsonSerializer.Deserialize<Header>(Encoding.UTF8.GetString(reader.ReadBytes(reader.ReadInt32())))!;
        float[] Floats(int count)
        {
            var values = new float[count];
            Buffer.BlockCopy(reader.ReadBytes(count * 4), 0, values, 0, count * 4);
            return values;
        }
        var vertices = Floats(header.vertices * FloatsPerVertex);
        var indices = new int[header.indices];
        Buffer.BlockCopy(reader.ReadBytes(indices.Length * 4), 0, indices, 0, indices.Length * 4);
        var poses = Floats(header.rows * header.bones.Length * FloatsPerBone);

        string name = Path.GetFileNameWithoutExtension(path);
        DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath(SkinnedSoldiers.Folder));
        var mesh = BuildMesh(vertices, indices, mounted: header.bones[0].StartsWith("H") && header.bones[0] != "Hips");
        var clips = new Godot.Collections.Dictionary<string, Vector3>();
        foreach (var (clip, c) in header.clips) clips[clip] = new Vector3(c.start, c.frames, c.stride);
        mesh.SetMeta("clips", clips);
        mesh.SetMeta("upper_body_from", UpperBodyFrom(header.bones));
        mesh.SetMeta("moves", header.moves);
        mesh.SetMeta("weapon_bone", Array.IndexOf(header.bones, "Rifle"));
        Save(mesh, $"{SkinnedSoldiers.Folder}{name}_mesh.res");
        string shared = $"{SkinnedSoldiers.Folder}{header.moves}_poses.res";
        if (!name.Contains('_') || !ResourceLoader.Exists(shared)) Save(BuildPoses(header, poses), shared);
        GD.Print($"[Soldier] imported {name}: {header.vertices} vertices, {header.indices / 3} triangles, {header.rows} frames");
    }

    private static void Save(Resource resource, string path)
    {
        var error = ResourceSaver.Save(resource, path, ResourceSaver.SaverFlags.Compress);
        if (error != Error.Ok) throw new IOException($"Could not save {path}: {error}");
    }

    /// <summary>The skeleton lists hips and legs first; everything from the first spine bone on can aim while the legs walk.</summary>
    private static int UpperBodyFrom(string[] bones)
    {
        int first = Array.FindIndex(bones, b => b.StartsWith("Spine"));
        if (bones.Skip(first).Any(b => b.Contains("Leg") || b.Contains("Foot") || b.Contains("Toe")))
            throw new InvalidDataException("Leg bones must come before the spine.");
        return first;
    }

    private static ArrayMesh BuildMesh(float[] data, int[] indices, bool mounted)
    {
        int count = data.Length / FloatsPerVertex;
        var points = new Vector3[count];
        var normals = new Vector3[count];
        var tangents = new float[count * 4];
        var uvs = new Vector2[count];
        var bones = new float[count * 4];
        var weights = new float[count * 4];
        for (int i = 0; i < count; i++)
        {
            var v = data.AsSpan(i * FloatsPerVertex, FloatsPerVertex);
            points[i] = new Vector3(v[0], v[1], v[2]);
            normals[i] = new Vector3(v[3], v[4], v[5]);
            v.Slice(6, 4).CopyTo(tangents.AsSpan(i * 4));
            uvs[i] = new Vector2(v[10], v[11]);
            v.Slice(12, 4).CopyTo(bones.AsSpan(i * 4));
            v.Slice(16, 4).CopyTo(weights.AsSpan(i * 4));
        }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = points;
        arrays[(int)Mesh.ArrayType.Normal] = normals;
        arrays[(int)Mesh.ArrayType.Tangent] = tangents;
        arrays[(int)Mesh.ArrayType.TexUV] = uvs;
        arrays[(int)Mesh.ArrayType.Custom0] = bones;
        arrays[(int)Mesh.ArrayType.Custom1] = weights;
        arrays[(int)Mesh.ArrayType.Index] = indices;
        const long rgba = (long)Mesh.ArrayCustomFormat.RgbaFloat;
        long format = rgba << (int)Mesh.ArrayFormat.FormatCustom0Shift | rgba << (int)Mesh.ArrayFormat.FormatCustom1Shift;

        var importer = new ImporterMesh();
        importer.AddSurface(Mesh.PrimitiveType.Triangles, arrays, flags: (ulong)format);
        importer.GenerateLods(60f, 25f, new Godot.Collections.Array());
        var mesh = importer.GetMesh();
        mesh.CustomAabb = mounted ? new Aabb(new Vector3(-3.2f, -0.4f, -2.6f), new Vector3(6.4f, 3.6f, 5.2f))
            : new Aabb(new Vector3(-1.6f, -0.4f, -1.8f), new Vector3(3.2f, 2.6f, 3.6f)); // room for the rifle and for falling
        GD.Print($"[Soldier] {importer.GetSurfaceLodCount(0)} lighter versions: " +
            string.Join(", ", Enumerable.Range(0, importer.GetSurfaceLodCount(0)).Select(l => importer.GetSurfaceLodIndices(0, l).Length / 3)));
        return mesh;
    }

    /// <summary>One row per frame, two texels per bone: its turn and where its joint is. The last row holds the rest pose.</summary>
    private static ImageTexture BuildPoses(Header header, float[] poses)
    {
        int bones = header.bones.Length;
        var image = Image.CreateEmpty(bones * 2, header.rows + 1, false, Image.Format.Rgbah);
        for (int row = 0; row < header.rows; row++)
            for (int b = 0; b < bones; b++)
            {
                int at = (row * bones + b) * FloatsPerBone;
                var turn = new Quaternion(poses[at], poses[at + 1], poses[at + 2], poses[at + 3]).Normalized();
                image.SetPixel(b * 2, row, new Color(turn.X, turn.Y, turn.Z, turn.W));
                image.SetPixel(b * 2 + 1, row, new Color(poses[at + 4], poses[at + 5], poses[at + 6], 1f));
            }
        for (int b = 0; b < bones; b++)
        {
            image.SetPixel(b * 2, header.rows, new Color(0f, 0f, 0f, 1f));
            image.SetPixel(b * 2 + 1, header.rows, new Color(header.rest[b][0], header.rest[b][1], header.rest[b][2], 1f));
        }
        return ImageTexture.CreateFromImage(image);
    }
}
