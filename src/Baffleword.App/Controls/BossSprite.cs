// <copyright file="BossSprite.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Controls;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using Baffleword.App.Effects;
using Baffleword.App.ViewModels;
using Baffleword.Fx.Avalonia;
using Baffleword.Fx.Engine;
using SkiaSharp;

/// <summary>
/// Draws a boss on its stage: the act's sheet, frame by frame on its timeline. Its idle's frame is centered on
/// the stage, a stander's on the ground line and a flyer's in midair, and every act keeps that size and lines up on that
/// pivot, so a swing, a glow or an exit may reach past the stage; in phase 2 the enraged aura's mask, tinted and pulsing,
/// is behind it. Reduced motion holds loops still and crossfades one-shots (the timeline's rule). It reports an attack's
/// impact frame and a one-shot's end.
/// </summary>
public sealed class BossSprite : Control
{
    /// <summary>The share of the stage the idle boss's frame fills at most.</summary>
    public const double FillShare = 0.96;

    /// <summary>The pivot kind a flyer's sheets name: the body point it hovers by.</summary>
    public const string FlyerPivot = "body_center";

    /// <summary>Defines the <see cref="Act"/> property.</summary>
    public static readonly StyledProperty<BossAct?> ActProperty =
        AvaloniaProperty.Register<BossSprite, BossAct?>(nameof(Act));

    /// <summary>Defines the <see cref="ShowsAura"/> property.</summary>
    public static readonly StyledProperty<bool> ShowsAuraProperty =
        AvaloniaProperty.Register<BossSprite, bool>(nameof(ShowsAura));

    /// <summary>Defines the <see cref="ReferenceSheet"/> property.</summary>
    public static readonly StyledProperty<string?> ReferenceSheetProperty =
        AvaloniaProperty.Register<BossSprite, string?>(nameof(ReferenceSheet));

    /// <summary>Defines the <see cref="IsReducedMotion"/> property.</summary>
    public static readonly StyledProperty<bool> IsReducedMotionProperty =
        AvaloniaProperty.Register<BossSprite, bool>(nameof(IsReducedMotion));

    /// <summary>Defines the <see cref="IsPortrait"/> property.</summary>
    public static readonly StyledProperty<bool> IsPortraitProperty =
        AvaloniaProperty.Register<BossSprite, bool>(nameof(IsPortrait));

    // The art's tile size when a sheet doesn't give one.
    private const float DefaultTilePx = 192f;

    private readonly Action<TimeSpan> _onFrame;
    private long _startedAt;
    private TimeSpan? _previous;
    private bool _finishedReported;
    private bool _framing;
    private bool _attached;

    static BossSprite()
    {
        AffectsRender<BossSprite>(ActProperty, ShowsAuraProperty, ReferenceSheetProperty, IsReducedMotionProperty, IsPortraitProperty);
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="BossSprite"/> class.
    /// </summary>
    public BossSprite()
    {
        IsHitTestVisible = false;
        _onFrame = OnFrame;
    }

    /// <summary>Raised when a one-shot act has played to its end.</summary>
    public event EventHandler<BossActEventArgs>? ActFinished;

    /// <summary>Raised when an attack's impact frame comes.</summary>
    public event EventHandler<BossActEventArgs>? ImpactReached;

    /// <summary>Gets or sets what the boss plays.</summary>
    public BossAct? Act
    {
        get => GetValue(ActProperty);
        set => SetValue(ActProperty, value);
    }

    /// <summary>Gets or sets a value indicating whether the enraged aura glows behind the boss.</summary>
    public bool ShowsAura
    {
        get => GetValue(ShowsAuraProperty);
        set => SetValue(ShowsAuraProperty, value);
    }

    /// <summary>Gets or sets the sheet the boss's size is fitted by (its idle), so it keeps its size from act to act.</summary>
    public string? ReferenceSheet
    {
        get => GetValue(ReferenceSheetProperty);
        set => SetValue(ReferenceSheetProperty, value);
    }

    /// <summary>Gets or sets a value indicating whether reduced motion is on.</summary>
    public bool IsReducedMotion
    {
        get => GetValue(IsReducedMotionProperty);
        set => SetValue(IsReducedMotionProperty, value);
    }

    /// <summary>
    /// Gets or sets a value indicating whether the art itself, without its frame's empty margins, is fitted to the control
    /// and centered in it, as on a field guide page or a visitor on its tile, instead of standing on a stage's ground or
    /// hovering above it.
    /// </summary>
    public bool IsPortrait
    {
        get => GetValue(IsPortraitProperty);
        set => SetValue(IsPortraitProperty, value);
    }

    /// <summary>Gets or sets the clock the acts are timed on; the system clock when <see langword="null"/>.</summary>
    public TimeProvider? TimeProvider { get; set; }

    /// <summary>
    /// Gets where the boss was last drawn: its sheet's placement point on the stage, the tile size it was scaled by, and
    /// its frame (as a portrait, the art in it).
    /// </summary>
    public (Point Target, double TileSize, Rect Frame)? LastPlacement { get; private set; }

    /// <summary>Gets the frame last drawn, counted from 0.</summary>
    public int LastFrame { get; private set; }

    /// <summary>Gets a value indicating whether the aura was drawn with the last frame.</summary>
    public bool DrewAura { get; private set; }

    /// <summary>Gets the time and allocation of each frame's draw, for the frame budget.</summary>
    public FrameSamples Frames { get; } = new();

    private TimeProvider Clock => TimeProvider ?? TimeProvider.System;

    /// <summary>
    /// Works out where a boss is drawn on a stage from the sheet its size is fitted by: that sheet's frame centered,
    /// standing on the stage's ground line or, for a flyer, in midair. Every act is drawn at the same point and tile size,
    /// so the boss never changes size or jumps between acts.
    /// </summary>
    /// <param name="stage">The stage's size.</param>
    /// <param name="reference">The sheet the size is fitted by.</param>
    /// <param name="isPortrait">Whether the art, not its whole frame, is fitted and centered.</param>
    /// <returns>The point the sheets' placement points go on, and the tile size to draw with.</returns>
    public static (SKPoint Target, float TileSize) Place(Size stage, SpriteSheet reference, bool isPortrait)
    {
        ArgumentNullException.ThrowIfNull(reference);
        SpriteSheetManifest manifest = reference.Manifest;
        SKRect fitted = isPortrait ? reference.DrawnBox : SKRect.Create(0, 0, manifest.FrameWidth, manifest.FrameHeight);
        double scale = FillShare * Math.Min(stage.Width / Math.Max(1, fitted.Width), stage.Height / Math.Max(1, fitted.Height));
        double width = fitted.Width * scale;
        double height = fitted.Height * scale;
        bool floats = isPortrait || (manifest.PivotValue is { } pivot && pivot.TryGetProperty("kind", out System.Text.Json.JsonElement kind)
            && string.Equals(kind.GetString(), FlyerPivot, StringComparison.Ordinal));
        double left = (stage.Width - width) / 2;
        double top = floats ? (stage.Height - height) / 2 : stage.Height - height;
        var target = new SKPoint(
            (float)(left + ((manifest.PlacementPoint.X - fitted.Left) * scale)),
            (float)(top + ((manifest.PlacementPoint.Y - fitted.Top) * scale)));
        return (target, (float)(scale * (manifest.TileSizePx > 0 ? manifest.TileSizePx : DefaultTilePx)));
    }

    /// <inheritdoc/>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "The drawing context owns a custom draw operation and disposes it.")]
    public override void Render(DrawingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (Act is not { } act || ArcadeScope.GetSprites(this) is not { } sprites || !sprites.TryGet(act.Sheet, out SpriteSheet? sheet)
            || !sprites.TryGet(ReferenceSheet ?? act.Sheet, out SpriteSheet? reference))
        {
            return;
        }

        SpriteTimeline timeline = sprites.Timeline(act.Sheet, act.Clip, IsReducedMotion);
        SpriteFrame frame = timeline.At(Elapsed(timeline, act));
        (SKPoint target, float tileSize) = Place(Bounds.Size, reference, IsPortrait);
        SKRect drawn = sheet.Placement(target, tileSize);
        Rect frameBox = new(drawn.Left, drawn.Top, drawn.Width, drawn.Height);
        if (IsPortrait)
        {
            float scale = drawn.Width / sheet.Manifest.FrameWidth;
            SKRect art = sheet.DrawnBox;
            frameBox = new Rect(drawn.Left + (art.Left * scale), drawn.Top + (art.Top * scale), art.Width * scale, art.Height * scale);
        }

        LastPlacement = (new Point(target.X, target.Y), tileSize, frameBox);
        LastFrame = frame.Frame;
        SpriteSheet? aura = ShowsAura ? sheet.Aura : null;
        float strength = aura is not null && sheet.Manifest.Aura is { } glow ? glow.StrengthAt(Clock.GetElapsedTime(_startedAt), IsReducedMotion) : 0;
        DrewAura = aura is not null;

        // The frame reaches past the stage in some acts, so what it covers, not the stage, is what gets redrawn.
        SKRect covered = aura is null ? drawn : SKRect.Union(drawn, aura.Placement(target, tileSize));
        context.Custom(new BossDraw(new Rect(covered.Left, covered.Top, covered.Width, covered.Height), sheet, aura, sheet.Manifest.Aura?.Tint ?? SKColors.White, strength, frame, target, tileSize, Frames));
    }

    /// <inheritdoc/>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _attached = true;
        RequestFrame();
    }

    /// <inheritdoc/>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _attached = false;
        base.OnDetachedFromVisualTree(e);
    }

    /// <inheritdoc/>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ActProperty)
        {
            _startedAt = Clock.GetTimestamp();
            _previous = null;
            _finishedReported = false;
            RequestFrame();
        }
    }

    // The time into the act's timeline: from its start frame (a hurt restarting from its second).
    private TimeSpan Elapsed(SpriteTimeline timeline, BossAct act) =>
        Clock.GetElapsedTime(_startedAt) + (act.StartFrame > 0 ? timeline.StartOf(act.StartFrame) ?? TimeSpan.Zero : TimeSpan.Zero);

    private void RequestFrame()
    {
        if (_framing || !_attached || Act is null || TopLevel.GetTopLevel(this) is not { } top)
        {
            return;
        }

        _framing = true;
        top.RequestAnimationFrame(_onFrame);
    }

    private void OnFrame(TimeSpan frameTime)
    {
        _framing = false;
        if (Act is null)
        {
            // Nothing plays: the next act asks for frames again.
            InvalidateVisual();
            return;
        }

        if (Act is { } act && ArcadeScope.GetSprites(this) is { } sprites && sprites.TryGet(act.Sheet, out SpriteSheet? _))
        {
            SpriteTimeline timeline = sprites.Timeline(act.Sheet, act.Clip, IsReducedMotion);
            TimeSpan now = Elapsed(timeline, act);
            if (act.Kind == BossActKind.Attack && (timeline.Crossed(_previous, now) & SpriteMarkers.Impact) != 0)
            {
                ImpactReached?.Invoke(this, new BossActEventArgs(act));
            }

            _previous = now;
            if (!timeline.IsLooping && !_finishedReported && timeline.IsFinished(now))
            {
                _finishedReported = true;
                ActFinished?.Invoke(this, new BossActEventArgs(act));
            }
        }

        InvalidateVisual();
        RequestFrame();
    }

    private sealed class BossDraw(Rect bounds, SpriteSheet sheet, SpriteSheet? aura, SKColor tint, float strength, SpriteFrame frame, SKPoint target, float tileSize, FrameSamples samples) : ICustomDrawOperation
    {
        // The paints are kept, drawn on the render thread alone, and the aura's tint filter kept per color, so a steady
        // frame allocates nothing.
        private static readonly SKPaint _glow = new();
        private static readonly SKPaint _fade = new();
        private static readonly SKPaint _next = new();
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<SKColor, SKColorFilter> _tints = new();

        public Rect Bounds { get; } = bounds;

        public bool HitTest(Point p) => false;

        public bool Equals(ICustomDrawOperation? other) => false;

        public override bool Equals(object? obj) => ReferenceEquals(this, obj);

        public override int GetHashCode() => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(this);

        public void Dispose()
        {
        }

        public void Render(ImmediateDrawingContext context)
        {
            if (context.TryGetFeature<ISkiaSharpApiLeaseFeature>() is not { } feature)
            {
                return;
            }

            // Timed from the lease on: the lease itself is Avalonia's, whatever draws through it.
            using ISkiaSharpApiLease lease = feature.Lease();
            long start = System.Diagnostics.Stopwatch.GetTimestamp();
            long before = GC.GetAllocatedBytesForCurrentThread();
            SKCanvas canvas = lease.SkCanvas;
            if (aura is not null && strength > 0)
            {
                // The mask is white: tinted with the aura's color, at its pulse's strength, behind the frame.
                _glow.ColorFilter = _tints.GetOrAdd(tint, color => SKColorFilter.CreateBlendMode(color, SKBlendMode.SrcIn));
                _glow.Color = SKColors.White.WithAlpha((byte)Math.Clamp(strength * 255, 0, 255));
                aura.Draw(canvas, frame.Frame, target, tileSize, _glow);
            }

            if (frame.IsBlending)
            {
                _fade.Color = SKColors.White.WithAlpha((byte)Math.Clamp((1 - frame.Blend) * 255, 0, 255));
                _next.Color = SKColors.White.WithAlpha((byte)Math.Clamp(frame.Blend * 255, 0, 255));
                sheet.Draw(canvas, frame.Frame, target, tileSize, _fade);
                sheet.Draw(canvas, frame.Next, target, tileSize, _next);
            }
            else
            {
                sheet.Draw(canvas, frame.Frame, target, tileSize);
            }

            samples.Record(start, GC.GetAllocatedBytesForCurrentThread() - before);
        }
    }
}
