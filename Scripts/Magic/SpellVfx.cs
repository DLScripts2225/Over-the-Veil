using Godot;
using OverTheVeil.Battle;
using OverTheVeil.Core;
using OverTheVeil.UI;

namespace OverTheVeil.Magic;

/// <summary>
/// Shows the spells on the field (each a <see cref="SpellEffect"/>, sharing one pool of puffs)
/// and a crisp terrain-projected brass-violet aiming reticle.
/// </summary>
public partial class SpellVfx : Node3D
{
    private readonly List<SpellEffect> _effects = new();
    private readonly PuffPool _puffs = new(700, 1916) { Name = "SpellPuffs" };
    private CombatLightPool? _lightPool;
    private Decal _reticle = null!;

    public float TimeScale { get; set; } = 1f;

    public void SetLightPool(CombatLightPool pool) => _lightPool = pool;

    public override void _Ready()
    {
        _reticle = new Decal
        {
            TextureAlbedo = DecalTextures.Reticle(),
            TextureEmission = DecalTextures.Reticle(),
            Modulate = new Color(UiKit.Veil, 0.78f),
            EmissionEnergy = 0.55f,
            AlbedoMix = 0.65f,
            UpperFade = 0.3f,
            LowerFade = 0.3f,
            CullMask = 1,
            Visible = false,
        };
        AddChild(_reticle);
        AddChild(_puffs);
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
        float y = TerrainField.SampleHeight(zone.Center.X, zone.Center.Z);
        Audio.AudioManager.PlaySfx3D(Audio.SoundIds.ForSpell(zone.SpellId), new Vector3(zone.Center.X, y, zone.Center.Z));
        var effect = new SpellEffect(zone, _puffs, _lightPool);
        AddChild(effect);
        _effects.Add(effect);
    }

    public override void _Process(double delta)
    {
        using var timer = PerfProbe.Time(PerfSection.SpellVfx);
        float dt = (float)delta * Math.Max(0f, TimeScale);
        if (dt <= 0f) return;
        for (int i = _effects.Count - 1; i >= 0; i--)
        {
            _effects[i].Step(dt);
            if (!_effects[i].IsOver) continue;
            _effects[i].QueueFree();
            _effects.RemoveAt(i);
        }
        _puffs.Step(dt);
    }
}
