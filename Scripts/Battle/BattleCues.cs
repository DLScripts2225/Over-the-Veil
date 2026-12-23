using OverTheVeil.Audio;
using OverTheVeil.Core;

namespace OverTheVeil.Battle;

/// <summary>Watches a battle and names the event cues that are due, as the player's side hears them. It only reads the battle.</summary>
public sealed class BattleCues
{
    private const float WarnAgainAfter = 20f;   // seconds before the same sector may ring again
    private const float LowMomentum = 0.25f;
    private const float LastMinute = 60f;
    private const float QuietAfter = 8f;        // seconds without a shot

    private readonly Alliance _player;
    private readonly Dictionary<string, Alliance?> _holders;
    private readonly Dictionary<string, float> _warnedAt = new();
    private readonly HashSet<string> _pressed = new(), _charging = new(), _routed = new();
    private bool _momentumTold, _timeTold;
    private float _now, _lastShot = float.NegativeInfinity;

    public BattleCues(BattleSim sim, Alliance player)
    {
        _player = player;
        _holders = sim.Objectives.ToDictionary(o => o.Id, o => o.Controller);
    }

    /// <summary>True while shots were fired a moment ago.</summary>
    public bool IsFighting => _now - _lastShot < QuietAfter;

    public IReadOnlyCollection<string> Update(BattleSim sim, float seconds)
    {
        _now += seconds;
        var due = new HashSet<string>();
        foreach (var s in sim.Squads)
        {
            if (s.FireFlashTimer > 0f) _lastShot = _now;
            if (Began(_charging, s.Id, s.IsCombatEffective && s.Stance == UnitStance.Charge)) due.Add(SoundIds.Whistle);
            if (Began(_routed, s.Id, s.IsAlive && s.IsRouted) && s.Side == _player) due.Add(SoundIds.Rout);
        }
        foreach (var o in sim.Objectives) WatchSector(sim, o, due);
        if (sim.Setup.AttackerAlliance == _player) WatchAttack(sim, due);
        if (sim.IsFinished) due.Clear(); // the end of the battle has a cue of its own
        return due;
    }

    private void WatchSector(BattleSim sim, BattleObjective o, HashSet<string> due)
    {
        var before = _holders.GetValueOrDefault(o.Id);
        _holders[o.Id] = o.Controller;
        if (before != o.Controller)
        {
            if (o.Controller == _player) due.Add(SoundIds.SectorTaken);
            else if (before == _player) due.Add(SoundIds.SectorLost);
        }
        int enemies = sim.Setup.AttackerAlliance == _player ? o.DefendersInZone : o.AttackersInZone;
        if (!Began(_pressed, o.Id, enemies > 0) || o.Controller != _player || before != _player) return;
        if (_warnedAt.TryGetValue(o.Id, out float last) && _now - last < WarnAgainAfter) return;
        _warnedAt[o.Id] = _now;
        due.Add(SoundIds.Warning);
    }

    private void WatchAttack(BattleSim sim, HashSet<string> due)
    {
        if (!_momentumTold && sim.AssaultMomentum < sim.StartingAssaultMomentum * LowMomentum) (_momentumTold, _) = (true, due.Add(SoundIds.Warning));
        if (!_timeTold && sim.TimeRemaining < LastMinute) (_timeTold, _) = (true, due.Add(SoundIds.Warning));
    }

    private static bool Began(HashSet<string> active, string id, bool isNow)
    {
        if (isNow) return active.Add(id);
        active.Remove(id);
        return false;
    }
}
