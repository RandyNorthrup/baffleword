// <copyright file="AudioBankTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Audio.Tests;

using System.Text;
using AwesomeAssertions;
using Baffleword.Audio.Engine;
using Baffleword.Audio.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

/// <summary>
/// The game's audio is packed and found by cue. The cue manifest gives each sound effect and music track its
/// files and settings; the bank opens the files from wherever they are packed (the game's assembly) and never from
/// loose files; a manifest that names an unknown cue, a cue twice, a property it doesn't know or a path outside the
/// bank is refused rather than half read; and the engine decodes and plays a cue from the bank's bytes.
/// </summary>
public sealed class AudioBankTests : IDisposable
{
    private const string Manifest = """
        {
          "comment": "A test bank.",
          "effects": [
            { "id": "TileClick", "files": ["Sounds/b.wav", "Sounds/a.wav"], "gainDb": -2.5, "priority": "Low", "maxVoices": 3, "cooldownMs": 25, "pitchVarianceSemitones": 0.3, "ducksMusic": true, "comment": "Two alternates." },
            { "id": "WordValid", "files": ["Sounds/a.wav"] }
          ],
          "music": [
            { "id": "Menu", "file": "Music/menu.wav", "loopStartFrame": 10, "loopEndFrame": 4800 },
            { "id": "ResultsClear", "file": "Music/jingle.wav", "stinger": true, "gainDb": -1 }
          ]
        }
        """;

    private readonly TempDirectory _directory = new();

    public void Dispose()
    {
        _directory.Dispose();
    }

    [Fact]
    public void Load_ReadsEachCuesFilesAndSettings()
    {
        AudioBank bank = Load(Manifest, _ => null);

        SoundEffectDefinition click = bank.Effects[SoundEffect.TileClick];
        click.Files.Should().Equal("Sounds/b.wav", "Sounds/a.wav");
        click.GainDb.Should().Be(-2.5f);
        click.Priority.Should().Be(SoundPriority.Low);
        click.MaxVoices.Should().Be(3);
        click.CooldownMs.Should().Be(25);
        click.PitchVarianceSemitones.Should().Be(0.3f);
        click.DucksMusic.Should().BeTrue();
        SoundEffectDefinition plain = bank.Effects[SoundEffect.WordValid];
        plain.Files.Should().Equal("Sounds/a.wav");
        plain.Should().Be(new SoundEffectDefinition(plain.Files), "a cue's settings default to one voice, normal priority, no gain");
        bank.Music[MusicTrack.Menu].Should().Be(new MusicTrackDefinition("Music/menu.wav", LoopStartFrame: 10, LoopEndFrame: 4800));
        bank.Music[MusicTrack.ResultsClear].Should().Be(new MusicTrackDefinition("Music/jingle.wav", 0, 0, IsStinger: true, GainDb: -1f));
        bank.Files.Should().Equal("Music/jingle.wav", "Music/menu.wav", "Sounds/a.wav", "Sounds/b.wav");
    }

    [Theory]
    [InlineData("""{ "effects": [ { "id": "NotACue", "files": ["Sounds/a.wav"] } ] }""", "unknown SoundEffect 'NotACue'")]
    [InlineData("""{ "effects": [ { "id": "7", "files": ["Sounds/a.wav"] } ] }""", "unknown SoundEffect '7'")]
    [InlineData("""{ "music": [ { "id": "Boss", "file": "Music/a.wav" } ] }""", "unknown MusicTrack 'Boss'")]
    [InlineData("""{ "effects": [ { "id": "TileClick", "files": ["Sounds/a.wav"] }, { "id": "TileClick", "files": ["Sounds/b.wav"] } ] }""", "TileClick is in the manifest twice")]
    [InlineData("""{ "effects": [ { "id": "TileClick", "files": ["Sounds/a.wav"], "maxVoice": 3 } ] }""", "unknown property 'maxVoice'")]
    [InlineData("""{ "effect": [] }""", "unknown property 'effect'")]
    [InlineData("""{ "effects": [ { "id": "TileClick", "files": [] } ] }""", "TileClick names no file")]
    [InlineData("""{ "music": [ { "id": "Menu" } ] }""", "Menu names no file")]
    [InlineData("""{ "effects": [ { "id": "TileClick", "files": ["../a.wav"] } ] }""", "isn't a relative path")]
    [InlineData("""{ "effects": [ { "id": "TileClick", "files": ["/Sounds/a.wav"] } ] }""", "isn't a relative path")]
    [InlineData("""{ "effects": [ { "id": "TileClick", "files": ["Sounds\\a.wav"] } ] }""", "isn't a relative path")]
    [InlineData("""{ "effects": [ { "id": "TileClick", "files": ["Sounds/a.wav"], "maxVoices": "three" } ] }""", "can't be read")]
    [InlineData("""{ "effects": [ """, "can't be read")]
    [InlineData("""{ "effects": [ { "id": "TileClick", "files": ["Sounds/a.wav"], "gainDb": 12.5 } ] }""", "TileClick asks for a gain of 12.5 dB")]
    [InlineData("""{ "effects": [ { "id": "TileClick", "files": ["Sounds/a.wav"], "gainDb": -24.5 } ] }""", "TileClick asks for a gain of -24.5 dB")]
    [InlineData("""{ "effects": [ { "id": "TileClick", "files": ["Sounds/a.wav"], "gainDb": 770 } ] }""", "TileClick asks for a gain of 770 dB")]
    [InlineData("""{ "effects": [ { "id": "TileClick", "files": ["Sounds/a.wav"], "gainDb": 1e39 } ] }""", "TileClick asks for a gain of Infinity dB")]
    [InlineData("""{ "music": [ { "id": "Menu", "file": "Music/a.wav", "gainDb": 40 } ] }""", "Menu asks for a gain of 40 dB")]
    public void Load_RefusesAManifestItCannotTrust(string manifest, string reason)
    {
        Action load = () => Load(manifest, _ => null);

        load.Should().Throw<InvalidDataException>().WithMessage($"*{reason}*");
    }

    [Fact]
    public void Open_GivesAFilesBytesFromTheBank_OrNothingWhenItIsMissing()
    {
        byte[] bytes = [1, 2, 3];
        AudioBank bank = Load(Manifest, file => file == "Sounds/a.wav" ? new MemoryStream(bytes) : null);

        using Stream? found = bank.Open("Sounds/a.wav");
        using Stream? missing = bank.Open("Sounds/b.wav");

        found.Should().NotBeNull();
        using var copy = new MemoryStream();
        found!.CopyTo(copy);
        copy.ToArray().Should().Equal(bytes);
        missing.Should().BeNull();
    }

    [Fact]
    public void FromAssembly_RefusesAnAssemblyThatPacksNoAudio()
    {
        Action load = () => AudioBank.FromAssembly(typeof(AudioBankTests).Assembly);

        load.Should().Throw<InvalidDataException>().WithMessage($"*packs no audio cue manifest ({AudioBank.ManifestResourceName})*");
    }

    [Fact]
    public void ThePlayer_DecodesEachCueOnceFromTheBanksBytes_AndPlaysIt()
    {
        TestSignals.WriteConstantStereo(_directory.File("a.wav"), MixFormat.SampleRate / 10, 0.25f, 0.25f);
        TestSignals.WriteConstantStereo(_directory.File("b.wav"), MixFormat.SampleRate / 10, 0.5f, 0.5f);
        var packed = new Dictionary<string, byte[]>(StringComparer.Ordinal)
        {
            ["Sounds/a.wav"] = File.ReadAllBytes(_directory.File("a.wav")),
            ["Sounds/b.wav"] = File.ReadAllBytes(_directory.File("b.wav")),
        };
        var opened = new List<string>();
        AudioBank bank = Load(Manifest, file =>
        {
            opened.Add(file);
            return packed.TryGetValue(file, out byte[]? bytes) ? new MemoryStream(bytes, writable: false) : null;
        });
        var decoder = new CountingDecoder();
        var output = new OfflineAudioOutput();
        using var player = new SoundFlowSoundEffectPlayer(output, decoder, AudioBank.NoEffects(), TimeProvider.System, new Random(1), NullLogger<SoundFlowSoundEffectPlayer>.Instance)
        {
            Volume = 1f,
        };

        player.Preload(bank);
        player.Play(SoundEffect.WordValid);
        float[] rendered = output.Render(MixFormat.SampleRate / 20);

        decoder.Count.Should().Be(2, "the two files the cues name, each once, though one is named twice");
        opened.Should().BeEquivalentTo(["Sounds/a.wav", "Sounds/b.wav"], "the player reads the files from the bank, no folder");
        rendered.Max(Math.Abs).Should().BeGreaterThan(0.01f, "the cue plays from the decoded bytes");
    }

    private static AudioBank Load(string manifest, Func<string, Stream?> open)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(manifest));
        return AudioBank.Load(stream, open);
    }
}
