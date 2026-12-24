// <copyright file="MusicDeck.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Audio.Engine;

/// <summary>
/// Plays one music track from memory with a sample-accurate loop and an equal-power fade.
/// </summary>
/// <remarks>
/// <para>
/// Playback runs from frame 0 and, when looping, wraps from <c>LoopEndFrame</c> to
/// <c>LoopStartFrame</c> at the exact frame inside the buffer (no per-buffer overshoot).
/// </para>
/// <para>
/// The fade gain is <c>sin(angle)</c> with the angle moving linearly between 0 and pi/2.
/// A deck fading in and a deck fading out at the same rate therefore have gains
/// <c>sin(phi)</c> and <c>cos(phi)</c>: their power always sums to one.
/// </para>
/// </remarks>
internal sealed class MusicDeck
{
    private const double FullAngle = Math.PI / 2.0;

    private PcmClip? _clip;
    private long _position;
    private long _loopStart;
    private long _loopEnd;
    private bool _loop;
    private float _gain;
    private double _angle;
    private double _angleStep;
    private bool _fading;

    /// <summary>Gets a value indicating whether the deck is playing.</summary>
    public bool IsActive { get; private set; }

    /// <summary>Gets the current fade gain (0 to 1).</summary>
    public float FadeGain => (float)Math.Sin(_angle);

    /// <summary>Gets the next frame the deck will read.</summary>
    public long Position => _position;

    /// <summary>Gets the shared timeline to which this deck belongs.</summary>
    public string? SyncGroup { get; private set; }

    /// <summary>
    /// Starts a track from its first frame.
    /// </summary>
    /// <param name="request">The track settings.</param>
    /// <param name="position">The outgoing loop's position for a matched crossfade.</param>
    public void Start(in MusicRequest request, long position = 0)
    {
        _clip = request.Clip;
        SyncGroup = request.SyncGroup;
        _gain = request.Gain;
        long frames = request.Clip.FrameCount;
        _loopStart = Math.Clamp(request.LoopStartFrame, 0, frames);
        _loopEnd = Math.Clamp(request.LoopEndFrame, 0, frames);
        _loop = request.Loop && _loopEnd > _loopStart;
        _position = _loop && position >= _loopStart ? _loopStart + ((position - _loopStart) % (_loopEnd - _loopStart)) : 0;

        if (request.FadeFrames <= 0)
        {
            _angle = FullAngle;
            _angleStep = 0;
            _fading = false;
        }
        else
        {
            _angle = 0;
            _angleStep = FullAngle / request.FadeFrames;
            _fading = true;
        }

        IsActive = frames > 0;
    }

    /// <summary>
    /// Fades the deck out from its current level at the rate of a full fade of the given length.
    /// </summary>
    /// <param name="fadeFrames">The length of a full fade in frames.</param>
    public void FadeOut(int fadeFrames)
    {
        if (IsActive)
        {
            _angleStep = -FullAngle / Math.Max(1, fadeFrames);
            _fading = true;
        }
    }

    /// <summary>
    /// Stops immediately.
    /// </summary>
    public void Stop()
    {
        IsActive = false;
        _clip = null;
    }

    /// <summary>
    /// Adds the next frames into an interleaved stereo mix buffer.
    /// </summary>
    /// <param name="mix">The mix buffer.</param>
    /// <param name="frames">The number of frames to render.</param>
    public void Render(Span<float> mix, int frames)
    {
        int done = 0;
        while (done < frames && IsActive && _clip is not null)
        {
            long end = _loop ? _loopEnd : _clip.FrameCount;
            int run = (int)Math.Min(frames - done, end - _position);
            if (run > 0)
            {
                MixRun(mix.Slice(done * MixFormat.Channels, run * MixFormat.Channels), run);
                done += run;
                _position += run;
            }

            if (_position >= end && IsActive)
            {
                if (_loop)
                {
                    _position = _loopStart;
                }
                else
                {
                    Stop();
                }
            }
        }
    }

    private void MixRun(Span<float> mix, int frames)
    {
        short[] samples = _clip!.Samples;
        int source = (int)(_position * MixFormat.Channels);

        int frame = 0;
        for (; frame < frames && _fading; frame++)
        {
            _angle = Math.Clamp(_angle + _angleStep, 0.0, FullAngle);
            float fadeGain = _gain * (float)Math.Sin(_angle);
            int i = frame * MixFormat.Channels;
            mix[i] += samples[source + i] * PcmClip.SampleToFloat * fadeGain;
            mix[i + 1] += samples[source + i + 1] * PcmClip.SampleToFloat * fadeGain;

            if (_angleStep > 0 && _angle >= FullAngle)
            {
                _fading = false;
            }
            else if (_angleStep < 0 && _angle <= 0)
            {
                // Faded out: the rest of this run (and the deck) is silent.
                _fading = false;
                Stop();
                return;
            }
        }

        float gain = _gain * (float)Math.Sin(_angle);
        for (int i = frame * MixFormat.Channels; i < frames * MixFormat.Channels; i++)
        {
            mix[i] += samples[source + i] * PcmClip.SampleToFloat * gain;
        }
    }
}
