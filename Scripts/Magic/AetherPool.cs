namespace OverTheVeil.Magic;

using OverTheVeil.Core;

/// <summary>Per-alliance battle Aether pool: passive regen + casualty gain (Landwehr +25%).</summary>
public sealed class AetherPool
{
    public const float MaxAether = 100f;
    public const float Starting = 25f;
    public const float PassivePerSecond = 1.1f;
    /// <summary>For each man a side loses: what it gains itself, and what its enemy gains.</summary>
    public const float PerManLost = 0.9f, PerEnemyKilled = 0.4f;
    public const float ConscriptionMult = 1.25f;

    private readonly Dictionary<Alliance, float> _aether = new()
    {
        [Alliance.Entente] = Starting,
        [Alliance.CentralPowers] = Starting,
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
        float gain = modelsLost * PerManLost * (hasMassConscription ? ConscriptionMult : 1.0f);
        _aether[victimSide] = Math.Min(MaxAether, _aether[victimSide] + gain);
        // Enemy also harvests a smaller share of battlefield Aether
        var enemy = NationInfo.Opponent(victimSide);
        _aether[enemy] = Math.Min(MaxAether, _aether[enemy] + modelsLost * PerEnemyKilled);
    }

    public bool TrySpend(Alliance a, float cost)
    {
        if (_aether[a] < cost) return false;
        _aether[a] -= cost;
        return true;
    }
}
