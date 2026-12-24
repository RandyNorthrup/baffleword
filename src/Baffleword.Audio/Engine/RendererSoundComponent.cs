// <copyright file="RendererSoundComponent.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Audio.Engine;

using SoundFlow.Abstracts;
using SoundFlow.Structs;

/// <summary>
/// Bridges the <see cref="AudioRenderer"/> into SoundFlow's mixer graph as a single component.
/// </summary>
/// <remarks>
/// SoundFlow applies a constant-power pan law at every component and at the master mixer
/// (center pan is -3 dB per stage). <see cref="UnityVolume"/> cancels it, so the renderer's
/// output reaches the device unchanged.
/// </remarks>
internal sealed class RendererSoundComponent : SoundComponent
{
    /// <summary>The volume that makes SoundFlow's center-pan gain exactly 1.</summary>
    public static readonly float UnityVolume = MathF.Sqrt(2f);

    private readonly AudioRenderer _renderer;
    private int _faultCount;

    /// <summary>
    /// Initializes a new instance of the <see cref="RendererSoundComponent"/> class.
    /// </summary>
    /// <param name="engine">The SoundFlow engine.</param>
    /// <param name="format">The device format (48 kHz stereo).</param>
    /// <param name="renderer">The mixing pipeline.</param>
    public RendererSoundComponent(AudioEngine engine, AudioFormat format, AudioRenderer renderer)
        : base(engine, format)
    {
        _renderer = renderer ?? throw new ArgumentNullException(nameof(renderer));
        Volume = UnityVolume;
    }

    /// <inheritdoc/>
    public override string Name { get; set; } = "Baffleword mixer";

    /// <summary>
    /// Gets how many device buffers were replaced by silence because rendering failed.
    /// </summary>
    public int FaultCount => Volatile.Read(ref _faultCount);

    /// <summary>
    /// Gets the most recent rendering failure, if any.
    /// </summary>
    public Exception? LastFault { get; private set; }

    /// <inheritdoc/>
    protected override void GenerateAudio(Span<float> buffer, int channels)
    {
        if (channels != MixFormat.Channels)
        {
            buffer.Clear();
            return;
        }

        try
        {
            _renderer.Render(buffer);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Never let a fault escape onto the device thread: output silence for this buffer.
            buffer.Clear();
            LastFault = ex;
            Interlocked.Increment(ref _faultCount);
        }
    }
}
