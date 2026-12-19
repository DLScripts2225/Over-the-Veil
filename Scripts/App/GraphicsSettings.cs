using System.Text.Json;
using Godot;
using OverTheVeil.Core;

namespace OverTheVeil.App;

/// <summary>Persists and applies runtime graphics quality presets (Low / Medium / High / Ultra).</summary>
public static class GraphicsSettings
{
    private const string SettingsUserPath = "user://graphics_settings.json";

    private sealed record SettingsDto(string Quality);

    public static GraphicsQuality Current { get; private set; } = GraphicsQuality.High;
    public static GraphicsPresetConfig CurrentConfig => GraphicsPresets.Get(Current);

    public static event Action<GraphicsPresetConfig>? Changed;

    public static void Load(SceneTree? tree)
    {
        var quality = GraphicsQuality.High;
        try
        {
            string path = ProjectSettings.GlobalizePath(SettingsUserPath);
            if (File.Exists(path))
            {
                var dto = JsonSerializer.Deserialize<SettingsDto>(File.ReadAllText(path));
                if (dto is not null && Enum.TryParse<GraphicsQuality>(dto.Quality, ignoreCase: true, out var parsed))
                    quality = parsed;
            }
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[GraphicsSettings] Could not load settings: {ex.Message}");
        }

        SetQuality(quality, tree, save: false);
    }

    public static void SetQuality(GraphicsQuality quality, SceneTree? tree = null, bool save = true)
    {
        Current = quality;
        var cfg = GraphicsPresets.Get(quality);
        ApplyGlobal(cfg, tree);

        if (save)
        {
            try
            {
                string path = ProjectSettings.GlobalizePath(SettingsUserPath);
                string? dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(path, JsonSerializer.Serialize(new SettingsDto(quality.ToString())));
            }
            catch (Exception ex)
            {
                GD.PushWarning($"[GraphicsSettings] Could not save settings: {ex.Message}");
            }
        }

        Changed?.Invoke(cfg);
    }

    public static GraphicsQuality Cycle(SceneTree? tree = null)
    {
        var next = GraphicsPresets.Next(Current);
        SetQuality(next, tree, save: true);
        return next;
    }

    private static void ApplyGlobal(GraphicsPresetConfig cfg, SceneTree? tree)
    {
        try
        {
            RenderingServer.DirectionalShadowAtlasSetSize(cfg.DirectionalShadowSize, true);
            if (tree?.Root is not null)
            {
                tree.Root.Msaa3D = cfg.MsaaLevel switch
                {
                    0 => Viewport.Msaa.Disabled,
                    1 => Viewport.Msaa.Msaa2X,
                    _ => Viewport.Msaa.Msaa4X,
                };
            }
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[GraphicsSettings] ApplyGlobal skipped: {ex.Message}");
        }
    }
}
