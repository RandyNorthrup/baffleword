// <copyright file="IAudioOutput.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Audio.Engine;

/// <summary>
/// Where the mixing pipeline's output goes: the SoundFlow device, or an offline buffer in tests.
/// </summary>
internal interface IAudioOutput
{
    /// <summary>Gets the mixing pipeline that feeds the output.</summary>
    AudioRenderer Renderer { get; }

    /// <summary>Gets a value indicating whether the output is running.</summary>
    bool IsAvailable { get; }

    /// <summary>
    /// Starts the output if needed. Call it from a loading path, never from a play path:
    /// opening a device can take tens of milliseconds.
    /// </summary>
    /// <returns><see langword="true"/> when the output is running.</returns>
    bool TryStart();
}
