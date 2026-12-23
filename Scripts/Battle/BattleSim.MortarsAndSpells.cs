namespace OverTheVeil.Battle;

using OverTheVeil.Core;
using OverTheVeil.Magic;

// Frontline mortars, spell casting, active spell zones and cooldown timers.
public sealed partial class BattleSim
{
    public bool TryOrderSquadMortar(string squadId, SquadMortarKind kind, Vec2 targetPos)
    {
        if (IsFinished || kind == SquadMortarKind.None) return false;
        var sq = GetSquad(squadId);
        if (sq is null || !sq.IsCombatEffective || !sq.HasFrontlineMortar) return false;
        if (sq.MortarCooldown > 0f) return false;
        int ammo = kind == SquadMortarKind.HighExplosive ? sq.HeMortarAmmo : sq.SmokeMortarAmmo;
        if (ammo <= 0) return false;

        var clamped = ClampToField(targetPos);
        if (sq.Position.DistanceTo(clamped) > FrontlineMortarRange) return false;

        if (IsPaused)
        {
            sq.PendingMortar = new QueuedMortarOrder(kind, clamped);
            return true;
        }

        ExecuteSquadMortar(sq, kind, clamped);
        return true;
    }

    private void ExecuteSquadMortar(SquadState sq, SquadMortarKind kind, Vec2 target)
    {
        if (kind == SquadMortarKind.HighExplosive)
        {
            if (sq.HeMortarAmmo <= 0) return;
            sq.HeMortarAmmo--;
            sq.MortarCooldown = FrontlineMortarCooldown;
            const float radius = 5.2f;
            const float flightTime = 1.15f;
            PendingMortarImpacts.Add(new PendingMortarImpact(target, kind, flightTime, radius));
            ImpactTelegraphed?.Invoke(target, radius, flightTime, false);
        }
        else if (kind == SquadMortarKind.Smoke)
        {
            if (sq.SmokeMortarAmmo <= 0) return;
            sq.SmokeMortarAmmo--;
            sq.MortarCooldown = FrontlineMortarCooldown;
            Artillery.SpawnSmokeCloud(target, 9.5f, 18f, sq.Side);
        }

        SquadMortarFired?.Invoke(sq.Position, target, kind);
    }

    private void StepPendingMortars(float dt)
    {
        for (int i = PendingMortarImpacts.Count - 1; i >= 0; i--)
        {
            var m = PendingMortarImpacts[i];
            var next = m with { Remaining = m.Remaining - dt };
            if (next.Remaining <= 0f)
            {
                PendingMortarImpacts.RemoveAt(i);
                RegisterDynamicCrater(m.TargetPos.X, m.TargetPos.Z, 1.85f, 0.30f);
                foreach (var enemy in Squads)
                {
                    if (!enemy.IsAlive) continue;
                    float d = enemy.Position.DistanceTo(m.TargetPos);
                    if (d > m.Radius) continue;
                    float falloff = 1f - 0.55f * (d / m.Radius);
                    var cover = EvaluateCoverFor(enemy);
                    bool directHit = d < m.Radius * 0.25f;
                    var (dmgMult, supMult) = ArtilleryCoverMultipliers(cover, directHit, Rules);
                    int lost = enemy.ApplyDamage(125f * falloff * dmgMult * PostureShellMult(enemy, Rules));
                    OnModelsLost(enemy, lost);
                    if (enemy.HexSurgeTimer <= 0f)
                        enemy.Suppression = Math.Min(100f, enemy.Suppression + 45f * falloff * supMult);
                    if (cover == CoverState.HastyTrench && directHit && enemy.IsInTrench)
                        DestroyTrench(enemy.GarrisonTrenchId);
                }
            }
            else
            {
                PendingMortarImpacts[i] = next;
            }
        }
    }

    public float SpellCooldown(Alliance side, string spellId) =>
        _cooldowns.TryGetValue((side, spellId), out var cd) ? Math.Max(0f, cd) : 0f;

    public bool TryCastSpell(Alliance side, string spellId, Vec2 center)
    {
        if (IsFinished) return false;
        var spell = SpellBook.Get(spellId);
        if (spell.Alliance != side || SpellCooldown(side, spellId) > 0f) return false;
        if (Aether.Get(side) < spell.AetherCost) return false;

        if (IsPaused)
        {
            QueuedSpells.RemoveAll(q => q.Side == side && q.SpellId == spellId);
            QueuedSpells.Add(new PendingSpellOrder(side, spellId, ClampToField(center)));
            return true;
        }

        if (!Aether.TrySpend(side, spell.AetherCost)) return false;

        _cooldowns[(side, spellId)] = spell.Cooldown;
        var zone = new ActiveSpellZone(spellId, side, ClampToField(center), spell.Radius, spell.Duration);
        ActiveSpells.Add(zone);
        ApplyInstantSpell(zone);
        SpellCast?.Invoke(zone);
        return true;
    }

    /// <summary>How many fallen men Raise the Mud-Dead brings back to a regiment; the undying rise more easily.</summary>
    public static int RaisedModels(UnitDefinition def, BattleRulesConfig rules) => def.Has(UnitTrait.DreadUndying)
        ? Math.Max(2, (int)(def.ModelCount * rules.RaiseDeadFraction * rules.RaiseUndyingMult))
        : Math.Max(1, (int)(def.ModelCount * rules.RaiseDeadFraction));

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
                    if (sq.HexSurgeTimer <= 0f)
                        sq.Suppression = Math.Min(100f, sq.Suppression + Rules.SolarFlareSuppression);
                    sq.BlindedTimer = Math.Max(sq.BlindedTimer, zone.Remaining);
                    sq.ConcealedTimer = 0f;
                    break;
                case "gb_spectral_mist" when ally && sq.IsAlive:
                    sq.ConcealedTimer = Math.Max(sq.ConcealedTimer, zone.Remaining);
                    break;
                case "gb_arc_tempest" when !ally && sq.IsAlive:
                    int lost = sq.ApplyDamage(Rules.ArcTempestDamage * SpellHarmMult(sq, Rules));
                    OnModelsLost(sq, lost);
                    if (sq.HexSurgeTimer <= 0f)
                        sq.Suppression = Math.Min(100f, sq.Suppression + Rules.ArcTempestSuppression);
                    break;
                case "de_viridian_barrage" when !ally && sq.IsAlive:
                    int vLost = sq.ApplyDamage(Rules.ViridianBurst * SpellHarmMult(sq, Rules));
                    OnModelsLost(sq, vLost);
                    sq.CorrodedTimer = Math.Max(sq.CorrodedTimer, zone.Remaining);
                    break;
                case "de_iron_hex_surge" when ally && sq.IsAlive:
                    sq.HexSurgeTimer = Math.Max(sq.HexSurgeTimer, zone.Remaining);
                    sq.Suppression = 0f;
                    break;
                case "ah_raise_muddead" when ally && sq.IsAlive:
                    sq.HealModels(RaisedModels(sq.Def, Rules));
                    break;
                case "ah_dread_toll" when !ally && sq.IsCombatEffective && !sq.Def.IsUnbreakable:
                    float drainMult = sq.Def.Has(UnitTrait.FierceResolve) ? 0.65f : 1f;
                    sq.Morale = Math.Max(0f, sq.Morale - Rules.DreadTollBurst * drainMult);
                    if (sq.Morale <= 0f) { sq.IsRouted = true; LeaveTrench(sq); }
                    break;
            }
        }
    }

    private void UpdateSpellsAndTimers(float dt)
    {
        if (_cooldowns.Count > 0)
        {
            _spellCooldownKeyBuf.Clear();
            foreach (var k in _cooldowns.Keys) _spellCooldownKeyBuf.Add(k);
            for (int i = 0; i < _spellCooldownKeyBuf.Count; i++)
            {
                var k = _spellCooldownKeyBuf[i];
                _cooldowns[k] = Math.Max(0f, _cooldowns[k] - dt);
            }
        }

        foreach (var s in Squads)
        {
            s.AegisTimer = Math.Max(0f, s.AegisTimer - dt);
            s.ConcealedTimer = Math.Max(0f, s.ConcealedTimer - dt);
            s.HexSurgeTimer = Math.Max(0f, s.HexSurgeTimer - dt);
            s.CorrodedTimer = Math.Max(0f, s.CorrodedTimer - dt);
            s.BlindedTimer = Math.Max(0f, s.BlindedTimer - dt);
            s.BuriedTimer = Math.Max(0f, s.BuriedTimer - dt);
        }

        for (int i = ActiveSpells.Count - 1; i >= 0; i--)
        {
            var z = ActiveSpells[i];
            z.Remaining -= dt;
            float rSq = z.Radius * z.Radius;
            for (int j = 0; j < Squads.Count; j++)
            {
                var sq = Squads[j];
                if (!sq.IsAlive) continue;
                float dx = sq.Position.X - z.Center.X;
                float dz = sq.Position.Z - z.Center.Z;
                if (dx * dx + dz * dz > rSq) continue;
                bool ally = sq.Side == z.Caster;
                switch (z.SpellId)
                {
                    case "de_viridian_barrage" when !ally:
                        int lost = sq.ApplyDamage(Rules.ViridianDps * SpellHarmMult(sq, Rules) * dt);
                        OnModelsLost(sq, lost);
                        sq.CorrodedTimer = Math.Max(sq.CorrodedTimer, 2f);
                        break;
                    case "fr_aegis_sigil" when ally:
                        sq.AegisTimer = Math.Max(sq.AegisTimer, 1.5f);
                        break;
                    case "fr_solar_flare" when !ally && sq.IsCombatEffective:
                        sq.BlindedTimer = Math.Max(sq.BlindedTimer, 1.5f);
                        sq.ConcealedTimer = 0f;
                        break;
                    case "gb_spectral_mist" when ally:
                        sq.ConcealedTimer = Math.Max(sq.ConcealedTimer, 1.5f);
                        break;
                    case "ah_dread_toll" when !ally && sq.IsCombatEffective && !sq.Def.IsUnbreakable:
                        float drainMult = sq.Def.Has(UnitTrait.FierceResolve) ? 0.65f : 1f;
                        sq.Morale = Math.Max(0f, sq.Morale - Rules.DreadTollDrain * drainMult * dt);
                        if (sq.Morale <= 0f) { sq.IsRouted = true; LeaveTrench(sq); }
                        break;
                }
            }
            if (z.Remaining <= 0f) ActiveSpells.RemoveAt(i);
        }
    }
}
