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
            Pack(folder, GroundTiles.Layers, GroundTiles.PathOf);
        }
        catch (Exception ex)
        {
            GD.PushError($"[Ground] import failed: {ex}");
        }
        game.GetTree().Quit();
    }

    internal static void Pack(string folder, string[] layers, Func<string, string, string> pathOf)
    {
        DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath(pathOf(layers[0], "colour").GetBaseDir()));
        Pack(folder, layers, pathOf, "colour", Image.CompressSource.Srgb);
        Pack(folder, layers, pathOf, "normal", Image.CompressSource.Generic);
    }

    private static void Pack(string folder, string[] layers, Func<string, string, string> pathOf, string kind, Image.CompressSource source)
    {
        foreach (var layer in layers)
        {
            var image = Image.LoadFromFile(Path.Combine(folder, $"ground_{layer}_{kind}.png"))
                ?? throw new FileNotFoundException($"{layer} {kind}");
            image.Convert(Image.Format.Rgba8);
            Check(image.GenerateMipmaps());
            Check(image.Compress(Image.CompressMode.Bptc, source));
            Check(ResourceSaver.Save(image, pathOf(layer, kind), ResourceSaver.SaverFlags.Compress));
            GD.Print($"[Ground] imported {layer} {kind}: {image.GetWidth()} px");
        }
    }

    private static void Check(Error error)
    {
        if (error != Error.Ok) throw new InvalidOperationException(error.ToString());
    }
}
