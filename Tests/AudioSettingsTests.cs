using OverTheVeil.Audio;
using OverTheVeil.Magic;
using Xunit;

namespace OverTheVeil.Tests;

public sealed class AudioSettingsTests
{
    [Fact]
    public void MixerState_ClampsVolumes_AndZerosWhenMuted()
    {
        var mixer = new AudioMixerState
        {
            MasterVolume = 2.0f,
            SfxVolume = -0.5f,
            AmbientVolume = 0.5f,
        };

        Assert.Equal(1.0f, mixer.MasterVolume);
        Assert.Equal(0.0f, mixer.SfxVolume);
        Assert.Equal(0.5f, mixer.EffectiveAmbientLinear);

        mixer.SfxVolume = 0.8f;
        mixer.Muted = true;
        Assert.Equal(0.0f, mixer.EffectiveSfxLinear);
        Assert.Equal(0.0f, mixer.EffectiveAmbientLinear);
        Assert.Equal(-80f, AudioMixerState.LinearToDb(0f));
    }

    [Fact]
    public void SoundIds_ForSpell_MapsAllEightSpellsToUniqueIds()
    {
        var mapped = SpellBook.All.Select(s => SoundIds.ForSpell(s.Id)).ToList();
        Assert.Equal(8, mapped.Count);
        Assert.Equal(8, mapped.Distinct().Count());
        Assert.All(mapped, id => Assert.StartsWith("spell_", id));
    }
}
