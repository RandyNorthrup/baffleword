// <copyright file="OfflineRender.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Audio.Tests.Support;

using Baffleword.Audio.Engine;

/// <summary>
/// Pulls audio from the mixing pipeline the way a device callback does.
/// </summary>
internal static class OfflineRender
{
    public static float[] Render(AudioRenderer renderer, int frames, int blockFrames = 480)
    {
        float[] output = new float[frames * 2];
        int done = 0;
        while (done < frames)
        {
            int block = Math.Min(blockFrames, frames - done);
            renderer.Render(output.AsSpan(done * 2, block * 2));
            done += block;
        }

        return output;
    }

    public static float[] Render(SoundFlowAudioDevice device, int frames, int blockFrames = 480)
    {
        float[] output = new float[frames * 2];
        float[] block = new float[blockFrames * 2];
        int done = 0;
        while (done < frames)
        {
            int count = Math.Min(blockFrames, frames - done);
            Span<float> span = block.AsSpan(0, count * 2);
            device.RenderOffline(span);
            span.CopyTo(output.AsSpan(done * 2));
            done += count;
        }

        return output;
    }

    /// <summary>
    /// Extracts one channel of interleaved stereo audio.
    /// </summary>
    /// <param name="interleaved">The stereo audio.</param>
    /// <param name="channel">0 for left, 1 for right.</param>
    /// <returns>The channel samples.</returns>
    public static float[] Channel(float[] interleaved, int channel)
    {
        float[] samples = new float[interleaved.Length / 2];
        for (int i = 0; i < samples.Length; i++)
        {
            samples[i] = interleaved[(i * 2) + channel];
        }

        return samples;
    }
}
