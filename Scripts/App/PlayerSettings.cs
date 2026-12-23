using Godot;
using OverTheVeil.Audio;
using OverTheVeil.Core;

namespace OverTheVeil.App;

/// <summary>Keeps the player's settings in user://settings.cfg and applies them. A missing or damaged entry falls back to its default.</summary>
public static class PlayerSettings
{
    private const string FilePath = "user://settings.cfg", Sound = "sound", Display = "display";

    public static bool Fullscreen { get; private set; }
    /// <summary>Zero until the player picks a size: the window then keeps the size it opened with.</summary>
    public static Vector2I WindowSize { get; private set; }
    public static float InterfaceScale { get; private set; } = 1f;

    /// <summary>The stored graphics quality, or null if none was ever saved here.</summary>
    public static GraphicsQuality? StoredQuality { get; private set; }

    public static void Load(SceneTree tree)
    {
        Read(FilePath);
        GraphicsSettings.Load(tree);
        if (!CanChangeWindow) return;
        if (Fullscreen || WindowSize.X > 0) ApplyWindow(tree.Root);
        tree.Root.ContentScaleFactor = InterfaceScale;
    }

    internal static void Read(string path)
    {
        var file = new ConfigFile();
        if (file.Load(path) == Error.Ok)
        {
            if (AudioManager.Instance?.Mixer is { } mixer)
            {
                mixer.MasterVolume = Number(file, Sound, "master", mixer.MasterVolume);
                mixer.MusicVolume = Number(file, Sound, "music", mixer.MusicVolume);
                mixer.SfxVolume = Number(file, Sound, "effects", mixer.SfxVolume);
                mixer.AmbientVolume = Number(file, Sound, "surroundings", mixer.AmbientVolume);
                AudioManager.SetMuted(Flag(file, Sound, "muted"));
            }
            Fullscreen = Flag(file, Display, "fullscreen");
            WindowSize = new Vector2I((int)Number(file, Display, "width", 0f), (int)Number(file, Display, "height", 0f));
            InterfaceScale = DisplayChoices.NearestScale(Number(file, Display, "interface_scale", 1f));
            if (Enum.TryParse<GraphicsQuality>(file.GetValue(Display, "quality", "").ToString(), true, out var quality) && Enum.IsDefined(quality)) StoredQuality = quality;
        }
    }

    public static void Save()
    {
        if (!GameStateNode.IsCaptureRun) Write(FilePath);
    }

    internal static void Write(string path)
    {
        if (AudioManager.Instance?.Mixer is not { } mixer) return;
        var file = new ConfigFile();
        file.SetValue(Sound, "master", mixer.MasterVolume);
        file.SetValue(Sound, "music", mixer.MusicVolume);
        file.SetValue(Sound, "effects", mixer.SfxVolume);
        file.SetValue(Sound, "surroundings", mixer.AmbientVolume);
        file.SetValue(Sound, "muted", mixer.Muted);
        file.SetValue(Display, "fullscreen", Fullscreen);
        file.SetValue(Display, "width", WindowSize.X);
        file.SetValue(Display, "height", WindowSize.Y);
        file.SetValue(Display, "interface_scale", InterfaceScale);
        file.SetValue(Display, "quality", GraphicsSettings.Current.ToString());
        if (file.Save(path) is var error and not Error.Ok) GD.PushWarning($"[Settings] Could not save the settings: {error}");
    }

    public static void SetFullscreen(bool on, Window window)
    {
        Fullscreen = on;
        if (CanChangeWindow) ApplyWindow(window);
        Save();
    }

    public static void SetWindowSize(Vector2I size, Window window)
    {
        WindowSize = size;
        if (CanChangeWindow) ApplyWindow(window);
        Save();
    }

    public static void SetInterfaceScale(float scale, Window window)
    {
        InterfaceScale = DisplayChoices.NearestScale(scale);
        window.ContentScaleFactor = InterfaceScale;
        Save();
    }

    // Films and screenshots keep the size they were asked for.
    private static bool CanChangeWindow => !GameStateNode.IsCaptureRun && DisplayServer.GetName() != "headless";

    private static void ApplyWindow(Window window)
    {
        if (Fullscreen)
        {
            window.Mode = Window.ModeEnum.Fullscreen;
            return;
        }
        if (window.Mode == Window.ModeEnum.Fullscreen || WindowSize.X > 0) window.Mode = Window.ModeEnum.Windowed;
        if (WindowSize.X <= 0) return;
        var screen = DisplayServer.ScreenGetSize(window.CurrentScreen);
        window.Size = new Vector2I(Math.Clamp(WindowSize.X, 1280, Math.Max(1280, screen.X)), Math.Clamp(WindowSize.Y, 720, Math.Max(720, screen.Y)));
        window.MoveToCenter();
    }

    private static float Number(ConfigFile file, string section, string key, float fallback)
    {
        var value = file.GetValue(section, key, fallback);
        return value.VariantType is Variant.Type.Float or Variant.Type.Int && float.IsFinite(value.AsSingle()) ? value.AsSingle() : fallback;
    }

    private static bool Flag(ConfigFile file, string section, string key) => file.GetValue(section, key, false) is { VariantType: Variant.Type.Bool } v && v.AsBool();
}
