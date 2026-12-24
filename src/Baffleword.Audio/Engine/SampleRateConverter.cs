// <copyright file="SampleRateConverter.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Audio.Engine;

/// <summary>
/// High-quality offline sample-rate conversion (64-tap Kaiser-windowed sinc), used once at load.
/// </summary>
internal static class SampleRateConverter
{
    private const int HalfTaps = 32;
    private const int Phases = 512;
    private const double Beta = 9.0;
    private const double Passband = 0.95;

    /// <summary>
    /// Converts interleaved audio between sample rates, preserving duration and pitch.
    /// </summary>
    /// <param name="interleaved">The interleaved source samples.</param>
    /// <param name="channels">The channel count.</param>
    /// <param name="sourceRate">The source sample rate in hertz.</param>
    /// <param name="targetRate">The target sample rate in hertz.</param>
    /// <returns>The converted interleaved samples (the input itself when the rates match).</returns>
    public static float[] Convert(float[] interleaved, int channels, int sourceRate, int targetRate)
    {
        ArgumentNullException.ThrowIfNull(interleaved);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(channels);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sourceRate);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(targetRate);

        if (sourceRate == targetRate)
        {
            return interleaved;
        }

        int sourceFrames = interleaved.Length / channels;
        long targetFrames = (long)Math.Round((double)sourceFrames * targetRate / sourceRate);
        if (targetFrames * channels > Array.MaxLength)
        {
            throw new InvalidDataException("The converted audio is too long.");
        }

        double step = (double)sourceRate / targetRate;
        var kernel = new WindowedSincTable(HalfTaps, Phases, Passband * Math.Min(1.0, (double)targetRate / sourceRate), Beta);
        float[] output = new float[targetFrames * channels];
        Span<float> weights = stackalloc float[kernel.Taps];
        Span<double> accumulators = channels <= 8 ? stackalloc double[channels] : new double[channels];

        for (long frame = 0; frame < targetFrames; frame++)
        {
            double position = frame * step;
            long center = (long)Math.Floor(position);
            kernel.GetWeights(position - center, weights);
            accumulators.Clear();

            long first = center - HalfTaps + 1;
            for (int k = 0; k < weights.Length; k++)
            {
                long source = first + k;
                if (source < 0 || source >= sourceFrames)
                {
                    continue;
                }

                long baseIndex = source * channels;
                for (int c = 0; c < channels; c++)
                {
                    accumulators[c] += weights[k] * interleaved[baseIndex + c];
                }
            }

            long outIndex = frame * channels;
            for (int c = 0; c < channels; c++)
            {
                output[outIndex + c] = (float)accumulators[c];
            }
        }

        return output;
    }
}
