using Godot;
using OverTheVeil.Battle;
using OverTheVeil.Campaign;
using OverTheVeil.Core;
using OverTheVeil.UI;

namespace OverTheVeil.App;

/// <summary>
/// Developer tool: photographs the game's own models for the unit portraits in the panels. Run with a window:
/// `--path . -- --bake-portraits`, after a model has changed. Writes ui/textures/portrait_UNIT.png; import them afterwards.
/// </summary>
public static class PortraitStudio
{
    public const string Argument = "--bake-portraits";
    private const int Size = 192;

    public static bool Requested() => OS.GetCmdlineUserArgs().Contains(Argument);

    public static async Task RunAsync(GameStateNode game)
    {
        var studio = new SubViewport
        {
            Size = new Vector2I(Size * 2, Size * 2),
            OwnWorld3D = true,
            TransparentBg = true,
            Msaa3D = Viewport.Msaa.Msaa8X,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };
        game.AddChild(studio);
        var camera = new Camera3D { Fov = 18f };
        studio.AddChild(camera);
        Light(studio);

        foreach (var unit in UnitRoster.All)
        {
            var sitter = Sitter(unit, out bool machine);
            if (sitter is null)
            {
                GD.PushError($"[Portraits] {unit.Id} has no model.");
                continue;
            }
            studio.AddChild(sitter);
            var (turn, target, span) = Framing(unit.VisualTag, machine);
            sitter.RotationDegrees = new Vector3(0f, turn, 0f);
            float distance = span / (2f * MathF.Tan(Mathf.DegToRad(camera.Fov) * 0.5f));
            camera.Position = target + new Vector3(0f, machine && turn < -30f ? 0.30f : 0.05f, 1f).Normalized() * distance;
            camera.LookAt(target);
            await game.WaitFrames(8);

            var shot = studio.GetTexture().GetImage();
            shot.Convert(Image.Format.Rgba8);
            var picture = Backdrop(UiKit.ToColor(NationInfo.PrimaryColor(unit.Nation)), unit.IsSupernatural);
            picture.BlendRect(shot, new Rect2I(0, 0, Size * 2, Size * 2), Vector2I.Zero);
            picture.Resize(Size, Size, Image.Interpolation.Lanczos);
            picture.SavePng(ProjectSettings.GlobalizePath(IconFactory.PortraitPath(unit)));
            sitter.QueueFree();
            await game.WaitFrames(1);
        }
        GD.Print("[Portraits] done");
        game.GetTree().Quit();
    }

    /// <summary>How far the subject is turned, what the camera looks at, and the height of the picture in metres.</summary>
    private static (float Turn, Vector3 Target, float Span) Framing(string tag, bool machine) => tag switch
    {
        "ah_golem" => (-18f, new Vector3(0f, 1.02f, 0f), 0.86f),
        "ah_siegemortar" => (-52f, new Vector3(0f, 0.42f, 0f), 1.25f),
        "de_mortar" => (-52f, new Vector3(0f, 0.38f, 0f), 1.15f),
        "gb_tank" => (-52f, new Vector3(0f, 0.20f, 0f), 1f),
        "fr_fieldgun" => (-52f, new Vector3(0f, 0.17f, 0f), 0.82f),
        "gb_mg" => (-52f, new Vector3(0f, 0.24f, 0f), 0.98f),
        "fr_cuirassier" => (-10f, new Vector3(0.02f, 2.27f, 0f), 0.62f),
        "ah_revenant" => (8f, new Vector3(0.02f, 1.40f, 0f), 0.62f),
        _ when machine => (-52f, new Vector3(0f, 0.26f, 0f), 1f),
        _ => (12f, new Vector3(0f, 1.56f, 0f), 0.60f),
    };

    private static Node3D? Sitter(UnitDefinition unit, out bool machine)
    {
        machine = true;
        if (ArmyHeavyPiece.Create(unit, 1f) is { } piece) return piece;
        machine = false;
        if (SkinnedSoldiers.MeshFor(unit, 0) is not { } mesh) return null;
        var man = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = mesh, InstanceCount = 1 };
        man.SetInstanceTransform(0, Transform3D.Identity);
        man.SetInstanceCustomData(0, new Color(0f, 0f, 0f, 0f));
        var root = new Node3D();
        root.AddChild(new MultiMeshInstance3D { Multimesh = man, CustomAabb = new Aabb(new Vector3(-2f, 0f, -2f), new Vector3(4f, 3f, 4f)) });
        return root;
    }

    private static void Light(Node studio)
    {
        studio.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-34f, -38f, 0f), LightColor = new Color(1f, 0.92f, 0.80f), LightEnergy = 1.7f, ShadowEnabled = true });
        studio.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-20f, 145f, 0f), LightColor = new Color(0.62f, 0.76f, 1f), LightEnergy = 1.3f }); // rim
        studio.AddChild(new WorldEnvironment
        {
            Environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Color,
                BackgroundColor = new Color(0f, 0f, 0f, 0f),
                AmbientLightSource = Godot.Environment.AmbientSource.Color,
                AmbientLightColor = new Color(0.72f, 0.76f, 0.84f),
                AmbientLightEnergy = 0.55f,
                TonemapMode = Godot.Environment.ToneMapper.Filmic,
            },
        });
    }

    /// <summary>The nation's colour, darkened and lit from behind the head; violet for units of the Veil.</summary>
    private static Image Backdrop(Color nation, bool veil)
    {
        var picture = Image.CreateEmpty(Size * 2, Size * 2, false, Image.Format.Rgba8);
        var bright = (veil ? new Color(0.42f, 0.30f, 0.66f) : nation.Lerp(new Color(0.55f, 0.52f, 0.46f), 0.45f)).Darkened(0.12f);
        for (int y = 0; y < Size * 2; y++)
            for (int x = 0; x < Size * 2; x++)
            {
                float far = new Vector2(x / (float)Size - 1f, y / (float)Size - 0.75f).Length();
                picture.SetPixel(x, y, bright.Lerp(new Color(0.07f, 0.08f, 0.10f), Mathf.SmoothStep(0.05f, 1.35f, far)));
            }
        return picture;
    }
}
