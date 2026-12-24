// <copyright file="TrophyStageView.axaml.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Views;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Baffleword.App.Effects;
using Baffleword.Fx.Avalonia;

/// <summary>
/// The trophy stage's centerpiece: the celebration medallion with the live score over its glow, and the ribbon with the
/// moment's heading, both in the look showing. The glow turns once every <see cref="SecondsPerTurn"/> seconds on the
/// clock the window's effect layers run on, and stays still under reduced motion.
/// </summary>
public sealed partial class TrophyStageView : UserControl
{
    /// <summary>How long the glow takes to turn once.</summary>
    public const double SecondsPerTurn = 40;

    /// <summary>Defines the <see cref="Heading"/> property.</summary>
    public static readonly StyledProperty<string?> HeadingProperty = AvaloniaProperty.Register<TrophyStageView, string?>(nameof(Heading));

    /// <summary>Defines the <see cref="ScoreText"/> property.</summary>
    public static readonly StyledProperty<string?> ScoreTextProperty = AvaloniaProperty.Register<TrophyStageView, string?>(nameof(ScoreText));

    private TimeProvider _clock = TimeProvider.System;
    private long _started;
    private bool _turning;

    /// <summary>
    /// Initializes a new instance of the <see cref="TrophyStageView"/> class.
    /// </summary>
    public TrophyStageView()
    {
        InitializeComponent();
    }

    /// <summary>Gets or sets the moment's heading on the ribbon, for example "7-Day Streak!".</summary>
    public string? Heading
    {
        get => GetValue(HeadingProperty);
        set => SetValue(HeadingProperty, value);
    }

    /// <summary>Gets or sets the score on the medallion.</summary>
    public string? ScoreText
    {
        get => GetValue(ScoreTextProperty);
        set => SetValue(ScoreTextProperty, value);
    }

    /// <summary>Gets the glow's angle now, in degrees.</summary>
    public double GlowAngle => (Glow.RenderTransform as RotateTransform)?.Angle ?? 0;

    /// <summary>Gets a value indicating whether the glow turns (not under reduced motion).</summary>
    public bool IsGlowTurning => _turning;

    /// <inheritdoc/>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == HeadingProperty)
        {
            HeadingLine.Text = Heading;
        }
        else if (change.Property == ScoreTextProperty)
        {
            ScoreLine.Text = ScoreText;
        }
    }

    /// <inheritdoc/>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _clock = GetValue(FxLayer.TimeProviderProperty) ?? TimeProvider.System;
        _started = _clock.GetTimestamp();
        _turning = FxScope.GetBroadcaster(this) is not { ReducedMotion: true };
        if (_turning)
        {
            RequestTurn();
        }
    }

    /// <inheritdoc/>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _turning = false;
        base.OnDetachedFromVisualTree(e);
    }

    private void RequestTurn() => TopLevel.GetTopLevel(this)?.RequestAnimationFrame(_ => Turn());

    private void Turn()
    {
        if (!_turning || Glow.RenderTransform is not RotateTransform rotation)
        {
            return;
        }

        rotation.Angle = (_clock.GetElapsedTime(_started).TotalSeconds * 360 / SecondsPerTurn) % 360;
        RequestTurn();
    }
}
