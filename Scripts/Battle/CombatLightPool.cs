using Godot;

namespace OverTheVeil.Battle;

/// <summary>
/// Pooled OmniLight3D manager for transient combat flashes (muzzle flickers, artillery blasts)
/// and sustained arcane light sources (4-layer Aether Rifts illuminating wet mud and metallic helmets).
/// </summary>
public partial class CombatLightPool : Node3D
{
    private const int PoolSize = 16;

    public float TimeScale { get; set; } = 1f;

    private struct LightSlot
    {
        public OmniLight3D Light;
        public bool Sustained;
        public float Age;
        public float Duration;
        public float PeakEnergy;
    }

    private readonly LightSlot[] _slots = new LightSlot[PoolSize];

    public override void _Ready()
    {
        for (int i = 0; i < PoolSize; i++)
        {
            var l = new OmniLight3D
            {
                ShadowEnabled = false,
                OmniAttenuation = 1.6f,
                LightEnergy = 0f,
                Visible = false,
            };
            AddChild(l);
            _slots[i] = new LightSlot { Light = l };
        }
    }

    public void SpawnFlash(Vector3 pos, Color color, float peakEnergy, float range, float duration)
    {
        if (duration <= 0.01f || peakEnergy <= 0.01f) return;

        int chosen = -1;
        float oldestAge = -1f;
        for (int i = 0; i < PoolSize; i++)
        {
            if (_slots[i].Sustained) continue;
            if (!_slots[i].Light.Visible)
            {
                chosen = i;
                break;
            }
            if (_slots[i].Age > oldestAge)
            {
                oldestAge = _slots[i].Age;
                chosen = i;
            }
        }
        if (chosen < 0) return;

        ref var s = ref _slots[chosen];
        s.Sustained = false;
        s.Age = 0f;
        s.Duration = duration;
        s.PeakEnergy = peakEnergy;
        s.Light.GlobalPosition = pos;
        s.Light.LightColor = color;
        s.Light.OmniRange = range;
        s.Light.LightEnergy = peakEnergy;
        s.Light.Visible = true;
    }

    public int AcquireSustained(Vector3 pos, Color color, float energy, float range)
    {
        for (int i = 0; i < PoolSize; i++)
        {
            if (_slots[i].Light.Visible && _slots[i].Sustained) continue;
            ref var s = ref _slots[i];
            s.Sustained = true;
            s.Age = 0f;
            s.Duration = 0f;
            s.PeakEnergy = energy;
            s.Light.GlobalPosition = pos;
            s.Light.LightColor = color;
            s.Light.OmniRange = range;
            s.Light.LightEnergy = energy;
            s.Light.Visible = true;
            return i;
        }
        return -1;
    }

    public void UpdateSustained(int handle, Vector3 pos, float energy)
    {
        if (handle < 0 || handle >= PoolSize) return;
        ref var s = ref _slots[handle];
        if (!s.Sustained) return;
        s.Light.GlobalPosition = pos;
        s.Light.LightEnergy = energy;
        s.Light.Visible = energy > 0.01f;
    }

    public void ReleaseSustained(int handle)
    {
        if (handle < 0 || handle >= PoolSize) return;
        ref var s = ref _slots[handle];
        if (!s.Sustained) return;
        s.Sustained = false;
        s.Light.LightEnergy = 0f;
        s.Light.Visible = false;
    }

    public override void _Process(double delta)
    {
        float dt = (float)Math.Min(0.05, delta) * Math.Max(0f, TimeScale);
        if (dt <= 0f) return;
        for (int i = 0; i < PoolSize; i++)
        {
            ref var s = ref _slots[i];
            if (s.Sustained || !s.Light.Visible) continue;
            s.Age += dt;
            if (s.Age >= s.Duration)
            {
                s.Light.LightEnergy = 0f;
                s.Light.Visible = false;
                continue;
            }
            float t = s.Age / s.Duration;
            float fade = (1f - t) * (1f - t);
            s.Light.LightEnergy = s.PeakEnergy * fade;
        }
    }
}
