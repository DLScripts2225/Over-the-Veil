using Godot;
using OverTheVeil.Battle;
using OverTheVeil.Core;
using OverTheVeil.UI;

namespace OverTheVeil.Magic;

/// <summary>
/// Diegetic spell VFX: a scorched sigil decal burned into the mud whose rune lines glow faintly,
/// a hovering HDR Aether core (the only thing bright enough to bloom), drifting embers and smoke.
/// The aiming reticle is a faint painted ring decal rather than a neon torus.
/// </summary>
public partial class SpellVfx : Node3D
{
    private sealed class Effect
    {
        public required Node3D Root;
        public required Decal Sigil;
        public required MeshInstance3D Core;
        public required OmniLight3D Light;
        public required GpuParticles3D Embers;
        public float Remaining;
        public float Total;
        public float Phase;
    }

    private readonly List<Effect> _effects = new();
    private Decal _reticle = null!;

    public override void _Ready()
    {
        _reticle = new Decal
        {
            TextureAlbedo = DecalTextures.Reticle(),
            TextureEmission = DecalTextures.Reticle(),
            Modulate = new Color(UiKit.Veil, 0.7f),
            EmissionEnergy = 0.3f,
            AlbedoMix = 0.6f,
            UpperFade = 0.3f,
            CullMask = 1,
            LowerFade = 0.3f,
            Visible = false,
        };
        AddChild(_reticle);
    }

    public void ShowReticle(bool visible, Vec2 pos, float radius)
    {
        _reticle.Visible = visible;
        if (!visible) return;
        float y = TerrainField.SampleHeight(pos.X, pos.Z);
        _reticle.Position = new Vector3(pos.X, y, pos.Z);
        _reticle.Size = new Vector3(radius * 2f, 6f, radius * 2f);
    }

    public void SpawnEffect(ActiveSpellZone zone)
    {
        var def = SpellBook.Get(zone.SpellId);
        var accent = UiKit.ToColor(NationInfo.AccentColor(def.Nation));
        // Aether reads as cold violet-white bleeding into the nation's colour.
        var aether = UiKit.Veil.Lerp(accent, 0.45f);
        float y = TerrainField.SampleHeight(zone.Center.X, zone.Center.Z);
        Audio.AudioManager.PlaySfx3D(Audio.SoundIds.ForSpell(zone.SpellId), new Vector3(zone.Center.X, y, zone.Center.Z));

        var root = new Node3D { Position = new Vector3(zone.Center.X, y, zone.Center.Z) };
        AddChild(root);

        var scorch = new Decal
        {
            Size = new Vector3(zone.Radius * 2.3f, 6f, zone.Radius * 2.3f),
            TextureAlbedo = DecalTextures.Scorch(),
            Modulate = new Color(1f, 1f, 1f, 0.85f),
            UpperFade = 0.3f,
            CullMask = 1,
            LowerFade = 0.3f,
        };
        root.AddChild(scorch);

        var sigil = new Decal
        {
            Size = new Vector3(zone.Radius * 2f, 6f, zone.Radius * 2f),
            TextureAlbedo = DecalTextures.Sigil(),
            TextureEmission = DecalTextures.Sigil(),
            Modulate = new Color(aether, 0.7f),
            AlbedoMix = 0.12f,
            EmissionEnergy = 0.25f,
            UpperFade = 0.3f,
            CullMask = 1,
            LowerFade = 0.3f,
        };
        root.AddChild(sigil);

        var core = new MeshInstance3D
        {
            Mesh = new SphereMesh { Radius = 0.14f, Height = 0.28f, RadialSegments = 12, Rings = 6 },
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = Colors.Black,
                EmissionEnabled = true,
                Emission = aether.Lightened(0.35f),
                EmissionEnergyMultiplier = 6f,
            },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Position = new Vector3(0f, 1.3f, 0f),
        };
        root.AddChild(core);

        var light = new OmniLight3D
        {
            LightColor = aether,
            LightEnergy = 1.4f,
            OmniRange = zone.Radius * 1.6f,
            OmniAttenuation = 1.6f,
            Position = core.Position,
        };
        root.AddChild(light);

        var embers = new GpuParticles3D
        {
            Amount = 40,
            Lifetime = 2.6f,
            Position = new Vector3(0f, 0.2f, 0f),
            DrawPass1 = BattleParticles.EmberQuad(aether, 2.4f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            ProcessMaterial = new ParticleProcessMaterial
            {
                EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Ring,
                EmissionRingAxis = Vector3.Up,
                EmissionRingRadius = zone.Radius * 0.85f,
                EmissionRingInnerRadius = zone.Radius * 0.2f,
                EmissionRingHeight = 0.1f,
                Direction = Vector3.Up,
                Spread = 20f,
                InitialVelocityMin = 0.4f,
                InitialVelocityMax = 1.2f,
                Gravity = new Vector3(0.1f, 0.25f, 0f),
                ColorRamp = BattleParticles.FadeRamp(0.9f),
                TurbulenceEnabled = true,
                TurbulenceNoiseStrength = 0.8f,
            },
        };
        root.AddChild(embers);
        root.AddChild(BattleParticles.SmokeColumn(new Vector3(0f, 0.2f, 0f), SmokeVisualConfig.SpellSmokePeakAlpha));

        float total = Math.Max(2.2f, zone.Remaining);
        _effects.Add(new Effect
        {
            Root = root, Sigil = sigil, Core = core, Light = light, Embers = embers,
            Remaining = total, Total = total, Phase = (float)GD.RandRange(0.0, 6.28),
        });
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        for (int i = _effects.Count - 1; i >= 0; i--)
        {
            var e = _effects[i];
            e.Remaining -= dt;
            if (e.Remaining <= 0f)
            {
                e.Root.QueueFree();
                _effects.RemoveAt(i);
                continue;
            }

            // Ease in over 0.3 s, fade out over the last second; the core breathes.
            float age = e.Total - e.Remaining;
            float k = Math.Clamp(age / 0.3f, 0f, 1f) * Math.Clamp(e.Remaining / 1f, 0f, 1f);
            e.Phase += dt;
            float pulse = 0.8f + 0.2f * MathF.Sin(e.Phase * 5.3f);
            e.Sigil.EmissionEnergy = 0.25f * k * pulse;
            e.Sigil.Modulate = new Color(e.Sigil.Modulate.R, e.Sigil.Modulate.G, e.Sigil.Modulate.B, k);
            e.Sigil.RotateY(dt * 0.15f);
            e.Light.LightEnergy = 1.4f * k * pulse;
            e.Core.Scale = Vector3.One * Math.Max(0.01f, k * pulse);
            if (e.Remaining < 0.8f) e.Embers.Emitting = false;
            e.Core.Position = new Vector3(0f, 1.3f + 0.08f * MathF.Sin(e.Phase * 1.7f), 0f);
            if (e.Remaining < 1f) e.Embers.Emitting = false;
        }
    }
}
