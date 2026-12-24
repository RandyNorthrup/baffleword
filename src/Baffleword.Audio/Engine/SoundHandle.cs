// <copyright file="SoundHandle.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Audio.Engine;

/// <summary>
/// Handle to one voice. Stopping posts a command, so it never waits for the audio thread.
/// </summary>
internal sealed class SoundHandle : ISoundHandle
{
    private readonly AudioRenderer? _renderer;
    private volatile bool _isPlaying;

    /// <summary>
    /// Initializes a new instance of the <see cref="SoundHandle"/> class.
    /// </summary>
    /// <param name="renderer">The renderer that plays the voice, or <see langword="null"/> for an inert handle.</param>
    /// <param name="id">The handle id.</param>
    public SoundHandle(AudioRenderer? renderer, long id)
    {
        _renderer = renderer;
        Id = id;
        _isPlaying = renderer is not null;
    }

    /// <summary>Gets a handle that never plays.</summary>
    public static SoundHandle Inactive { get; } = new(null, 0);

    /// <summary>Gets the handle id.</summary>
    public long Id { get; }

    /// <inheritdoc/>
    public bool IsPlaying => _isPlaying;

    /// <inheritdoc/>
    public void StopPlayback(TimeSpan fadeOut)
    {
        if (_isPlaying && _renderer is not null)
        {
            _renderer.TryPost(RenderCommand.StopVoice(Id, MixFormat.ToFrames(fadeOut)));
        }
    }

    /// <summary>
    /// Marks the voice as finished (called on the audio thread).
    /// </summary>
    public void MarkStopped()
    {
        _isPlaying = false;
    }
}
