// <copyright file="SoundFlowAudioDevice.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Audio;

using Baffleword.Audio.Engine;
using Microsoft.Extensions.Logging;
using SoundFlow.Abstracts.Devices;
using SoundFlow.Backends.MiniAudio;
using SoundFlow.Backends.MiniAudio.Enums;
using SoundFlow.Structs;

/// <summary>
/// Shared SoundFlow playback device for cross-platform audio. It hosts the engine's mixing
/// pipeline as one component, so every sound reaches the device in the device format.
/// </summary>
public sealed class SoundFlowAudioDevice : IDisposable, IAudioOutput
{
    private readonly Lock _lock = new();
    private readonly ILogger<SoundFlowAudioDevice> _logger;
    private readonly MiniAudioBackend[]? _backends;
    private readonly bool _startPlayback;
    private MiniAudioEngine? _engine;
    private AudioPlaybackDevice? _device;
    private RendererSoundComponent? _component;
    private bool _isUnavailable;
    private bool _disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="SoundFlowAudioDevice"/> class.
    /// </summary>
    /// <param name="logger">The logger instance.</param>
    public SoundFlowAudioDevice(ILogger<SoundFlowAudioDevice> logger)
        : this(logger, backends: null, startPlayback: true)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="SoundFlowAudioDevice"/> class with a
    /// backend choice; tests use the null backend without starting playback and pull audio
    /// through <see cref="RenderOffline(Span{float})"/>.
    /// </summary>
    /// <param name="logger">The logger instance.</param>
    /// <param name="backends">The miniaudio backends to try, or <see langword="null"/> for the platform default.</param>
    /// <param name="startPlayback">Whether to start the device once it is initialized.</param>
    internal SoundFlowAudioDevice(ILogger<SoundFlowAudioDevice> logger, IEnumerable<MiniAudioBackend>? backends, bool startPlayback)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _backends = backends?.ToArray();
        _startPlayback = startPlayback;
    }

    /// <summary>
    /// Gets the shared playback format.
    /// </summary>
    public AudioFormat Format { get; } = AudioFormat.DvdHq;

    /// <summary>
    /// Gets a value indicating whether the device is initialized and available.
    /// </summary>
    public bool IsAvailable
    {
        get
        {
            lock (_lock)
            {
                return _device is not null && _engine is not null && !_disposed;
            }
        }
    }

    /// <summary>
    /// Gets the mixing pipeline the device plays.
    /// </summary>
    AudioRenderer IAudioOutput.Renderer => Renderer;

    /// <summary>
    /// Gets the mixing pipeline the device plays.
    /// </summary>
    internal AudioRenderer Renderer { get; } = new();

    /// <inheritdoc/>
    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            if (_component is { FaultCount: > 0 } component)
            {
                _logger.LogError(component.LastFault, "Audio rendering failed {Count} times; those buffers were silenced", component.FaultCount);
            }

            _device?.Stop();
            _device?.Dispose();
            _component?.Dispose();
            _engine?.Dispose();
            _device = null;
            _component = null;
            _engine = null;
        }
    }

    /// <inheritdoc/>
    bool IAudioOutput.TryStart() => TryStart();

    /// <summary>
    /// Initializes and starts the device if needed.
    /// </summary>
    /// <returns><see langword="true"/> when the device is running.</returns>
    internal bool TryStart()
    {
        lock (_lock)
        {
            return TryEnsureInitialized();
        }
    }

    /// <summary>
    /// Pulls audio through SoundFlow's master mixer exactly as the device callback does.
    /// Only valid for a device created without starting playback.
    /// </summary>
    /// <param name="buffer">Interleaved output in the device format.</param>
    internal void RenderOffline(Span<float> buffer)
    {
        AudioPlaybackDevice device;
        lock (_lock)
        {
            if (_startPlayback || _device is null)
            {
                throw new InvalidOperationException("Offline rendering needs an initialized device that is not playing.");
            }

            device = _device;
        }

        buffer.Clear();
        device.MasterMixer.Process(buffer, Format.Channels);
    }

    private static void DisposeQuietly(IDisposable? resource)
    {
        resource?.Dispose();
    }

    private bool TryEnsureInitialized()
    {
        if (_device is not null && _engine is not null)
        {
            return true;
        }

        if (_disposed || _isUnavailable)
        {
            return false;
        }

        MiniAudioEngine? engine = null;
        AudioPlaybackDevice? device = null;
        RendererSoundComponent? component = null;
        try
        {
            engine = _backends is null ? new MiniAudioEngine() : new MiniAudioEngine(_backends);
            engine.UpdateAudioDevicesInfo();
            device = engine.InitializePlaybackDevice(deviceInfo: null, Format);

            // SoundFlow's center pan law costs 3 dB per stage; cancel it at the master as well.
            device.MasterMixer.Volume = RendererSoundComponent.UnityVolume;
            component = new RendererSoundComponent(engine, Format, Renderer);
            device.MasterMixer.AddComponent(component);
            if (_startPlayback)
            {
                device.Start();
            }

            _engine = engine;
            _device = device;
            _component = component;
            _logger.LogInformation("SoundFlow audio device initialized");
            return true;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogWarning(ex, "SoundFlow audio device is unavailable");
            DisposeQuietly(device);
            DisposeQuietly(component);
            DisposeQuietly(engine);
            _isUnavailable = true;
            return false;
        }
    }
}
