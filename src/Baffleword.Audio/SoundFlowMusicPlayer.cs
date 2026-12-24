// <copyright file="SoundFlowMusicPlayer.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Audio;

using Baffleword.Audio.Decoding;
using Baffleword.Audio.Engine;
using Microsoft.Extensions.Logging;

/// <summary>
/// Plays background music through the shared SoundFlow device.
/// </summary>
/// <remarks>
/// Tracks are decoded once into memory on a background thread (a small cache keeps recent ones),
/// then handed to the audio thread, which loops them sample-accurately, crossfades with
/// equal-power curves and ducks the bed under stingers.
/// </remarks>
public sealed class SoundFlowMusicPlayer : IMusicPlayer
{
    // Recent decoded tracks kept for quick returns (menu <-> round); about 25 MB per two minutes.
    private const int ClipCacheCapacity = 3;

    private readonly IAudioOutput _output;
    private readonly IAudioDecoder _decoder;
    private readonly IReadOnlyDictionary<MusicTrack, MusicTrackDefinition> _table;
    private readonly Func<Func<PcmClip?>, Task<PcmClip?>> _runLoad;
    private readonly ILogger<SoundFlowMusicPlayer> _logger;
    private readonly Lock _lock = new();
    private readonly List<KeyValuePair<string, PcmClip>> _cache = [];
    private AudioBank? _bank;
    private long _requestId;
    private int _pendingLoads;
    private MusicTrack? _currentTrack;
    private string? _currentFile;
    private float _volume = 0.5f;
    private bool _isMuted;
    private bool _disposed;
    private TimeSpan _crossfade = TimeSpan.FromSeconds(1.5);
    private float _duckingDb = -10f;
    private TimeSpan _duckAttack = TimeSpan.FromMilliseconds(60);
    private TimeSpan _duckRelease = TimeSpan.FromMilliseconds(500);

    /// <summary>
    /// Initializes a new instance of the <see cref="SoundFlowMusicPlayer"/> class.
    /// </summary>
    /// <param name="audioDevice">The shared SoundFlow audio device.</param>
    /// <param name="logger">The logger instance.</param>
    public SoundFlowMusicPlayer(SoundFlowAudioDevice audioDevice, ILogger<SoundFlowMusicPlayer> logger)
        : this(audioDevice, new AudioFileDecoder(), AudioBank.NoMusic(), static load => Task.Run(load), logger)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="SoundFlowMusicPlayer"/> class with its collaborators.
    /// </summary>
    /// <param name="output">The audio output.</param>
    /// <param name="decoder">The file decoder.</param>
    /// <param name="table">The music table.</param>
    /// <param name="runLoad">Runs a decode off the calling thread (tests may run it inline).</param>
    /// <param name="logger">The logger instance.</param>
    internal SoundFlowMusicPlayer(
        IAudioOutput output,
        IAudioDecoder decoder,
        IReadOnlyDictionary<MusicTrack, MusicTrackDefinition> table,
        Func<Func<PcmClip?>, Task<PcmClip?>> runLoad,
        ILogger<SoundFlowMusicPlayer> logger)
    {
        _output = output ?? throw new ArgumentNullException(nameof(output));
        _decoder = decoder ?? throw new ArgumentNullException(nameof(decoder));
        _table = table ?? throw new ArgumentNullException(nameof(table));
        _runLoad = runLoad ?? throw new ArgumentNullException(nameof(runLoad));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        ApplyBus();
        ApplyDucking();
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
    public bool IsPlaying
    {
        get
        {
            lock (_lock)
            {
                if (_disposed || _isMuted || _currentFile is null)
                {
                    return false;
                }
            }

            AudioRenderer renderer = _output.Renderer;
            return Volatile.Read(ref _pendingLoads) > 0 || renderer.IsMusicActive || renderer.HasPendingCommands;
        }
    }

    /// <inheritdoc/>
    public MusicTrack? CurrentTrack
    {
        get
        {
            lock (_lock)
            {
                return _currentTrack;
            }
        }
    }

    /// <inheritdoc/>
    public TimeSpan CrossfadeDuration
    {
        get => _crossfade;
        set => _crossfade = value < TimeSpan.Zero ? TimeSpan.Zero : value;
    }

    /// <inheritdoc/>
    public float DuckingDb
    {
        get
        {
            return _duckingDb;
        }

        set
        {
            _duckingDb = Math.Clamp(value, -60f, 0f);
            ApplyDucking();
        }
    }

    /// <inheritdoc/>
    public TimeSpan DuckAttack
    {
        get
        {
            return _duckAttack;
        }

        set
        {
            _duckAttack = value < TimeSpan.Zero ? TimeSpan.Zero : value;
            ApplyDucking();
        }
    }

    /// <inheritdoc/>
    public TimeSpan DuckRelease
    {
        get
        {
            return _duckRelease;
        }

        set
        {
            _duckRelease = value < TimeSpan.Zero ? TimeSpan.Zero : value;
            ApplyDucking();
        }
    }

    /// <inheritdoc/>
    public void LoadTracks(AudioBank bank)
    {
        ArgumentNullException.ThrowIfNull(bank);

        lock (_lock)
        {
            _bank = bank;
            _cache.Clear();
        }
    }

    /// <inheritdoc/>
    public void PlayTrack(MusicTrack track) => PlayTrack(track, CrossfadeDuration);

    /// <inheritdoc/>
    public void PlayTrack(MusicTrack track, TimeSpan crossfade)
    {
        if (TryResolve(track) is not { } resolved)
        {
            return;
        }

        if (CurrentTrack == track && IsPlaying)
        {
            return;
        }

        MusicTrackDefinition definition = resolved.Definition;
        StartFile(resolved.Path, track, definition, crossfade);
    }

    /// <inheritdoc/>
    public void PlayStinger(MusicTrack track)
    {
        if (TryResolve(track) is not { } resolved)
        {
            return;
        }

        float gain = Decibels.ToGain(resolved.Definition.GainDb);
        _ = LoadAndPostAsync(resolved.Path, requestId: null, clip => RenderCommand.PlayStinger(new MusicRequest(clip, 0, 0, false, gain, 0)));
    }

    /// <inheritdoc/>
    public void StopMusic(TimeSpan fadeOut)
    {
        lock (_lock)
        {
            if (_disposed)
            {
                return;
            }

            _requestId++;
            _currentTrack = null;
            _currentFile = null;
        }

        _output.Renderer.TryPost(RenderCommand.StopMusic(MixFormat.ToFrames(fadeOut)));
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
            _requestId++;
            _currentTrack = null;
            _currentFile = null;
            _cache.Clear();
        }

        _output.Renderer.TryPost(RenderCommand.StopMusic(AudioRenderer.MinMusicFadeFrames));
        _logger.LogDebug("SoundFlowMusicPlayer disposed");
    }

    /// <summary>
    /// Plays the track table this player was made with from a folder of loose files (the engine's tests).
    /// </summary>
    /// <param name="directory">The folder the table's file names are relative to.</param>
    internal void LoadTracks(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);

        if (!Directory.Exists(directory))
        {
            _logger.LogWarning("Music directory not found: {Directory}", directory);
        }

        LoadTracks(AudioBank.FromDirectory(directory, AudioBank.NoEffects(), _table));
    }

    private (string Path, MusicTrackDefinition Definition)? TryResolve(MusicTrack track)
    {
        AudioBank? bank;
        lock (_lock)
        {
            if (_disposed)
            {
                return null;
            }

            bank = _bank;
        }

        if (bank is null)
        {
            _logger.LogWarning("No audio bank loaded; cannot play {Track}", track);
            return null;
        }

        if (!bank.Music.TryGetValue(track, out MusicTrackDefinition? definition))
        {
            _logger.LogWarning("Music track has no cue: {Track}", track);
            return null;
        }

        if (!bank.Has(definition.File))
        {
            _logger.LogWarning("Music file not in the audio bank: {File}", definition.File);
            return null;
        }

        return (definition.File, definition);
    }

    private void StartFile(string path, MusicTrack track, MusicTrackDefinition definition, TimeSpan crossfade)
    {
        long requestId;
        lock (_lock)
        {
            requestId = ++_requestId;
            _currentTrack = track;
            _currentFile = path;
        }

        float gain = Decibels.ToGain(definition.GainDb);
        int fadeFrames = MixFormat.ToFrames(crossfade);
        _ = LoadAndPostAsync(path, requestId, clip =>
        {
            long loopEnd = definition.LoopEndFrame;
            bool loop = !definition.IsStinger;
            long end = Math.Min(loopEnd, clip.FrameCount);
            if (loop && loopEnd != long.MaxValue && loopEnd != clip.FrameCount && _logger.IsEnabled(LogLevel.Warning))
            {
                _logger.LogWarning("Loop end {LoopEnd} does not match {Frames} frames in {FilePath}", loopEnd, clip.FrameCount, path);
            }

            return RenderCommand.PlayMusic(new MusicRequest(clip, definition.LoopStartFrame, end, loop, gain, fadeFrames, definition.SyncGroup));
        });
    }

    private async Task LoadAndPostAsync(string path, long? requestId, Func<PcmClip, RenderCommand> createCommand)
    {
        Interlocked.Increment(ref _pendingLoads);
        try
        {
            PcmClip? clip = GetCached(path) ?? await _runLoad(() => Decode(path)).ConfigureAwait(false);
            if (clip is null)
            {
                return;
            }

            lock (_lock)
            {
                if (_disposed || (requestId is { } id && id != _requestId))
                {
                    // A newer request superseded this one while it was loading.
                    return;
                }
            }

            if (_output.TryStart())
            {
                _output.Renderer.TryPost(createCommand(clip));
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "Failed to play music: {FilePath}", path);
        }
        finally
        {
            Interlocked.Decrement(ref _pendingLoads);
        }
    }

    private PcmClip? GetCached(string path)
    {
        lock (_lock)
        {
            int index = _cache.FindIndex(entry => string.Equals(entry.Key, path, StringComparison.Ordinal));
            if (index < 0)
            {
                return null;
            }

            KeyValuePair<string, PcmClip> entry = _cache[index];
            _cache.RemoveAt(index);
            _cache.Add(entry);
            return entry.Value;
        }
    }

    private PcmClip? Decode(string path)
    {
        try
        {
            AudioBank? bank;
            lock (_lock)
            {
                bank = _bank;
            }

            using Stream? stream = bank?.Open(path);
            if (stream is null)
            {
                _logger.LogWarning("Music file not in the audio bank: {File}", path);
                return null;
            }

            PcmClip clip = PcmClip.FromDecoded(Path.GetFileName(path), _decoder.Decode(stream, path));
            lock (_lock)
            {
                if (!_disposed)
                {
                    _cache.RemoveAll(entry => string.Equals(entry.Key, path, StringComparison.Ordinal));
                    _cache.Add(new KeyValuePair<string, PcmClip>(path, clip));
                    if (_cache.Count > ClipCacheCapacity)
                    {
                        _cache.RemoveAt(0);
                    }
                }
            }

            return clip;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or NotSupportedException or UnauthorizedAccessException)
        {
            _logger.LogError(ex, "Failed to decode music {FilePath}", path);
            return null;
        }
    }

    private void ApplyBus()
    {
        _output.Renderer.SetMusicBus(_volume, _isMuted);
    }

    private void ApplyDucking()
    {
        _output.Renderer.TryPost(RenderCommand.ConfigureDucking(_duckingDb, MixFormat.ToFrames(_duckAttack), MixFormat.ToFrames(_duckRelease)));
    }
}
