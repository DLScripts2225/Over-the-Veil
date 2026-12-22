using Godot;
using OverTheVeil.Battle;
using OverTheVeil.Core;
using OverTheVeil.UI;

namespace OverTheVeil.Campaign;

/// <summary>
/// An army on the campaign map: some of its own soldiers and its colours on a brass base. The larger the army, the more men,
/// the wider the base and the taller the flag, and from Corps up its heaviest weapon stands among them.
/// An army in a city stands beside it, so that both stay visible.
/// </summary>
public partial class ArmyMarker : Node3D
{
    private const float ManHeight = 0.50f; // map units per metre of soldier
    private const float StepLength = 0.74f, StridePerUnit = 9f;
    private const float CityReach = 1.1f;
    /// <summary>Render layer of the figures, so that a light of their own can reach them (see CampaignView).</summary>
    public const uint FigureLayer = 1u << 10;

    /// <summary>Where the men stand, and last the spot for the heaviest weapon; without one, another man takes it.</summary>
    private static Vector3[] PlacesFor(ArmySize size) => size switch
    {
        ArmySize.Detachment => new Vector3[] { new(0f, 0.1f, 0.04f) },
        ArmySize.Division => new Vector3[] { new(0f, 0.1f, 0.17f), new(-0.21f, 0.1f, -0.11f), new(0.19f, 0.1f, -0.14f) },
        ArmySize.Corps => new Vector3[] { new(-0.40f, 0.1f, -0.04f), new(0.40f, 0.1f, -0.06f), new(-0.15f, 0.1f, -0.32f), new(0.17f, 0.1f, -0.34f), new(0f, 0.1f, 0.24f) },
        _ => new Vector3[] { new(-0.54f, 0.1f, 0f), new(0.54f, 0.1f, -0.02f), new(-0.33f, 0.1f, -0.32f), new(0f, 0.1f, -0.46f), new(0.33f, 0.1f, -0.34f), new(0f, 0.1f, 0.26f) },
    };

    private static (float Base, float Flag, float Weapon) Scales(ArmySize size) => size switch
    {
        ArmySize.Detachment => (0.80f, 0.70f, 0f),
        ArmySize.Division => (1f, 0.82f, 0f),
        ArmySize.Corps => (1.28f, 1.0f, 0.95f),
        _ => (1.55f, 1.25f, 1.20f),
    };

    private readonly List<(MultiMesh Mesh, Vector3 Place)> _men = new();
    private Node3D? _weapon;
    private Vector3 _weaponPlace;
    private float _weaponTurn;
    private readonly Node3D _figures = new() { Name = "Figures" };
    private float _restYaw, _stride;

    public string ArmyId { get; private set; } = "";
    public ArmyPlate Plate { get; private set; } = null!;
    /// <summary>The point on the map the plate stands on: the top of the flag.</summary>
    public Vector3 PlatePoint => _figures.GlobalPosition + Vector3.Up * _flagTop;
    private float _flagTop;
    public Vector3 PickPoint => _figures.GlobalPosition + Vector3.Up * 0.45f;

    public static ArmyMarker Create(Army army, bool selected, bool isPlayers, int warYear)
    {
        var marker = new ArmyMarker { Name = $"Army_{army.Id}", ArmyId = army.Id };
        marker.Build(army, selected);
        marker.Plate = new ArmyPlate(army, selected, isPlayers, warYear);
        return marker;
    }

    /// <summary>Where the marker's figures stand relative to the army's true place.</summary>
    private static Vector3 StandingOffset(Army army)
    {
        foreach (var city in EuropeMapData.Cities)
        {
            float dx = army.WorldPos.X - city.X, dz = army.WorldPos.Z - city.Z;
            if (dx * dx + dz * dz > CityReach * CityReach) continue;
            float away = city.Tier switch { SettlementTier.Capital => 1.36f, SettlementTier.MajorCity => 1.20f, _ => 1.06f }
                + 0.5f * (Scales(ArmySizes.Of(army)).Base - 1f);
            float x = city.X + (army.Owner == Alliance.Entente ? -away : away), z = city.Z + 0.12f;
            if (MapRelief.CoastAt(x, z) < 0.2f) x = 2f * city.X - x; // not in the sea
            return new Vector3(x - army.WorldPos.X, MapRelief.HeightAt(x, z) - MapRelief.HeightAt(army.WorldPos.X, army.WorldPos.Z), z - army.WorldPos.Z);
        }
        return Vector3.Zero;
    }

    private void Build(Army army, bool selected)
    {
        bool isEntente = army.Owner == Alliance.Entente;
        var enamel = ArmyPlate.SideColour(army.Owner);
        var size = ArmySizes.Of(army);
        var (width, flag, _) = Scales(size);
        var wide = new Vector3(width, 1f, width);
        AddChild(_figures);
        _figures.Position = StandingOffset(army);
        _figures.AddChild(new MeshInstance3D { Mesh = TabletopPieces.ArmyBrassBase(), Scale = wide });
        _figures.AddChild(new MeshInstance3D
        {
            Mesh = TabletopPieces.ArmyEnamelDisc(),
            Scale = wide,
            Position = new Vector3(0f, 0.052f, 0f), // its top just above the base it is set in
            MaterialOverride = new StandardMaterial3D { AlbedoColor = enamel, Roughness = 0.38f, Metallic = 0.25f },
        });

        _restYaw = isEntente ? 0.45f : -0.45f;
        AddMen(army, size);

        var banner = TabletopPieces.Banner(enamel.Darkened(0.25f), UiKit.ToColor(NationInfo.PrimaryColor(army.PrimaryNation)).Lightened(0.35f), army.Id.Length * 1.1f);
        banner.Position = new Vector3(0.34f * width, 0.08f, -0.16f * width);
        banner.Scale = Vector3.One * flag;
        _figures.AddChild(banner);
        _flagTop = 0.08f + 1.62f * flag;

        if (size == ArmySize.FieldArmy)
            _figures.AddChild(new MeshInstance3D
            {
                Mesh = new TorusMesh { InnerRadius = 0.52f * width, OuterRadius = 0.58f * width, Rings = 40 },
                MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(1f, 0.78f, 0.30f), Metallic = 0.6f, Roughness = 0.3f },
                Position = new Vector3(0f, 0.09f, 0f),
            });

        if (selected)
            _figures.AddChild(new MeshInstance3D
            {
                Mesh = new TorusMesh { InnerRadius = 0.58f * width + 0.07f, OuterRadius = 0.58f * width + 0.18f, Rings = 36 },
                MaterialOverride = new StandardMaterial3D
                {
                    AlbedoColor = WarRoomTheme.BrassBright,
                    EmissionEnabled = true,
                    Emission = new Color(1f, 0.82f, 0.38f),
                    EmissionEnergyMultiplier = 0.65f,
                },
                Position = new Vector3(0f, 0.04f, 0f),
            });
        foreach (var piece in _figures.FindChildren("*", nameof(GeometryInstance3D), true, false).OfType<GeometryInstance3D>())
            if (!banner.IsAncestorOf(piece)) piece.Layers |= FigureLayer; // the cloth is bright enough already
    }

    /// <summary>Men of as many different regiments as there are places, and the heaviest weapon.</summary>
    private void AddMen(Army army, ArmySize size)
    {
        var places = PlacesFor(size);
        int men = places.Length;
        if (size >= ArmySize.Corps && ArmySizes.HeaviestWeapon(army) is { } heavy && ArmyHeavyPiece.Create(heavy, Scales(size).Weapon) is { } weapon)
        {
            _weapon = weapon;
            _weaponPlace = places[--men];
            if (heavy.VisualTag == "ah_golem") // towers over the men from behind; anything lower stands in front of them, side on
            {
                for (int i = 0; i < places.Length; i++) places[i].Z *= -1f;
                _weaponPlace = places[men];
            }
            else
            {
                _weaponTurn = 0.95f;
            }
            _figures.AddChild(weapon);
        }
        var kinds = army.Regiments.Select(r => r.Definition).Where(SkinnedSoldiers.Has).DistinctBy(d => d.VisualTag).Take(men).ToList();
        if (kinds.Count == 0) kinds = UnitRoster.ForNation(army.PrimaryNation).Where(SkinnedSoldiers.Has).Take(1).ToList();
        for (int i = 0; i < men && kinds.Count > 0; i++)
        {
            var man = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                UseCustomData = true,
                Mesh = SkinnedSoldiers.MeshFor(kinds[i % kinds.Count], i % SkinnedSoldiers.Faces),
                InstanceCount = 1,
            };
            _men.Add((man, places[i]));
            _figures.AddChild(new MultiMeshInstance3D { Multimesh = man, CustomAabb = new Aabb(new Vector3(-1f, 0f, -1f), new Vector3(2f, 1.5f, 2f)) });
        }
        Pose(_restYaw, 0f);
    }

    private void Pose(float yaw, float step)
    {
        var turn = Basis.FromEuler(new Vector3(0f, yaw, 0f));
        if (_weapon is not null) _weapon.Transform = new Transform3D(turn * new Basis(Vector3.Up, _weaponTurn), turn * _weaponPlace);
        for (int i = 0; i < _men.Count; i++)
        {
            var (man, place) = _men[i];
            man.SetInstanceTransform(0, new Transform3D(turn * Basis.FromScale(Vector3.One * ManHeight), turn * place));
            man.SetInstanceCustomData(0, new Color(Mathf.PosMod(_stride + i * 0.5f, Mathf.Tau), step, 0f, 0f));
        }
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
