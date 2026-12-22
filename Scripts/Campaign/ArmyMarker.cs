using Godot;
using OverTheVeil.Battle;
using OverTheVeil.Core;
using OverTheVeil.UI;

namespace OverTheVeil.Campaign;

/// <summary>
/// An army on the campaign map: three of its own soldiers and its colours on a brass base.
/// An army in a city stands beside it, so that both stay visible.
/// </summary>
public partial class ArmyMarker : Node3D
{
    private const float ManHeight = 0.50f; // map units per metre of soldier
    private const float StepLength = 0.74f, StridePerUnit = 9f;
    private const float CityReach = 1.1f;
    private static readonly Vector3[] Places = { new(0f, 0.1f, 0.17f), new(-0.21f, 0.1f, -0.11f), new(0.19f, 0.1f, -0.14f) };

    private readonly MultiMesh?[] _men = new MultiMesh?[3];
    private readonly Node3D _figures = new() { Name = "Figures" };
    private float _restYaw, _stride;

    public string ArmyId { get; private set; } = "";
    public Label3D Label { get; private set; } = null!;
    public Vector3 PickPoint => _figures.GlobalPosition + Vector3.Up * 0.45f;

    public static ArmyMarker Create(Army army, bool selected)
    {
        var marker = new ArmyMarker { Name = $"Army_{army.Id}", ArmyId = army.Id };
        marker.Build(army, selected);
        return marker;
    }

    /// <summary>Where the marker's figures stand relative to the army's true place.</summary>
    private static Vector3 StandingOffset(Army army)
    {
        foreach (var city in EuropeMapData.Cities)
        {
            float dx = army.WorldPos.X - city.X, dz = army.WorldPos.Z - city.Z;
            if (dx * dx + dz * dz > CityReach * CityReach) continue;
            float away = city.Tier switch { SettlementTier.Capital => 1.36f, SettlementTier.MajorCity => 1.20f, _ => 1.06f };
            float x = city.X + (army.Owner == Alliance.Entente ? -away : away), z = city.Z + 0.12f;
            if (MapRelief.CoastAt(x, z) < 0.2f) x = 2f * city.X - x; // not in the sea
            return new Vector3(x - army.WorldPos.X, MapRelief.HeightAt(x, z) - MapRelief.HeightAt(army.WorldPos.X, army.WorldPos.Z), z - army.WorldPos.Z);
        }
        return Vector3.Zero;
    }

    private void Build(Army army, bool selected)
    {
        bool isEntente = army.Owner == Alliance.Entente;
        var enamel = isEntente ? new Color(0.20f, 0.34f, 0.58f) : new Color(0.55f, 0.18f, 0.16f);
        AddChild(_figures);
        _figures.Position = StandingOffset(army);
        _figures.AddChild(new MeshInstance3D { Mesh = TabletopPieces.ArmyBrassBase() });
        _figures.AddChild(new MeshInstance3D
        {
            Mesh = TabletopPieces.ArmyEnamelDisc(),
            MaterialOverride = new StandardMaterial3D { AlbedoColor = enamel, Roughness = 0.38f, Metallic = 0.25f },
        });

        _restYaw = isEntente ? 0.45f : -0.45f;
        AddMen(army);

        var banner = TabletopPieces.Banner(UiKit.ToColor(NationInfo.PrimaryColor(army.PrimaryNation)), enamel, army.Id.Length * 1.1f);
        banner.Position = new Vector3(0.32f, 0.08f, 0.10f);
        banner.Scale = Vector3.One * 0.82f;
        _figures.AddChild(banner);

        if (selected)
            _figures.AddChild(new MeshInstance3D
            {
                Mesh = new TorusMesh { InnerRadius = 0.65f, OuterRadius = 0.76f, Rings = 36 },
                MaterialOverride = new StandardMaterial3D
                {
                    AlbedoColor = WarRoomTheme.BrassBright,
                    EmissionEnabled = true,
                    Emission = new Color(1f, 0.82f, 0.38f),
                    EmissionEnergyMultiplier = 0.65f,
                },
                Position = new Vector3(0f, 0.04f, 0f),
            });

        AddLabel(army, isEntente);
    }

    /// <summary>One man from each of the first three regiments that have a soldier model.</summary>
    private void AddMen(Army army)
    {
        var kinds = army.Regiments.Select(r => r.Definition).Where(SkinnedSoldiers.Has).DistinctBy(d => d.VisualTag).Take(3).ToList();
        if (kinds.Count == 0) kinds = UnitRoster.ForNation(army.PrimaryNation).Where(SkinnedSoldiers.Has).Take(1).ToList();
        for (int i = 0; i < _men.Length && kinds.Count > 0; i++)
        {
            _men[i] = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                UseCustomData = true,
                Mesh = SkinnedSoldiers.MeshFor(kinds[i % kinds.Count], i % SkinnedSoldiers.Faces),
                InstanceCount = 1,
            };
            _figures.AddChild(new MultiMeshInstance3D { Multimesh = _men[i], CustomAabb = new Aabb(new Vector3(-1f, 0f, -1f), new Vector3(2f, 1.5f, 2f)) });
        }
        Pose(_restYaw, 0f);
    }

    private void Pose(float yaw, float step)
    {
        for (int i = 0; i < _men.Length; i++)
        {
            if (_men[i] is not { } man) continue;
            var turn = Basis.FromEuler(new Vector3(0f, yaw, 0f));
            man.SetInstanceTransform(0, new Transform3D(turn * Basis.FromScale(Vector3.One * ManHeight), turn * Places[i]));
            man.SetInstanceCustomData(0, new Color(Mathf.PosMod(_stride + i * 0.5f, Mathf.Tau), step, 0f, 0f));
        }
    }

    private void AddLabel(Army army, bool isEntente)
    {
        int bars = (int)MathF.Round(Math.Clamp(army.FreeMp / Math.Max(1f, army.MaxFreeMp), 0f, 1f) * 5f);
        string mpBar = new string('█', bars) + new string('░', 5 - bars);
        string mpLine = army.IsEntrenched ? "ENTRENCHED (+1 Fort)"
            : army.CanMove ? $"MP {mpBar} {army.FreeMp:0}/{army.MaxFreeMp:0} ({army.Fatigue})"
            : "EXHAUSTED — End Turn to Rest";
        Label = new Label3D
        {
            Text = $"{army.Name} [{army.Regiments.Count}]\n{mpLine}",
            Font = WarRoomTheme.Serif(bold: true),
            Position = new Vector3(0f, 1.75f, 0f),
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            FontSize = 22,
            PixelSize = 0.012f,
            Modulate = !army.CanMove ? new Color(1.0f, 0.52f, 0.42f) : isEntente ? new Color(0.80f, 0.89f, 1f) : new Color(1f, 0.80f, 0.74f),
            OutlineModulate = new Color(0.06f, 0.05f, 0.04f, 0.95f),
            OutlineSize = 8,
        };
        _figures.AddChild(Label);
    }

    /// <summary>Marches the army to a new place on the map, facing the way it goes.</summary>
    public void MarchTo(Vector3 place)
    {
        var step = place - Position;
        Position = place;
        _figures.Position = Vector3.Zero;
        float distance = new Vector2(step.X, step.Z).Length();
        if (distance < 0.0005f) return;
        _stride += distance * StridePerUnit;
        Pose(MathF.Atan2(step.X, step.Z), StepLength);
    }

    public void Halt() => Pose(_restYaw, 0f);
}
