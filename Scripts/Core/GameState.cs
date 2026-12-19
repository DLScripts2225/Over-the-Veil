namespace OverTheVeil.Core;

/// <summary>Persistent campaign-wide state. Pure C#; lives in the GameStateNode autoload across scenes.</summary>
public sealed class GameState
{
    public const int StartingRequisition = 1000;
    public const int StartingAether = 50;

    public static readonly ResourceBundle StartingBundle = new(
        Treasury: StartingRequisition,
        Food: 500,
        CoalSteel: 400,
        Munitions: 250,
        Manpower: 600,
        Aether: StartingAether);

    public bool CampaignActive { get; private set; }
    public Alliance PlayerAlliance { get; private set; } = Alliance.Entente;
    public Alliance AiAlliance => NationInfo.Opponent(PlayerAlliance);
    public int Turn { get; private set; }
    public BattleSetup? PendingBattle { get; set; }
    public bool QuickStartShown { get; set; }

    private readonly Dictionary<Alliance, ResourceBundle> _bundles = new();

    public ResourceBundle GetResources(Alliance a) =>
        _bundles.TryGetValue(a, out var b) ? b : ResourceBundle.Zero;

    public int Requisition(Alliance a) => GetResources(a).Treasury;
    public int Aether(Alliance a) => GetResources(a).Aether;

    public void StartNewCampaign(Alliance player)
    {
        PlayerAlliance = player;
        Turn = 1;
        QuickStartShown = false;
        foreach (Alliance a in Enum.GetValues<Alliance>())
            _bundles[a] = StartingBundle;
        CampaignActive = true;
    }

    public void EndCampaign() => CampaignActive = false;

    public void AdvanceTurn() => Turn++;

    public void SetBundle(Alliance a, ResourceBundle bundle) =>
        _bundles[a] = bundle.ClampNonNegative();

    public void AddBundle(Alliance a, ResourceBundle delta) =>
        _bundles[a] = (GetResources(a) + delta).ClampNonNegative();

    public bool TrySpendBundle(Alliance a, ResourceBundle cost)
    {
        var cur = GetResources(a);
        if (!cur.CanAfford(cost)) return false;
        _bundles[a] = (cur - cost).ClampNonNegative();
        return true;
    }

    public void AddResources(Alliance a, int requisition, int aether) =>
        AddBundle(a, new ResourceBundle(requisition, 0, 0, 0, 0, aether));

    public bool TrySpend(Alliance a, int requisition, int aether) =>
        TrySpendBundle(a, new ResourceBundle(requisition, 0, 0, 0, 0, aether));

    public void RestoreBundles(bool active, Alliance player, int turn, ResourceBundle entente, ResourceBundle central)
    {
        CampaignActive = active;
        PlayerAlliance = player;
        Turn = turn;
        _bundles[Alliance.Entente] = entente.ClampNonNegative();
        _bundles[Alliance.CentralPowers] = central.ClampNonNegative();
    }

    public void Restore(bool active, Alliance player, int turn, int ententeReq, int ententeAether, int cpReq, int cpAether)
    {
        CampaignActive = active;
        PlayerAlliance = player;
        Turn = turn;
        _bundles[Alliance.Entente] = new ResourceBundle(ententeReq, 500, 400, 250, 600, ententeAether);
        _bundles[Alliance.CentralPowers] = new ResourceBundle(cpReq, 500, 400, 250, 600, cpAether);
    }
}
