// <copyright file="LivingScene.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Avalonia;

using Baffleword.Fx.Scenes;
using global::Avalonia;
using global::Avalonia.Controls;
using global::Avalonia.Rendering.Composition;

/// <summary>
/// A screen's painted backdrop: the look's scene, cover-cropped around its safe area so it fills any window, softened
/// and tinted behind the content area, with a gentle parallax drift by depth and the look's ambient particles. Place it
/// behind a screen's content; it takes no input and asks for no space. Reduced motion shows a still picture, and the
/// Low quality tier keeps the picture still and thins the particles (see <see cref="ScenePolicy"/>). It draws on the
/// render thread, like the effects layers, and receives the effects preferences as <see cref="FxCommand"/>s.
/// </summary>
public sealed class LivingScene : Control, IFxCommandSink
{
    /// <summary>Defines the <see cref="Scene"/> property.</summary>
    public static readonly StyledProperty<SceneAsset?> SceneProperty =
        AvaloniaProperty.Register<LivingScene, SceneAsset?>(nameof(Scene));

    /// <summary>Defines the <see cref="QualityMode"/> property.</summary>
    public static readonly StyledProperty<FxQualityMode> QualityModeProperty =
        AvaloniaProperty.Register<LivingScene, FxQualityMode>(nameof(QualityMode));

    /// <summary>Defines the <see cref="ReducedMotion"/> property.</summary>
    public static readonly StyledProperty<bool> ReducedMotionProperty =
        AvaloniaProperty.Register<LivingScene, bool>(nameof(ReducedMotion));

    private static readonly SemaphoreSlim _largeDecodes = new(2);
    private CompositionCustomVisual? _visual;
    private TopLevel? _window;
    private int _sceneVersion;
    private bool _large;

    /// <summary>
    /// Initializes a new instance of the <see cref="LivingScene"/> class.
    /// </summary>
    public LivingScene()
    {
        IsHitTestVisible = false;
        Focusable = false;
        ClipToBounds = true;
    }

    /// <summary>Gets or sets the scene to show; <see langword="null"/> shows nothing.</summary>
    public SceneAsset? Scene
    {
        get => GetValue(SceneProperty);
        set => SetValue(SceneProperty, value);
    }

    /// <summary>Gets or sets the effects-quality preference.</summary>
    public FxQualityMode QualityMode
    {
        get => GetValue(QualityModeProperty);
        set => SetValue(QualityModeProperty, value);
    }

    /// <summary>Gets or sets a value indicating whether reduced motion is on (a still picture).</summary>
    public bool ReducedMotion
    {
        get => GetValue(ReducedMotionProperty);
        set => SetValue(ReducedMotionProperty, value);
    }

    /// <summary>
    /// Gets or sets a value indicating whether the drift shader may run on a CPU canvas. Off by default (it costs too
    /// much there); turn it on before the scene is shown, for captures and tests of the drift.
    /// </summary>
    public bool AllowShadersOnRaster { get; set; }

    /// <summary>Gets the scene's cross-thread diagnostics.</summary>
    public SceneDiagnostics Diagnostics { get; } = new();

    /// <summary>Gets a value indicating whether the scene is on screen and drawing on the render thread.</summary>
    public bool IsConnected => _visual is not null;

    /// <summary>
    /// Takes the effects preferences the app broadcasts (quality and reduced motion); other commands are ignored.
    /// </summary>
    /// <param name="command">The command.</param>
    public void Post(FxCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        switch (command)
        {
            case SetQualityCommand quality:
                QualityMode = quality.Mode;
                break;
            case SetReducedMotionCommand motion:
                ReducedMotion = motion.IsEnabled;
                break;
            default:
                break;
        }
    }

    /// <inheritdoc/>
    protected override Size MeasureOverride(Size availableSize) => default;

    /// <inheritdoc/>
    protected override Size ArrangeOverride(Size finalSize)
    {
        _visual?.Size = new Vector(finalSize.Width, finalSize.Height);
        UpdatePaintingSize();
        return base.ArrangeOverride(finalSize);
    }

    /// <inheritdoc/>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Compositor? compositor = ElementComposition.GetElementVisual(this)?.Compositor;
        if (compositor is null)
        {
            return;
        }

        _visual = compositor.CreateCustomVisual(new SceneVisualHandler(Diagnostics, AllowShadersOnRaster));
        _visual.Size = new Vector(Bounds.Width, Bounds.Height);
        ElementComposition.SetElementChildVisual(this, _visual);
        _window = TopLevel.GetTopLevel(this);
        _window?.ScalingChanged += OnWindowScalingChanged;

        _large = WantsLargePainting();
        SendPolicy();
        SendScene();
    }

    /// <inheritdoc/>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _sceneVersion++;
        _window?.ScalingChanged -= OnWindowScalingChanged;
        _window = null;

        if (_visual is not null)
        {
            _visual.SendHandlerMessage(SceneVisualHandler.ShutdownMessage);
            ElementComposition.SetElementChildVisual(this, null);
            _visual = null;
        }

        base.OnDetachedFromVisualTree(e);
    }

    /// <inheritdoc/>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        ArgumentNullException.ThrowIfNull(change);
        base.OnPropertyChanged(change);
        if (change.Property == SceneProperty)
        {
            _large = WantsLargePainting();
            SendScene();
        }
        else if (change.Property == QualityModeProperty || change.Property == ReducedMotionProperty)
        {
            SendPolicy();
            UpdatePaintingSize();
        }
    }

    private bool WantsLargePainting() => Scene?.HasLargePainting == true && QualityMode != FxQualityMode.Low
        && _window is { } window && (window.ClientSize.Width * window.RenderScaling > 1600 || window.ClientSize.Height * window.RenderScaling > 1080);

    private void OnWindowScalingChanged(object? sender, EventArgs e) => UpdatePaintingSize();

    private void UpdatePaintingSize()
    {
        bool large = WantsLargePainting();
        if (_visual is not null && large != _large)
        {
            _large = large;
            SendScene();
        }
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "A scene that cannot be decoded must never stop the screen it decorates; the backdrop stays empty and the error is reported.")]
    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Reliability",
        "CA2000:Dispose objects before losing scope",
        Justification = "The lease passes to the render thread with the message; the handler disposes it when the next scene arrives or the scene leaves the screen.")]
    private void SendScene()
    {
        if (_visual is null)
        {
            return;
        }

        SceneTextureLease? lease = null;
        int version = ++_sceneVersion;
        if (Scene is { IsDisposed: false } scene)
        {
            try
            {
                lease = scene.Acquire();
            }
            catch (Exception ex)
            {
                Diagnostics.RecordError(ex);
            }
        }

        _visual.SendHandlerMessage(new SceneMessage(lease));
        if (_large && lease is not null)
        {
            _ = LoadLargePaintingAsync(lease.Asset, version);
        }
    }

    private async Task LoadLargePaintingAsync(SceneAsset scene, int version)
    {
        SceneTextureLease? detail = null;
        await _largeDecodes.WaitAsync().ConfigureAwait(true);
        try
        {
            if (version != _sceneVersion)
            {
                return;
            }

            detail = await Task.Run(scene.AcquireLarge).ConfigureAwait(true);
            if (_visual is not null && version == _sceneVersion)
            {
                _visual.SendHandlerMessage(new SceneMessage(detail));
                detail = null;
            }
        }
        catch (Exception error) when (error is IOException or InvalidOperationException or UnauthorizedAccessException or InvalidDataException)
        {
            if (version == _sceneVersion)
            {
                Diagnostics.RecordError(error);
            }
        }
        finally
        {
            detail?.Dispose();
            _largeDecodes.Release();
        }
    }

    private void SendPolicy() => _visual?.SendHandlerMessage(new ScenePolicyMessage(QualityMode, ReducedMotion));
}
