// <copyright file="SignalAnalysis.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Audio.Tests.Support;

/// <summary>
/// Measurements on rendered audio.
/// </summary>
internal static class SignalAnalysis
{
    // Finds the first and last frames whose magnitude exceeds a threshold.
    public static (int First, int Last) ActiveRange(float[] mono, float threshold)
    {
        int first = Array.FindIndex(mono, s => Math.Abs(s) > threshold);
        int last = Array.FindLastIndex(mono, s => Math.Abs(s) > threshold);
        return (first, last);
    }

    // Root-mean-square level of a range.
    public static double Rms(float[] mono, int start, int length)
    {
        double sum = 0;
        for (int i = start; i < start + length; i++)
        {
            sum += mono[i] * (double)mono[i];
        }

        return Math.Sqrt(sum / length);
    }

    // The frequency of the strongest spectral peak (Hann window, FFT, parabolic interpolation).
    public static double DominantFrequency(float[] mono, int start, int length, int sampleRate)
    {
        int size = 1;
        while (size * 2 <= length)
        {
            size *= 2;
        }

        double[] re = new double[size];
        double[] im = new double[size];
        for (int i = 0; i < size; i++)
        {
            double window = 0.5 - (0.5 * Math.Cos(2 * Math.PI * i / (size - 1)));
            re[i] = mono[start + i] * window;
        }

        Fft(re, im);
        int best = 1;
        double bestMagnitude = 0;
        double[] magnitude = new double[(size / 2) + 1];
        for (int k = 1; k < magnitude.Length; k++)
        {
            magnitude[k] = Math.Sqrt((re[k] * re[k]) + (im[k] * im[k]));
            if (magnitude[k] > bestMagnitude)
            {
                bestMagnitude = magnitude[k];
                best = k;
            }
        }

        double offset = 0;
        if (best > 1 && best < magnitude.Length - 1)
        {
            double a = Math.Log(magnitude[best - 1] + 1e-30);
            double b = Math.Log(magnitude[best] + 1e-30);
            double c = Math.Log(magnitude[best + 1] + 1e-30);
            offset = 0.5 * (a - c) / (a - (2 * b) + c);
        }

        return (best + offset) * sampleRate / size;
    }

    private static void Fft(double[] re, double[] im)
    {
        int n = re.Length;
        for (int i = 1, j = 0; i < n; i++)
        {
            int bit = n >> 1;
            for (; (j & bit) != 0; bit >>= 1)
            {
                j ^= bit;
            }

            j ^= bit;
            if (i < j)
            {
                (re[i], re[j]) = (re[j], re[i]);
                (im[i], im[j]) = (im[j], im[i]);
            }
        }

        for (int length = 2; length <= n; length <<= 1)
        {
            double angle = -2 * Math.PI / length;
            for (int i = 0; i < n; i += length)
            {
                for (int k = 0; k < length / 2; k++)
                {
                    double wr = Math.Cos(angle * k);
                    double wi = Math.Sin(angle * k);
                    int a = i + k;
                    int b = a + (length / 2);
                    double tr = (re[b] * wr) - (im[b] * wi);
                    double ti = (re[b] * wi) + (im[b] * wr);
                    re[b] = re[a] - tr;
                    im[b] = im[a] - ti;
                    re[a] += tr;
                    im[a] += ti;
                }
            }
        }
    }
}
