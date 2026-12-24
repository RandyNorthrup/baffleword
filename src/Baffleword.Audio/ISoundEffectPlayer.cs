// <copyright file="ISoundEffectPlayer.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Audio;

/// <summary>
/// Plays sound effects from a data table of per-effect settings.
/// </summary>
/// <remarks>
/// Every play method returns immediately: it never decodes, opens files or waits for the
/// audio thread. Effects are decoded once by <see cref="Preload(AudioBank)"/>.
/// </remarks>
public interface ISoundEffectPlayer : IDisposable
{
    /// <summary>
    /// Gets or sets a value indicating whether sound effects are muted.
    /// </summary>
    bool IsMuted { get; set; }

    /// <summary>
    /// Gets or sets the master volume for sound effects (0.0 to 1.0). Changes apply to playing voices.
    /// </summary>
    float Volume { get; set; }

    /// <summary>
    /// Plays a sound effect once.
    /// </summary>
    /// <param name="effect">The sound effect to play.</param>
    void Play(SoundEffect effect);

    /// <summary>
    /// Plays a sound effect once with per-trigger pitch and gain adjustments.
    /// </summary>
    /// <param name="effect">The sound effect to play.</param>
    /// <param name="options">The pitch and gain adjustments.</param>
    void Play(SoundEffect effect, SoundPlayOptions options);

    /// <summary>
    /// Starts a sound effect looping until its handle is stopped.
    /// </summary>
    /// <param name="effect">The sound effect to loop.</param>
    /// <returns>A handle that stops the loop; its <see cref="ISoundHandle.IsPlaying"/> is
    /// <see langword="false"/> when the loop could not start.</returns>
    ISoundHandle PlayLoop(SoundEffect effect);

    /// <summary>
    /// Fades out every playing sound effect, including loops.
    /// </summary>
    void StopAll();

    /// <summary>
    /// Decodes every sound effect cue of the bank, once, into memory.
    /// </summary>
    /// <param name="bank">The packed sounds and music, by cue.</param>
    void Preload(AudioBank bank);
}
