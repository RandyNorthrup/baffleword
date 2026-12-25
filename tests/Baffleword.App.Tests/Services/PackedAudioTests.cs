// <copyright file="PackedAudioTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.Services;

using System.Reflection;
using System.Text.Json;
using AwesomeAssertions;
using Baffleword.Audio;
using Baffleword.Audio.Decoding;
using Xunit;

/// <summary>
/// The game's sounds and music ship packed inside its assembly, never as loose files, because the sound
/// effects' license (ElevenLabs) forbids distributing them as isolated audio files. Every sound effect and music track
/// has its cue in the packed manifest, every file a cue names is packed and decodes in the mix format, nothing else is
/// packed, and the build's output holds no audio file at all.
/// </summary>
public sealed class PackedAudioTests
{
    private static readonly string[] _audioExtensions = [".ogg", ".oga", ".wav", ".mp3", ".flac", ".opus", ".aiff", ".m4a"];

    private static readonly Assembly _game = typeof(App).Assembly;

    [Fact]
    public void EveryCue_IsPackedInTheGamesAssembly_AndDecodesInTheMixFormat()
    {
        AudioBank bank = AudioBank.FromAssembly(_game);
        var decoder = new AudioFileDecoder();

        bank.Effects.Keys.Should().BeEquivalentTo(Enum.GetValues<SoundEffect>(), "every sound effect has its cue");
        bank.Music.Keys.Should().BeEquivalentTo(Enum.GetValues<MusicTrack>(), "every music track has its cue");
        bank.Files.Should().NotBeEmpty();
        foreach (string file in bank.Files)
        {
            using Stream? stream = bank.Open(file);
            stream.Should().NotBeNull($"{file} is packed into the game's assembly");
            DecodedAudio audio = decoder.Decode(stream, file);
            audio.SampleRate.Should().Be(48_000, $"{file} ships in the mix format");
            audio.Channels.Should().Be(2, $"{file} ships in stereo");
            audio.FrameCount.Should().BePositive($"{file} has sound");
        }
    }

    [Fact]
    public void TheGamesAssembly_PacksExactlyTheFilesTheCuesName()
    {
        AudioBank bank = AudioBank.FromAssembly(_game);

        List<string> resources = [.. _game.GetManifestResourceNames().Where(name => name.StartsWith(AudioBank.ResourcePrefix, StringComparison.Ordinal))];
        resources.Should().Contain([AudioBank.ManifestResourceName, AudioBank.PackResourceName]);
        IEnumerable<string> single = resources.Except([AudioBank.ManifestResourceName, AudioBank.PackResourceName]).Select(name => name[AudioBank.ResourcePrefix.Length..]);

        single.Concat(Pack().Files).Should().BeEquivalentTo(
            bank.Files,
            "a file dropped into Assets/Sounds or Assets/Music needs its row in Assets/audio-cues.json, and every row its file");
    }

    [Fact]
    public void AudioMadeWithElevenLabs_IsOnlyInThePack()
    {
        string root = RepositoryRoot(new DirectoryInfo(AppContext.BaseDirectory))!.FullName;
        using JsonDocument credits = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "src", "Baffleword.App", "Assets", "Credits", "audio.json")));
        List<string> generated = [
            .. credits.RootElement.EnumerateArray()
                .Where(entry => entry.GetProperty("license").GetString()!.Contains("ElevenLabs", StringComparison.Ordinal))
                .SelectMany(entry => entry.GetProperty("files").EnumerateArray())
                .Select(file => file.GetString()!)
        ];

        generated.Should().NotBeEmpty();
        Pack().Files.Should().BeEquivalentTo(generated, "the license allows this audio in a game but not as isolated files");
    }

    [Fact]
    public void TheBuild_ShipsNoAudioFile_NextToTheGame()
    {
        List<string> folders = [AppContext.BaseDirectory];
        if (GameOutputFolder() is { } game)
        {
            folders.Add(game);
        }

        List<string> loose = [
            .. folders.SelectMany(folder => Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
                .Where(path => _audioExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase))
        ];

        loose.Should().BeEmpty("the sounds and music ship inside the game's assembly; their licenses forbid shipping them as files");
    }

    private static AudioPack Pack()
    {
        using Stream stream = _game.GetManifestResourceStream(AudioBank.PackResourceName)!;
        return AudioPack.Read(stream);
    }

    // The game's own build output beside this test's: src/Baffleword.App/bin/<configuration>/<framework>, when it was built.
    private static string? GameOutputFolder()
    {
        var output = new DirectoryInfo(AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        DirectoryInfo? configuration = output.Parent;
        if (configuration is null || RepositoryRoot(configuration) is not { } root)
        {
            return null;
        }

        string game = Path.Combine(root.FullName, "src", "Baffleword.App", "bin", configuration.Name, output.Name);
        return Directory.Exists(game) ? game : null;
    }

    private static DirectoryInfo? RepositoryRoot(DirectoryInfo from)
    {
        DirectoryInfo? root = from;
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "Baffleword.sln")))
        {
            root = root.Parent;
        }

        return root;
    }
}
