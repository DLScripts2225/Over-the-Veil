namespace OverTheVeil.Battle;

using OverTheVeil.Core;
using OverTheVeil.Magic;

/// <summary>Pure C# real-time-with-pause tactical trench battle simulation.</summary>
public sealed class BattleSim
{
    public const float FieldHalfWidth = 55f;
    public const float FieldHalfDepth = 45f;

    public BattleSetup Setup { get; }
    public List<SquadState> Squads { get; } = new();
    public List<TrenchSegment> Trenches { get; } = new();
    public List<BattleObjective> Objectives { get; } = new();
    public AetherPool Aether { get; } = new();
    public List<ActiveSpellZone> ActiveSpells { get; } = new();
    private readonly Dictionary<(Alliance, string), float> _cooldowns = new();

    public float SpeedMultiplier { get; set; } = 1f; // 0 = paused, 1 = 1x, 2 = 2x
    public float ElapsedTime { get; private set; }
    public bool IsFinished { get; private set; }
    public Alliance? Winner { get; private set; }
    public event Action<ActiveSpellZone>? SpellCast;

    public BattleSim(BattleSetup setup)
    {
        Setup = setup;
        BuildLayout();
        SpawnSide(setup.AttackerAlliance, setup.AttackerRegiments);
        SpawnSide(setup.DefenderAlliance, setup.DefenderRegiments);
    }

    private void BuildLayout()
    {
        // Entente on -Z (south), Central Powers on +Z (north), 2 trench lines per side
        float[] ententeZ = { -28f, -15f };
        float[] cpZ = { 28f, 15f };
        float[] xOffsets = { -22f, 0f, 22f };

        int idx = 0;
        foreach (float z in ententeZ)
            foreach (float x in xOffsets)
                Trenches.Add(new TrenchSegment($"tr_ent_{idx++}", Alliance.Entente, new Vec2(x, z)));

        idx = 0;
        foreach (float z in cpZ)
            foreach (float x in xOffsets)
                Trenches.Add(new TrenchSegment($"tr_cp_{idx++}", Alliance.CentralPowers, new Vec2(x, z)));

        Objectives.Add(new BattleObjective("obj_west", "West Crater", new Vec2(-22f, 0f)));
        Objectives.Add(new BattleObjective("obj_center", "No Man's Land", new Vec2(0f, 0f)));
        Objectives.Add(new BattleObjective("obj_east", "East Redoubt", new Vec2(22f, 0f)));
    }

    private void SpawnSide(Alliance side, IReadOnlyList<BattleRegimentSpec> specs)
    {
        float baseZ = side == Alliance.Entente ? -32f : 32f;
        Vec2 facing = side == Alliance.Entente ? new Vec2(0f, 1f) : new Vec2(0f, -1f);
        int count = specs.Count;

        for (int i = 0; i < count; i++)
        {
            var spec = specs[i];
            var def = UnitRoster.Get(spec.UnitId);
            float spread = (i - (count - 1) * 0.5f) * 12f;
            float z = baseZ + (def.Has(UnitTrait.Artillery) ? (side == Alliance.Entente ? -6f : 6f) : 0f);
            Squads.Add(new SquadState($"{side}_{i}", i, side, def, spec.ModelCount, new Vec2(spread, z), facing));
        }
    }

    public SquadState? GetSquad(string id) => Squads.FirstOrDefault(s => s.Id == id);

    public void IssueMove(string squadId, Vec2 pos, Vec2? facing = null)
    {
        var s = GetSquad(squadId);
        if (s is null || !s.IsCombatEffective) return;
        LeaveTrench(s);
        s.Order = OrderKind.Move;
        s.TargetSquadId = null;
        s.TargetPos = ClampToField(pos);
        if (facing is not null) s.Facing = facing.Value.Normalized();
    }

    public void IssueAttack(string squadId, string targetId)
    {
        var s = GetSquad(squadId);
        var t = GetSquad(targetId);
        if (s is null || t is null || !s.IsCombatEffective || s.Side == t.Side) return;
        LeaveTrench(s);
        s.Order = OrderKind.Attack;
        s.TargetSquadId = targetId;
    }

    public void IssueGarrison(string squadId, string trenchId)
    {
        var s = GetSquad(squadId);
        var tr = Trenches.FirstOrDefault(x => x.Id == trenchId);
        if (s is null || tr is null || !s.IsCombatEffective) return;
        if (tr.OccupantSquadId is not null && tr.OccupantSquadId != s.Id) return;
        LeaveTrench(s);
        s.Order = OrderKind.Garrison;
        s.GarrisonTrenchId = trenchId;
        s.TargetPos = tr.Center;
        tr.OccupantSquadId = s.Id;
    }

    private void LeaveTrench(SquadState s)
    {
        if (s.GarrisonTrenchId is null) return;
        var tr = Trenches.FirstOrDefault(x => x.Id == s.GarrisonTrenchId);
        if (tr is not null && tr.OccupantSquadId == s.Id) tr.OccupantSquadId = null;
        s.GarrisonTrenchId = null;
    }

    public float SpellCooldown(Alliance side, string spellId) =>
        _cooldowns.TryGetValue((side, spellId), out var cd) ? Math.Max(0f, cd) : 0f;

    public bool TryCastSpell(Alliance side, string spellId, Vec2 center)
    {
        if (IsFinished) return false;
        var spell = SpellBook.Get(spellId);
        if (spell.Alliance != side || SpellCooldown(side, spellId) > 0f) return false;
        if (!Aether.TrySpend(side, spell.AetherCost)) return false;

        _cooldowns[(side, spellId)] = spell.Cooldown;
        var zone = new ActiveSpellZone(spellId, side, ClampToField(center), spell.Radius, spell.Duration);
        ActiveSpells.Add(zone);
        ApplyInstantSpell(zone);
        SpellCast?.Invoke(zone);
        return true;
    }

    private void ApplyInstantSpell(ActiveSpellZone zone)
    {
        foreach (var sq in Squads.Where(s => s.Position.DistanceTo(zone.Center) <= zone.Radius))
        {
            bool ally = sq.Side == zone.Caster;
            switch (zone.SpellId)
            {
                case "fr_aegis_sigil" when ally && sq.IsAlive:
                    sq.AegisTimer = Math.Max(sq.AegisTimer, zone.Remaining);
                    break;
                case "fr_solar_flare" when !ally && sq.IsCombatEffective:
                    sq.Suppression = Math.Min(100f, sq.Suppression + 55f);
                    break;
                case "gb_spectral_mist" when ally && sq.IsAlive:
                    sq.ConcealedTimer = Math.Max(sq.ConcealedTimer, zone.Remaining);
                    break;
                case "gb_arc_tempest" when !ally && sq.IsAlive:
                    int lost = sq.ApplyDamage(240f);
                    Aether.OnModelsLost(sq.Side, lost, sq.Def.Has(UnitTrait.MassConscription));
                    sq.Suppression = Math.Min(100f, sq.Suppression + 30f);
                    break;
                case "de_viridian_barrage" when !ally && sq.IsAlive:
                    int vLost = sq.ApplyDamage(160f);
                    Aether.OnModelsLost(sq.Side, vLost, sq.Def.Has(UnitTrait.MassConscription));
                    sq.CorrodedTimer = Math.Max(sq.CorrodedTimer, zone.Remaining);
                    break;
                case "de_iron_hex_surge" when ally && sq.IsAlive:
                    sq.HexSurgeTimer = Math.Max(sq.HexSurgeTimer, zone.Remaining);
                    sq.Suppression = 0f;
                    break;
                case "ah_raise_muddead" when ally && sq.IsAlive:
                    sq.HealModels(Math.Max(2, sq.Def.ModelCount / 4));
                    break;
                case "ah_dread_toll" when !ally && sq.IsCombatEffective && !sq.Def.IsUnbreakable:
                    sq.Morale = Math.Max(0f, sq.Morale - 32f);
                    if (sq.Morale <= 0f) { sq.IsRouted = true; LeaveTrench(sq); }
                    break;
            }
        }
    }

    public void Step(float rawDelta)
    {
        if (IsFinished || SpeedMultiplier <= 0f) return;
        float dt = Math.Min(rawDelta, 0.05f) * SpeedMultiplier;
        ElapsedTime += dt;

        Aether.Tick(dt);
        UpdateSpellsAndTimers(dt);
        RunBasicAi();
        UpdateMovement(dt);
        UpdateCombat(dt);
        UpdateMoraleAndSuppression(dt);
        UpdateObjectives(dt);
        CheckVictory();
    }

    private void UpdateSpellsAndTimers(float dt)
    {
        foreach (var k in _cooldowns.Keys.ToList())
            _cooldowns[k] = Math.Max(0f, _cooldowns[k] - dt);

        foreach (var s in Squads)
        {
            s.AegisTimer = Math.Max(0f, s.AegisTimer - dt);
            s.ConcealedTimer = Math.Max(0f, s.ConcealedTimer - dt);
            s.HexSurgeTimer = Math.Max(0f, s.HexSurgeTimer - dt);
            s.CorrodedTimer = Math.Max(0f, s.CorrodedTimer - dt);
        }

        for (int i = ActiveSpells.Count - 1; i >= 0; i--)
        {
            var z = ActiveSpells[i];
            z.Remaining -= dt;
            if (z.SpellId == "de_viridian_barrage")
            {
                foreach (var sq in Squads.Where(s => s.Side != z.Caster && s.IsAlive && s.Position.DistanceTo(z.Center) <= z.Radius))
                {
                    int lost = sq.ApplyDamage(28f * dt);
                    Aether.OnModelsLost(sq.Side, lost, sq.Def.Has(UnitTrait.MassConscription));
                    sq.CorrodedTimer = Math.Max(sq.CorrodedTimer, 2f);
                }
            }
            if (z.Remaining <= 0f) ActiveSpells.RemoveAt(i);
        }
    }

    private void RunBasicAi()
    {
        var aiSide = Setup.DefenderAlliance == Alliance.CentralPowers ? Alliance.CentralPowers : Setup.AttackerAlliance;
        foreach (var s in Squads.Where(x => x.Side == aiSide && x.IsCombatEffective))
        {
            if (s.Order != OrderKind.Hold) continue;
            var enemy = FindNearestEnemy(s);
            if (enemy is null) continue;
            if (s.Def.Has(UnitTrait.Artillery))
                IssueAttack(s.Id, enemy.Id);
            else
            {
                var openTrench = Trenches.FirstOrDefault(t => t.Side == aiSide && t.OccupantSquadId is null && MathF.Abs(t.Center.Z) < 20f);
                if (openTrench is not null && s.Def.HasRanged && s.Position.DistanceTo(openTrench.Center) < 18f)
                    IssueGarrison(s.Id, openTrench.Id);
                else
                    IssueMove(s.Id, enemy.Position * 0.35f);
            }
        }

        // AI casts an affordable spell on cooldown
        foreach (var sp in SpellBook.ForAlliance(aiSide))
        {
            if (Aether.Get(aiSide) < sp.AetherCost || SpellCooldown(aiSide, sp.Id) > 0f) continue;
            var targetSquad = sp.TargetKind == SpellTargetKind.FriendlyArea
                ? Squads.FirstOrDefault(s => s.Side == aiSide && s.IsCombatEffective)
                : Squads.FirstOrDefault(s => s.Side != aiSide && s.IsCombatEffective);
            if (targetSquad is not null)
            {
                TryCastSpell(aiSide, sp.Id, targetSquad.Position);
                break;
            }
        }
    }

    private void UpdateMovement(float dt)
    {
        foreach (var s in Squads)
        {
            if (s.FireFlashTimer > 0f) s.FireFlashTimer = Math.Max(0f, s.FireFlashTimer - dt);
            if (!s.IsAlive) continue;

            if (s.IsRouted)
            {
                Vec2 retreat = new(s.Position.X, s.Side == Alliance.Entente ? -FieldHalfDepth - 5f : FieldHalfDepth + 5f);
                MoveToward(s, retreat, s.Def.Speed * 1.25f, dt);
                continue;
            }

            if (s.Order == OrderKind.Attack && s.TargetSquadId is not null)
            {
                var target = GetSquad(s.TargetSquadId);
                if (target is null || !target.IsAlive) { s.Order = OrderKind.Hold; continue; }
                float dist = s.Position.DistanceTo(target.Position);
                float desiredRange = s.Def.HasRanged ? s.Def.Range * 0.85f : 2.2f;
                if (dist > desiredRange)
                    MoveToward(s, target.Position, EffectiveSpeed(s), dt);
                else
                    s.Facing = (target.Position - s.Position).Normalized();
            }
            else if (s.Order is OrderKind.Move or OrderKind.Garrison)
            {
                if (s.Position.DistanceTo(s.TargetPos) > 0.35f)
                    MoveToward(s, s.TargetPos, EffectiveSpeed(s), dt);
                else if (s.Order == OrderKind.Move)
                    s.Order = OrderKind.Hold;
            }
        }
    }

    private float EffectiveSpeed(SquadState s)
    {
        float supMult = 1f - 0.55f * (s.Suppression / 100f);
        bool inWireZone = Math.Abs(s.Position.Z) is > 8f and < 12f && !s.Def.Has(UnitTrait.WireCrusher);
        float wireMult = inWireZone ? 0.55f : 1f;
        return Math.Max(0.4f, s.Def.Speed * supMult * wireMult);
    }

    private static void MoveToward(SquadState s, Vec2 dest, float speed, float dt)
    {
        Vec2 diff = dest - s.Position;
        float dist = diff.Length;
        if (dist < 1e-4f) return;
        Vec2 dir = diff * (1f / dist);
        s.Facing = dir;
        float step = Math.Min(dist, speed * dt);
        s.Position += dir * step;
    }

    private void UpdateCombat(float dt)
    {
        foreach (var atk in Squads)
        {
            if (!atk.IsCombatEffective) continue;
            var target = (atk.TargetSquadId is not null ? GetSquad(atk.TargetSquadId) : null) ?? FindNearestEnemy(atk);
            if (target is null || !target.IsAlive) continue;

            float dist = atk.Position.DistanceTo(target.Position);
            float scale = (float)atk.AliveModels / atk.Def.ModelCount;
            float supPenalty = atk.HexSurgeTimer > 0f ? 1f : 1f - 0.5f * (atk.Suppression / 100f);

            // Supernatural aura/buff mitigation
            bool hasAegisAura = Squads.Any(a => a.Side == target.Side && a.IsCombatEffective && a.Def.Has(UnitTrait.AegisAura) && a.Position.DistanceTo(target.Position) < 9f);
            float wardMult = (target.AegisTimer > 0f || hasAegisAura) ? 0.5f : 1f;
            if (target.HexSurgeTimer > 0f || target.Def.Has(UnitTrait.RunicPlate)) wardMult *= 0.75f;
            float concealMult = target.IsConcealed && dist > 10f ? 0.45f : 1f;

            if (dist <= 2.8f)
            {
                float meleeDps = atk.Def.MeleeDps * scale * supPenalty * wardMult;
                int lost = target.ApplyDamage(meleeDps * dt);
                Aether.OnModelsLost(target.Side, lost, target.Def.Has(UnitTrait.MassConscription));
                if (target.HexSurgeTimer <= 0f)
                    target.Suppression = Math.Min(100f, target.Suppression + (atk.Def.Has(UnitTrait.BlindingCharge) ? 24f : 12f) * dt);
                atk.FireFlashTimer = 0.15f;
            }
            else if (atk.Def.HasRanged && dist <= atk.Def.Range)
            {
                bool ap = atk.Def.Has(UnitTrait.ArmorPiercing) || atk.Def.Has(UnitTrait.Artillery) || target.CorrodedTimer > 0f;
                float armorMult = ap ? 1f : 1f - target.Def.Armor / 100f;
                float coverMult = target.IsInTrench && !atk.Def.Has(UnitTrait.Indirect) ? 0.5f : 1f;
                float dps = atk.Def.RangedDps * scale * supPenalty * armorMult * coverMult * wardMult * concealMult;
                int lost = target.ApplyDamage(dps * dt);
                Aether.OnModelsLost(target.Side, lost, target.Def.Has(UnitTrait.MassConscription));

                // ArcConduit chain lightning splash to a second nearby enemy
                if (atk.Def.Has(UnitTrait.ArcConduit))
                {
                    var chain = Squads.FirstOrDefault(e => e.Side == target.Side && e.Id != target.Id && e.IsAlive && e.Position.DistanceTo(target.Position) < 8f);
                    if (chain is not null)
                    {
                        int cLost = chain.ApplyDamage(dps * 0.4f * dt);
                        Aether.OnModelsLost(chain.Side, cLost, chain.Def.Has(UnitTrait.MassConscription));
                    }
                }
                if (atk.Def.Has(UnitTrait.ViridianHazard))
                    target.CorrodedTimer = Math.Max(target.CorrodedTimer, 3f);

                if (target.HexSurgeTimer <= 0f)
                {
                    float supGain = atk.Def.Has(UnitTrait.HeavySuppression) || atk.Def.Has(UnitTrait.Artillery) ? 18f : 7f;
                    target.Suppression = Math.Min(100f, target.Suppression + supGain * (target.IsInTrench ? 0.5f : 1f) * dt);
                }
                atk.FireFlashTimer = 0.2f;
            }
        }
    }

    private void UpdateMoraleAndSuppression(float dt)
    {
        foreach (var s in Squads)
        {
            if (!s.IsAlive) continue;
            s.Suppression = Math.Max(0f, s.Suppression - 8f * dt);
            if (s.Def.IsUnbreakable || s.IsRouted) continue;

            float drain = s.Suppression * 0.06f;
            foreach (var enemy in Squads)
            {
                if (enemy.Side == s.Side || !enemy.IsCombatEffective) continue;
                float d = s.Position.DistanceTo(enemy.Position);
                if (d < 10f && (enemy.Def.Has(UnitTrait.Dread) || enemy.Def.Has(UnitTrait.Terror)))
                    drain += enemy.Def.Has(UnitTrait.Terror) ? 6f : 3.5f;
            }

            float recovery = s.IsInTrench ? 3.5f : 1.5f;
            s.Morale = Math.Clamp(s.Morale + (recovery - drain) * dt, 0f, s.Def.Morale);
            if (s.Morale <= 0f)
            {
                s.IsRouted = true;
                LeaveTrench(s);
            }
        }
    }

    private void UpdateObjectives(float dt)
    {
        foreach (var obj in Objectives)
        {
            int ent = Squads.Count(s => s.Side == Alliance.Entente && s.IsCombatEffective && s.Position.DistanceTo(obj.Position) < 8f);
            int cp = Squads.Count(s => s.Side == Alliance.CentralPowers && s.IsCombatEffective && s.Position.DistanceTo(obj.Position) < 8f);
            if (ent > cp) obj.CaptureProgress = Math.Min(1f, obj.CaptureProgress + 0.25f * dt);
            else if (cp > ent) obj.CaptureProgress = Math.Max(-1f, obj.CaptureProgress - 0.25f * dt);

            if (obj.CaptureProgress >= 0.99f) obj.Controller = Alliance.Entente;
            else if (obj.CaptureProgress <= -0.99f) obj.Controller = Alliance.CentralPowers;
        }
    }

    private void CheckVictory()
    {
        bool atkAlive = Squads.Any(s => s.Side == Setup.AttackerAlliance && s.IsCombatEffective);
        bool defAlive = Squads.Any(s => s.Side == Setup.DefenderAlliance && s.IsCombatEffective);
        if (!atkAlive || !defAlive)
        {
            IsFinished = true;
            Winner = atkAlive ? Setup.AttackerAlliance : Setup.DefenderAlliance;
        }
    }

    public BattleOutcome BuildOutcome()
    {
        var atkSurv = Squads.Where(s => s.Side == Setup.AttackerAlliance).OrderBy(s => s.SpecIndex).Select(s => s.AliveModels).ToList();
        var defSurv = Squads.Where(s => s.Side == Setup.DefenderAlliance).OrderBy(s => s.SpecIndex).Select(s => s.AliveModels).ToList();
        return new BattleOutcome(Winner == Setup.AttackerAlliance, atkSurv, defSurv);
    }

    private SquadState? FindNearestEnemy(SquadState s) => Squads
        .Where(e => e.Side != s.Side && e.IsAlive)
        .OrderBy(e => s.Position.DistanceTo(e.Position))
        .FirstOrDefault();

    private static Vec2 ClampToField(Vec2 p) =>
        new(Math.Clamp(p.X, -FieldHalfWidth, FieldHalfWidth), Math.Clamp(p.Z, -FieldHalfDepth, FieldHalfDepth));
}
