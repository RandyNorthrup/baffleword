// <copyright file="RenderCommandKind.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Audio.Engine;

/// <summary>
/// The kinds of command posted to the audio thread.
/// </summary>
internal enum RenderCommandKind
{
    /// <summary>Start a sound-effect voice.</summary>
    PlayVoice,

    /// <summary>Fade out the voice owned by a handle.</summary>
    StopVoice,

    /// <summary>Fade out every sound-effect voice.</summary>
    StopAllVoices,

    /// <summary>Crossfade to a music track.</summary>
    PlayMusic,

    /// <summary>Fade out all music.</summary>
    StopMusic,

    /// <summary>Play a music stinger over the bed.</summary>
    PlayStinger,

    /// <summary>Change the ducking depth and timing.</summary>
    ConfigureDucking,
}
