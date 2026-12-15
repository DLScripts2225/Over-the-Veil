namespace OverTheVeil.Core;

/// <summary>Persistent campaign-wide state. Pure C#; lives in the GameStateNode autoload across scenes.</summary>
public sealed class GameState
{
    public const int StartingRequisition = 1000;
    public const int StartingAether = 50;

    public bool CampaignActive { get; private set; }
    public Alliance PlayerAlliance { get; private set; } = Alliance.Entente;
    public Alliance AiAlliance => NationInfo.Opponent(PlayerAlliance);
    public int Turn { get; private set; }
    public BattleSetup? PendingBattle { get; set; }

    private readonly Dictionary<Alliance, int> _requisition = new();
    private readonly Dictionary<Alliance, int> _aether = new();

    public int Requisition(Alliance a) => _requisition.GetValueOrDefault(a);
    public int Aether(Alliance a) => _aether.GetValueOrDefault(a);

    public void StartNewCampaign(Alliance player)
    {
        PlayerAlliance = player;
        Turn = 1;
        foreach (Alliance a in Enum.GetValues<Alliance>())
        {
            _requisition[a] = StartingRequisition;
            _aether[a] = StartingAether;
        }
        CampaignActive = true;
    }

    public void EndCampaign() => CampaignActive = false;

    public void AdvanceTurn() => Turn++;

    public void AddResources(Alliance a, int requisition, int aether)
    {
        _requisition[a] = Math.Max(0, Requisition(a) + requisition);
        _aether[a] = Math.Max(0, Aether(a) + aether);
    }

    public bool TrySpend(Alliance a, int requisition, int aether)
    {
        if (Requisition(a) < requisition || Aether(a) < aether) return false;
        _requisition[a] -= requisition;
        _aether[a] -= aether;
        return true;
    }

    public void Restore(bool active, Alliance player, int turn, int ententeReq, int ententeAether, int cpReq, int cpAether)
    {
        CampaignActive = active;
        PlayerAlliance = player;
        Turn = turn;
        _requisition[Alliance.Entente] = ententeReq;
        _aether[Alliance.Entente] = ententeAether;
        _requisition[Alliance.CentralPowers] = cpReq;
        _aether[Alliance.CentralPowers] = cpAether;
    }
}
