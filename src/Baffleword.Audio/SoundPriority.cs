// <copyright file="SoundPriority.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Audio;

/// <summary>
/// Steal priority of a sound effect when the global voice cap is reached.
/// </summary>
/// <remarks>
/// A new voice may only steal a playing voice of strictly lower priority.
/// </remarks>
public enum SoundPriority
{
    /// <summary>Ambient or rapid-fire sounds that are the first to be cut.</summary>
    Low = 0,

    /// <summary>Ordinary interface and feedback sounds.</summary>
    Normal = 1,

    /// <summary>Stingers and key feedback that should always be heard.</summary>
    High = 2,
}
