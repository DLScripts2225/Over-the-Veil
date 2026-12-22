using Godot;
using OverTheVeil.Campaign;

namespace OverTheVeil.App;

/// <summary>
/// Both ends of Tools/AssetPipeline/map/make_relief.py: `--headless --path . -- --export-map=folder` writes the rules map it
/// starts from, and `--import-map=folder` packs the relief it sculpted.
/// </summary>
public static class MapReliefImporter
{
    private const string ExportPrefix = "--export-map=", ImportPrefix = "--import-map=";

    public static string? Requested() =>
        OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith(ExportPrefix) || a.StartsWith(ImportPrefix));

    public static void Run(GameStateNode game, string arg)
    {
        try
        {
            if (arg.StartsWith(ExportPrefix)) Export(arg[ExportPrefix.Length..]);
            else Import(arg[ImportPrefix.Length..]);
        }
        catch (Exception ex)
        {
            GD.PushError($"[Map] failed: {ex}");
        }
        game.GetTree().Quit();
    }

    private static void Export(string folder)
    {
        Directory.CreateDirectory(folder);
        var layers = new Func<float, float, float>[]
        {
            EuropeMapData.SampleHeight,
            EuropeMapData.SampleCoastSignedDist,
            EuropeMapData.SampleRiverDist,
            (x, z) => EuropeMapData.Cities.Min(c => MathF.Sqrt((x - c.X) * (x - c.X) + (z - c.Z) * (z - c.Z)) - MapRelief.TownRadius(c.Tier)),
            EuropeMapData.SampleRoadDist,
        };
        using var file = new BinaryWriter(File.Create(Path.Combine(folder, "base.f32")));
        foreach (var layer in layers)
        {
            var values = new float[MapRelief.Width * MapRelief.Height];
            Parallel.For(0, MapRelief.Height, py =>
            {
                for (int px = 0; px < MapRelief.Width; px++)
                    values[py * MapRelief.Width + px] = layer(MapRelief.WorldX(px), MapRelief.WorldZ(py));
            });
            foreach (float v in values) file.Write(v);
        }
        var cities = EuropeMapData.Cities.Select(c => new { id = c.Id, tier = c.Tier.ToString(), role = c.Role.ToString(), port = c.Role == CityRole.Port, south = c.Z > 10f });
        File.WriteAllText(Path.Combine(folder, "cities.json"), System.Text.Json.JsonSerializer.Serialize(cities));
        GD.Print("[Map] exported base.f32 and cities.json");
    }

    private static void Import(string folder)
    {
        var raw = File.ReadAllBytes(Path.Combine(folder, "relief.f32"));
        int n = MapRelief.Width * MapRelief.Height;
        if (raw.Length != n * 3 * sizeof(float)) throw new InvalidDataException("relief.f32 has the wrong size");
        var layers = new float[n * 3];
        Buffer.BlockCopy(raw, 0, layers, 0, raw.Length);
        var packed = new Half[n * 4];
        for (int i = 0; i < n; i++)
        {
            for (int k = 0; k < 3; k++) packed[i * 4 + k] = (Half)layers[k * n + i];
            packed[i * 4 + 3] = (Half)1f;
        }
        var bytes = System.Runtime.InteropServices.MemoryMarshal.AsBytes<Half>(packed).ToArray();
        var image = Image.CreateFromData(MapRelief.Width, MapRelief.Height, false, Image.Format.Rgbah, bytes);
        DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath(MapRelief.ResourcePath.GetBaseDir()));
        var error = ResourceSaver.Save(image, MapRelief.ResourcePath, ResourceSaver.SaverFlags.Compress);
        if (error != Error.Ok) throw new InvalidOperationException(error.ToString());
        GD.Print("[Map] imported the relief");
        ImportModels(folder);
    }

    /// <summary>Corners written by shapes.py: position, normal and colour, three to a triangle.</summary>
    private static void ImportModels(string folder)
    {
        DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath(MapModels.Folder));
        int triangles = 0;
        var files = Directory.GetFiles(folder, "*.map");
        foreach (string file in files)
        {
            using var reader = new BinaryReader(File.OpenRead(file));
            Vector3 Next() => new(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
            var corners = new (Vector3 At, Vector3 Normal, Color Colour)[reader.ReadInt32()];
            for (int i = 0; i < corners.Length; i++)
                corners[i] = (Next(), Next(), new Color(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()));
            var st = new SurfaceTool();
            st.Begin(Mesh.PrimitiveType.Triangles);
            for (int i = 0; i < corners.Length; i++)
            {
                var (at, normal, colour) = corners[i - i % 3 + (3 - i % 3) % 3]; // Godot winds its faces clockwise
                st.SetNormal(normal);
                st.SetColor(colour);
                st.AddVertex(at);
            }
            st.Index();
            var error = ResourceSaver.Save(st.Commit(), $"{MapModels.Folder}{Path.GetFileNameWithoutExtension(file)}.res", ResourceSaver.SaverFlags.Compress);
            if (error != Error.Ok) throw new InvalidOperationException($"{file}: {error}");
            triangles += corners.Length / 3;
        }
        GD.Print($"[Map] imported {files.Length} models, {triangles} triangles");
    }
}
