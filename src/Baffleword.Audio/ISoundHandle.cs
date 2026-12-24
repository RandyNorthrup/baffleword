// <copyright file="ISoundHandle.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Audio;

/// <summary>
/// Controls one playing voice, such as a looping sound effect.
/// </summary>
public interface ISoundHandle
{
    /// <summary>
    /// Gets a value indicating whether the voice is still playing (or about to start).
    /// </summary>
    /// <remarks>
    /// Becomes <see langword="false"/> once the voice ends, is stopped, is stolen by a
    /// higher-priority voice, or could not be started.
    /// </remarks>
    bool IsPlaying { get; }

    /// <summary>
    /// Stops the voice after a fade-out. Calling it again, or after the voice ended, has no effect.
    /// </summary>
    /// <param name="fadeOut">The fade-out duration. <see cref="TimeSpan.Zero"/> stops as fast as a click-free ramp allows.</param>
    void StopPlayback(TimeSpan fadeOut);
}
