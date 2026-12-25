// <copyright file="ConfettiFall.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Controls;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Baffleword.App.Effects;
using Baffleword.Fx;
using Baffleword.Fx.Avalonia;

/// <summary>
/// The trophy stage's confetti: the celebration set's frames falling and turning across the control, a tumbling square
/// and strip alternating their two frames. Each piece is about 16 to 36 px long on a 1536 px wide stage. The Low effects
/// setting keeps about 60% of the pieces and reduced motion shows none (the effects settings this window's effects
/// follow). It runs on the clock the window's effect layers run on, so captures and tests see the same frame.
/// </summary>
public sealed class ConfettiFall : Control
{
    /// <summary>The pieces at full effects quality.</summary>
    public const int FullCount = 48;

    /// <summary>The share of the pieces the Low effects setting keeps.</summary>
    public const double LowShare = 0.6;

    /// <summary>Defines the <see cref="Frames"/> property.</summary>
    public static readonly StyledProperty<IReadOnlyList<IImage>?> FramesProperty =
        AvaloniaProperty.Register<ConfettiFall, IReadOnlyList<IImage>?>(nameof(Frames));

    private const double ReferenceWidth = 1536;
    private const double MinimumLength = 16;
    private const double MaximumLength = 36;
    private const double FlipsPerSecond = 3;

    private readonly List<Piece> _pieces = [];
    private TimeProvider _clock = TimeProvider.System;
    private long _started;
    private bool _running;

    static ConfettiFall()
    {
        AffectsRender<ConfettiFall>(FramesProperty);
        IsHitTestVisibleProperty.OverrideDefaultValue<ConfettiFall>(false);
    }

    /// <summary>Gets or sets the confetti's frames; none draws nothing.</summary>
    public IReadOnlyList<IImage>? Frames
    {
        get => GetValue(FramesProperty);
        set => SetValue(FramesProperty, value);
    }

    /// <summary>Gets how many pieces fall: none under reduced motion, about 60% at Low.</summary>
    public int PieceCount => _pieces.Count;

    /// <inheritdoc/>
    public override void Render(DrawingContext context)
    {
        base.Render(context);
        if (Frames is not { Count: > 0 } frames || _pieces.Count == 0 || Bounds.Width <= 0)
        {
            return;
        }

        double seconds = _clock.GetElapsedTime(_started).TotalSeconds;
        double scale = Bounds.Width / ReferenceWidth;
        foreach (Piece piece in _pieces)
        {
            double length = piece.Length * scale;
            double fall = ((piece.Start + (seconds * piece.Speed)) % 1.2) - 0.1;
            double x = (piece.X * Bounds.Width) + (Math.Sin((seconds * piece.SwaySpeed) + piece.Phase) * length);
            double y = fall * Bounds.Height;
            int frame = piece.Frame;
            if (frame is 0 or 2 && frames.Count > frame + 1 && (int)((seconds * FlipsPerSecond) + piece.Phase) % 2 == 1)
            {
                frame++;
            }

            IImage image = frames[frame % frames.Count];
            double angle = (piece.Phase * 57.3) + (seconds * piece.Turn);
            Matrix transform = Matrix.CreateTranslation(-length / 2, -length / 2) * Matrix.CreateRotation(angle * Math.PI / 180) * Matrix.CreateTranslation(x, y);
            using (context.PushTransform(transform))
            {
                context.DrawImage(image, new Rect(0, 0, length, length));
            }
        }

        if (_running)
        {
            TopLevel.GetTopLevel(this)?.RequestAnimationFrame(_ => InvalidateVisual());
        }
    }

    /// <inheritdoc/>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _clock = GetValue(FxLayer.TimeProviderProperty) ?? TimeProvider.System;
        _started = _clock.GetTimestamp();
        FxBroadcaster? effects = FxScope.GetBroadcaster(this);
        int count = effects switch
        {
            { ReducedMotion: true } => 0,
            { QualityMode: FxQualityMode.Low } => (int)Math.Round(FullCount * LowShare),
            _ => FullCount,
        };
        Scatter(count);
        _running = count > 0;
        InvalidateVisual();
    }

    /// <inheritdoc/>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _running = false;
        _pieces.Clear();
        base.OnDetachedFromVisualTree(e);
    }

    // The pieces, spread from a fixed seed so every showing (and capture) starts the same.
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Security", "CA5394:Do not use insecure randomness", Justification = "Confetti placement does not require cryptographic randomness.")]
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Security", "S2245:Using pseudorandom number generators (PRNGs) is security-sensitive", Justification = "Confetti placement does not require cryptographic randomness.")]
    private void Scatter(int count)
    {
        _pieces.Clear();
        var random = new Random(1536);
        for (int i = 0; i < count; i++)
        {
            _pieces.Add(new Piece(
                Frame: random.Next(8),
                X: random.NextDouble(),
                Start: random.NextDouble() * 1.2,
                Speed: 0.08 + (random.NextDouble() * 0.08),
                Length: MinimumLength + (random.NextDouble() * (MaximumLength - MinimumLength)),
                Turn: (random.NextDouble() - 0.5) * 240,
                SwaySpeed: 0.8 + random.NextDouble(),
                Phase: random.NextDouble() * Math.Tau));
        }
    }

    // One piece: its frame, where it falls (shares of the control), how fast it falls and turns, and its sway.
    private readonly record struct Piece(int Frame, double X, double Start, double Speed, double Length, double Turn, double SwaySpeed, double Phase);
}
