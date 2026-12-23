namespace OverTheVeil.Battle;

using OverTheVeil.Core;
using OverTheVeil.Magic;

// Building the field, spawning both sides and calling up reserves.
public sealed partial class BattleSim
{
    private void InitializeAssaultMomentum(IReadOnlyList<BattleRegimentSpec> attackerSpecs)
    {
        float totalWeight = 0f;
        foreach (var spec in attackerSpecs)
        {
            var def = UnitRoster.Get(spec.UnitId);
            float ratio = Math.Clamp((float)spec.ModelCount / Math.Max(1, def.ModelCount), 0.1f, 1f);
            totalWeight += ratio * Rules.MomentumPerRegiment;
        }
        StartingAssaultMomentum = Math.Max(Rules.MinStartingMomentum, totalWeight);
        AssaultMomentum = StartingAssaultMomentum;
    }

    private void SeedReserves(Alliance side, IReadOnlyList<BattleRegimentSpec> specs, IReadOnlyList<BattleRegimentSpec>? explicitReserves)
    {
        if (explicitReserves is not null)
        {
            for (int i = 0; i < explicitReserves.Count; i++)
                Reserves.Add(new ReserveEntry($"res_{side}_{i}", side, explicitReserves[i].UnitId, explicitReserves[i].ModelCount));
            return;
        }

        // Default Fixed-Army model: do not synthesize phantom reserves unlinked to campaign armies.
        if (!Rules.AllowSyntheticReserves)
            return;

        var nonArtillery = specs
            .Select(s => (Spec: s, Def: UnitRoster.Get(s.UnitId)))
            .Where(x => !x.Def.Has(UnitTrait.Artillery))
            .ToList();

        if (nonArtillery.Count == 0)
        {
            var fallbackNation = NationInfo.NationsOf(side).First();
            var fallbackUnit = UnitRoster.ForNation(fallbackNation).First(u => !u.Has(UnitTrait.Artillery));
            nonArtillery.Add((new BattleRegimentSpec(fallbackUnit.Id, fallbackUnit.ModelCount), fallbackUnit));
        }

        int reserveCount = Math.Clamp(nonArtillery.Count, 2, 4);
        for (int i = 0; i < reserveCount; i++)
        {
            var pick = nonArtillery[i % nonArtillery.Count];
            Reserves.Add(new ReserveEntry($"res_{side}_{i}", side, pick.Spec.UnitId, pick.Def.ModelCount));
        }
    }

    public float GetReserveCooldown(Alliance side) =>
        _reserveCooldowns.TryGetValue(side, out float cd) ? Math.Max(0f, cd) : 0f;

    public SquadState? TryDeployReserve(Alliance side, string reserveId, Vec2? rallyPos = null)
    {
        if (IsFinished) return null;
        if (GetReserveCooldown(side) > 0f) return null;

        var entry = Reserves.FirstOrDefault(r => r.Id == reserveId && r.Side == side && !r.Deployed);
        if (entry is null) return null;

        entry.Deployed = true;
        _reserveCooldowns[side] = ReserveMobilizationCooldown;

        int deployedIdx = Reserves.Count(r => r.Side == side && r.Deployed) - 1;
        float spawnX = Math.Clamp(((deployedIdx % 4) - 1.5f) * 14f, -34f, 34f);
        float spawnZ = side == Alliance.Entente ? -42f : 42f;
        Vec2 spawnPos = new(spawnX, spawnZ);
        Vec2 facing = side == Alliance.Entente ? new Vec2(0f, 1f) : new Vec2(0f, -1f);

        var def = UnitRoster.Get(entry.UnitId);
        var sq = new SquadState($"res_sq_{side}_{deployedIdx}_{Squads.Count}", -1, side, def, entry.ModelCount, spawnPos, facing);
        Vec2 dest = rallyPos ?? new Vec2(spawnX, side == Alliance.Entente ? -28f : 28f);
        sq.Order = OrderKind.Move;
        sq.TargetPos = ClampToField(dest);
        sq.CurrentCover = EvaluateCover(sq);

        AddSquad(sq);
        entry.Squad = sq;
        ReinforcementDeployed?.Invoke(sq);
        return sq;
    }

    private void BuildLayout()
    {
        Layout = BattlefieldLayout.Generate(
            Setup.BattleSeed,
            Setup.SectorId,
            Setup.TerrainType,
            Setup.DefenderFortLevel + (Setup.DefenderEntrenched ? 1 : 0),
            Setup.DefenderAlliance);
        TerrainField.ApplyLayout(Layout);
        Trees = BattleTrees.Plant(Layout);
        BuildWire();

        int idx = 0;
        foreach (var g in Layout.Garrisons)
            Trenches.Add(new TrenchSegment(g.Id, g.Side, g.Center, g.HalfWidth));

        // Campaign fort/entrenchment continuity: add forward reinforced redoubts for defender
        int effectiveFort = Setup.DefenderFortLevel + (Setup.DefenderEntrenched ? 1 : 0);
        if (effectiveFort > 0)
        {
            float defZ = Setup.DefenderAlliance == Alliance.Entente ? -10f : 10f;
            float[] fortX = effectiveFort >= 2 ? new[] { -12f, 12f } : new[] { 0f };
            foreach (float fx in fortX)
                Trenches.Add(new TrenchSegment($"tr_fort_{idx++}", Setup.DefenderAlliance, new Vec2(fx, defZ), 7.5f));
        }

        BuildStructures();

        // Campaign terrain continuity: add battle-specific craters/cover zones
        if (Setup.TerrainType is "hills" or "mountain")
        {
            DynamicCraters.Add(new DynamicCraterEntry(-12f, -4f, 4.2f, 0.35f));
            DynamicCraters.Add(new DynamicCraterEntry(14f, 5f, 4.0f, 0.35f));
        }
        else if (Setup.TerrainType == "forest")
        {
            DynamicCraters.Add(new DynamicCraterEntry(-8f, 3f, 5.0f, 0.2f));
            DynamicCraters.Add(new DynamicCraterEntry(8f, -3f, 5.0f, 0.2f));
        }

        foreach (var o in Layout.Objectives)
            Objectives.Add(new BattleObjective(o.Id, o.Name, o.Position, o.Kind, Setup.DefenderAlliance));
    }

    private void SpawnSide(Alliance side, IReadOnlyList<BattleRegimentSpec> specs, BattleFatigueTier fatigue = BattleFatigueTier.Fresh, bool isDefender = false)
    {
        float sideSign = side == Alliance.Entente ? -1f : 1f;
        Vec2 facing = side == Alliance.Entente ? new Vec2(0f, 1f) : new Vec2(0f, -1f);
        int count = specs.Count;
        var all = WithEscorts(specs);

        float moralePenalty = fatigue switch
        {
            BattleFatigueTier.Winded => 12f,
            BattleFatigueTier.Exhausted => 25f,
            _ => 0f,
        };

        if (isDefender)
        {
            // Order defender trenches: front sector trenches first (West, Center, East), then rear/Command/fort trenches.
            var frontObjs = Objectives.Where(o => o.Kind == ObjectiveKind.FrontSector).ToList();
            var cmdObj = Objectives.FirstOrDefault(o => o.Kind == ObjectiveKind.CommandTrench);
            var sideTrenches = Trenches.Where(t => t.Side == side && !t.IsDestroyed).ToList();
            var orderedTrenches = new List<TrenchSegment>();
            foreach (var obj in frontObjs)
            {
                var nearest = sideTrenches
                    .Where(t => !orderedTrenches.Contains(t))
                    .OrderBy(t => t.Center.DistanceTo(obj.Position))
                    .FirstOrDefault();
                if (nearest is not null) orderedTrenches.Add(nearest);
            }
            if (cmdObj is not null)
            {
                var cmdTrench = sideTrenches
                    .Where(t => !orderedTrenches.Contains(t))
                    .OrderBy(t => t.Center.DistanceTo(cmdObj.Position))
                    .FirstOrDefault();
                if (cmdTrench is not null) orderedTrenches.Add(cmdTrench);
            }
            foreach (var t in sideTrenches.OrderBy(t => t.IsPillbox ? 0 : 1)) // pillboxes before the reserve trenches
            {
                if (!orderedTrenches.Contains(t)) orderedTrenches.Add(t);
            }

            int supportIdx = 0;
            int artIdx = 0;
            float rearBaseZ = sideSign * 36f;
            float supportBaseZ = sideSign * 22f;

            for (int i = 0; i < all.Count; i++)
            {
                var spec = all[i];
                var def = UnitRoster.Get(spec.UnitId);
                bool canGarrison = def.CanGarrison;
                SquadState sq;
                if (canGarrison && orderedTrenches.Find(t => t.Suits(def)) is { } tr)
                {
                    orderedTrenches.Remove(tr);
                    sq = new SquadState($"{side}_{i}", i < count ? i : -1, side, def, spec.ModelCount, tr.Center, facing)
                    {
                        Order = OrderKind.Garrison,
                        GarrisonTrenchId = tr.Id,
                        IsGarrisoned = true,
                        TargetPos = tr.Center,
                        CurrentCover = tr.IsPillbox ? CoverState.Pillbox : CoverState.Trench,
                    };
                    tr.OccupantSquadId = sq.Id;
                }
                else if (def.Has(UnitTrait.Artillery))
                {
                    float x = (artIdx++ - 0.5f) * 14f;
                    sq = new SquadState($"{side}_{i}", i < count ? i : -1, side, def, spec.ModelCount, ClampToField(new Vec2(x, rearBaseZ)), facing);
                }
                else
                {
                    float x = (supportIdx++ - 0.5f) * 14f;
                    sq = new SquadState($"{side}_{i}", i < count ? i : -1, side, def, spec.ModelCount, ClampToField(new Vec2(x, supportBaseZ)), facing);
                }
                if (!def.IsUnbreakable && moralePenalty > 0f)
                    sq.Morale = Math.Max(20f, sq.Morale - moralePenalty);
                sq.IsEscort = i >= count;
                AddSquad(sq);
            }
            return;
        }

        // Attacker staging deployment across No Man's Land
        float baseZ = sideSign * 26f;
        var guns = Enumerable.Range(0, count).Where(i => EscortFor(specs[i], Rules) is not null).ToList();
        for (int i = 0; i < all.Count; i++)
        {
            var spec = all[i];
            var def = UnitRoster.Get(spec.UnitId);
            int place = i < count ? i : guns[i - count]; // an escort stands in front of its battery
            float spread = (place - (count - 1) * 0.5f) * 12f;
            float z = baseZ + (def.Has(UnitTrait.Artillery) ? sideSign * 10f : 0f);
            var sq = new SquadState($"{side}_{i}", i < count ? i : -1, side, def, spec.ModelCount, ClampToField(new Vec2(spread, z)), facing);
            if (!def.IsUnbreakable && moralePenalty > 0f)
                sq.Morale = Math.Max(20f, sq.Morale - moralePenalty);
            sq.IsEscort = i >= count;
            AddSquad(sq);
        }
    }

    private void AddSquad(SquadState sq)
    {
        if (sq.Side == Setup.AttackerAlliance && CarriesSmoke(sq.Def)) sq.SmokeCharges = Rules.SquadSmokeCharges;
        Squads.Add(sq);
        _squadsById[sq.Id] = sq;
    }
}
