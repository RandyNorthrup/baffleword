// <copyright file="RenderCommand.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Audio.Engine;

/// <summary>
/// A command from a control thread to the audio thread. A value type, so posting allocates nothing.
/// </summary>
internal readonly record struct RenderCommand
{
    /// <summary>Gets the command kind.</summary>
    public RenderCommandKind Kind { get; private init; }

    /// <summary>Gets the voice to start (<see cref="RenderCommandKind.PlayVoice"/>).</summary>
    public VoiceRequest Voice { get; private init; }

    /// <summary>Gets the track to start (<see cref="RenderCommandKind.PlayMusic"/>, <see cref="RenderCommandKind.PlayStinger"/>).</summary>
    public MusicRequest Music { get; private init; }

    /// <summary>Gets the handle id (<see cref="RenderCommandKind.StopVoice"/>).</summary>
    public long HandleId { get; private init; }

    /// <summary>Gets the fade length in frames (stop commands).</summary>
    public int FadeFrames { get; private init; }

    /// <summary>Gets the ducking depth in dB (<see cref="RenderCommandKind.ConfigureDucking"/>).</summary>
    public float DuckDepthDb { get; private init; }

    /// <summary>Gets the ducking attack in frames.</summary>
    public int DuckAttackFrames { get; private init; }

    /// <summary>Gets the ducking release in frames.</summary>
    public int DuckReleaseFrames { get; private init; }

    /// <summary>Creates a command that starts a voice.</summary>
    /// <param name="request">The voice to start.</param>
    /// <returns>The command.</returns>
    public static RenderCommand PlayVoice(in VoiceRequest request) => new() { Kind = RenderCommandKind.PlayVoice, Voice = request };

    /// <summary>Creates a command that fades out one voice.</summary>
    /// <param name="handleId">The handle id.</param>
    /// <param name="fadeFrames">The fade length.</param>
    /// <returns>The command.</returns>
    public static RenderCommand StopVoice(long handleId, int fadeFrames) =>
        new() { Kind = RenderCommandKind.StopVoice, HandleId = handleId, FadeFrames = fadeFrames };

    /// <summary>Creates a command that fades out every voice.</summary>
    /// <param name="fadeFrames">The fade length.</param>
    /// <returns>The command.</returns>
    public static RenderCommand StopAllVoices(int fadeFrames) => new() { Kind = RenderCommandKind.StopAllVoices, FadeFrames = fadeFrames };

    /// <summary>Creates a command that crossfades to a track.</summary>
    /// <param name="request">The track to start.</param>
    /// <returns>The command.</returns>
    public static RenderCommand PlayMusic(in MusicRequest request) => new() { Kind = RenderCommandKind.PlayMusic, Music = request };

    /// <summary>Creates a command that fades out all music.</summary>
    /// <param name="fadeFrames">The fade length.</param>
    /// <returns>The command.</returns>
    public static RenderCommand StopMusic(int fadeFrames) => new() { Kind = RenderCommandKind.StopMusic, FadeFrames = fadeFrames };

    /// <summary>Creates a command that plays a stinger over the bed.</summary>
    /// <param name="request">The stinger.</param>
    /// <returns>The command.</returns>
    public static RenderCommand PlayStinger(in MusicRequest request) => new() { Kind = RenderCommandKind.PlayStinger, Music = request };

    /// <summary>Creates a command that changes the ducking.</summary>
    /// <param name="depthDb">The ducked level in dB.</param>
    /// <param name="attackFrames">Frames to reach the ducked level.</param>
    /// <param name="releaseFrames">Frames to recover.</param>
    /// <returns>The command.</returns>
    public static RenderCommand ConfigureDucking(float depthDb, int attackFrames, int releaseFrames) =>
        new() { Kind = RenderCommandKind.ConfigureDucking, DuckDepthDb = depthDb, DuckAttackFrames = attackFrames, DuckReleaseFrames = releaseFrames };
}
