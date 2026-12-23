using OverTheVeil.Audio;
using OverTheVeil.Core;
using Xunit;

namespace OverTheVeil.Tests;

public sealed class ScoreTests
{
    private static float[] Samples(byte[] pcm) => Enumerable.Range(0, pcm.Length / 2).Select(i => BitConverter.ToInt16(pcm, i * 2) / 32768f).ToArray();

    [Fact]
    public void EveryCue_IsShortAudibleAndUnclipped()
    {
        foreach (string id in SoundIds.Cues)
        {
            var s = Samples(Score.Cue(id));
            Assert.InRange(s.Length / (float)SynthTrack.SampleRate, 0.3f, 5f);
            Assert.InRange(s.Max(MathF.Abs), 0.3f, 0.8f);
            Assert.True(MathF.Sqrt(s.Average(v => v * v)) > 0.02f, $"{id} is almost silent");
            Assert.True(MathF.Abs(s[^1]) < 0.05f, $"{id} ends with a click");
        }
        Assert.Equal(SoundIds.Cues.Count, SoundIds.Cues.Select(id => Convert.ToHexString(Score.Cue(id))).Distinct().Count());
    }

    [Theory]
    [InlineData(SoundIds.MusicMapRoom)]
    [InlineData(SoundIds.MusicLongRoad)]
    [InlineData(SoundIds.MusicBattle)]
    public void Music_NeverFallsSilentInTheMiddle(string id)
    {
        var s = Samples(Score.Music(id));
        int second = SynthTrack.SampleRate * 2; // stereo
        Assert.InRange(s.Length / second, 30, 90);
        for (int at = second; at + second < s.Length - 4 * second; at += second)
            Assert.True(s.Skip(at).Take(second).Average(v => v * v) > 1e-5f, $"{id} is silent at {at / second} s");
    }

    [Fact]
    public void BattleMusic_LoopsWithoutAJump()
    {
        var s = Samples(Score.Music(SoundIds.MusicBattle));
        float seam = MathF.Abs(s[0] - s[^2]);
        float largest = Enumerable.Range(1, s.Length / 2 - 1).Max(i => MathF.Abs(s[i * 2] - s[i * 2 - 2]));
        Assert.True(seam <= largest, $"jump of {seam} at the seam");
    }

    [Fact]
    public void MusicVolume_FollowsMasterAndMute()
    {
        var mixer = new AudioMixerState { MasterVolume = 0.5f, MusicVolume = 0.5f };
        Assert.Equal(0.25f, mixer.EffectiveMusicLinear);
        mixer.Muted = true;
        Assert.Equal(0f, mixer.EffectiveMusicLinear);
    }

    [Fact]
    public void DisplayChoices_StayUsable()
    {
        Assert.Equal((1280, 720), Assert.Single(DisplayChoices.Fitting(1024, 600)));
        Assert.Equal((1920, 1080), DisplayChoices.Fitting(1920, 1080)[^1]);
        Assert.Equal(1f, DisplayChoices.NearestScale(float.NaN));
        Assert.Equal(1.1f, DisplayChoices.NearestScale(50f));
        Assert.Equal(0.8f, DisplayChoices.NearestScale(0f));
    }
}
