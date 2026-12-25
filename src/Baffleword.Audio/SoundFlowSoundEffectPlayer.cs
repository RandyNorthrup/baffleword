// <copyright file="SoundFlowSoundEffectPlayer.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Audio;

using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using Baffleword.Audio.Decoding;
using Baffleword.Audio.Engine;
using Microsoft.Extensions.Logging;

/// <summary>
/// Plays sound effects through the shared SoundFlow device.
/// </summary>
/// <remarks>
/// <see cref="Preload(AudioBank)"/> decodes every file of the bank's effect cues once and converts it to
/// the mix format. A play then only checks the cooldown, picks an alternate and a pitch, and
/// posts a command to the audio thread; voice caps and stealing are applied there.
/// </remarks>
public sealed class SoundFlowSoundEffectPlayer : ISoundEffectPlayer
{
    private static readonly TimeSpan _stopAllFade = TimeSpan.FromMilliseconds(80);

    private readonly IAudioOutput _output;
    private readonly IAudioDecoder _decoder;
    private readonly IReadOnlyDictionary<SoundEffect, SoundEffectDefinition> _table;
    private readonly TimeProvider _timeProvider;
    private readonly Random _random;
    private readonly ILogger<SoundFlowSoundEffectPlayer> _logger;
    private readonly Lock _lock = new();
    private readonly ConcurrentDictionary<string, PcmClip> _clipsByPath = new(StringComparer.Ordinal);
    private readonly Dictionary<SoundEffect, EffectState> _effects = [];
    private float _volume = 0.8f;
    private bool _isMuted;
    private bool _disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="SoundFlowSoundEffectPlayer"/> class.
    /// </summary>
    /// <param name="audioDevice">The shared SoundFlow audio device.</param>
    /// <param name="logger">The logger instance.</param>
    public SoundFlowSoundEffectPlayer(SoundFlowAudioDevice audioDevice, ILogger<SoundFlowSoundEffectPlayer> logger)
        : this(audioDevice, new AudioFileDecoder(), AudioBank.NoEffects(), TimeProvider.System, Random.Shared, logger)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="SoundFlowSoundEffectPlayer"/> class with its collaborators.
    /// </summary>
    /// <param name="output">The audio output.</param>
    /// <param name="decoder">The file decoder.</param>
    /// <param name="table">The sound-effect table.</param>
    /// <param name="timeProvider">The clock for cooldowns.</param>
    /// <param name="random">The source of alternates and pitch variation.</param>
    /// <param name="logger">The logger instance.</param>
    internal SoundFlowSoundEffectPlayer(
        IAudioOutput output,
        IAudioDecoder decoder,
        IReadOnlyDictionary<SoundEffect, SoundEffectDefinition> table,
        TimeProvider timeProvider,
        Random random,
        ILogger<SoundFlowSoundEffectPlayer> logger)
    {
        _output = output ?? throw new ArgumentNullException(nameof(output));
        _decoder = decoder ?? throw new ArgumentNullException(nameof(decoder));
        _table = table ?? throw new ArgumentNullException(nameof(table));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _random = random ?? throw new ArgumentNullException(nameof(random));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        ApplyBus();
    }

    /// <inheritdoc/>
    public bool IsMuted
    {
        get
        {
            return _isMuted;
        }

        set
        {
            _isMuted = value;
            ApplyBus();
        }
    }

    /// <inheritdoc/>
    public float Volume
    {
        get
        {
            return _volume;
        }

        set
        {
            _volume = Math.Clamp(value, 0f, 1f);
            ApplyBus();
        }
    }

    /// <inheritdoc/>
    public void Preload(AudioBank bank)
    {
        ArgumentNullException.ThrowIfNull(bank);

        // The files decode side by side, which start-up waits for; one core is left for the window.
        string[] files = [.. bank.Effects.Values.SelectMany(definition => definition.Files).Distinct(StringComparer.Ordinal)];
        var cores = new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 1) };
        Parallel.ForEach(files, cores, file => DecodeClip(bank, file));

        var loaded = new Dictionary<SoundEffect, EffectState>();
        foreach ((SoundEffect effect, SoundEffectDefinition definition) in bank.Effects)
        {
            var clips = new List<PcmClip>(definition.Files.Count);
            foreach (string file in definition.Files)
            {
                if (_clipsByPath.TryGetValue(file, out PcmClip? clip))
                {
                    clips.Add(clip);
                }
            }

            if (clips.Count > 0)
            {
                loaded[effect] = new EffectState(definition, [.. clips]);
            }
        }

        lock (_lock)
        {
            if (_disposed)
            {
                return;
            }

            _effects.Clear();
            foreach ((SoundEffect effect, EffectState state) in loaded)
            {
                _effects[effect] = state;
            }
        }

        _output.TryStart();
        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation("Decoded {Count} sound effects ({Files} files)", loaded.Count, _clipsByPath.Count);
        }
    }

    /// <inheritdoc/>
    public void Play(SoundEffect effect) => Play(effect, SoundPlayOptions.None);

    /// <inheritdoc/>
    public void Play(SoundEffect effect, SoundPlayOptions options)
    {
        _ = TryPost(effect, options, loop: false);
    }

    /// <inheritdoc/>
    public ISoundHandle PlayLoop(SoundEffect effect) => TryPost(effect, SoundPlayOptions.None, loop: true) ?? SoundHandle.Inactive;

    /// <inheritdoc/>
    public void StopAll()
    {
        if (!_disposed)
        {
            _output.Renderer.TryPost(RenderCommand.StopAllVoices(MixFormat.ToFrames(_stopAllFade)));
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _effects.Clear();
        }

        _output.Renderer.TryPost(RenderCommand.StopAllVoices(SfxVoice.MinReleaseFrames));
    }

    /// <summary>
    /// Decodes the effect table this player was made with from a folder of loose files (the engine's tests).
    /// </summary>
    /// <param name="directory">The folder the table's file names are relative to.</param>
    internal void Preload(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);

        if (!Directory.Exists(directory))
        {
            _logger.LogWarning("Sound effects directory not found: {Directory}", directory);
            return;
        }

        Preload(AudioBank.FromDirectory(directory, _table, AudioBank.NoMusic()));
    }

    // Keeps a file's clip, decoding it the first time; a file that can't be read is logged and left out.
    private void DecodeClip(AudioBank bank, string file)
    {
        if (_clipsByPath.ContainsKey(file))
        {
            return;
        }

        try
        {
            using Stream? stream = bank.Open(file);
            if (stream is null)
            {
                _logger.LogWarning("Sound effect file not in the audio bank: {File}", file);
                return;
            }

            _clipsByPath[file] = PcmClip.FromDecoded(Path.GetFileName(file), _decoder.Decode(stream, file));
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or NotSupportedException or UnauthorizedAccessException)
        {
            _logger.LogError(ex, "Failed to decode sound effect {File}", file);
        }
    }

    [SuppressMessage("Security", "CA5394:Do not use insecure randomness", Justification = "Sound variation does not require cryptographic randomness.")]
    private SoundHandle? TryPost(SoundEffect effect, SoundPlayOptions options, bool loop)
    {
        if (_disposed || _isMuted || !_output.IsAvailable)
        {
            return null;
        }

        PcmClip clip;
        double semitones;
        SoundEffectDefinition definition;
        lock (_lock)
        {
            if (!_effects.TryGetValue(effect, out EffectState? state))
            {
                return null;
            }

            definition = state.Definition;
            long now = _timeProvider.GetTimestamp();
            if (definition.CooldownMs > 0 && state.LastPlayed is { } last &&
                _timeProvider.GetElapsedTime(last, now).TotalMilliseconds < definition.CooldownMs)
            {
                return null;
            }

            state.LastPlayed = now;
            int index = 0;
            if (state.Clips.Length > 1 && state.LastIndex < 0)
            {
                index = _random.Next(state.Clips.Length);
            }
            else if (state.Clips.Length > 1)
            {
                // A random alternate, never the same one twice in a row.
                index = _random.Next(state.Clips.Length - 1);
                if (index >= state.LastIndex)
                {
                    index++;
                }
            }

            state.LastIndex = index;
            clip = state.Clips[index];
            float variance = definition.PitchVarianceSemitones;
            semitones = options.PitchSemitones + (variance > 0f ? ((_random.NextDouble() * 2.0) - 1.0) * variance : 0.0);
        }

        double ratio = Decibels.SemitonesToRatio(semitones);
        bool unchangedPitch = Math.Abs(ratio - 1.0) < 1e-9;
        AudioRenderer renderer = _output.Renderer;
        SoundHandle? handle = loop ? renderer.CreateHandle() : null;
        var request = new VoiceRequest(
            clip,
            (int)effect,
            Decibels.ToGain(definition.GainDb + options.VolumeDb),
            unchangedPitch ? 1.0 : ratio,
            unchangedPitch ? null : PitchKernels.ForRatio(ratio),
            definition.Priority,
            definition.MaxVoices,
            definition.DucksMusic,
            loop,
            handle);

        if (!renderer.TryPost(RenderCommand.PlayVoice(request)))
        {
            handle?.MarkStopped();
            return null;
        }

        return handle;
    }

    private void ApplyBus()
    {
        _output.Renderer.SetSfxBus(_volume, _isMuted);
    }

    private sealed class EffectState(SoundEffectDefinition definition, PcmClip[] clips)
    {
        public SoundEffectDefinition Definition { get; } = definition;

        public PcmClip[] Clips { get; } = clips;

        public long? LastPlayed { get; set; }

        public int LastIndex { get; set; } = -1;
    }
}
