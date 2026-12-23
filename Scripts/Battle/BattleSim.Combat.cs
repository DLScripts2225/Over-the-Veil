namespace OverTheVeil.Battle;

using OverTheVeil.Core;
using OverTheVeil.Magic;

// Cover, craters, target finding and damage.
public sealed partial class BattleSim
{
    public void RegisterDynamicCrater(float x, float z, float radius, float depth, bool heavyShell = false)
    {
        if (DynamicCraters.Count >= TerrainField.MaxDynamicCraters)
            DynamicCraters.RemoveAt(0);
        DynamicCraters.Add(new DynamicCraterEntry(x, z, radius, depth));
        CraterSpawned?.Invoke(x, z, radius, depth);
        FellTrees(x, z, radius);
        ShellWire(x, z, radius);
        ShellStructures(x, z, radius, heavyShell);
    }

    public bool IsInAnyCrater(float x, float z)
    {
        if (TerrainField.IsInCrater(x, z)) return true;
        for (int i = 0; i < DynamicCraters.Count; i++)
        {
            var c = DynamicCraters[i];
            float dx = x - c.X, dz = z - c.Z;
            if (dx * dx + dz * dz <= c.Radius * c.Radius) return true;
        }
        return false;
    }

    public CoverState EvaluateCoverFor(SquadState sq)
    {
        if (sq.IsDiggingHastyTrench) return CoverState.Open;
        if (sq.HasGarrisonOrder && sq.Position.DistanceTo(sq.TargetPos) <= 2.2f)
        {
            for (int i = 0; i < Trenches.Count; i++)
            {
                var tr = Trenches[i];
                if (tr.Id == sq.GarrisonTrenchId && !tr.IsDestroyed)
                    return tr.Pillbox is { } box ? box.Stage >= StructureStage.Breached ? CoverState.BreachedPillbox : CoverState.Pillbox
                        : tr.IsHasty ? CoverState.HastyTrench : CoverState.Trench;
            }
        }
        if (IsInAnyCrater(sq.Position.X, sq.Position.Z) || IsInRubble(sq.Position)) return CoverState.Crater;
        return CoverState.Open;
    }

    public static CoverState EvaluateCover(SquadState sq)
    {
        if (sq.IsDiggingHastyTrench) return CoverState.Open;
        if (sq.HasGarrisonOrder && sq.Position.DistanceTo(sq.TargetPos) <= 2.2f) return CoverState.Trench;
        if (TerrainField.IsInCrater(sq.Position.X, sq.Position.Z)) return CoverState.Crater;
        return CoverState.Open;
    }

    public static (float DamageMult, float SuppressionMult) ArtilleryCoverMultipliers(CoverState cover, bool directHit = false, BattleRulesConfig? rules = null) =>
        cover switch
        {
            CoverState.Pillbox => directHit ? (0.12f, 0.45f) : (0.08f, 0.30f),
            CoverState.BreachedPillbox => directHit ? (0.45f, 0.60f) : (0.25f, 0.45f),
            CoverState.Trench => directHit ? (0.45f, 0.60f) : (0.30f, 0.50f), // -70% dmg, -50% sup (direct still reduced)
            CoverState.HastyTrench => directHit
                ? (0.95f, 0.95f)
                : (rules?.HastyTrenchArtilleryDamageMult ?? 0.80f, rules?.HastyTrenchArtillerySuppressionMult ?? 0.85f),
            CoverState.Crater => (0.50f, 0.65f), // -50% dmg, -35% sup
            _ => (1.0f, 1.0f),
        };

    private void UpdateCoverStates()
    {
        foreach (var sq in Squads)
        {
            sq.CurrentCover = EvaluateCoverFor(sq);
            sq.IsInWoods = IsInWoods(sq.Position);
            sq.IsByWalls = IsByWalls(sq.Position);
        }
    }

    /// <summary>Ground and forts worth fighting for: garrisoned defenders take less and deal more, by the same terrain and fort values the campaign odds use.</summary>
    private float DefenseMult(SquadState atk, SquadState target)
    {
        float k = 1f + DefenseBonus;
        if (target.Side == Setup.DefenderAlliance && target.Position.Z * DefenderSign > 8f) return 1f / k;
        if (atk.Side == Setup.DefenderAlliance && atk.Position.Z * DefenderSign > 8f) return k;
        return 1f;
    }
    private float TiredMult(SquadState s) => (s.Side == Setup.AttackerAlliance ? Setup.AttackerFatigue : Setup.DefenderFatigue) switch
    {
        BattleFatigueTier.Winded => Rules.WindedDamageMult,
        BattleFatigueTier.Exhausted => Rules.ExhaustedDamageMult,
        _ => 1f,
    };
    private float DefenderSign => Setup.DefenderAlliance == Alliance.Entente ? -1f : 1f;
    private float DefenseBonus => Rules.FortBonusScale * 0.12f * (Setup.DefenderFortLevel + (Setup.DefenderEntrenched ? 1 : 0))
        + Rules.TerrainBonusScale * (Setup.TerrainType switch { "mountain" => 0.18f, "hills" => 0.10f, "river" => 0.08f, "forest" => 0.06f, _ => 0f });

    private void UpdateCombat(float dt)
    {
        foreach (var atk in Squads)
        {
            if (!atk.IsCombatEffective || atk.BuriedTimer > 0f) continue;
            var target = (atk.TargetSquadId is not null ? GetSquad(atk.TargetSquadId) : null) ?? FindNearestEnemy(atk);
            if (target is not null && atk.Def.HasRanged && !atk.Def.Has(UnitTrait.Artillery)
                && (!target.IsAlive || atk.Position.DistanceTo(target.Position) > atk.Def.Range))
                target = FindNearestEnemy(atk);
            if (target is null || !target.IsAlive) continue;

            float dist = atk.Position.DistanceTo(target.Position);
            // Men halted or in a trench turn to face whoever they are fighting, so a flank shot means a second enemy, not a stale facing.
            if (atk.IsStationary && dist <= MathF.Max(atk.Def.Range, 12f))
                TurnToward(atk, (target.Position - atk.Position).Normalized(), dt * Rules.GarrisonTurnRate / 4.5f);
            float scale = (float)atk.AliveModels / atk.Def.ModelCount;
            float supPenalty = (atk.HexSurgeTimer > 0f ? 1f : 1f - 0.5f * (atk.Suppression / 100f)) * TiredMult(atk);

            // Supernatural aura/buff & trait mitigation (HexSurge now stacks with RunicPlate)
            bool hasAegisAura = false;
            for (int j = 0; j < Squads.Count; j++)
            {
                var a = Squads[j];
                if (a.Side != target.Side || !a.IsCombatEffective || !a.Def.Has(UnitTrait.AegisAura)) continue;
                float adx = a.Position.X - target.Position.X;
                float adz = a.Position.Z - target.Position.Z;
                if (adx * adx + adz * adz < 81f)
                {
                    hasAegisAura = true;
                    break;
                }
            }
            float wardMult = (target.AegisTimer > 0f || hasAegisAura) ? 0.5f : 1f;
            if (target.Def.Has(UnitTrait.RunicPlate)) wardMult *= 0.75f;
            if (target.HexSurgeTimer > 0f) wardMult *= Rules.HexSurgeDamageMult;
            if (target.Def.Has(UnitTrait.Elan) && target.IsInTrench) wardMult *= 0.75f;
            if (target.Def.Has(UnitTrait.DreadUndying)) wardMult *= 0.85f;
            bool inMist = target.ConcealedTimer > 0f && dist > 10f;
            float concealMult = inMist ? Rules.MistRifleDamageMult : target.IsConcealed && dist > 10f ? 0.45f : 1f;

            // Directional flanking: frontDot < 0.25 = flank, < -0.35 = rear
            var dirToAtk = (atk.Position - target.Position).Normalized();
            float frontDot = target.Facing.X * dirToAtk.X + target.Facing.Z * dirToAtk.Z;
            bool inPillbox = target.CurrentCover is CoverState.Pillbox or CoverState.BreachedPillbox; // walls and slits on every side
            bool isRear = !inPillbox && frontDot < -0.35f;
            bool isFlank = !inPillbox && !isRear && frontDot < 0.25f;
            float flankDmgMult = isRear ? 1.35f : (isFlank ? 1.20f : 1f);
            float blindMult = atk.BlindedTimer > 0f ? 0.55f : 1f;

            if (dist <= MeleeReach(target))
            {
                float elanMult = atk.Def.Has(UnitTrait.Elan) ? 1.25f : 1f;
                float chargeMult = atk.Stance == UnitStance.Charge ? 1.30f : 1f;
                float colossusMult = (atk.Def.Has(UnitTrait.ColossusTerror) && target.Def.Has(UnitTrait.Armored)) ? 1.25f : 1f;
                if (atk.Def.Has(UnitTrait.ColossusTerror) && target.IsInTrench) DamageTrench(target.GarrisonTrenchId, dt / 5f); // about five seconds to flatten one

                float parapetMult = target.CurrentCover switch
                {
                    CoverState.Pillbox => 0.45f,
                    CoverState.Trench or CoverState.BreachedPillbox => 0.65f,
                    CoverState.HastyTrench => 0.85f,
                    _ => 1f,
                };
                float meleeDps = DefenseMult(atk, target) * atk.Def.MeleeDps * scale * supPenalty * wardMult * elanMult * chargeMult * colossusMult * flankDmgMult * parapetMult;
                int lost = target.ApplyDamage(meleeDps * dt);
                OnModelsLost(target, lost);
                if (target.HexSurgeTimer <= 0f)
                    target.Suppression = Math.Min(100f, target.Suppression + (atk.Def.Has(UnitTrait.BlindingCharge) ? 24f : 12f) * dt);
                atk.FireFlashTimer = 0.15f;
                atk.LastFireTargetId = target.Id;
                atk.LastFireWasMelee = true;
            }
            else if (atk.Def.HasRanged && !atk.Def.Has(UnitTrait.Artillery) && dist <= atk.Def.Range && atk.Stance != UnitStance.HoldFire && !(atk.IsDiggingHastyTrench && atk.Position.DistanceTo(atk.DigTargetPos) <= 1.8f))
            {
                bool ap = atk.Def.Has(UnitTrait.ArmorPiercing) || target.CorrodedTimer > 0f;
                float armorMult = ap ? 1f : 1f - target.Def.Armor / 100f;
                bool ignoresCover = !inPillbox && (isFlank || isRear
                    || atk.Def.Has(UnitTrait.Indirect)
                    || atk.Def.Has(UnitTrait.HighArcBombard)
                    || (atk.Def.Has(UnitTrait.TrenchRaiders) && dist <= 7f));
                float coverMult = 1f;
                if (!ignoresCover)
                {
                    if (target.CurrentCover == CoverState.Pillbox) coverMult = 0.22f;
                    else if (target.CurrentCover is CoverState.Trench or CoverState.BreachedPillbox) coverMult = 0.35f;
                    else if (target.CurrentCover == CoverState.HastyTrench) coverMult = Rules.HastyTrenchRifleDamageMult;
                    else if (target.CurrentCover == CoverState.Crater) coverMult = 0.68f;
                    if (target.IsInGunPit) coverMult = MathF.Min(coverMult, Rules.GunPitDamageMult);
                }
                coverMult *= PostureRifleMult(target);
                if (!atk.Def.Has(UnitTrait.Indirect) && !atk.Def.Has(UnitTrait.HighArcBombard)) coverMult *= WoodsRifleMult(target);

                bool obscured = Artillery.IsObscuredBySmoke(atk.Position, target.Position);
                if (!obscured)
                {
                    for (int j = 0; j < ActiveSpells.Count; j++)
                    {
                        var z = ActiveSpells[j];
                        if (z.SpellId != "gb_spectral_mist" || z.Caster == atk.Side) continue;
                        float mdx = target.Position.X - z.Center.X;
                        float mdz = target.Position.Z - z.Center.Z;
                        if (mdx * mdx + mdz * mdz <= z.Radius * z.Radius)
                        {
                            obscured = true;
                            break;
                        }
                    }
                }
                bool defenderInSmoke = IsDefendingInSmoke(atk, target);
                float smokeMult = !obscured ? 1f : (defenderInSmoke ? 0.20f : 0.85f);
                float bombardMult = (atk.Def.Has(UnitTrait.HighArcBombard) && target.IsInTrench && !inPillbox) ? 1.20f : 1f;
                float rapidMult = atk.Def.Has(UnitTrait.RapidFire) ? 1.25f : 1f;
                float madMinuteMult = (atk.Def.Has(UnitTrait.MadMinute) && (atk.IsStationary || atk.IsInTrench)) ? 1.35f : 1f;
                float volleyMult = (atk.Def.Has(UnitTrait.DisciplinedVolley) && atk.IsStationary && atk.Suppression < 30f) ? 1.20f : 1f;
                bool bracedInTrench = atk.CurrentCover is CoverState.Trench or CoverState.Pillbox or CoverState.BreachedPillbox && atk.IsStationary;
                float bracedFireMult = bracedInTrench ? 1.15f : 1f;
                float moveFireMult = (!atk.IsStationary && !atk.Def.Has(UnitTrait.Armored)) ? 0.72f : 1f;
                float dps = DefenseMult(atk, target) * atk.Def.RangedDps * scale * supPenalty * armorMult * coverMult * wardMult * concealMult * smokeMult * bombardMult * rapidMult * madMinuteMult * volleyMult * bracedFireMult * moveFireMult * flankDmgMult * blindMult;
                int lost = target.ApplyDamage(dps * dt);
                OnModelsLost(target, lost);

                if ((isFlank || isRear) && !target.Def.IsUnbreakable && !target.IsRouted)
                {
                    float flankShock = (isRear ? 15f : 8f) * (target.Def.Has(UnitTrait.FierceResolve) ? 0.65f : 1f);
                    target.Morale = Math.Max(0f, target.Morale - flankShock * dt);
                    if (target.Morale <= 0f) { target.IsRouted = true; CancelDigHastyTrench(target); LeaveTrench(target); }
                }

                // The landship's six-pounders fire straight into the slits: it is what the Entente has against concrete.
                if (inPillbox && atk.Def.Has(UnitTrait.TrenchCrosser) && atk.Def.Has(UnitTrait.Armored)) DamageTrench(target.GarrisonTrenchId, dt / 12f);

                // FortressBreaker: destroys trench cover, shocks morale, 45% AoE splash within 8m
                if (atk.Def.Has(UnitTrait.FortressBreaker))
                {
                    if (inPillbox) DamageTrench(target.GarrisonTrenchId, dt / 4f);
                    else if (target.IsInTrench) DestroyTrench(target.GarrisonTrenchId);
                    if (!target.Def.IsUnbreakable && !target.IsRouted)
                    {
                        target.Morale = Math.Max(0f, target.Morale - 14f * dt);
                        if (target.Morale <= 0f) { target.IsRouted = true; CancelDigHastyTrench(target); LeaveTrench(target); }
                    }
                    for (int j = 0; j < Squads.Count; j++)
                    {
                        var splash = Squads[j];
                        if (splash.Side != target.Side || splash.Id == target.Id || !splash.IsAlive) continue;
                        float sdx = splash.Position.X - target.Position.X;
                        float sdz = splash.Position.Z - target.Position.Z;
                        if (sdx * sdx + sdz * sdz > 64f) continue;
                        int sLost = splash.ApplyDamage(dps * 0.45f * dt);
                        OnModelsLost(splash, sLost);
                    }
                }

                // ArcConduit chain lightning splash to a second nearby enemy
                if (atk.Def.Has(UnitTrait.ArcConduit))
                {
                    SquadState? chain = null;
                    for (int j = 0; j < Squads.Count; j++)
                    {
                        var e = Squads[j];
                        if (e.Side != target.Side || e.Id == target.Id || !e.IsAlive) continue;
                        float cdx = e.Position.X - target.Position.X;
                        float cdz = e.Position.Z - target.Position.Z;
                        if (cdx * cdx + cdz * cdz < 64f)
                        {
                            chain = e;
                            break;
                        }
                    }
                    if (chain is not null)
                    {
                        int cLost = chain.ApplyDamage(dps * 0.4f * dt);
                        OnModelsLost(chain, cLost);
                    }
                }
                if (atk.Def.Has(UnitTrait.ViridianHazard))
                    target.CorrodedTimer = Math.Max(target.CorrodedTimer, 3f);

                if (target.HexSurgeTimer <= 0f)
                {
                    float supGain = atk.Def.Has(UnitTrait.HeavySuppression) || atk.Def.Has(UnitTrait.Artillery) ? 28f : 14f;
                    supGain *= Rules.SuppressionScale;
                    if (atk.Def.Has(UnitTrait.RapidFire)) supGain *= 1.5f;
                    if (bracedInTrench) supGain *= atk.Def.Has(UnitTrait.HeavySuppression) ? Rules.MachineGunNestSuppression : 1.25f;
                    if (defenderInSmoke) supGain *= 0.25f;
                    if (target.AegisTimer > 0f || hasAegisAura) supGain *= Rules.WardSuppressionMult;
                    if (inMist) supGain *= Rules.MistSuppressionMult;
                    float targetSupMult = target.CurrentCover switch
                    {
                        CoverState.Pillbox => 0.28f,
                        CoverState.Trench or CoverState.BreachedPillbox => 0.40f,
                        CoverState.HastyTrench => 0.62f,
                        CoverState.Crater => 0.72f,
                        _ => 1f,
                    };
                    bool targetInWire = !(target.Def.Has(UnitTrait.WireCrusher) || target.Def.Has(UnitTrait.ColossusTerror))
                        && Layout.IsInWire(target.Position.X, target.Position.Z);
                    if (targetInWire) targetSupMult *= 1.20f;
                    target.Suppression = Math.Min(100f, target.Suppression + supGain * targetSupMult * dt);
                }
                atk.FireFlashTimer = 0.2f;
                atk.LastFireTargetId = target.Id;
                atk.LastFireWasMelee = false;
            }
        }
    }

    public bool IsDefendingInSmoke(SquadState shooter, SquadState target) =>
        Artillery.IsObscuredBySmoke(shooter.Position, target.Position) &&
        (shooter.Side == Setup.DefenderAlliance || (shooter.IsInTrench && !target.IsInTrench));

    private SquadState? FindNearestEnemy(SquadState s)
    {
        SquadState? best = null;
        float minDistSq = float.MaxValue;
        for (int i = 0; i < Squads.Count; i++)
        {
            var e = Squads[i];
            if (e.Side == s.Side || !e.IsAlive) continue;
            float dx = s.Position.X - e.Position.X;
            float dz = s.Position.Z - e.Position.Z;
            float distSq = dx * dx + dz * dz;
            if (distSq >= minDistSq) continue;
            if (distSq > 196f && IsDefendingInSmoke(s, e)) continue;
            minDistSq = distSq;
            best = e;
        }
        return best;
    }
}
