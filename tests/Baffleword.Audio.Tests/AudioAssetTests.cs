// <copyright file="AudioAssetTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Audio.Tests;

using System.Globalization;
using System.Text.Json;
using AwesomeAssertions;
using Baffleword.Audio;
using Baffleword.Audio.Decoding;
using Baffleword.Audio.Tests.Support;
using Xunit;

/// <summary>
/// Every shipped sound and music file decodes in the project format, meets its tier's
/// duration, peak and loudness spec, is referenced by the engine tables and is credited; and every cue
/// plays at about the loudness of the rest of its tier.
/// </summary>
public sealed class AudioAssetTests
{
    // The ElevenLabs Sound Effects commercial license on the owner's paid plan: allowed inside the game, never as loose
    // audio files (the files ship packed), no attribution required.
    private const string ElevenLabsLicense = "ElevenLabs commercial license (paid plan)";

    private const string ElevenLabsMusicLicense = "ElevenLabs Music commercial license (paid Pro plan, Indie Game use)";

    private const int MixRate = 48000;

    // How far a cue may play from its tier's median integrated loudness, after its gain.
    private const double LoudnessSpreadDb = 3.0;
    private const long SizeBudgetBytes = 40L * 1024 * 1024;

    private static readonly JsonSerializerOptions _jsonOptions = new() { PropertyNameCaseInsensitive = true };
    private static readonly Lazy<List<CreditEntry>> _credits = new(LoadCredits);

    public static TheoryData<string> ShippedFiles()
    {
        var data = new TheoryData<string>();
        foreach (string file in ShippedAudioSpec.EnumerateShippedFiles())
        {
            data.Add(file);
        }

        return data;
    }

    public static TheoryData<MusicTrack> LoopingTracks()
    {
        var data = new TheoryData<MusicTrack>();
        foreach ((MusicTrack track, MusicTrackDefinition definition) in ShippedAudioSpec.Bank.Music)
        {
            if (!definition.IsStinger)
            {
                data.Add(track);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(ShippedFiles))]
    public void ShippedFile_DecodesAs48kHzStereoWithinItsTierDurationPeakAndLoudness(string file)
    {
        ShippedAudioSpec.Files.Should().ContainKey(file, "every shipped file needs a tier in the loudness spec");
        (AssetTier tier, double trimDb) = ShippedAudioSpec.Files[file];

        DecodedAudio audio = Decode(ShippedAudioSpec.Bank, new AudioFileDecoder(), file);

        audio.SampleRate.Should().Be(MixRate, "assets ship in the device format");
        audio.Channels.Should().Be(2, "assets ship in the device format");

        TimeSpan duration = TimeSpan.FromSeconds(audio.FrameCount / (double)MixRate);
        TimeSpan longest = ShippedAudioSpec.MaxDuration(file);
        duration.Should().BeGreaterThanOrEqualTo(tier.MinDuration).And.BeLessThanOrEqualTo(longest, $"the {tier.Name} tier allows {tier.MinDuration}-{longest} for this file");

        double peakDbfs = 20 * Math.Log10(audio.Samples.Max(s => Math.Abs(s)));
        peakDbfs.Should().BeLessThanOrEqualTo(AssetTier.PeakCeilingDbfs, "decoded sample peaks stay at or below -1 dBFS");

        double target = tier.TargetLufs + trimDb;
        double loudness = tier.IsMusic ? LoudnessMeter.Integrated(audio.Samples) : LoudnessMeter.MaxShortWindowLoudness(audio.Samples);
        loudness.Should().BeApproximately(target, AssetTier.LoudnessToleranceLu, $"the {tier.Name} tier targets {target} LUFS");
    }

    [Fact]
    public void EveryCue_PlaysWithin3dBOfItsTiersMedianLoudness_AfterItsGain()
    {
        // A tier's sounds are matched on their loudest 100 ms (music on its integrated loudness), so a sound whose energy
        // runs on, or comes in one sharp burst, can still play louder or quieter overall than the rest of its tier. A cue's
        // gainDb in the manifest levels it at playback and leaves its delivered file as it is. Measured on the cue
        // manifest and files the build packs into the game (PackedAudioTests holds the packed set to exactly these).
        AudioBank bank = ShippedAudioSpec.Bank;
        var decoder = new AudioFileDecoder();
        List<(string Cue, string File, string Tier, double Lufs)> plays = [];
        foreach ((SoundEffect effect, SoundEffectDefinition cue) in bank.Effects)
        {
            plays.AddRange(cue.Files.Select(file => (effect.ToString(), file, ShippedAudioSpec.Files[file].Tier.Name, IntegratedLoudness(bank, decoder, file) + cue.GainDb)));
        }

        foreach ((MusicTrack track, MusicTrackDefinition definition) in bank.Music)
        {
            plays.Add((track.ToString(), definition.File, ShippedAudioSpec.Files[definition.File].Tier.Name, IntegratedLoudness(bank, decoder, definition.File) + definition.GainDb));
        }

        List<string> outliers = [];
        foreach (IGrouping<string, (string Cue, string File, string Tier, double Lufs)> tier in plays.GroupBy(play => play.Tier))
        {
            double median = Median(tier.Select(play => play.Lufs));
            outliers.AddRange(tier.Where(play => Math.Abs(play.Lufs - median) > LoudnessSpreadDb).Select(play => string.Create(
                CultureInfo.InvariantCulture,
                $"{play.Cue} ({play.File}) plays at {play.Lufs:0.0} LUFS, {play.Lufs - median:+0.0;-0.0} dB from the {tier.Key} median of {median:0.0}")));
        }

        string.Join(Environment.NewLine, outliers).Should().BeEmpty($"every cue plays within {LoudnessSpreadDb} dB of its tier's median integrated loudness, after its gain");
    }

    [Fact]
    public void EveryCue_PeaksAtOrBelowTheCeiling_AfterItsGain()
    {
        // A gain that lifts a file's peak over the ceiling sends the master limiter into the whole mix, music included,
        // each time the cue plays; a cue that needs more level than its peak allows needs a remastered file instead.
        AudioBank bank = ShippedAudioSpec.Bank;
        var decoder = new AudioFileDecoder();
        List<(string Cue, string File, float GainDb)> plays = [];
        foreach ((SoundEffect effect, SoundEffectDefinition cue) in bank.Effects)
        {
            plays.AddRange(cue.Files.Select(file => (effect.ToString(), file, cue.GainDb)));
        }

        foreach ((MusicTrack track, MusicTrackDefinition definition) in bank.Music)
        {
            plays.Add((track.ToString(), definition.File, definition.GainDb));
        }

        List<string> over = [];
        foreach ((string cue, string file, float gainDb) in plays)
        {
            double peak = PeakDbfs(Decode(bank, decoder, file).Samples) + gainDb;
            if (peak > AssetTier.PeakCeilingDbfs)
            {
                over.Add(string.Create(CultureInfo.InvariantCulture, $"{cue} ({file}) peaks at {peak:0.00} dBFS with its {gainDb:+0.0;-0.0} dB gain"));
            }
        }

        string.Join(Environment.NewLine, over).Should().BeEmpty($"every cue peaks at or below {AssetTier.PeakCeilingDbfs} dBFS after its gain");
    }

    [Fact]
    public void DurationExceptions_AreForShippedFiles_AndEachIsStillNeeded()
    {
        ShippedAudioSpec.LongerThanTier.Should().NotBeEmpty();
        foreach ((string file, (TimeSpan longest, string reason)) in ShippedAudioSpec.LongerThanTier)
        {
            ShippedAudioSpec.Files.Should().ContainKey(file, "an exception only ever widens a shipped file's tier");
            reason.Should().NotBeNullOrWhiteSpace();
            AssetTier tier = ShippedAudioSpec.Files[file].Tier;
            longest.Should().BeGreaterThan(tier.MaxDuration);

            DecodedAudio audio = Decode(ShippedAudioSpec.Bank, new AudioFileDecoder(), file);
            TimeSpan duration = TimeSpan.FromSeconds(audio.FrameCount / (double)MixRate);
            duration.Should().BeGreaterThan(tier.MaxDuration, $"{file}'s exception is kept only while the file needs it");
        }
    }

    [Theory]
    [MemberData(nameof(ShippedFiles))]
    public void ShippedFile_HasACreditsEntry(string file)
    {
        _credits.Value.Should().Contain(entry => entry.Files.Contains(file), $"{file} must be credited in Assets/Credits/audio.json");
    }

    [Fact]
    public void CueManifest_ReferencesExactlyTheShippedFiles()
    {
        AudioBank bank = ShippedAudioSpec.Bank;

        bank.Files.Should().BeEquivalentTo(ShippedAudioSpec.EnumerateShippedFiles(), "no cue lacks a file and no file is unused");
        bank.Effects.Keys.Should().BeEquivalentTo(Enum.GetValues<SoundEffect>(), "every sound effect has a cue");
        bank.Music.Keys.Should().BeEquivalentTo(Enum.GetValues<MusicTrack>(), "every music track has a cue");
    }

    [Fact]
    public void Credits_EveryEntryIsCompleteAndCoversOnlyShippedFiles()
    {
        IReadOnlyList<string> shipped = ShippedAudioSpec.EnumerateShippedFiles();

        _credits.Value.Should().NotBeEmpty();
        foreach (CreditEntry entry in _credits.Value)
        {
            entry.Category.Should().BeOneOf("Music", "Sound");
            new[] { entry.Title, entry.Author, entry.Source, entry.License, entry.LicenseUrl, entry.Attribution, entry.Notes }
                .Should().AllSatisfy(value => value.Should().NotBeNullOrWhiteSpace(), $"entry '{entry.Title}' must be complete");
            entry.License.Should().BeOneOf("CC0 1.0", "CC BY 3.0", "CC BY 4.0", ElevenLabsLicense, ElevenLabsMusicLicense, "Original Baffleword audio");
            bool generated = entry.License is ElevenLabsLicense or ElevenLabsMusicLicense;
            string origin = entry.License switch
            {
                "Original Baffleword audio" => "https://github.com/RandyNorthrup/baffleword",
                _ when generated => "https://elevenlabs.io/",
                _ => "https://creativecommons.org/",
            };
            entry.LicenseUrl.Should().StartWith(origin);
            entry.AiGenerated.Should().Be(generated || entry.License == "Original Baffleword audio", "generated and AI-assisted audio have their provenance disclosed");
            entry.Notes.Should().Contain("converted to 48 kHz stereo Ogg Vorbis").And.Contain("loudness-normalized");
            entry.Files.Should().NotBeEmpty().And.OnlyContain(file => shipped.Contains(file));

            if (entry.License.StartsWith("CC BY", StringComparison.Ordinal))
            {
                entry.Attribution.Should().Contain(entry.Title).And.Contain(entry.Author).And.Contain(entry.License)
                    .And.Contain(entry.LicenseUrl).And.Contain("Changes:", "CC BY requires indicating modifications");
            }
        }
    }

    [Theory]
    [MemberData(nameof(LoopingTracks))]
    public void LoopingTrack_LoopPointsMatchTheFileAndTheSeamHasNoGapJumpOrDip(MusicTrack track)
    {
        MusicTrackDefinition definition = ShippedAudioSpec.Bank.Music[track];
        DecodedAudio audio = Decode(ShippedAudioSpec.Bank, new AudioFileDecoder(), definition.File);
        float[] samples = audio.Samples;

        definition.LoopStartFrame.Should().Be(0);
        definition.LoopEndFrame.Should().Be(audio.FrameCount, "the loop end is the exact decoded length");

        int end = (int)definition.LoopEndFrame;
        int start = (int)definition.LoopStartFrame;
        for (int channel = 0; channel < 2; channel++)
        {
            double meanStep = 0;
            for (int i = 1; i < audio.FrameCount; i++)
            {
                meanStep += Math.Abs(samples[(i * 2) + channel] - samples[((i - 1) * 2) + channel]);
            }

            meanStep /= audio.FrameCount - 1;
            double jump = Math.Abs(samples[(start * 2) + channel] - samples[((end - 1) * 2) + channel]);
            jump.Should().BeLessThanOrEqualTo(12 * meanStep, $"channel {channel} is continuous across the seam");
        }

        double whole = RmsDb(samples, 0, audio.FrameCount);
        RmsDb(samples, end - (MixRate / 20), MixRate / 20).Should().BeGreaterThan(-45, "no silent gap before the seam");
        RmsDb(samples, start, MixRate / 20).Should().BeGreaterThan(-45, "no silent gap after the seam");
        RmsDb(samples, end - MixRate, MixRate).Should().BeGreaterThan(whole - 10, "no fade-out dip before the seam");
        RmsDb(samples, start, MixRate).Should().BeGreaterThan(whole - 10, "no fade-in dip after the seam");
    }

    [Fact]
    public void ShippedAudio_StaysWithinTheM1SizeBudget()
    {
        long bytes = ShippedAudioSpec.EnumerateShippedFiles().Sum(file =>
        {
            using Stream stream = ShippedAudioSpec.Bank.Open(file)!;
            return stream.Length;
        });

        bytes.Should().BeLessThan(SizeBudgetBytes);
    }

    private static double RmsDb(float[] interleaved, int startFrame, int frames)
    {
        double sum = 0;
        for (int i = startFrame * 2; i < (startFrame + frames) * 2; i++)
        {
            sum += interleaved[i] * (double)interleaved[i];
        }

        return 10 * Math.Log10((sum / (frames * 2)) + 1e-20);
    }

    // The integrated loudness of a file as the bank holds it.
    private static double IntegratedLoudness(AudioBank bank, AudioFileDecoder decoder, string file) =>
        LoudnessMeter.Integrated(Decode(bank, decoder, file).Samples);

    private static DecodedAudio Decode(AudioBank bank, AudioFileDecoder decoder, string file)
    {
        using Stream stream = bank.Open(file) ?? throw new InvalidOperationException($"{file} isn't in the bank.");
        return decoder.Decode(stream, file);
    }

    private static double PeakDbfs(float[] samples) => 20 * Math.Log10(samples.Max(s => Math.Abs(s)));

    private static double Median(IEnumerable<double> values)
    {
        double[] sorted = [.. values.Order()];
        int middle = sorted.Length / 2;
        return sorted.Length % 2 == 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) / 2;
    }

    private static List<CreditEntry> LoadCredits()
    {
        return [
            .. Directory.EnumerateFiles(Path.Combine(ShippedAudioSpec.AssetsRoot, "Credits"), "*audio.json")
                .SelectMany(path => JsonSerializer.Deserialize<List<CreditEntry>>(File.ReadAllText(path), _jsonOptions) ?? [])
        ];
    }
}
