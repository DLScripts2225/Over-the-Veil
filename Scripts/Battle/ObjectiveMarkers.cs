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

    private sealed record Marker(BattleObjective Obj, Decal Ring, MeshInstance3D Flag, ShaderMaterial FlagMat, Label3D Label, float PoleHeight);

    private readonly List<Marker> _markers = new();

    private static readonly Color Neutral = new(0.70f, 0.67f, 0.58f);
    private static readonly Color Entente = new(0.38f, 0.47f, 0.60f);   // faded horizon blue
    private static readonly Color Central = new(0.52f, 0.22f, 0.18f);   // dull imperial red
    private static readonly Color ContestedAmber = new(0.95f, 0.72f, 0.24f);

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
            bool isCmd = obj.Kind == ObjectiveKind.CommandTrench;
            float poleH = isCmd ? 7.0f : PoleHeight;
            float ringSize = isCmd ? 10.5f : 8.5f;
            float y = TerrainField.SampleHeight(obj.Position.X, obj.Position.Z);
            var root = new Node3D { Position = new Vector3(obj.Position.X, y, obj.Position.Z), Name = $"Objective_{obj.Id}" };
            AddChild(root);

            var ring = new Decal
            {
                Size = new Vector3(ringSize, 5f, ringSize),
                TextureAlbedo = DecalTextures.ObjectiveRing(),
                Modulate = Neutral,
                AlbedoMix = isCmd ? 0.95f : 0.85f,
                UpperFade = 0.4f,
                LowerFade = 0.4f,
                CullMask = 1, // ground + trench dressing; regiments render on layer 2
            };
            root.AddChild(ring);

            // Pole leans a little, as if planted in a hurry in soft ground.
            var pole = new Node3D { RotationDegrees = new Vector3(isCmd ? 0.8f : (2.5f - i * 1.5f), i * 70f, isCmd ? 0.8f : 3f) };
            root.AddChild(pole);
            pole.AddChild(new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = isCmd ? 0.06f : 0.045f, BottomRadius = isCmd ? 0.09f : 0.07f, Height = poleH, RadialSegments = 7 },
                MaterialOverride = poleMat,
                Position = new Vector3(0f, poleH * 0.5f - 0.25f, 0f),
            });

            var flagMat = new ShaderMaterial { Shader = shader };
            flagMat.SetShaderParameter("noise_tex", noise);
            flagMat.SetShaderParameter("flag_length", isCmd ? FlagLength * 1.25f : FlagLength);
            flagMat.SetShaderParameter("phase", i * 2.1f);
            flagMat.SetShaderParameter("flag_color", Neutral);
            var flag = new MeshInstance3D
            {
                Mesh = new PlaneMesh
                {
                    Size = new Vector2(isCmd ? FlagLength * 1.25f : FlagLength, isCmd ? FlagHeight * 1.2f : FlagHeight),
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
                Text = isCmd ? $"[CMD] {obj.Name}" : obj.Name,
                Position = new Vector3(0f, poleH + 0.7f, 0f),
                Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
                FontSize = isCmd ? 30 : 26,
                PixelSize = 0.011f,
                Modulate = new Color(UiKit.Parchment, isCmd ? 0.95f : 0.82f),
                OutlineSize = 6,
                OutlineModulate = new Color(0f, 0f, 0f, 0.65f),
            };
            root.AddChild(label);

            var m = new Marker(obj, ring, flag, flagMat, label, poleH);
            _markers.Add(m);
            PlaceFlag(m, 0.85f);
            i++;
        }
    }

    private static void PlaceFlag(Marker m, float raised)
    {
        float top = m.PoleHeight - 0.3f - FlagHeight * 0.5f;
        float bottom = 1.4f;
        float len = m.Obj.Kind == ObjectiveKind.CommandTrench ? FlagLength * 1.25f : FlagLength;
        m.Flag.Position = new Vector3(len * 0.5f + 0.05f, Mathf.Lerp(bottom, top, raised), 0f);
    }

    private static Color SideColor(Alliance? side) => side switch
    {
        Alliance.Entente => Entente,
        Alliance.CentralPowers => Central,
        _ => Neutral,
    };

    public void UpdateVisuals()
    {
        float pulse = 0.5f + 0.5f * MathF.Sin((float)Time.GetTicksMsec() * 0.008f);
        foreach (var m in _markers)
        {
            float p = Math.Clamp(m.Obj.CaptureProgress, 0f, 1f);
            bool contested = m.Obj.CaptureState == ObjectiveCaptureState.Contested;
            Color ownerCol = SideColor(m.Obj.Controller);
            Color oppCol = m.Obj.Controller.HasValue ? SideColor(NationInfo.Opponent(m.Obj.Controller.Value)) : Neutral;
            Color flagCol = contested ? ownerCol.Lerp(ContestedAmber, 0.45f + 0.35f * pulse) : ownerCol.Lerp(oppCol, p * 0.35f);
            float hold = contested ? 0.55f : (0.9f - 0.45f * MathF.Sin(p * MathF.PI));

            m.FlagMat.SetShaderParameter("flag_color", flagCol);
            PlaceFlag(m, Math.Clamp(hold, 0.15f, 1f));
            m.Ring.Modulate = contested
                ? ContestedAmber.Lerp(Colors.White, pulse * 0.25f)
                : Neutral.Lerp(ownerCol, 0.7f);
            string baseName = m.Obj.Kind == ObjectiveKind.CommandTrench ? $"[CMD] {m.Obj.Name}" : m.Obj.Name;
            m.Label.Text = contested
                ? $"{baseName} (CONTESTED)"
                : (m.Obj.CaptureState == ObjectiveCaptureState.Capturing ? $"{baseName} {p * 100f:0}%" : baseName);
            m.Label.Modulate = new Color(
                contested ? ContestedAmber : UiKit.Parchment.Lerp(ownerCol.Lightened(0.3f), 0.45f),
                0.9f);
        }
    }
}
