// <copyright file="ArcadeSheetView.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Controls;

using Avalonia;
using Avalonia.Controls;
using Baffleword.App.Effects;
using Baffleword.Fx.Avalonia;
using Baffleword.Fx.Engine;

/// <summary>
/// Plays a sprite sheet named by the view model (an Arcade tile's skin or badge, an intro card's preview): it finds the
/// sheet in the shared sprite library (<see cref="ArcadeScope"/>) and hands it to a <see cref="SpriteSheetPlayer"/>.
/// A badge plays in a box at the top-right corner (<see cref="BadgeBox"/>) so the letter stays clear.
/// A name the library hasn't loaded draws nothing.
/// </summary>
public sealed class ArcadeSheetView : Decorator
{
    /// <summary>Defines the <see cref="SheetName"/> property.</summary>
    public static readonly StyledProperty<string?> SheetNameProperty =
        AvaloniaProperty.Register<ArcadeSheetView, string?>(nameof(SheetName));

    /// <summary>Defines the <see cref="Playback"/> property.</summary>
    public static readonly StyledProperty<SpriteClip?> PlaybackProperty =
        AvaloniaProperty.Register<ArcadeSheetView, SpriteClip?>(nameof(Playback));

    /// <summary>Defines the <see cref="Box"/> property.</summary>
    public static readonly StyledProperty<BadgeBox?> BoxProperty =
        AvaloniaProperty.Register<ArcadeSheetView, BadgeBox?>(nameof(Box));

    /// <summary>Defines the <see cref="IsReducedMotion"/> property.</summary>
    public static readonly StyledProperty<bool> IsReducedMotionProperty =
        AvaloniaProperty.Register<ArcadeSheetView, bool>(nameof(IsReducedMotion));

    private readonly SpriteSheetPlayer _player = new();

    /// <summary>
    /// Initializes a new instance of the <see cref="ArcadeSheetView"/> class.
    /// </summary>
    public ArcadeSheetView()
    {
        IsHitTestVisible = false;
        Focusable = false;
        Child = _player;
    }

    /// <summary>Gets or sets the name of the sheet to play, or <see langword="null"/> for none.</summary>
    public string? SheetName
    {
        get => GetValue(SheetNameProperty);
        set => SetValue(SheetNameProperty, value);
    }

    /// <summary>Gets or sets the clip; the sheet's own when <see langword="null"/>.</summary>
    public SpriteClip? Playback
    {
        get => GetValue(PlaybackProperty);
        set => SetValue(PlaybackProperty, value);
    }

    /// <summary>
    /// Gets or sets the corner box the sheet plays in, as a badge; with none, the sheet plays over the whole view.
    /// </summary>
    public BadgeBox? Box
    {
        get => GetValue(BoxProperty);
        set => SetValue(BoxProperty, value);
    }

    /// <summary>Gets or sets a value indicating whether reduced motion is on (loops hold still, one-shots crossfade).</summary>
    public bool IsReducedMotion
    {
        get => GetValue(IsReducedMotionProperty);
        set => SetValue(IsReducedMotionProperty, value);
    }

    /// <summary>Gets the sheet the view plays now, for tests and captures.</summary>
    public SpriteSheet? Sheet => _player.Sheet;

    /// <inheritdoc/>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Resolve();
    }

    /// <inheritdoc/>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == SheetNameProperty || change.Property == ArcadeScope.SpritesProperty)
        {
            Resolve();
        }
        else if (change.Property == PlaybackProperty)
        {
            _player.Playback = Playback;
        }
        else if (change.Property == IsReducedMotionProperty)
        {
            _player.IsReducedMotion = IsReducedMotion;
        }
        else if (change.Property == BoxProperty)
        {
            InvalidateArrange();
        }
    }

    /// <inheritdoc/>
    protected override Size ArrangeOverride(Size finalSize)
    {
        if (SheetName == "antenna_wiggle_loop")
        {
            // SpriteSheetPlayer places the sheet's anchor at its own center. Both casings mount the rods near x=0.5, y=20/192 on the face.
            _player.Arrange(new Rect(0, finalSize.Height * ((20d / 192) - 0.5), finalSize.Width, finalSize.Height));
            return finalSize;
        }

        if (Box is not { } box)
        {
            return base.ArrangeOverride(finalSize);
        }

        // The player stays stretched in the corner box it is given: aligned instead, it would shrink to its desired size,
        // which is none.
        double side = Math.Min(finalSize.Width, finalSize.Height) * box.Share;
        double overhang = side * box.Overhang;
        _player.Arrange(new Rect(finalSize.Width - side + overhang, -overhang, side, side));
        return finalSize;
    }

    private void Resolve()
    {
        SpriteLibrary? sprites = ArcadeScope.GetSprites(this);
        _player.Playback = Playback;
        _player.IsReducedMotion = IsReducedMotion;
        _player.Sheet = sprites is not null && sprites.TryGet(SheetName, out SpriteSheet? sheet) ? sheet : null;
    }
}
