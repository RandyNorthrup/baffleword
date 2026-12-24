// <copyright file="WindowedSincTable.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Audio.Engine;

/// <summary>
/// A precomputed Kaiser-windowed sinc interpolation kernel for band-limited resampling.
/// </summary>
/// <remarks>
/// For a read position <c>p</c> with <c>center = floor(p)</c> and <c>fraction = p - center</c>,
/// tap <c>k</c> applies to source frame <c>center - HalfTaps + 1 + k</c>. Rows are stored for
/// <see cref="Phases"/> + 1 evenly spaced fractions and blended linearly between neighbors.
/// Each row is normalized to unity DC gain.
/// </remarks>
internal sealed class WindowedSincTable
{
    private readonly float[] _table;

    /// <summary>
    /// Initializes a new instance of the <see cref="WindowedSincTable"/> class.
    /// </summary>
    /// <param name="halfTaps">Taps on each side of the read position.</param>
    /// <param name="phases">Number of fractional phases.</param>
    /// <param name="cutoff">Cutoff as a fraction of the source Nyquist frequency (0 to 1].</param>
    /// <param name="beta">Kaiser window shape (higher means more stopband attenuation).</param>
    public WindowedSincTable(int halfTaps, int phases, double cutoff, double beta)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(halfTaps, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(phases, 1);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(cutoff);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(cutoff, 1.0);

        HalfTaps = halfTaps;
        Phases = phases;
        Cutoff = cutoff;
        _table = new float[(phases + 1) * Taps];

        double windowNorm = BesselI0(beta);
        double[] row = new double[Taps];
        for (int phase = 0; phase <= phases; phase++)
        {
            double fraction = (double)phase / phases;
            double sum = 0;
            for (int k = 0; k < Taps; k++)
            {
                double distance = k - halfTaps + 1 - fraction;
                double x = distance / halfTaps;
                double window = Math.Abs(x) >= 1.0 ? 0.0 : BesselI0(beta * Math.Sqrt(1.0 - (x * x))) / windowNorm;
                row[k] = cutoff * Sinc(cutoff * distance) * window;
                sum += row[k];
            }

            for (int k = 0; k < Taps; k++)
            {
                _table[(phase * Taps) + k] = (float)(row[k] / sum);
            }
        }
    }

    /// <summary>Gets the number of taps on each side of the read position.</summary>
    public int HalfTaps { get; }

    /// <summary>Gets the total number of taps.</summary>
    public int Taps => HalfTaps * 2;

    /// <summary>Gets the number of fractional phases.</summary>
    public int Phases { get; }

    /// <summary>Gets the cutoff as a fraction of the source Nyquist frequency.</summary>
    public double Cutoff { get; }

    /// <summary>
    /// Writes the tap weights for a fractional read offset.
    /// </summary>
    /// <param name="fraction">The fractional part of the read position, in [0, 1).</param>
    /// <param name="weights">Destination with at least <see cref="Taps"/> elements.</param>
    public void GetWeights(double fraction, Span<float> weights)
    {
        double scaled = fraction * Phases;
        int phase = (int)scaled;
        if (phase >= Phases)
        {
            phase = Phases - 1;
        }

        float blend = (float)(scaled - phase);
        int taps = Taps;
        ReadOnlySpan<float> low = _table.AsSpan(phase * taps, taps);
        ReadOnlySpan<float> high = _table.AsSpan((phase + 1) * taps, taps);
        for (int k = 0; k < taps; k++)
        {
            weights[k] = low[k] + ((high[k] - low[k]) * blend);
        }
    }

    private static double Sinc(double x)
    {
        if (Math.Abs(x) < 1e-12)
        {
            return 1.0;
        }

        double px = Math.PI * x;
        return Math.Sin(px) / px;
    }

    private static double BesselI0(double x)
    {
        // Power series of the zeroth-order modified Bessel function of the first kind.
        double sum = 1.0;
        double term = 1.0;
        double halfX = x / 2.0;
        for (int k = 1; k < 64; k++)
        {
            term *= halfX / k;
            double squared = term * term;
            sum += squared;
            if (squared < sum * 1e-17)
            {
                break;
            }
        }

        return sum;
    }
}
