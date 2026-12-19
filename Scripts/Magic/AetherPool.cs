namespace OverTheVeil.Magic;

using OverTheVeil.Core;

/// <summary>Per-alliance battle Aether pool: passive regen + casualty gain (Landwehr +25%).</summary>
public sealed class AetherPool
{
    public const float MaxAether = 100f;
    public const float PassivePerSecond = 2.2f;

    private readonly Dictionary<Alliance, float> _aether = new()
    {
        [Alliance.Entente] = 25f,
        [Alliance.CentralPowers] = 25f,
    };

    public float Get(Alliance a) => _aether[a];

    public void Add(Alliance a, float amount)
    {
        if (amount <= 0f) return;
        _aether[a] = Math.Min(MaxAether, _aether[a] + amount);
    }

    public void Tick(float dt)
    {
        foreach (Alliance a in Enum.GetValues<Alliance>())
            _aether[a] = Math.Min(MaxAether, _aether[a] + PassivePerSecond * dt);
    }

    public void OnModelsLost(Alliance victimSide, int modelsLost, bool hasMassConscription)
    {
        if (modelsLost <= 0) return;
        float gain = modelsLost * 1.4f * (hasMassConscription ? 1.25f : 1.0f);
        _aether[victimSide] = Math.Min(MaxAether, _aether[victimSide] + gain);
        // Enemy also harvests a smaller share of battlefield Aether
        var enemy = NationInfo.Opponent(victimSide);
        _aether[enemy] = Math.Min(MaxAether, _aether[enemy] + modelsLost * 0.7f);
    }

    public bool TrySpend(Alliance a, float cost)
    {
        if (_aether[a] < cost) return false;
        _aether[a] -= cost;
        return true;
    }
}
