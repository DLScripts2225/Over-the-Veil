using Godot;
using OverTheVeil.Core;
using OverTheVeil.UI;

namespace OverTheVeil.Battle;

/// <summary>
/// Diegetic capture points: a chalked, trampled ring projected onto the mud (Decal), a leaning
/// weathered flagpole whose cloth flag climbs the pole as control firms up, and a discreet name plate.
/// </summary>
public partial class ObjectiveMarkers : Node3D
{
    private const float PoleHeight = 5.6f, FlagLength = 1.7f, FlagHeight = 1.0f;

    private sealed record Marker(BattleObjective Obj, Decal Ring, MeshInstance3D Flag, ShaderMaterial FlagMat, Label3D Label, float BaseY);

    private readonly List<Marker> _markers = new();

    private static readonly Color Neutral = new(0.70f, 0.67f, 0.58f);
    private static readonly Color Entente = new(0.38f, 0.47f, 0.60f);   // faded horizon blue
    private static readonly Color Central = new(0.52f, 0.22f, 0.18f);   // dull imperial red

    public void Build(IReadOnlyList<BattleObjective> objectives)
    {
        var shader = GD.Load<Shader>("res://Assets/Shaders/flag_cloth.gdshader");
        var noise = new NoiseTexture2D
        {
            Width = 128, Height = 128, Seamless = true, GenerateMipmaps = true,
            Noise = new FastNoiseLite { Frequency = 0.05f, FractalOctaves = 3, Seed = 1914 },
        };
        var poleMat = new StandardMaterial3D { AlbedoColor = new Color(0.30f, 0.25f, 0.19f), Roughness = 0.92f };

        int i = 0;
        foreach (var obj in objectives)
        {
            float y = TerrainField.SampleHeight(obj.Position.X, obj.Position.Z);
            var root = new Node3D { Position = new Vector3(obj.Position.X, y, obj.Position.Z), Name = $"Objective_{obj.Id}" };
            AddChild(root);

            var ring = new Decal
            {
                Size = new Vector3(8f, 5f, 8f),
                TextureAlbedo = DecalTextures.ObjectiveRing(),
                Modulate = Neutral,
                AlbedoMix = 0.85f,
                UpperFade = 0.4f,
                LowerFade = 0.4f,
                CullMask = 1, // ground + trench dressing; regiments render on layer 2
            };
            root.AddChild(ring);

            // Pole leans a little, as if planted in a hurry in soft ground.
            var pole = new Node3D { RotationDegrees = new Vector3(2.5f - i * 1.5f, i * 70f, 3f) };
            root.AddChild(pole);
            pole.AddChild(new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = 0.045f, BottomRadius = 0.07f, Height = PoleHeight, RadialSegments = 7 },
                MaterialOverride = poleMat,
                Position = new Vector3(0f, PoleHeight * 0.5f - 0.25f, 0f),
            });

            var flagMat = new ShaderMaterial { Shader = shader };
            flagMat.SetShaderParameter("noise_tex", noise);
            flagMat.SetShaderParameter("flag_length", FlagLength);
            flagMat.SetShaderParameter("phase", i * 2.1f);
            flagMat.SetShaderParameter("flag_color", Neutral);
            var flag = new MeshInstance3D
            {
                Mesh = new PlaneMesh
                {
                    Size = new Vector2(FlagLength, FlagHeight),
                    Orientation = PlaneMesh.OrientationEnum.Z,
                    SubdivideWidth = 24,
                    SubdivideDepth = 8,
                },
                MaterialOverride = flagMat,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
            };
            pole.AddChild(flag);

            var label = new Label3D
            {
                Text = obj.Name,
                Position = new Vector3(0f, PoleHeight + 0.7f, 0f),
                Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
                FontSize = 26,
                PixelSize = 0.011f,
                Modulate = new Color(UiKit.Parchment, 0.8f),
                OutlineSize = 6,
                OutlineModulate = new Color(0f, 0f, 0f, 0.6f),
            };
            root.AddChild(label);

            var m = new Marker(obj, ring, flag, flagMat, label, 0f);
            _markers.Add(m);
            PlaceFlag(m, 0.3f);
            i++;
        }
    }

    private static void PlaceFlag(Marker m, float raised)
    {
        float top = PoleHeight - 0.3f - FlagHeight * 0.5f;
        float bottom = 1.4f;
        m.Flag.Position = new Vector3(FlagLength * 0.5f + 0.05f, Mathf.Lerp(bottom, top, raised), 0f);
    }

    public void UpdateVisuals()
    {
        foreach (var m in _markers)
        {
            float p = m.Obj.CaptureProgress;
            Color side = m.Obj.Controller switch
            {
                Alliance.Entente => Entente,
                Alliance.CentralPowers => Central,
                _ => p > 0.05f ? Entente : p < -0.05f ? Central : Neutral,
            };
            float hold = m.Obj.Controller is null ? 0.3f + MathF.Abs(p) * 0.4f : 0.6f + 0.4f * MathF.Abs(p);
            Color flagCol = m.Obj.Controller is null ? Neutral.Lerp(side, MathF.Abs(p)) : side;

            m.FlagMat.SetShaderParameter("flag_color", flagCol);
            PlaceFlag(m, Math.Clamp(hold, 0f, 1f));
            m.Ring.Modulate = Neutral.Lerp(side, 0.65f);
            m.Label.Modulate = new Color(UiKit.Parchment.Lerp(side.Lightened(0.3f), 0.5f), 0.8f);
        }
    }
}
