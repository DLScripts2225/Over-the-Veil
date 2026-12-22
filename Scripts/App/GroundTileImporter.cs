using Godot;
using OverTheVeil.Battle;

namespace OverTheVeil.App;

/// <summary>
/// Packs the tiles written by Tools/AssetPipeline/ground/make_ground.py into compressed images with mipmaps:
/// `--headless --path . -- --import-ground=path/to/folder`.
/// </summary>
public static class GroundTileImporter
{
    private const string ArgPrefix = "--import-ground=";

    public static string? Requested() =>
        OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith(ArgPrefix))?[ArgPrefix.Length..];

    public static void Run(GameStateNode game, string folder)
    {
        try
        {
            DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath(GroundTiles.PathOf("mud", "colour").GetBaseDir()));
            Pack(folder, "colour", Image.CompressSource.Srgb);
            Pack(folder, "normal", Image.CompressSource.Generic);
        }
        catch (Exception ex)
        {
            GD.PushError($"[Ground] import failed: {ex}");
        }
        game.GetTree().Quit();
    }

    private static void Pack(string folder, string kind, Image.CompressSource source)
    {
        foreach (var layer in GroundTiles.Layers)
        {
            var image = Image.LoadFromFile(Path.Combine(folder, $"ground_{layer}_{kind}.png"))
                ?? throw new FileNotFoundException($"{layer} {kind}");
            image.Convert(Image.Format.Rgba8);
            Check(image.GenerateMipmaps());
            Check(image.Compress(Image.CompressMode.Bptc, source));
            Check(ResourceSaver.Save(image, GroundTiles.PathOf(layer, kind), ResourceSaver.SaverFlags.Compress));
            GD.Print($"[Ground] imported {layer} {kind}: {image.GetWidth()} px");
        }
    }

    private static void Check(Error error)
    {
        if (error != Error.Ok) throw new InvalidOperationException(error.ToString());
    }
}
