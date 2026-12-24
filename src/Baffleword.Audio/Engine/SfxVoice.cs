// <copyright file="SfxVoice.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Audio.Engine;

/// <summary>
/// One preallocated sound-effect voice. Reads a shared decoded clip, so starting a voice
/// allocates nothing; pitch changes resample with a windowed-sinc kernel.
/// </summary>
internal sealed class SfxVoice
{
    /// <summary>The shortest release ramp, so even an immediate stop does not click.</summary>
    public const int MinReleaseFrames = 48;

    private readonly float[] _weights = new float[PitchKernels.Taps];
    private PcmClip? _clip;
    private double _position;
    private double _ratio = 1.0;
    private WindowedSincTable? _kernel;
    private bool _loop;
    private float _releaseStartGain;
    private int _releaseFrames;
    private int _releaseRemaining;

    /// <summary>Gets a value indicating whether the voice is sounding.</summary>
    public bool IsActive { get; private set; }

    /// <summary>Gets a value indicating whether the voice is fading out.</summary>
    public bool IsReleasing { get; private set; }

    /// <summary>Gets the effect key.</summary>
    public int EffectId { get; private set; }

    /// <summary>Gets the steal priority.</summary>
    public SoundPriority Priority { get; private set; }

    /// <summary>Gets the start order; lower is older.</summary>
    public long Sequence { get; private set; }

    /// <summary>Gets a value indicating whether the music bed ducks while this voice plays.</summary>
    public bool DucksMusic { get; private set; }

    /// <summary>Gets the handle that controls the voice, if any.</summary>
    public SoundHandle? Handle { get; private set; }

    /// <summary>Gets the resampling ratio (source frames per output frame).</summary>
    public double Ratio => _ratio;

    /// <summary>Gets the linear voice gain.</summary>
    public float Gain { get; private set; }

    /// <summary>
    /// Starts the voice from the beginning of a clip.
    /// </summary>
    /// <param name="request">The voice settings.</param>
    /// <param name="sequence">The start order.</param>
    public void Start(in VoiceRequest request, long sequence)
    {
        _clip = request.Clip;
        _position = 0;
        _ratio = request.Ratio;
        _kernel = request.Kernel is { } kernel && kernel.Taps <= _weights.Length ? kernel : null;
        _loop = request.Loop;
        _releaseStartGain = 1f;
        _releaseFrames = 0;
        _releaseRemaining = 0;
        Gain = request.Gain;
        EffectId = request.EffectId;
        Priority = request.Priority;
        DucksMusic = request.DucksMusic;
        Handle = request.Handle;
        Sequence = sequence;
        IsReleasing = false;
        IsActive = request.Clip.FrameCount > 0;
        if (!IsActive)
        {
            Kill();
        }
    }

    /// <summary>
    /// Starts a linear fade-out; the voice ends after exactly the fade length.
    /// </summary>
    /// <param name="fadeFrames">The fade length in frames. A shorter fade already running wins.</param>
    public void Release(int fadeFrames)
    {
        if (!IsActive)
        {
            return;
        }

        int frames = Math.Max(MinReleaseFrames, fadeFrames);
        if (IsReleasing && frames >= _releaseRemaining)
        {
            return;
        }

        _releaseStartGain = CurrentReleaseGain();
        _releaseFrames = frames;
        _releaseRemaining = frames;
        IsReleasing = true;
    }

    /// <summary>
    /// Ends the voice immediately and marks its handle stopped.
    /// </summary>
    public void Kill()
    {
        IsActive = false;
        IsReleasing = false;
        _clip = null;
        _kernel = null;
        Handle?.MarkStopped();
        Handle = null;
    }

    /// <summary>
    /// Adds the voice's next frames into an interleaved stereo mix buffer.
    /// </summary>
    /// <param name="mix">The mix buffer.</param>
    /// <param name="frames">The number of frames to render.</param>
    public void Render(Span<float> mix, int frames)
    {
        if (!IsActive || _clip is null)
        {
            return;
        }

        short[] samples = _clip.Samples;
        int length = _clip.FrameCount;
        for (int frame = 0; frame < frames; frame++)
        {
            float envelope = Gain;
            if (IsReleasing)
            {
                if (_releaseRemaining == 0)
                {
                    Kill();
                    return;
                }

                envelope *= CurrentReleaseGain();
                _releaseRemaining--;
            }

            float left;
            float right;
            if (_kernel is null)
            {
                int index = (int)_position * MixFormat.Channels;
                left = samples[index] * PcmClip.SampleToFloat;
                right = samples[index + 1] * PcmClip.SampleToFloat;
            }
            else
            {
                (left, right) = Interpolate(samples, length);
            }

            int output = frame * MixFormat.Channels;
            mix[output] += left * envelope;
            mix[output + 1] += right * envelope;

            _position += _ratio;
            if (_position >= length)
            {
                if (!_loop)
                {
                    Kill();
                    return;
                }

                _position -= length;
            }
        }
    }

    private float CurrentReleaseGain() =>
        IsReleasing ? _releaseStartGain * _releaseRemaining / _releaseFrames : _releaseStartGain;

    private (float Left, float Right) Interpolate(short[] samples, int length)
    {
        double floor = Math.Floor(_position);
        int center = (int)floor;
        WindowedSincTable kernel = _kernel!;
        kernel.GetWeights(_position - floor, _weights);
        int taps = kernel.Taps;
        int first = center - kernel.HalfTaps + 1;
        float left = 0f;
        float right = 0f;

        if (first >= 0 && first + taps <= length)
        {
            int index = first * MixFormat.Channels;
            for (int k = 0; k < taps; k++)
            {
                float weight = _weights[k];
                left += weight * samples[index];
                right += weight * samples[index + 1];
                index += MixFormat.Channels;
            }
        }
        else
        {
            for (int k = 0; k < taps; k++)
            {
                int source = first + k;
                if (_loop)
                {
                    source %= length;
                    if (source < 0)
                    {
                        source += length;
                    }
                }
                else if (source < 0 || source >= length)
                {
                    continue;
                }

                float weight = _weights[k];
                left += weight * samples[source * MixFormat.Channels];
                right += weight * samples[(source * MixFormat.Channels) + 1];
            }
        }

        return (left * PcmClip.SampleToFloat, right * PcmClip.SampleToFloat);
    }
}
