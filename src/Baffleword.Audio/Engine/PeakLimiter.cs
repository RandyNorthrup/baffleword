// <copyright file="PeakLimiter.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Audio.Engine;

/// <summary>
/// Master safety limiter: 1 ms look-ahead, smooth gain reduction, exponential release.
/// </summary>
/// <remarks>
/// The required gain of each frame passes through a sliding minimum and then a moving average,
/// both one look-ahead window long. The averaged gain therefore ramps down smoothly before a peak
/// and is never above the gain that peak requires when it leaves the delay line, so the output
/// never exceeds the ceiling. Signals below the ceiling pass through unchanged, only delayed.
/// </remarks>
internal sealed class PeakLimiter
{
    /// <summary>The look-ahead (and output delay) in frames: 1 ms at 48 kHz.</summary>
    public const int LookaheadFrames = 48;

    private const int Window = LookaheadFrames + 1;

    private readonly float _ceiling;
    private readonly float _releaseCoefficient;
    private readonly float[] _delayLeft = new float[Window];
    private readonly float[] _delayRight = new float[Window];
    private readonly float[] _required = new float[Window];
    private readonly float[] _minima = new float[Window];
    private double _minimaSum = Window;
    private int _index;
    private int _reducingFrames;
    private float _gain = 1f;

    /// <summary>
    /// Initializes a new instance of the <see cref="PeakLimiter"/> class.
    /// </summary>
    /// <param name="ceilingDb">The output ceiling in dBFS.</param>
    /// <param name="releaseMilliseconds">The release time constant.</param>
    public PeakLimiter(float ceilingDb, float releaseMilliseconds)
    {
        _ceiling = Decibels.ToGain(ceilingDb);
        _releaseCoefficient = 1f - MathF.Exp(-1f / (releaseMilliseconds / 1000f * MixFormat.SampleRate));
        Array.Fill(_required, 1f);
        Array.Fill(_minima, 1f);
    }

    /// <summary>Gets the gain applied to the most recent output frame.</summary>
    public float CurrentGain => _gain;

    /// <summary>
    /// Limits interleaved stereo audio in place (delayed by <see cref="LookaheadFrames"/>).
    /// </summary>
    /// <param name="interleaved">The audio to process.</param>
    public void Process(Span<float> interleaved)
    {
        int frames = interleaved.Length / MixFormat.Channels;
        for (int frame = 0; frame < frames; frame++)
        {
            int i = frame * MixFormat.Channels;
            float left = interleaved[i];
            float right = interleaved[i + 1];
            float peak = Math.Max(Math.Abs(left), Math.Abs(right));
            float required = peak > _ceiling ? _ceiling / peak : 1f;

            int slot = _index;
            int oldest = slot + 1 == Window ? 0 : slot + 1;

            if (_required[slot] < 1f)
            {
                _reducingFrames--;
            }

            if (required < 1f)
            {
                _reducingFrames++;
            }

            _required[slot] = required;
            float minimum = _reducingFrames == 0 ? 1f : Minimum(_required);
            _minimaSum += minimum - _minima[slot];
            _minima[slot] = minimum;
            float averaged = (float)(_minimaSum / Window);

            float released = _gain + ((1f - _gain) * _releaseCoefficient);
            _gain = Math.Min(averaged, released);

            interleaved[i] = _delayLeft[oldest] * _gain;
            interleaved[i + 1] = _delayRight[oldest] * _gain;
            _delayLeft[slot] = left;
            _delayRight[slot] = right;
            _index = oldest;
        }
    }

    private static float Minimum(float[] values)
    {
        float minimum = 1f;
        foreach (float value in values)
        {
            minimum = Math.Min(minimum, value);
        }

        return minimum;
    }
}
