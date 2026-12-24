// <copyright file="LoudnessMeter.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Audio.Tests.Support;

/// <summary>
/// ITU-R BS.1770-4 loudness at 48 kHz, matching tools/audio/build_audio_assets.py.
/// </summary>
internal static class LoudnessMeter
{
    private const int SampleRate = 48000;

    // BS.1770-4 K-weighting at 48 kHz: high-shelf pre-filter, then RLB high-pass.
    private static readonly double[] _shelfB = [1.53512485958697, -2.69169618940638, 1.19839281085285];
    private static readonly double[] _shelfA = [1.0, -1.69065929318241, 0.73248077421585];
    private static readonly double[] _highPassB = [1.0, -2.0, 1.0];
    private static readonly double[] _highPassA = [1.0, -1.99004745483398, 0.99007225036621];

    // The maximum K-weighted loudness of the mono fold over 100 ms windows (10 ms hop), in LUFS.
    // The whole signal is one window when it is shorter than 100 ms.
    public static double MaxShortWindowLoudness(float[] interleavedStereo)
    {
        int frames = interleavedStereo.Length / 2;
        double[] mono = new double[frames];
        for (int i = 0; i < frames; i++)
        {
            mono[i] = 0.5 * (interleavedStereo[i * 2] + (double)interleavedStereo[(i * 2) + 1]);
        }

        double[] squared = KWeightSquared(mono);
        const int Window = SampleRate / 10;
        const int Hop = SampleRate / 100;
        double meanSquare;
        if (frames <= Window)
        {
            meanSquare = squared.Average();
        }
        else
        {
            double[] prefix = Prefix(squared);
            meanSquare = 0;
            for (int start = 0; start + Window <= frames; start += Hop)
            {
                meanSquare = Math.Max(meanSquare, (prefix[start + Window] - prefix[start]) / Window);
            }
        }

        return -0.691 + (10 * Math.Log10(Math.Max(meanSquare, 1e-20)));
    }

    // BS.1770-4 gated integrated loudness of a stereo signal, in LUFS.
    public static double Integrated(float[] interleavedStereo)
    {
        int frames = interleavedStereo.Length / 2;
        const int Block = SampleRate * 4 / 10;
        const int Hop = SampleRate / 10;
        double[][] prefixes = new double[2][];
        for (int channel = 0; channel < 2; channel++)
        {
            double[] samples = new double[frames];
            for (int i = 0; i < frames; i++)
            {
                samples[i] = interleavedStereo[(i * 2) + channel];
            }

            prefixes[channel] = Prefix(KWeightSquared(samples));
        }

        var energies = new List<double>();
        if (frames < Block)
        {
            energies.Add((prefixes[0][frames] + prefixes[1][frames]) / frames);
        }
        else
        {
            for (int start = 0; start + Block <= frames; start += Hop)
            {
                energies.Add(((prefixes[0][start + Block] - prefixes[0][start]) + (prefixes[1][start + Block] - prefixes[1][start])) / Block);
            }
        }

        static double Loudness(double energy) => -0.691 + (10 * Math.Log10(Math.Max(energy, 1e-20)));
        List<double> absolute = energies.Where(e => Loudness(e) > -70.0).ToList();
        if (absolute.Count == 0)
        {
            return -70.0;
        }

        double relative = Loudness(absolute.Average()) - 10.0;
        return Loudness(absolute.Where(e => Loudness(e) > relative).Average());
    }

    private static double[] KWeightSquared(double[] input)
    {
        double[] stage = Biquad(input, _shelfB, _shelfA);
        double[] output = Biquad(stage, _highPassB, _highPassA);
        for (int i = 0; i < output.Length; i++)
        {
            output[i] *= output[i];
        }

        return output;
    }

    private static double[] Biquad(double[] x, double[] b, double[] a)
    {
        double[] y = new double[x.Length];
        double x1 = 0;
        double x2 = 0;
        double y1 = 0;
        double y2 = 0;
        for (int i = 0; i < x.Length; i++)
        {
            double value = (b[0] * x[i]) + (b[1] * x1) + (b[2] * x2) - (a[1] * y1) - (a[2] * y2);
            x2 = x1;
            x1 = x[i];
            y2 = y1;
            y1 = value;
            y[i] = value;
        }

        return y;
    }

    private static double[] Prefix(double[] values)
    {
        double[] prefix = new double[values.Length + 1];
        for (int i = 0; i < values.Length; i++)
        {
            prefix[i + 1] = prefix[i] + values[i];
        }

        return prefix;
    }
}
