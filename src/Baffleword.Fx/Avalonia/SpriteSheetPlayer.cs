// <copyright file="SpriteSheetPlayer.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Avalonia;

using Baffleword.Fx.Engine;
using global::Avalonia;
using global::Avalonia.Controls;
using global::Avalonia.Rendering.Composition;
using global::Avalonia.Threading;

/// <summary>
/// Plays one sprite sheet over its bounds, drawn on the render thread: a tile skin looping under a letter
/// (<c>gold_shimmer</c>), a tile's own loop (<c>wildcard_swirl_loop</c>), a HUD coin, or a one-shot. Size it like the
/// tile it dresses: the sheet's tile rectangle covers the control, and its margins reach past it. It never takes input.
/// </summary>
/// <remarks>
/// <para>
/// The clip (<see cref="Playback"/>, or the sheet's own default) starts over whenever the sheet, the clip or reduced motion
/// changes, and on <see cref="Restart"/>. It runs on the inherited <see cref="FxLayer.TimeProviderProperty"/> clock when
/// a host sets one (render tests step it), otherwise on the compositor's frame clock. Under
/// <see cref="IsReducedMotion"/> a loop holds a still frame and a one-shot crossfades
/// (<see cref="SpriteTimeline"/>).
/// </para>
/// <para>
/// The sheet comes from the shared <see cref="SpriteLibrary"/>, which owns its bitmaps. The player lets go of the sheet
/// when it leaves the visual tree. <see cref="MarkerReached"/> and <see cref="Finished"/> are raised on the UI thread.
/// </para>
/// </remarks>
public sealed class SpriteSheetPlayer : Control
{
    /// <summary>Defines the <see cref="Sheet"/> property.</summary>
    public static readonly StyledProperty<SpriteSheet?> SheetProperty =
        AvaloniaProperty.Register<SpriteSheetPlayer, SpriteSheet?>(nameof(Sheet));

    /// <summary>Defines the <see cref="Playback"/> property.</summary>
    public static readonly StyledProperty<SpriteClip?> PlaybackProperty =
        AvaloniaProperty.Register<SpriteSheetPlayer, SpriteClip?>(nameof(Playback));

    /// <summary>Defines the <see cref="IsReducedMotion"/> property.</summary>
    public static readonly StyledProperty<bool> IsReducedMotionProperty =
        AvaloniaProperty.Register<SpriteSheetPlayer, bool>(nameof(IsReducedMotion));

    private CompositionCustomVisual? _visual;

    /// <summary>
    /// Initializes a new instance of the <see cref="SpriteSheetPlayer"/> class.
    /// </summary>
    public SpriteSheetPlayer()
    {
        IsHitTestVisible = false;
        Focusable = false;
    }

    /// <summary>Raised on the UI thread when the clip crosses a marker frame (an impact, a release).</summary>
    public event EventHandler<SpriteMarkersEventArgs>? MarkerReached;

    /// <summary>Raised on the UI thread once a one-shot has played through.</summary>
    public event EventHandler? Finished;

    /// <summary>Gets or sets the sheet to play; <see langword="null"/> draws nothing.</summary>
    public SpriteSheet? Sheet
    {
        get => GetValue(SheetProperty);
        set => SetValue(SheetProperty, value);
    }

    /// <summary>Gets or sets the clip; <see langword="null"/> plays the sheet's default (<see cref="SpriteClip.For"/>).</summary>
    public SpriteClip? Playback
    {
        get => GetValue(PlaybackProperty);
        set => SetValue(PlaybackProperty, value);
    }

    /// <summary>Gets or sets a value indicating whether reduced motion is on.</summary>
    public bool IsReducedMotion
    {
        get => GetValue(IsReducedMotionProperty);
        set => SetValue(IsReducedMotionProperty, value);
    }

    /// <summary>Gets what the player drew, readable from any thread.</summary>
    public SpriteSheetPlayerDiagnostics Diagnostics { get; } = new();

    /// <summary>
    /// Plays the clip again from its start.
    /// </summary>
    public void Restart() => SendPlay();

    /// <inheritdoc/>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Compositor? compositor = ElementComposition.GetElementVisual(this)?.Compositor;
        if (compositor is null)
        {
            return;
        }

        _visual = compositor.CreateCustomVisual(new SpriteSheetPlayerHandler(Diagnostics, FxLayer.GetTimeProvider(this), OnMarkers, OnFinished));
        _visual.Size = new Vector(Bounds.Width, Bounds.Height);

        // The art's margins (a burst's coins, a reveal's stardust) reach past the tile the player covers.
        _visual.ClipToBounds = false;
        ElementComposition.SetElementChildVisual(this, _visual);
        SendPlay();
    }

    /// <inheritdoc/>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_visual is not null)
        {
            _visual.SendHandlerMessage(SpriteSheetPlayerHandler.ShutdownMessage);
            ElementComposition.SetElementChildVisual(this, null);
            _visual = null;
        }

        base.OnDetachedFromVisualTree(e);
    }

    /// <inheritdoc/>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == SheetProperty || change.Property == PlaybackProperty || change.Property == IsReducedMotionProperty)
        {
            SendPlay();
        }
        else if (change.Property == FxLayer.TimeProviderProperty)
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

    private void SendPlay()
    {
        if (_visual is null)
        {
            return;
        }

        SpriteSheet? sheet = Sheet;
        SpriteTimeline? timeline = sheet is null ? null : SpriteTimeline.For(sheet.Manifest, Playback ?? SpriteClip.For(sheet.Manifest), IsReducedMotion);
        _visual.SendHandlerMessage(new SpritePlayMessage(sheet, timeline));
    }

    private void OnMarkers(SpriteMarkers markers) =>
        Dispatcher.UIThread.Post(() => MarkerReached?.Invoke(this, new SpriteMarkersEventArgs(markers)));

    private void OnFinished() => Dispatcher.UIThread.Post(() => Finished?.Invoke(this, EventArgs.Empty));
}
