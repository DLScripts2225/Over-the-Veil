namespace OverTheVeil.Campaign;

using System.Text.Json;
using OverTheVeil.Core;

/// <summary>Pure-C# JSON serialization for full campaign state save/load (v3: typed DTOs, queues, fatigue, entrenchment).</summary>
public static class CampaignPersistence
{
    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };

    public sealed record RegimentDto(string UnitId, int CurrentModels, bool Reinforced = false);
    public sealed record BuildingDto(BuildingType Type, int Level);
    public sealed record BuildQueueDto(BuildingType Type, int TurnsRemaining);
    public sealed record RecruitQueueDto(string UnitId, int TurnsRemaining);

    public sealed record ArmyDto(
        string Id, string Name, Alliance Owner, Nation PrimaryNation, CampaignFaction Faction,
        string SectorId, float WorldX, float WorldZ, float FreeMp, int CarriedMunitions,
        List<RegimentDto> Regiments,
        ArmyFatigue Fatigue = ArmyFatigue.Fresh,
        bool IsEntrenched = false,
        string? GarrisonedCityId = null,
        bool Recruited = false);

    public sealed record CityDto(
        string Id, CampaignFaction OwnerFaction,
        List<BuildingDto> Buildings,
        List<BuildQueueDto>? BuildQueue = null,
        List<RecruitQueueDto>? RecruitQueue = null,
        int RecentConquestUnrest = 0,
        float GarrisonHealthRatio = 1.0f,
        float FortDamage = 0f,
        bool IsRepairingFort = false);

    public sealed record ProvinceDto(string Id, TaxRate Tax, ProvincialEdict Edict, int PublicOrder);

    public sealed record CampaignSaveDto(
        int Version,
        bool CampaignActive,
        Alliance PlayerAlliance,
        int Turn,
        ResourceBundle EntenteBundle,
        ResourceBundle CentralBundle,
        bool IsCampaignOver,
        Alliance? Winner,
        int BattlesFought,
        int BattlesWonByPlayer,
        int NextArmyNum,
        string LastLog,
        PendingClash? PendingClash,
        List<CityDto> Cities,
        List<ProvinceDto> Provinces,
        List<ArmyDto> Armies);

    public static string ToJson(GameState state, CampaignSim sim)
    {
        var dto = new CampaignSaveDto(
            Version: 4,
            CampaignActive: state.CampaignActive,
            PlayerAlliance: state.PlayerAlliance,
            Turn: state.Turn,
            EntenteBundle: state.GetResources(Alliance.Entente),
            CentralBundle: state.GetResources(Alliance.CentralPowers),
            IsCampaignOver: sim.IsCampaignOver,
            Winner: sim.Winner,
            BattlesFought: sim.BattlesFought,
            BattlesWonByPlayer: sim.BattlesWonByPlayer,
            NextArmyNum: sim.NextArmyNum,
            LastLog: sim.LastLog,
            PendingClash: sim.PendingClash,
            Cities: sim.Provinces.Cities.Select(c => new CityDto(
                c.Def.Id,
                c.OwnerFaction,
                c.Buildings.Select(b => new BuildingDto(b.Type, b.Level)).ToList(),
                c.BuildQueue.Select(q => new BuildQueueDto(q.Type, q.TurnsRemaining)).ToList(),
                c.RecruitQueue.Select(q => new RecruitQueueDto(q.UnitId, q.TurnsRemaining)).ToList(),
                c.RecentConquestUnrest,
                c.GarrisonHealthRatio,
                c.FortDamage,
                c.IsRepairingFort)).ToList(),
            Provinces: sim.Provinces.Provinces.Select(p => new ProvinceDto(
                p.Def.Id, p.Tax, p.Edict, p.PublicOrder)).ToList(),
            Armies: sim.Armies.Where(a => !a.IsGarrison).Select(a => new ArmyDto(
                a.Id, a.Name, a.Owner, a.PrimaryNation, a.Faction,
                a.SectorId, a.WorldPos.X, a.WorldPos.Z, a.FreeMp, a.CarriedMunitions,
                a.Regiments.Select(r => new RegimentDto(r.UnitId, r.CurrentModels, sim.WasReinforcedThisTurn(r))).ToList(),
                a.Fatigue,
                a.IsEntrenched,
                a.GarrisonedCityId,
                sim.HasRecruitedThisTurn(a))).ToList());

        return JsonSerializer.Serialize(dto, JsonOpts);
    }

    public static CampaignSim LoadFromJson(string json, GameState state)
    {
        var dto = JsonSerializer.Deserialize<CampaignSaveDto>(json, JsonOpts)
            ?? throw new InvalidDataException("Invalid campaign save JSON.");

        var sim = new CampaignSim(state, seedDefaultArmies: false);
        foreach (var c in dto.Cities)
        {
            var cs = sim.Provinces.GetCity(c.Id);
            cs.OwnerFaction = c.OwnerFaction;
            cs.RecentConquestUnrest = Math.Max(0, c.RecentConquestUnrest);
            cs.GarrisonHealthRatio = Math.Clamp(c.GarrisonHealthRatio <= 0f ? 1.0f : c.GarrisonHealthRatio, 0.25f, 1.0f);
            cs.FortDamage = Math.Clamp(c.FortDamage, 0f, 1f);
            cs.IsRepairingFort = c.IsRepairingFort && cs.FortDamage > 0f;
            cs.Buildings.Clear();
            if (c.Buildings is not null)
            {
                foreach (var b in c.Buildings)
                    cs.Buildings.Add(new BuildingInstance(b.Type, Math.Max(1, b.Level)));
            }
            cs.BuildQueue.Clear();
            if (c.BuildQueue is not null)
            {
                foreach (var q in c.BuildQueue)
                    cs.BuildQueue.Add(new BuildQueueItem(q.Type, Math.Max(1, q.TurnsRemaining)));
            }
            cs.RecruitQueue.Clear();
            if (c.RecruitQueue is not null)
            {
                // Older saves can hold the recruits of whoever owned the city before.
                foreach (var q in c.RecruitQueue.Where(q => UnitRoster.Get(q.UnitId).Alliance == cs.OwnerAlliance))
                    cs.RecruitQueue.Add(new RecruitQueueItem(q.UnitId, Math.Max(1, q.TurnsRemaining)));
            }
        }

        foreach (var p in dto.Provinces)
        {
            var ps = sim.Provinces.GetProvince(p.Id);
            ps.Tax = p.Tax;
            ps.Edict = p.Edict;
            ps.PublicOrder = p.PublicOrder;
        }

        foreach (var a in dto.Armies)
        {
            var army = new Army(a.Id, a.Name, a.Owner, a.PrimaryNation, a.SectorId)
            {
                Faction = a.Faction,
                WorldPos = new SectorPoint(a.WorldX, a.WorldZ),
                FreeMp = a.FreeMp,
                CarriedMunitions = a.CarriedMunitions,
            };
            army.RestoreState(a.Fatigue, a.IsEntrenched, a.GarrisonedCityId);
            army.SyncMovementFromFreeMp();
            foreach (var r in a.Regiments)
            {
                var regiment = new Regiment(r.UnitId, r.CurrentModels);
                army.Regiments.Add(regiment);
                if (r.Reinforced) sim.RestoreReinforced(regiment);
            }
            if (a.Recruited) sim.RestoreRecruited(a.Id);
            sim.Armies.Add(army);
        }

        sim.RestoreMeta(dto.IsCampaignOver, dto.Winner, dto.BattlesFought, dto.BattlesWonByPlayer, dto.NextArmyNum, dto.LastLog, dto.PendingClash);
        // Last, so that a save that cannot be read leaves the running campaign as it was.
        state.RestoreBundles(dto.CampaignActive, dto.PlayerAlliance, dto.Turn, dto.EntenteBundle, dto.CentralBundle);
        return sim;
    }

    /// <summary>Writes beside the old save and swaps the two at the end, so a crash half-way leaves the old one whole.</summary>
    public static void SaveToFile(string filePath, GameState state, CampaignSim sim)
    {
        var dir = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        string fresh = filePath + ".tmp";
        using (var file = File.Create(fresh))
        {
            file.Write(System.Text.Encoding.UTF8.GetBytes(ToJson(state, sim)));
            file.Flush(flushToDisk: true);
        }
        File.Move(fresh, filePath, overwrite: true);
    }

    public static CampaignSim LoadFromFile(string filePath, GameState state) =>
        LoadFromJson(File.ReadAllText(filePath), state);
}
