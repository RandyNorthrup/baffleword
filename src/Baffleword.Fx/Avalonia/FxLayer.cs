// <copyright file="FxLayer.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Avalonia;

using Baffleword.Fx.Engine;
using global::Avalonia;
using global::Avalonia.Controls;
using global::Avalonia.Rendering.Composition;
using global::Avalonia.Threading;

/// <summary>
/// An effects overlay control. Place it above the board (it never takes input). It hosts the engine in a
/// <see cref="CompositionCustomVisual"/> on the render thread and implements <see cref="IFxService"/> by forwarding
/// every event as an immutable <see cref="FxCommand"/> message. Bind <see cref="Service"/> to a shared
/// <see cref="FxService"/> (the one view models raise events on); without one, the layer uses its own.
/// </summary>
public sealed class FxLayer : Control, IFxService, IFxCommandSink
{
    /// <summary>Defines the <see cref="Service"/> property.</summary>
    public static readonly StyledProperty<FxService?> ServiceProperty =
        AvaloniaProperty.Register<FxLayer, FxService?>(nameof(Service));

    /// <summary>
    /// Defines the inherited TimeProvider attached property: the clock the effect layers below a control advance by.
    /// Unset (the default), effects advance by the compositor's frame clock. A host can set it on a window to run every
    /// layer in it on a clock of its own, such as a test that steps time frame by frame and so renders the exact
    /// moments it checks at any machine speed. Views that move things in step with their effects follow it too.
    /// </summary>
    public static readonly AttachedProperty<TimeProvider?> TimeProviderProperty =
        AvaloniaProperty.RegisterAttached<FxLayer, Control, TimeProvider?>("TimeProvider", inherits: true);

    private readonly FxService _ownService = new();
    private CompositionCustomVisual? _visual;
    private FxService? _attachedService;

    /// <summary>
    /// Initializes a new instance of the <see cref="FxLayer"/> class.
    /// </summary>
    public FxLayer()
    {
        IsHitTestVisible = false;
        Focusable = false;
    }

    /// <summary>Gets or sets the shared service whose events this layer renders.</summary>
    public FxService? Service
    {
        get => GetValue(ServiceProperty);
        set => SetValue(ServiceProperty, value);
    }

    /// <summary>Gets or sets the engine options; they apply the next time the layer joins the visual tree.</summary>
    public FxEngineOptions EngineOptions { get; set; } = new();

    /// <summary>Gets the layer's cross-thread diagnostics.</summary>
    public FxLayerDiagnostics Diagnostics { get; } = new();

    /// <summary>Gets a value indicating whether the layer is in a composited visual tree and accepts commands.</summary>
    public bool IsConnected => _visual is not null;

    private FxService ActiveService => Service ?? _ownService;

    /// <summary>
    /// Gets the clock the effect layers at and below a control advance by.
    /// </summary>
    /// <param name="control">The control.</param>
    /// <returns>The clock, or <see langword="null"/> for the compositor's frame clock.</returns>
    public static TimeProvider? GetTimeProvider(Control control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return control.GetValue(TimeProviderProperty);
    }

    /// <summary>
    /// Sets the clock the effect layers at and below a control advance by.
    /// </summary>
    /// <param name="control">The control, typically a window.</param>
    /// <param name="value">The clock, or <see langword="null"/> for the compositor's frame clock.</param>
    public static void SetTimeProvider(Control control, TimeProvider? value)
    {
        ArgumentNullException.ThrowIfNull(control);
        control.SetValue(TimeProviderProperty, value);
    }

    /// <summary>
    /// Sends a command to the render thread. Dropped while the layer is not connected. UI thread only.
    /// </summary>
    /// <param name="command">The command.</param>
    public void Post(FxCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        Dispatcher.UIThread.VerifyAccess();
        if (_visual is null)
        {
            return;
        }

        Diagnostics.RecordPosted();
        _visual.SendHandlerMessage(command);
    }

    /// <inheritdoc/>
    public void SetBoardLayout(FxBoardLayout layout) => ActiveService.SetBoardLayout(layout);

    /// <inheritdoc/>
    public void TileSelected(int tileIndex) => ActiveService.TileSelected(tileIndex);

    /// <inheritdoc/>
    public void TileSelected(FxRect tile) => ActiveService.TileSelected(tile);

    /// <inheritdoc/>
    public void PathUpdated(IReadOnlyList<int> tileIndices) => ActiveService.PathUpdated(tileIndices);

    /// <inheritdoc/>
    public void PathUpdated(IReadOnlyList<FxPoint> points) => ActiveService.PathUpdated(points);

    /// <inheritdoc/>
    public void WordAccepted(IReadOnlyList<int> tileIndices, int wordLength, int score) =>
        ActiveService.WordAccepted(tileIndices, wordLength, score);

    /// <inheritdoc/>
    public void WordAccepted(IReadOnlyList<FxRect> tiles, int wordLength, int score) =>
        ActiveService.WordAccepted(tiles, wordLength, score);

    /// <inheritdoc/>
    public void WordRejected(IReadOnlyList<int> tileIndices) => ActiveService.WordRejected(tileIndices);

    /// <inheritdoc/>
    public void WordRejected(IReadOnlyList<FxRect> tiles) => ActiveService.WordRejected(tiles);

    /// <inheritdoc/>
    public void ScorePopped(FxPoint position, string text) => ActiveService.ScorePopped(position, text);

    /// <inheritdoc/>
    public void ScorePopped(int tileIndex, string text) => ActiveService.ScorePopped(tileIndex, text);

    /// <inheritdoc/>
    public void AchievementSparkle(FxPoint position) => ActiveService.AchievementSparkle(position);

    /// <inheritdoc/>
    public void HintPulse(int tileIndex) => ActiveService.HintPulse(tileIndex);

    /// <inheritdoc/>
    public void HintPulse(FxRect tile) => ActiveService.HintPulse(tile);

    /// <inheritdoc/>
    public void HintTrail(IReadOnlyList<int> tileIndices) => ActiveService.HintTrail(tileIndices);

    /// <inheritdoc/>
    public void HintTrail(IReadOnlyList<FxPoint> points) => ActiveService.HintTrail(points);

    /// <inheritdoc/>
    public void TilesRevealed(IReadOnlyList<int> tileIndices) => ActiveService.TilesRevealed(tileIndices);

    /// <inheritdoc/>
    public void TilesRevealed(IReadOnlyList<FxRect> tiles) => ActiveService.TilesRevealed(tiles);

    /// <inheritdoc/>
    public void SpritePlayed(string sheet, int tileIndex, string? segment = null) => ActiveService.SpritePlayed(sheet, tileIndex, segment);

    /// <inheritdoc/>
    public void SpritePlayed(string sheet, FxRect tile, string? segment = null) => ActiveService.SpritePlayed(sheet, tile, segment);

    /// <inheritdoc/>
    public void SpriteSwept(string sheet, FxRect start, FxRect finish) => ActiveService.SpriteSwept(sheet, start, finish);

    /// <inheritdoc/>
    public void CoinsFlown(int tileIndex, FxPoint target, int coins) => ActiveService.CoinsFlown(tileIndex, target, coins);

    /// <inheritdoc/>
    public void CoinsFlown(FxRect from, FxPoint target, int coins) => ActiveService.CoinsFlown(from, target, coins);

    /// <inheritdoc/>
    public void PresetPlayed(string presetId, FxRect target) => ActiveService.PresetPlayed(presetId, target);

    /// <inheritdoc/>
    public void SetAmbient(string? presetId, FxRect area) => ActiveService.SetAmbient(presetId, area);

    /// <inheritdoc/>
    public void SetQuality(FxQualityMode mode) => ActiveService.SetQuality(mode);

    /// <inheritdoc/>
    public void SetReducedMotion(bool enabled) => ActiveService.SetReducedMotion(enabled);

    /// <inheritdoc/>
    public void SetTrailColors(FxTrailColors? colors) => ActiveService.SetTrailColors(colors);

    /// <inheritdoc/>
    public void Warmup() => ActiveService.Warmup();

    /// <inheritdoc/>
    public void ClearEffects() => ActiveService.ClearEffects();

    /// <inheritdoc/>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Compositor? compositor = ElementComposition.GetElementVisual(this)?.Compositor;
        if (compositor is null)
        {
            return;
        }

        _visual = compositor.CreateCustomVisual(new FxVisualHandler(EngineOptions, Diagnostics, GetTimeProvider(this)));
        _visual.Size = new Vector(Bounds.Width, Bounds.Height);
        ElementComposition.SetElementChildVisual(this, _visual);
        AttachService();
    }

    /// <inheritdoc/>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        DetachService();
        if (_visual is not null)
        {
            _visual.SendHandlerMessage(FxVisualHandler.ShutdownMessage);
            ElementComposition.SetElementChildVisual(this, null);
            _visual = null;
        }

        base.OnDetachedFromVisualTree(e);
    }

    /// <inheritdoc/>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ServiceProperty && _visual is not null)
        {
            DetachService();
            AttachService();
        }
        else if (change.Property == TimeProviderProperty)
        {
            _visual?.SendHandlerMessage(new FxClockMessage(change.GetNewValue<TimeProvider?>()));
        }
    }

    /// <inheritdoc/>
    protected override Size ArrangeOverride(Size finalSize)
    {
        _visual?.Size = new Vector(finalSize.Width, finalSize.Height);
        return base.ArrangeOverride(finalSize);
    }

    private void AttachService()
    {
        _attachedService = ActiveService;
        _attachedService.Attach(this);
    }

    private void DetachService()
    {
        _attachedService?.Detach(this);
        _attachedService = null;
    }
}
