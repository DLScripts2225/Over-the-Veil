using Godot;
using OverTheVeil.Battle;
using OverTheVeil.Core;

namespace OverTheVeil.Magic;

/// <summary>One spell on the field: its mark on the ground, its light, and whatever hangs over it. Reads nothing back into the battle.</summary>
public partial class SpellEffect : Node3D
{
    private const float TollEvery = 1.6f; // as in spell_ground.gdshader

    private readonly string _spell;
    private readonly float _radius, _spellTime, _total;
    private readonly SpellLook _look;
    private readonly PuffPool _puffs;
    private readonly CombatLightPool? _lights;
    private readonly int _light;
    private readonly ShaderMaterial _ground;
    private readonly Random _rng = new(1917);
    private readonly Vector3[] _fires = [];
    private readonly ShaderMaterial? _shapeMaterial;
    private readonly MeshInstance3D? _shape;
    private readonly ImmediateMesh? _bolts;
    private float _age, _nextPuff, _nextStrike, _nextTwitch;
    private (Vector3 From, Vector3 To, float Until)[] _strikes = [];

    public bool IsOver => _age >= _total;

    public SpellEffect(ActiveSpellZone zone, PuffPool puffs, CombatLightPool? lights)
    {
        _spell = zone.SpellId;
        _radius = zone.Radius;
        _look = SpellLook.Of(zone.SpellId);
        _spellTime = zone.Remaining;
        _total = _spellTime + _look.Linger;
        _puffs = puffs;
        _lights = lights;
        Name = $"Spell_{zone.SpellId}";
        Position = GroundAt(zone.Center.X, zone.Center.Z);
        _light = lights?.AcquireSustained(Position + Vector3.Up * _look.LightHeight, _look.Light, 0f, _radius * 1.7f) ?? -1;

        _ground = new ShaderMaterial { Shader = GD.Load<Shader>("res://Assets/Shaders/spell_ground.gdshader") };
        _ground.SetShaderParameter("look", _look.Pattern);
        _ground.SetShaderParameter("dark", _look.Dark);
        _ground.SetShaderParameter("glow", _look.Glow);
        _ground.SetShaderParameter("energy", _look.Energy);
        _ground.SetShaderParameter("radius", _radius);
        _ground.SetShaderParameter("noise", PuffPool.Noise);
        AddShape(SpellShapes.Ground(Position, _radius), _ground);

        switch (_spell)
        {
            case "fr_aegis_sigil":
                _shapeMaterial = SpellShapes.Glow(SpellLook.Gold, 0.8f, 0.006f, 0.38f, 3.6f, 0.6f);
                _shape = AddShape(new SphereMesh { Radius = _radius * 0.92f, Height = _radius * 0.92f, IsHemisphere = true, RadialSegments = 48, Rings = 16 }, _shapeMaterial);
                _shape.Scale = new Vector3(1f, 0.6f, 1f);
                break;
            case "fr_solar_flare":
                _shapeMaterial = SpellShapes.Glow(new Color(1f, 0.90f, 0.70f), 9f, 1f);
                _shape = AddShape(new SphereMesh { Radius = 0.55f, Height = 1.1f, RadialSegments = 24, Rings = 12 }, _shapeMaterial);
                _shape.Position = Vector3.Up * _look.LightHeight;
                break;
            case "ah_dread_toll":
                _shapeMaterial = SpellShapes.Glow(new Color(0.035f, 0.028f, 0.032f), 1f, 0.88f, 5f, 2.2f);
                _shape = AddShape(SpellShapes.Bell(), _shapeMaterial);
                _shape.Scale = Vector3.One * 4.2f;
                break;
            case "gb_arc_tempest":
                _bolts = new ImmediateMesh();
                AddShape(_bolts, SpellShapes.Glow(SpellLook.Lightning, 9f, 1f));
                break;
            case "de_viridian_barrage":
                _fires = Enumerable.Range(0, 14).Select(_ => Spot(0.85f)).ToArray();
                break;
        }
    }

    public void Step(float dt)
    {
        _age += dt;
        float here = Mathf.Clamp(_age / 0.25f, 0f, 1f) * Mathf.Clamp((_total - _age) / 1.4f, 0f, 1f);
        float power = here * Mathf.Clamp((_spellTime + 0.6f - _age) / 0.6f, 0f, 1f); // the magic itself, without the marks it leaves
        _ground.SetShaderParameter("age", _age);
        _ground.SetShaderParameter("strength", here);
        _shapeMaterial?.SetShaderParameter("strength", power);

        float flicker = 1f;
        switch (_spell)
        {
            case "fr_solar_flare":
                flicker = 0.35f + 2.2f * MathF.Exp(-_age * 2.2f); // blinding at first, then a small dying sun
                _shape!.Scale = Vector3.One * (0.5f + 1.3f * MathF.Exp(-_age * 1.6f));
                break;
            case "de_viridian_barrage" or "de_iron_hex_surge":
                flicker = 0.8f + 0.2f * MathF.Sin(_age * 11f) * MathF.Sin(_age * 7.3f);
                break;
            case "gb_arc_tempest":
                Storm(dt);
                break;
            case "ah_dread_toll":
                float swing = MathF.Cos(_age / TollEvery * Mathf.Tau * 0.5f);
                _shape!.Position = Vector3.Up * 6.5f + new Vector3(swing * 0.8f, 0f, 0f);
                _shape.Rotation = new Vector3(0f, 0.6f, swing * 0.5f);
                flicker = 1f - _age % TollEvery / TollEvery;
                break;
        }
        _lights?.UpdateSustained(_light, Position + Vector3.Up * _look.LightHeight, _look.LightEnergy * power * flicker);

        if (power <= 0.2f) return;
        for (_nextPuff -= dt; _nextPuff <= 0f; _nextPuff += SpellPuffs.Every(_spell))
            SpellPuffs.Add(_spell, _puffs, _age, _radius, Position, Spot, _fires);
    }

    /// <summary>Bolts strike out of a dark cloud, twitching while they last; each throws up earth and lights the field.</summary>
    private void Storm(float dt)
    {
        _nextStrike -= dt;
        if (_nextStrike <= 0f && _age < _spellTime + 0.4f)
        {
            _nextStrike = _puffs.Next(0.10f, 0.26f);
            var to = Spot(0.85f);
            var from = Position + _puffs.Around(_radius * 0.5f) + Vector3.Up * 14f;
            _strikes = [.. _strikes.Where(s => s.Until > _age), (from, to, _age + 0.22f)];
            _lights?.SpawnFlash(to + Vector3.Up * 2.5f, SpellLook.Lightning, 9f, 17f, 0.22f);
            SpellPuffs.Strike(_puffs, to);
        }
        if ((_nextTwitch -= dt) > 0f) return;
        _nextTwitch = 0.045f;
        _bolts!.ClearSurfaces();
        var live = _strikes.Where(s => s.Until > _age).ToArray();
        if (live.Length == 0 || GetViewport()?.GetCamera3D() is not { } camera) return;
        Vector3 eye = camera.GlobalPosition - Position;
        _bolts.SurfaceBegin(Mesh.PrimitiveType.Triangles);
        foreach (var (from, to, until) in live)
            SpellShapes.AddBolt(_bolts, from - Position, to - Position, eye, 0.04f + 0.5f * (until - _age), _rng);
        _bolts.SurfaceEnd();
    }

    public override void _ExitTree() => _lights?.ReleaseSustained(_light);

    /// <summary>A random place on the ground within this share of the radius.</summary>
    private Vector3 Spot(float share)
    {
        var off = _puffs.Around(_radius * share);
        return GroundAt(Position.X + off.X, Position.Z + off.Z);
    }

    private static Vector3 GroundAt(float x, float z) => new(x, TerrainField.SampleHeight(x, z), z);

    private MeshInstance3D AddShape(Mesh mesh, Material material)
    {
        var shape = new MeshInstance3D { Mesh = mesh, MaterialOverride = material, Layers = 2, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(shape);
        return shape;
    }
}
