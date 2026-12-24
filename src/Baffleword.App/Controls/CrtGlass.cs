// <copyright file="CrtGlass.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Controls;

using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

/// <summary>Phosphor scanlines, channel roll and power-off inside a Retro TV's illustrated casing.</summary>
public sealed class CrtGlass : Control
{
    /// <summary>Defines the displayed channel.</summary>
    public static readonly StyledProperty<int> ChannelProperty = AvaloniaProperty.Register<CrtGlass, int>(nameof(Channel));

    /// <summary>Defines whether this TV is clearing.</summary>
    public static readonly StyledProperty<bool> OffProperty = AvaloniaProperty.Register<CrtGlass, bool>(nameof(Off));

    /// <summary>Defines whether the transient animation is held still.</summary>
    public static readonly StyledProperty<bool> ReducedProperty = AvaloniaProperty.Register<CrtGlass, bool>(nameof(Reduced));

    private static readonly Pen _scan = new(Brush.Parse("#5312262C"), 1);
    private static readonly IBrush _glass = Brush.Parse("#70172628");
    private static readonly IBrush _roll = Brush.Parse("#405FE8C8");
    private static readonly IBrush _shut = Brush.Parse("#EE101D20");
    private static readonly IBrush _beam = Brush.Parse("#D6A2E8D2");
    private static readonly IBrush _live = Brush.Parse("#FFEA594A");
    private static readonly IBrush _offAir = Brush.Parse("#AB97998F");
    private long _changed;
    private bool _scheduled;

    /// <summary>Gets or sets the channel.</summary>
    public int Channel { get => GetValue(ChannelProperty); set => SetValue(ChannelProperty, value); }

    /// <summary>Gets or sets a value indicating whether the television is powering down.</summary>
    public bool Off { get => GetValue(OffProperty); set => SetValue(OffProperty, value); }

    /// <summary>Gets or sets a value indicating whether channel motion is reduced.</summary>
    public bool Reduced { get => GetValue(ReducedProperty); set => SetValue(ReducedProperty, value); }

    /// <inheritdoc/>
    public override void Render(DrawingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        double w = Bounds.Width;
        double h = Bounds.Height;
        var screen = new Rect(w * 0.13, h * 0.19, w * 0.73, h * 0.60);
        if (screen.Width < 1 || screen.Height < 1)
        {
            return;
        }

        double progress = Reduced || _changed == 0 ? 1 : Math.Min(1, Stopwatch.GetElapsedTime(_changed).TotalMilliseconds / 170);
        using (context.PushClip(new RoundedRect(screen, 5)))
        {
            context.DrawRectangle(Off ? _shut : _glass, null, screen);
            if (Off)
            {
                double length = screen.Width * Math.Max(0.035, 1 - progress);
                context.DrawRectangle(_beam, null, new Rect(screen.Center.X - (length / 2), screen.Center.Y, length, 1.8));
            }
            else
            {
                for (double y = screen.Top + 2; y < screen.Bottom; y += 4)
                {
                    context.DrawLine(_scan, new Point(screen.Left, y), new Point(screen.Right, y));
                }

                if (progress < 1)
                {
                    context.DrawRectangle(_roll, null, new Rect(screen.Left, screen.Top + (progress * screen.Height), screen.Width, 4));
                }
            }
        }

        context.DrawEllipse(Channel % 3 == 0 ? _live : _offAir, null, new Point(w * 0.82, h * 0.83), w * 0.029, w * 0.029);
        if (progress < 1 && !_scheduled && TopLevel.GetTopLevel(this) is { } root)
        {
            _scheduled = true;
            root.RequestAnimationFrame(_ =>
            {
                _scheduled = false;
                InvalidateVisual();
            });
        }
    }

    /// <inheritdoc/>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ChannelProperty || change.Property == OffProperty || change.Property == ReducedProperty)
        {
            _changed = Stopwatch.GetTimestamp();
            InvalidateVisual();
        }
    }
}
