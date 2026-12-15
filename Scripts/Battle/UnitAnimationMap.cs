namespace OverTheVeil.Battle;

public enum UnitAnimState { Idle, Walk, Fire, Crouch, Melee, Death }

/// <summary>Pure-C# animation state & clip-name resolver supporting canonical names and Mixamo/Blender aliases.</summary>
public static class UnitAnimationMap
{
    private static readonly Dictionary<UnitAnimState, string[]> Aliases = new()
    {
        [UnitAnimState.Idle] = new[] { "idle", "rifle_idle", "rifle idle", "stand", "breathing" },
        [UnitAnimState.Walk] = new[] { "walk", "run", "march", "rifle_walk", "rifle_run", "rifle run", "move" },
        [UnitAnimState.Fire] = new[] { "fire", "shoot", "firing", "firing_rifle", "firing rifle", "attack", "aim" },
        [UnitAnimState.Crouch] = new[] { "crouch", "kneel", "trench", "cover", "suppressed" },
        [UnitAnimState.Melee] = new[] { "melee", "bayonet", "slash", "strike", "charge" },
        [UnitAnimState.Death] = new[] { "death", "die", "dying", "dead", "fall" },
    };

    public static UnitAnimState DetermineState(bool isFallen, bool isMarching, bool isFiring, bool isMelee, bool isCrouched)
    {
        if (isFallen) return UnitAnimState.Death;
        if (isFiring && isMelee) return UnitAnimState.Melee;
        if (isFiring) return UnitAnimState.Fire;
        if (isMarching) return UnitAnimState.Walk;
        if (isCrouched) return UnitAnimState.Crouch;
        return UnitAnimState.Idle;
    }

    public static bool ShouldLoop(UnitAnimState state) =>
        state is UnitAnimState.Idle or UnitAnimState.Walk or UnitAnimState.Crouch;

    public static string? ResolveClip(IReadOnlyList<string> availableClips, UnitAnimState desired)
    {
        if (availableClips.Count == 0) return null;

        var hit = MatchState(availableClips, desired);
        if (hit is not null) return hit;

        return desired switch
        {
            UnitAnimState.Melee => MatchState(availableClips, UnitAnimState.Fire) ?? MatchState(availableClips, UnitAnimState.Idle),
            UnitAnimState.Fire => MatchState(availableClips, UnitAnimState.Idle),
            UnitAnimState.Crouch => MatchState(availableClips, UnitAnimState.Idle),
            UnitAnimState.Walk => MatchState(availableClips, UnitAnimState.Idle),
            UnitAnimState.Death => null, // caller falls back to procedural prone tilt
            _ => null,
        };
    }

    private static string? MatchState(IReadOnlyList<string> available, UnitAnimState state)
    {
        var keys = Aliases[state];
        foreach (var k in keys)
            foreach (var clip in available)
                if (string.Equals(clip, k, StringComparison.OrdinalIgnoreCase))
                    return clip;

        foreach (var k in keys)
            foreach (var clip in available)
                if (clip.Contains(k, StringComparison.OrdinalIgnoreCase))
                    return clip;

        return null;
    }
}
