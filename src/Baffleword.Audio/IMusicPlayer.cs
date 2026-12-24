// <copyright file="IMusicPlayer.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Audio;

/// <summary>
/// Plays background music: sample-accurate loops, equal-power crossfades between tracks,
/// and stingers that duck the music bed.
/// </summary>
/// <remarks>
/// Every method returns immediately. Tracks are decoded on a background thread and start
/// when ready; a newer request supersedes an older one that is still loading.
/// </remarks>
public interface IMusicPlayer : IDisposable
{
    /// <summary>
    /// Gets or sets a value indicating whether music is muted. Muting fades out and holds
    /// the playback position; unmuting resumes from it.
    /// </summary>
    bool IsMuted { get; set; }

    /// <summary>
    /// Gets or sets the music volume (0.0 to 1.0).
    /// </summary>
    float Volume { get; set; }

    /// <summary>
    /// Gets a value indicating whether music is currently playing (or loading to play).
    /// </summary>
    bool IsPlaying { get; }

    /// <summary>
    /// Gets the named track most recently requested, or <see langword="null"/> when none is playing.
    /// </summary>
    MusicTrack? CurrentTrack { get; }

    /// <summary>
    /// Gets or sets the default crossfade duration used by <see cref="PlayTrack(MusicTrack)"/>.
    /// </summary>
    TimeSpan CrossfadeDuration { get; set; }

    /// <summary>
    /// Gets or sets how far the music bed drops while a stinger plays, in decibels (negative).
    /// </summary>
    float DuckingDb { get; set; }

    /// <summary>
    /// Gets or sets how long the music bed takes to reach the ducked level.
    /// </summary>
    TimeSpan DuckAttack { get; set; }

    /// <summary>
    /// Gets or sets how long the music bed takes to recover after the stinger ends.
    /// </summary>
    TimeSpan DuckRelease { get; set; }

    /// <summary>
    /// Gives the player the bank's music cues. A track is decoded when it is first played.
    /// </summary>
    /// <param name="bank">The packed sounds and music, by cue.</param>
    void LoadTracks(AudioBank bank);

    /// <summary>
    /// Crossfades to a named track over <see cref="CrossfadeDuration"/>. Requesting the track
    /// that is already playing has no effect.
    /// </summary>
    /// <param name="track">The track to play.</param>
    void PlayTrack(MusicTrack track);

    /// <summary>
    /// Crossfades to a named track over the given duration with equal-power curves.
    /// </summary>
    /// <param name="track">The track to play.</param>
    /// <param name="crossfade">The crossfade duration.</param>
    void PlayTrack(MusicTrack track, TimeSpan crossfade);

    /// <summary>
    /// Plays a track once on top of the current music, ducking the music bed while it plays.
    /// </summary>
    /// <param name="track">The stinger track.</param>
    void PlayStinger(MusicTrack track);

    /// <summary>
    /// Fades out all music.
    /// </summary>
    /// <param name="fadeOut">The fade-out duration.</param>
    void StopMusic(TimeSpan fadeOut);
}
