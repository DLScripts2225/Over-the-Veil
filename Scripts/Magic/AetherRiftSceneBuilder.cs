using Godot;
using OverTheVeil.App;
using OverTheVeil.Battle;
using OverTheVeil.Core;
using OverTheVeil.UI;

namespace OverTheVeil.Magic;

/// <summary>
/// 4-layer native Godot 4 Aether Rift composite:
/// 1. Ground rune PlaneMesh (y + 0.06) bound to res://materials/aether_rift_ground.tres (+ scorch decal)
/// 2. Swirling purple volumetric FogVolume (+ subtle HDR hovering core)
/// 3. Rising HDR violet ember GPUParticles3D (quality-budget scaled)
/// 4. Pooled violet OmniLight3D illuminating wet mud puddles and metallic helmets.
/// </summary>
public sealed class AetherRiftHandle
{
    public required Node3D Root;
    public required ShaderMaterial GroundMat;
    public required MeshInstance3D Core;
    public required GpuParticles3D Embers;
    public FogVolume? Fog;
    public FogMaterial? FogMat;
    public int LightHandle;
    public Vector3 LightPos;
    public float Remaining;
    public float Total;
    public float Phase;
    public float BaseOpacity;
    public float BaseFogDensity;

    public void Update(float dt, CombatLightPool? lightPool)
    {
        float age = Total - Remaining;
        float k = Math.Clamp(age / 0.30f, 0f, 1f) * Math.Clamp(Remaining / 1.0f, 0f, 1f);
        Phase += dt;
        float pulse = 0.82f + 0.18f * MathF.Sin(Phase * 4.8f);

        GroundMat.SetShaderParameter("overall_opacity", BaseOpacity * k);
        GroundMat.SetShaderParameter("emission_strength", 2.8f + 1.0f * pulse * k);

        Core.Scale = Vector3.One * Math.Max(0.01f, k * pulse);
        Core.Position = new Vector3(0f, 1.32f + 0.10f * MathF.Sin(Phase * 1.9f), 0f);

        if (FogMat is not null)
            FogMat.Density = BaseFogDensity * k * pulse;

        lightPool?.UpdateSustained(LightHandle, LightPos, 3.2f * k * pulse);

        if (Remaining < 1.0f)
            Embers.Emitting = false;
    }

    public void Dispose(CombatLightPool? lightPool)
    {
        lightPool?.ReleaseSustained(LightHandle);
        Root.QueueFree();
    }
}

public static class AetherRiftSceneBuilder
{
    private const string MaterialPath = "res://materials/aether_rift_ground.tres";

    public static AetherRiftHandle Build(Node3D parent, ActiveSpellZone zone, CombatLightPool? lightPool)
    {
        var def = SpellBook.Get(zone.SpellId);
        var accent = UiKit.ToColor(NationInfo.AccentColor(def.Nation));
        var aether = new Color(0.62f, 0.28f, 1.0f).Lerp(accent, 0.32f);
        float y = TerrainField.SampleHeight(zone.Center.X, zone.Center.Z);
        var worldPos = new Vector3(zone.Center.X, y, zone.Center.Z);

        var root = new Node3D { Name = $"AetherRift_{zone.SpellId}", Position = worldPos };
        parent.AddChild(root);

        // Layer 1: Scorched terrain decal + glowing arcane rune PlaneMesh
        root.AddChild(new Decal
        {
            Size = new Vector3(zone.Radius * 2.25f, 5f, zone.Radius * 2.25f),
            TextureAlbedo = DecalTextures.Scorch(),
            Modulate = new Color(0.08f, 0.04f, 0.14f, 0.80f),
            UpperFade = 0.35f,
            LowerFade = 0.35f,
            CullMask = 1,
        });

        ShaderMaterial groundMat;
        if (ResourceLoader.Exists(MaterialPath) && GD.Load<ShaderMaterial>(MaterialPath) is ShaderMaterial shared)
            groundMat = (ShaderMaterial)shared.Duplicate();
        else
            groundMat = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/aether_rift_ground.gdshader") };

        groundMat.SetShaderParameter("rune_color", aether);
        groundMat.SetShaderParameter("core_color", new Color(0.55f, 0.86f, 1.0f));
        groundMat.SetShaderParameter("mist_color", new Color(0.18f, 0.04f, 0.38f));
        groundMat.SetShaderParameter("overall_opacity", 0.92f);

        root.AddChild(new MeshInstance3D
        {
            Name = "GroundRunes",
            Mesh = new PlaneMesh { Size = new Vector2(zone.Radius * 2.0f, zone.Radius * 2.0f) },
            MaterialOverride = groundMat,
            Position = new Vector3(0f, 0.08f, 0f),
            Layers = 2,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });

        // Layer 2: Swirling purple volumetric FogVolume + hovering HDR Aether core
        FogVolume? fog = null;
        FogMaterial? fogMat = null;
        if (GraphicsSettings.CurrentConfig.VolumetricFogEnabled)
        {
            fogMat = new FogMaterial
            {
                Albedo = new Color(0.42f, 0.16f, 0.88f),
                Emission = aether * 0.65f,
                Density = 0.42f,
                EdgeFade = 0.45f,
            };
            fog = new FogVolume
            {
                Name = "RiftFogVolume",
                Shape = RenderingServer.FogVolumeShape.Ellipsoid,
                Size = new Vector3(zone.Radius * 1.5f, 3.2f, zone.Radius * 1.5f),
                Material = fogMat,
                Position = new Vector3(0f, 1.1f, 0f),
            };
            root.AddChild(fog);
        }

        var core = new MeshInstance3D
        {
            Name = "RiftCore",
            Mesh = new SphereMesh { Radius = 0.18f, Height = 0.36f, RadialSegments = 12, Rings = 6 },
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = new Color(0.75f, 0.92f, 1.0f),
                EmissionEnabled = true,
                Emission = aether.Lightened(0.32f),
                EmissionEnergyMultiplier = 4.8f,
            },
            Position = new Vector3(0f, 1.32f, 0f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        root.AddChild(core);

        // Layer 3: Rising HDR violet ember GPUParticles3D (quality-budget scaled)
        float pScale = GraphicsSettings.CurrentConfig.ParticleBudgetScale;
        int emberAmt = Math.Max(14, (int)MathF.Round(48 * pScale));
        var embers = new GpuParticles3D
        {
            Name = "RiftEmbers",
            Amount = emberAmt,
            Lifetime = 2.4f,
            Preprocess = 0.9f,
            Position = new Vector3(0f, 0.22f, 0f),
            DrawPass1 = BattleParticles.EmberQuad(aether.Lightened(0.25f), 2.8f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            ProcessMaterial = new ParticleProcessMaterial
            {
                EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Ring,
                EmissionRingAxis = Vector3.Up,
                EmissionRingRadius = zone.Radius * 0.85f,
                EmissionRingInnerRadius = zone.Radius * 0.15f,
                EmissionRingHeight = 0.18f,
                Direction = Vector3.Up,
                Spread = 22f,
                InitialVelocityMin = 0.55f,
                InitialVelocityMax = 1.65f,
                Gravity = new Vector3(0.08f, 0.32f, 0f),
                ColorRamp = BattleParticles.FadeRamp(0.92f),
                TurbulenceEnabled = true,
                TurbulenceNoiseStrength = 0.9f,
            },
        };
        root.AddChild(embers);

        // Layer 4: Pooled violet OmniLight3D illuminating wet mud & metallic helmets
        var lightPos = worldPos + new Vector3(0f, 1.85f, 0f);
        int lightHandle = lightPool?.AcquireSustained(lightPos, aether, 3.2f, zone.Radius * 2.1f) ?? -1;

        float total = Math.Max(2.2f, zone.Remaining);
        return new AetherRiftHandle
        {
            Root = root,
            GroundMat = groundMat,
            Core = core,
            Embers = embers,
            Fog = fog,
            FogMat = fogMat,
            LightHandle = lightHandle,
            LightPos = lightPos,
            Remaining = total,
            Total = total,
            Phase = (float)GD.RandRange(0.0, 6.28),
            BaseOpacity = 0.92f,
            BaseFogDensity = 0.42f,
        };
    }
}
