namespace OverTheVeil.Core;

/// <summary>The window sizes and interface sizes the settings offer.</summary>
public static class DisplayChoices
{
    public static readonly IReadOnlyList<(int Width, int Height)> WindowSizes =
        [(1280, 720), (1366, 768), (1600, 900), (1920, 1080), (2560, 1440), (3200, 1800), (3840, 2160)];

    /// <summary>Beyond 110% the bars of the map and the battle no longer fit across the screen.</summary>
    public static readonly IReadOnlyList<float> InterfaceScales = [0.8f, 0.9f, 1f, 1.1f];

    /// <summary>The sizes that fit on a screen. The smallest is always offered.</summary>
    public static IReadOnlyList<(int Width, int Height)> Fitting(int screenWidth, int screenHeight) =>
        WindowSizes.Where((s, i) => i == 0 || (s.Width <= screenWidth && s.Height <= screenHeight)).ToList();

    /// <summary>The offered scale closest to a stored one, so that a damaged file cannot make the interface unusable.</summary>
    public static float NearestScale(float stored) => float.IsFinite(stored) ? InterfaceScales.MinBy(s => MathF.Abs(s - stored)) : 1f;
}
