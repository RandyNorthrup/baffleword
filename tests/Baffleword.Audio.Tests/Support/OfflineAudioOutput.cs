// <copyright file="OfflineAudioOutput.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Audio.Tests.Support;

using Baffleword.Audio.Engine;

/// <summary>
/// An audio output with no device: tests pull audio from <see cref="Renderer"/> directly.
/// </summary>
internal sealed class OfflineAudioOutput : IAudioOutput
{
    public OfflineAudioOutput(int maxVoices = AudioRenderer.DefaultMaxVoices)
    {
        Renderer = new AudioRenderer(maxVoices);
    }

    public AudioRenderer Renderer { get; }

    public bool IsAvailable => true;

    public int StartCalls { get; private set; }

    public bool TryStart()
    {
        StartCalls++;
        return true;
    }

    /// <summary>
    /// Renders frames in device-sized blocks and returns the interleaved stereo output.
    /// </summary>
    /// <param name="frames">The number of frames.</param>
    /// <param name="blockFrames">The block size of each render call.</param>
    /// <returns>The rendered audio.</returns>
    public float[] Render(int frames, int blockFrames = 480)
    {
        return OfflineRender.Render(Renderer, frames, blockFrames);
    }
}
