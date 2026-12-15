namespace OverTheVeil.Campaign;

using System.Text.Json;
using OverTheVeil.Core;

/// <summary>Pure-C# JSON serialization for full campaign state save/load.</summary>
public static class CampaignPersistence
{
    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };

    public sealed record RegimentDto(string UnitId, int CurrentModels);
    public sealed record ArmyDto(string Id, string Name, Alliance Owner, Nation PrimaryNation, string SectorId, int MovementPoints, List<RegimentDto> Regiments);
    public sealed record SectorDto(string Id, Alliance Owner);
    public sealed record CampaignSaveDto(
        int Version,
        bool CampaignActive,
        Alliance PlayerAlliance,
        int Turn,
        int EntenteReq,
        int EntenteAether,
        int CentralReq,
        int CentralAether,
        bool IsCampaignOver,
        Alliance? Winner,
        int BattlesFought,
        int BattlesWonByPlayer,
        int NextArmyNum,
        string LastLog,
        PendingClash? PendingClash,
        List<SectorDto> Sectors,
        List<ArmyDto> Armies);

    public static string ToJson(GameState state, CampaignSim sim)
    {
        var dto = new CampaignSaveDto(
            Version: 1,
            CampaignActive: state.CampaignActive,
            PlayerAlliance: state.PlayerAlliance,
            Turn: state.Turn,
            EntenteReq: state.Requisition(Alliance.Entente),
            EntenteAether: state.Aether(Alliance.Entente),
            CentralReq: state.Requisition(Alliance.CentralPowers),
            CentralAether: state.Aether(Alliance.CentralPowers),
            IsCampaignOver: sim.IsCampaignOver,
            Winner: sim.Winner,
            BattlesFought: sim.BattlesFought,
            BattlesWonByPlayer: sim.BattlesWonByPlayer,
            NextArmyNum: sim.NextArmyNum,
            LastLog: sim.LastLog,
            PendingClash: sim.PendingClash,
            Sectors: sim.Sectors.All.Select(s => new SectorDto(s.Id, s.Owner)).ToList(),
            Armies: sim.Armies.Select(a => new ArmyDto(
                a.Id, a.Name, a.Owner, a.PrimaryNation, a.SectorId, a.MovementPoints,
                a.Regiments.Select(r => new RegimentDto(r.UnitId, r.CurrentModels)).ToList())).ToList());

        return JsonSerializer.Serialize(dto, JsonOpts);
    }

    public static CampaignSim LoadFromJson(string json, GameState state)
    {
        var dto = JsonSerializer.Deserialize<CampaignSaveDto>(json, JsonOpts)
            ?? throw new InvalidDataException("Invalid campaign save JSON.");

        state.Restore(dto.CampaignActive, dto.PlayerAlliance, dto.Turn, dto.EntenteReq, dto.EntenteAether, dto.CentralReq, dto.CentralAether);

        var sim = new CampaignSim(state, seedDefaultArmies: false);
        foreach (var s in dto.Sectors)
            sim.Sectors.Get(s.Id).Owner = s.Owner;

        foreach (var a in dto.Armies)
        {
            var army = new Army(a.Id, a.Name, a.Owner, a.PrimaryNation, a.SectorId)
            {
                MovementPoints = a.MovementPoints,
            };
            foreach (var r in a.Regiments)
                army.Regiments.Add(new Regiment(r.UnitId, r.CurrentModels));
            sim.Armies.Add(army);
        }

        sim.RestoreMeta(dto.IsCampaignOver, dto.Winner, dto.BattlesFought, dto.BattlesWonByPlayer, dto.NextArmyNum, dto.LastLog, dto.PendingClash);
        return sim;
    }

    public static void SaveToFile(string filePath, GameState state, CampaignSim sim)
    {
        var dir = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.WriteAllText(filePath, ToJson(state, sim));
    }

    public static CampaignSim LoadFromFile(string filePath, GameState state) =>
        LoadFromJson(File.ReadAllText(filePath), state);
}
