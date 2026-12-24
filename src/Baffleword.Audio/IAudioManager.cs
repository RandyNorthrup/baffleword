// <copyright file="IAudioManager.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Audio;

/// <summary>
/// Top-level audio management combining sound effects and music.
/// </summary>
public interface IAudioManager : IDisposable
{
    /// <summary>
    /// Gets the sound effect player.
    /// </summary>
    ISoundEffectPlayer SoundEffects { get; }

    /// <summary>
    /// Gets the music player.
    /// </summary>
    IMusicPlayer Music { get; }

    /// <summary>
    /// Initializes the audio system from the game's packed audio: decodes every sound effect once, gives the music
    /// player the bank's tracks and starts the menu track.
    /// </summary>
    /// <param name="bank">The packed sounds and music, by cue.</param>
    void Initialize(AudioBank bank);
}
