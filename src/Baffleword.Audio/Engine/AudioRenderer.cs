// <copyright file="AudioRenderer.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Audio.Engine;

using System.Collections.Concurrent;

/// <summary>
/// The whole mixing pipeline: sound-effect voices, music decks, ducking, buses and the master
/// limiter, rendered to interleaved 48 kHz stereo.
/// </summary>
/// <remarks>
/// <para>
/// Control threads only post value-type commands to a lock-free queue and write volatile bus
/// targets, so they never wait for the audio thread. <see cref="Render(Span{float})"/> runs on
/// the audio thread (or offline in tests), drains the queue and allocates nothing.
/// </para>
/// <para>
/// Voice limiting: a request that hits its effect's cap steals that effect's oldest voice.
/// A request that hits the global cap steals the oldest voice of strictly lower priority, or is
/// rejected. Stolen voices fade out over <see cref="StealFadeFrames"/> in a reserve slot.
/// </para>
/// </remarks>
internal sealed class AudioRenderer
{
    /// <summary>The default global voice cap.</summary>
    public const int DefaultMaxVoices = 24;

    /// <summary>Extra voice slots for voices fading out after a steal or stop.</summary>
    public const int ReserveVoices = 8;

    /// <summary>The fade applied to a stolen voice: 5 ms.</summary>
    public const int StealFadeFrames = 240;

    /// <summary>The largest block rendered in one pass; longer requests are split.</summary>
    public const int MaxBlockFrames = 1024;

    /// <summary>The shortest music fade, so even an immediate change does not click: 10 ms.</summary>
    public const int MinMusicFadeFrames = 480;

    private const int MaxPendingCommands = 4096;
    private const int MaxCommandsPerBlock = 512;
    private const int MusicDeckCount = 3;
    private const int BusRampFrames = 960;

    private readonly ConcurrentQueue<RenderCommand> _commands = new();
    private readonly SfxVoice[] _voices;
    private readonly MusicDeck[] _decks = new MusicDeck[MusicDeckCount];
    private readonly MusicDeck _stinger = new();
    private readonly Ducker _ducker;
    private readonly SmoothedGain _sfxGain;
    private readonly SmoothedGain _musicGain;
    private readonly PeakLimiter _limiter = new(ceilingDb: -1f, releaseMilliseconds: 60f);
    private readonly float[] _sfxBuffer = new float[MaxBlockFrames * MixFormat.Channels];
    private readonly float[] _bedBuffer = new float[MaxBlockFrames * MixFormat.Channels];
    private readonly float[] _stingerBuffer = new float[MaxBlockFrames * MixFormat.Channels];
    private int _pendingCommands;
    private long _voiceSequence;
    private long _nextHandleId;
    private volatile float _sfxTarget;
    private volatile float _musicTarget;
    private volatile bool _musicMuted;
    private volatile bool _musicActive;
    private int _activeVoices;
    private int _peakActiveVoices;
    private int _stolenVoices;
    private int _rejectedVoices;

    /// <summary>
    /// Initializes a new instance of the <see cref="AudioRenderer"/> class.
    /// </summary>
    /// <param name="maxVoices">The global voice cap.</param>
    public AudioRenderer(int maxVoices = DefaultMaxVoices)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxVoices);

        MaxVoices = maxVoices;
        _voices = new SfxVoice[maxVoices + ReserveVoices];
        for (int i = 0; i < _voices.Length; i++)
        {
            _voices[i] = new SfxVoice();
        }

        for (int i = 0; i < _decks.Length; i++)
        {
            _decks[i] = new MusicDeck();
        }

        _sfxTarget = 1f;
        _musicTarget = 1f;
        _sfxGain = new SmoothedGain(1f, BusRampFrames);
        _musicGain = new SmoothedGain(1f, BusRampFrames);
        _ducker = new Ducker(-10f, MixFormat.ToFrames(TimeSpan.FromMilliseconds(60)), MixFormat.ToFrames(TimeSpan.FromMilliseconds(500)));
    }

    /// <summary>Gets the delay the master limiter adds, in frames.</summary>
    public static int LatencyFrames => PeakLimiter.LookaheadFrames;

    /// <summary>Gets the global voice cap.</summary>
    public int MaxVoices { get; }

    /// <summary>Gets the number of voice slots, including the fade-out reserve.</summary>
    public int VoicePoolSize => _voices.Length;

    /// <summary>Gets the number of voices playing and not fading out (as of the last block).</summary>
    public int ActiveVoiceCount => Volatile.Read(ref _activeVoices);

    /// <summary>Gets the most voices that have played at once (not counting fade-outs).</summary>
    public int PeakActiveVoiceCount => Volatile.Read(ref _peakActiveVoices);

    /// <summary>Gets the number of voices cut to make room for others.</summary>
    public int StolenVoiceCount => Volatile.Read(ref _stolenVoices);

    /// <summary>Gets the number of requests dropped because no voice could be freed.</summary>
    public int RejectedVoiceCount => Volatile.Read(ref _rejectedVoices);

    /// <summary>Gets a value indicating whether any music deck or stinger is playing.</summary>
    public bool IsMusicActive => _musicActive;

    /// <summary>Gets a value indicating whether commands are waiting for the audio thread.</summary>
    public bool HasPendingCommands => Volatile.Read(ref _pendingCommands) > 0;

    /// <summary>Gets the current music-bed ducking gain.</summary>
    public float DuckGain => _ducker.Gain;

    /// <summary>
    /// Posts a command for the audio thread. Never blocks.
    /// </summary>
    /// <param name="command">The command.</param>
    /// <returns><see langword="false"/> when the queue is full (the audio thread is not draining it).</returns>
    public bool TryPost(in RenderCommand command)
    {
        if (Interlocked.Increment(ref _pendingCommands) > MaxPendingCommands)
        {
            Interlocked.Decrement(ref _pendingCommands);
            return false;
        }

        _commands.Enqueue(command);
        return true;
    }

    /// <summary>
    /// Creates a handle for a voice that is about to be posted.
    /// </summary>
    /// <returns>A new handle.</returns>
    public SoundHandle CreateHandle() => new(this, Interlocked.Increment(ref _nextHandleId));

    /// <summary>
    /// Sets the sound-effect bus level; changes ramp over 20 ms.
    /// </summary>
    /// <param name="volume">The linear volume.</param>
    /// <param name="muted">Whether the bus is muted.</param>
    public void SetSfxBus(float volume, bool muted)
    {
        _sfxTarget = muted ? 0f : Math.Max(0f, volume);
    }

    /// <summary>
    /// Sets the music bus level; changes ramp over 20 ms. While muted the music holds its position.
    /// </summary>
    /// <param name="volume">The linear volume.</param>
    /// <param name="muted">Whether the bus is muted.</param>
    public void SetMusicBus(float volume, bool muted)
    {
        _musicMuted = muted;
        _musicTarget = muted ? 0f : Math.Max(0f, volume);
    }

    /// <summary>
    /// Counts the voices of one effect that are playing and not fading out.
    /// </summary>
    /// <param name="effectId">The effect key.</param>
    /// <returns>The count.</returns>
    public int GetActiveVoiceCount(int effectId)
    {
        int count = 0;
        foreach (SfxVoice voice in _voices)
        {
            if (voice.IsActive && !voice.IsReleasing && voice.EffectId == effectId)
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>
    /// Counts every sounding voice, including fade-outs.
    /// </summary>
    /// <returns>The count.</returns>
    public int GetSoundingVoiceCount()
    {
        int count = 0;
        foreach (SfxVoice voice in _voices)
        {
            if (voice.IsActive)
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>
    /// Lists the resampling ratios of the voices playing an effect (diagnostics).
    /// </summary>
    /// <param name="effectId">The effect key.</param>
    /// <returns>The ratios.</returns>
    public IReadOnlyList<double> GetVoiceRatios(int effectId)
    {
        var ratios = new List<double>();
        foreach (SfxVoice voice in _voices)
        {
            if (voice.IsActive && voice.EffectId == effectId)
            {
                ratios.Add(voice.Ratio);
            }
        }

        return ratios;
    }

    /// <summary>
    /// Renders the next frames, overwriting the buffer. Runs on the audio thread; never blocks or allocates.
    /// </summary>
    /// <param name="output">Interleaved stereo output.</param>
    public void Render(Span<float> output)
    {
        int frames = output.Length / MixFormat.Channels;
        int done = 0;
        while (done < frames)
        {
            int block = Math.Min(MaxBlockFrames, frames - done);
            RenderBlock(output.Slice(done * MixFormat.Channels, block * MixFormat.Channels), block);
            done += block;
        }

        if (output.Length % MixFormat.Channels != 0)
        {
            output[^1] = 0f;
        }
    }

    private void RenderBlock(Span<float> output, int frames)
    {
        DrainCommands();

        int samples = frames * MixFormat.Channels;
        Span<float> sfx = _sfxBuffer.AsSpan(0, samples);
        Span<float> bed = _bedBuffer.AsSpan(0, samples);
        Span<float> stinger = _stingerBuffer.AsSpan(0, samples);
        sfx.Clear();
        bed.Clear();
        stinger.Clear();

        bool duck = _stinger.IsActive;
        foreach (SfxVoice voice in _voices)
        {
            if (voice.IsActive)
            {
                duck |= voice.DucksMusic;
                voice.Render(sfx, frames);
            }
        }

        _sfxGain.Target = _sfxTarget;
        _musicGain.Target = _musicTarget;
        bool holdMusic = _musicMuted && _musicGain.IsSilent;
        if (!holdMusic)
        {
            foreach (MusicDeck deck in _decks)
            {
                deck.Render(bed, frames);
            }

            _stinger.Render(stinger, frames);
        }

        for (int frame = 0; frame < frames; frame++)
        {
            int i = frame * MixFormat.Channels;
            float sfxGain = _sfxGain.Next();
            float musicGain = _musicGain.Next();
            float duckGain = holdMusic ? _ducker.Gain : _ducker.Next(duck);
            output[i] = (sfx[i] * sfxGain) + (((bed[i] * duckGain) + stinger[i]) * musicGain);
            output[i + 1] = (sfx[i + 1] * sfxGain) + (((bed[i + 1] * duckGain) + stinger[i + 1]) * musicGain);
        }

        _limiter.Process(output);
        PublishState();
    }

    private void PublishState()
    {
        int active = 0;
        foreach (SfxVoice voice in _voices)
        {
            if (voice.IsActive && !voice.IsReleasing)
            {
                active++;
            }
        }

        bool music = _stinger.IsActive;
        foreach (MusicDeck deck in _decks)
        {
            music |= deck.IsActive;
        }

        _musicActive = music;
        Volatile.Write(ref _activeVoices, active);
    }

    private void DrainCommands()
    {
        int processed = 0;
        while (processed < MaxCommandsPerBlock && _commands.TryDequeue(out RenderCommand command))
        {
            Interlocked.Decrement(ref _pendingCommands);
            processed++;
            Apply(command);
        }
    }

    private void Apply(in RenderCommand command)
    {
        switch (command.Kind)
        {
            case RenderCommandKind.PlayVoice:
                StartVoice(command.Voice);
                break;
            case RenderCommandKind.StopVoice:
                StopVoice(command.HandleId, command.FadeFrames);
                break;
            case RenderCommandKind.StopAllVoices:
                foreach (SfxVoice voice in _voices)
                {
                    voice.Release(command.FadeFrames);
                }

                break;
            case RenderCommandKind.PlayMusic:
                StartMusic(command.Music);
                break;
            case RenderCommandKind.StopMusic:
                int fade = Math.Max(MinMusicFadeFrames, command.FadeFrames);
                foreach (MusicDeck deck in _decks)
                {
                    deck.FadeOut(fade);
                }

                _stinger.FadeOut(fade);
                break;
            case RenderCommandKind.PlayStinger:
                _stinger.Start(command.Music with { Loop = false, FadeFrames = 0 });
                break;
            case RenderCommandKind.ConfigureDucking:
                _ducker.Configure(command.DuckDepthDb, command.DuckAttackFrames, command.DuckReleaseFrames);
                break;
            default:
                break;
        }
    }

    private void StartVoice(in VoiceRequest request)
    {
        if (request.MaxVoices > 0 && GetActiveVoiceCount(request.EffectId) >= request.MaxVoices)
        {
            SfxVoice? sameEffect = FindOldestActive(request.EffectId, belowPriority: null);
            if (sameEffect is not null)
            {
                sameEffect.Release(StealFadeFrames);
                _stolenVoices++;
            }
        }

        if (CountActive() >= MaxVoices)
        {
            SfxVoice? victim = FindOldestActive(effectId: null, belowPriority: request.Priority);
            if (victim is null)
            {
                _rejectedVoices++;
                request.Handle?.MarkStopped();
                return;
            }

            victim.Release(StealFadeFrames);
            _stolenVoices++;
        }

        SfxVoice slot = FindFreeSlot();
        slot.Start(request, ++_voiceSequence);

        int active = CountActive();
        if (active > _peakActiveVoices)
        {
            Volatile.Write(ref _peakActiveVoices, active);
        }
    }

    private void StopVoice(long handleId, int fadeFrames)
    {
        foreach (SfxVoice voice in _voices)
        {
            if (voice.IsActive && voice.Handle is { } handle && handle.Id == handleId)
            {
                voice.Release(fadeFrames);
            }
        }
    }

    private void StartMusic(in MusicRequest request)
    {
        int fade = Math.Max(MinMusicFadeFrames, request.FadeFrames);
        MusicDeck? target = null;
        long position = 0;
        foreach (MusicDeck deck in _decks)
        {
            if (!deck.IsActive)
            {
                target ??= deck;
            }
            else
            {
                if (request.SyncGroup is not null && request.SyncGroup == deck.SyncGroup)
                {
                    position = deck.Position;
                }

                deck.FadeOut(fade);
            }
        }

        if (target is null)
        {
            // Every deck is busy: reuse the quietest one.
            target = _decks[0];
            foreach (MusicDeck deck in _decks)
            {
                if (deck.FadeGain < target.FadeGain)
                {
                    target = deck;
                }
            }
        }

        target.Start(request with { FadeFrames = fade }, position);
    }

    private int CountActive()
    {
        int count = 0;
        foreach (SfxVoice voice in _voices)
        {
            if (voice.IsActive && !voice.IsReleasing)
            {
                count++;
            }
        }

        return count;
    }

    private SfxVoice? FindOldestActive(int? effectId, SoundPriority? belowPriority)
    {
        SfxVoice? oldest = null;
        foreach (SfxVoice voice in _voices)
        {
            if (!voice.IsActive || voice.IsReleasing)
            {
                continue;
            }

            if ((effectId is { } id && voice.EffectId != id) || (belowPriority is { } priority && voice.Priority >= priority))
            {
                continue;
            }

            if (oldest is null || voice.Sequence < oldest.Sequence)
            {
                oldest = voice;
            }
        }

        return oldest;
    }

    private SfxVoice FindFreeSlot()
    {
        SfxVoice? quietest = null;
        foreach (SfxVoice voice in _voices)
        {
            if (!voice.IsActive)
            {
                return voice;
            }

            if (voice.IsReleasing && (quietest is null || voice.Sequence < quietest.Sequence))
            {
                quietest = voice;
            }
        }

        // Only fade-outs remain in the reserve: cut the oldest of them.
        SfxVoice slot = quietest ?? _voices[0];
        slot.Kill();
        return slot;
    }
}
