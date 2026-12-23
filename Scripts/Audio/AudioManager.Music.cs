using Godot;

namespace OverTheVeil.Audio;

public enum MusicMood { None, Campaign, Battle }

// Music: composed on a worker thread the first time it is wanted, faded between moods, quieter under cues.
public partial class AudioManager
{
    private const float FadePerSecond = 0.6f;
    private const float PauseBetweenPieces = 14f;
    private const float QuietBattle = 0.35f; // the share of its volume battle music keeps while nobody fights

    private readonly Dictionary<string, Task<byte[]>> _composing = new();
    private readonly Dictionary<string, AudioStream> _music = new();
    private AudioStreamPlayer _musicPlayer = null!;
    private MusicMood _mood = MusicMood.None;
    private string? _piece;
    private int _nextCampaignPiece;
    private float _musicGain, _silence, _duckFor;
    private float _intensity = 1f;

    /// <summary>Changes the music. Asking for the mood that already plays changes nothing.</summary>
    public static void PlayMusic(MusicMood mood)
    {
        if (Instance is null || Instance._mood == mood || App.GameStateNode.IsCaptureRun) return; // films bring their own score
        Instance._mood = mood;
        Instance._silence = 0f;
        Instance._intensity = mood == MusicMood.Battle ? QuietBattle : 1f;
    }

    /// <summary>Battle music rises while men are fighting.</summary>
    public static void SetFighting(bool fighting)
    {
        if (Instance is { _mood: MusicMood.Battle } audio) audio._intensity = fighting ? 1f : QuietBattle;
    }

    private void ReadyMusic()
    {
        _musicPlayer = new AudioStreamPlayer();
        AddChild(_musicPlayer);
        SetProcess(!IsHeadless);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _duckFor = Math.Max(0f, _duckFor - dt);
        bool rightPiece = _piece is not null && MoodOf(_piece) == _mood;
        float target = !rightPiece ? 0f : _intensity * (_duckFor > 0f ? 0.3f : 1f);
        _musicGain = Mathf.MoveToward(_musicGain, target, FadePerSecond * (_duckFor > 0f ? 3f : 1f) * dt);

        if (!rightPiece && _musicGain <= 0f) StartNextPiece();
        else if (rightPiece && !_musicPlayer.Playing)
        {
            // A campaign piece has ended: leave the map room to its clock for a while.
            _silence += dt;
            if (_silence >= PauseBetweenPieces) StartNextPiece();
        }
        ApplyMusicVolume();
    }

    private static MusicMood MoodOf(string piece) => piece == SoundIds.MusicBattle ? MusicMood.Battle : MusicMood.Campaign;

    private void StartNextPiece()
    {
        if (_mood == MusicMood.None)
        {
            _musicPlayer.Stop();
            _piece = null;
            return;
        }
        string next = _mood == MusicMood.Battle ? SoundIds.MusicBattle : SoundIds.CampaignMusic[_nextCampaignPiece % SoundIds.CampaignMusic.Count];
        if (MusicFor(next) is not { } stream) return; // still being composed
        if (_mood == MusicMood.Campaign) _nextCampaignPiece++;
        (_piece, _silence, _musicGain) = (next, 0f, 0f);
        _musicPlayer.Stream = stream;
        ApplyMusicVolume();
        _musicPlayer.Play();
    }

    private AudioStream? MusicFor(string id)
    {
        if (_music.TryGetValue(id, out var ready)) return ready;
        if (!_composing.TryGetValue(id, out var work))
        {
            if (ProceduralAudioFactory.LoadFile(id) is { } file) return _music[id] = file;
            _composing[id] = work = Task.Run(() => Score.Music(id));
        }
        if (!work.IsCompletedSuccessfully) return null;
        _composing.Remove(id);
        return _music[id] = ProceduralAudioFactory.FromPcm(work.Result, stereo: true, loop: id == SoundIds.MusicBattle);
    }

    private void ApplyMusicVolume()
    {
        if (_musicPlayer is not null) _musicPlayer.VolumeDb = AudioMixerState.LinearToDb(Mixer.EffectiveMusicLinear * _musicGain);
    }
}
