using Godot;

namespace OverTheVeil.Audio;

/// <summary>Pooled, headless-safe 3D spatial and 2D UI/ambient audio manager. Music is in AudioManager.Music.cs.</summary>
public partial class AudioManager : Node
{
    private const int Pool3DSize = 24;
    private const int Pool2DSize = 8;

    public static AudioManager? Instance { get; private set; }
    public AudioMixerState Mixer { get; } = new();

    private readonly AudioStreamPlayer3D[] _pool3D = new AudioStreamPlayer3D[Pool3DSize];
    private readonly AudioStreamPlayer[] _pool2D = new AudioStreamPlayer[Pool2DSize];
    private AudioStreamPlayer _ambient = null!;

    private readonly Dictionary<string, AudioStream> _streams = new();
    private readonly Dictionary<string, ulong> _lastPlayedMsec = new();
    private readonly Random _rng = new(1916);
    private int _cursor3D;
    private int _cursor2D;
    private string? _currentAmbientId;

    private static bool IsHeadless => DisplayServer.GetName() == "headless";

    public override void _EnterTree() => Instance = this;

    public override void _Ready()
    {
        for (int i = 0; i < Pool3DSize; i++)
        {
            var p = new AudioStreamPlayer3D
            {
                MaxDistance = 95f,
                UnitSize = 18f,
                AttenuationModel = AudioStreamPlayer3D.AttenuationModelEnum.InverseDistance,
                MaxDb = 0f,
            };
            _pool3D[i] = p;
            AddChild(p);
        }

        for (int i = 0; i < Pool2DSize; i++)
        {
            var p = new AudioStreamPlayer();
            _pool2D[i] = p;
            AddChild(p);
        }

        _ambient = new AudioStreamPlayer();
        AddChild(_ambient);
        ReadyMusic();
        ApplyVolumes();
    }

    public static void PlayUi(string id, float pitchJitter = 0.04f) =>
        Instance?.PlayUiInternal(id, pitchJitter);

    public static void PlaySfx3D(string id, Vector3 worldPos, float pitchJitter = 0.08f) =>
        Instance?.PlaySfx3DInternal(id, worldPos, pitchJitter);

    public static void PlayAmbient(string id) =>
        Instance?.PlayAmbientInternal(id);

    public static void StopAmbient() =>
        Instance?.StopAmbientInternal();

    public static void SetMasterVolume(float v)
    {
        if (Instance is null) return;
        Instance.Mixer.MasterVolume = v;
        Instance.ApplyVolumes();
    }

    public static void SetSfxVolume(float v)
    {
        if (Instance is null) return;
        Instance.Mixer.SfxVolume = v;
        Instance.ApplyVolumes();
    }

    public static void SetAmbientVolume(float v)
    {
        if (Instance is null) return;
        Instance.Mixer.AmbientVolume = v;
        Instance.ApplyVolumes();
    }

    public static void SetMusicVolume(float v)
    {
        if (Instance is null) return;
        Instance.Mixer.MusicVolume = v;
        Instance.ApplyVolumes();
    }

    public static void SetMuted(bool muted)
    {
        if (Instance is null) return;
        Instance.Mixer.Muted = muted;
        Instance.ApplyVolumes();
    }

    /// <summary>An event the player must not miss: the music makes room for it.</summary>
    public static void PlayCue(string id)
    {
        if (Instance is null) return;
        Instance.PlayUiInternal(id, 0f);
        Instance._duckFor = id is SoundIds.Victory or SoundIds.Defeat ? 4f : 1.4f;
    }

    private void PlayUiInternal(string id, float pitchJitter)
    {
        if (IsHeadless || Mixer.Muted || !AllowRate(id, MinIntervalMs(id))) return;
        try
        {
            var p = _pool2D[_cursor2D++ % Pool2DSize];
            p.Stream = GetStream(id);
            p.VolumeDb = AudioMixerState.LinearToDb(Mixer.EffectiveSfxLinear);
            p.PitchScale = 1f + ((float)_rng.NextDouble() * 2f - 1f) * pitchJitter;
            p.Play();
        }
        catch { /* headless / missing audio device safety */ }
    }

    private void PlaySfx3DInternal(string id, Vector3 worldPos, float pitchJitter)
    {
        if (IsHeadless || Mixer.Muted || !AllowRate(id, MinIntervalMs(id))) return;
        try
        {
            var p = _pool3D[_cursor3D++ % Pool3DSize];
            p.Stream = GetStream(id);
            p.GlobalPosition = worldPos;
            p.VolumeDb = AudioMixerState.LinearToDb(Mixer.EffectiveSfxLinear);
            p.PitchScale = 1f + ((float)_rng.NextDouble() * 2f - 1f) * pitchJitter;
            p.Play();
        }
        catch { /* headless / missing audio device safety */ }
    }

    private void PlayAmbientInternal(string id)
    {
        if (IsHeadless) return;
        if (_currentAmbientId == id && _ambient.Playing) return;
        _currentAmbientId = id;
        try
        {
            _ambient.Stream = GetStream(id);
            _ambient.VolumeDb = AudioMixerState.LinearToDb(Mixer.EffectiveAmbientLinear);
            _ambient.Play();
        }
        catch { /* headless / missing audio device safety */ }
    }

    private void StopAmbientInternal()
    {
        _currentAmbientId = null;
        try { _ambient.Stop(); } catch { }
    }

    private void ApplyVolumes()
    {
        float sfxDb = AudioMixerState.LinearToDb(Mixer.EffectiveSfxLinear);
        float ambDb = AudioMixerState.LinearToDb(Mixer.EffectiveAmbientLinear);
        foreach (var p in _pool3D) if (p is not null) p.VolumeDb = sfxDb;
        foreach (var p in _pool2D) if (p is not null) p.VolumeDb = sfxDb;
        if (_ambient is not null) _ambient.VolumeDb = ambDb;
        ApplyMusicVolume();
    }

    /// <summary>Makes every battle sound while the battle loads; the first use of one would otherwise hold up a frame.</summary>
    public static void PreloadBattle()
    {
        if (Instance is null || IsHeadless) return;
        foreach (var id in SoundIds.All.Concat(SoundIds.Cues))
        {
            try { Instance.GetStream(id); }
            catch { /* as when playing: a missing sound stays silent */ }
        }
    }

    private AudioStream GetStream(string id)
    {
        if (_streams.TryGetValue(id, out var s)) return s;
        s = ProceduralAudioFactory.LoadOrSynthesize(id);
        _streams[id] = s;
        return s;
    }

    private bool AllowRate(string id, ulong minMs)
    {
        ulong now = Time.GetTicksMsec();
        if (_lastPlayedMsec.TryGetValue(id, out ulong prev) && now - prev < minMs)
            return false;
        _lastPlayedMsec[id] = now;
        return true;
    }

    private static ulong MinIntervalMs(string id) => id switch
    {
        SoundIds.UiClick => 40,
        SoundIds.RifleVolley => 75,
        SoundIds.MgBurst => 140,
        SoundIds.ArtilleryFire => 180,
        SoundIds.ArtilleryImpact => 120,
        SoundIds.Melee => 450,
        SoundIds.Whistle => 1200,
        SoundIds.Warning or SoundIds.Rout => 1500,
        _ => 60,
    };
}
