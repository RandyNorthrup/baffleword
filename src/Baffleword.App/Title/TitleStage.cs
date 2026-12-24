// <copyright file="TitleStage.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Title;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Baffleword.App.Controls;
using Baffleword.App.Effects;
using Baffleword.App.Looks;
using Baffleword.App.Services;
using Baffleword.Fx;
using Baffleword.Fx.Avalonia;
using Baffleword.Fx.Engine;

/// <summary>
/// The title screen's table: the logo plaque, each world spot's prop (or its stand-in, until the player reaches the
/// world) and the creatures, placed from the look's title layout with the same crop as the title scene behind them,
/// over soft contact shadows; the menu below the logo and the version plaque at the bottom. Clicking a prop plays its
/// world hint (see <see cref="TitleMotionPlanner"/> and <see cref="TitlePresets"/>); it never navigates, takes focus or
/// covers the menu. Without title art it shows its fallback (the live wordmark) above the menu instead.
/// </summary>
/// <remarks>
/// Motion and effects follow the host's clock (<see cref="FxLayer.TimeProviderProperty"/>) when it has one. While on
/// screen the stage joins the app's effects broadcaster (<see cref="FxScope"/>) for the reduced-motion and quality
/// preferences. UI thread only.
/// </remarks>
public sealed class TitleStage : Control, IFxCommandSink
{
    /// <summary>Defines the <see cref="Art"/> property.</summary>
    public static readonly StyledProperty<TitleArt?> ArtProperty =
        AvaloniaProperty.Register<TitleStage, TitleArt?>(nameof(Art));

    /// <summary>Defines the <see cref="WorldProgress"/> property.</summary>
    public static readonly StyledProperty<IWorldProgress?> WorldProgressProperty =
        AvaloniaProperty.Register<TitleStage, IWorldProgress?>(nameof(WorldProgress));

    /// <summary>Defines the <see cref="ReducedMotion"/> property.</summary>
    public static readonly StyledProperty<bool> ReducedMotionProperty =
        AvaloniaProperty.Register<TitleStage, bool>(nameof(ReducedMotion));

    /// <summary>Defines the <see cref="Menu"/> property.</summary>
    public static readonly StyledProperty<Control?> MenuProperty =
        AvaloniaProperty.Register<TitleStage, Control?>(nameof(Menu));

    /// <summary>Defines the <see cref="Footer"/> property.</summary>
    public static readonly StyledProperty<Control?> FooterProperty =
        AvaloniaProperty.Register<TitleStage, Control?>(nameof(Footer));

    /// <summary>Defines the <see cref="Fallback"/> property.</summary>
    public static readonly StyledProperty<Control?> FallbackProperty =
        AvaloniaProperty.Register<TitleStage, Control?>(nameof(Fallback));

    // The gap between the logo (or the fallback wordmark) and the menu, and the footer's margin from the bottom.
    private const double MenuGap = 12;
    private const double FooterMargin = 10;
    private const double FallbackTop = 24;

    // The menu was laid out for the Steam Deck (1280 x 800), where the title scene shows at 0.83 of its size. Larger
    // windows scale the whole title, menu and all, by the game's one UI scale (UiScaleHost), so the stage lays out at the
    // Deck's proportions on every common screen and has no size steps of its own. Below 0.7 (the smallest and the
    // narrowest windows) the menu is a little narrower, so the props beside it stay clear of the buttons.
    private const double CompactScale = 0.7;

    // No effect events reach the stage from the broadcaster: it plays its own hints and takes only the preferences.
    private static readonly HashSet<FxCommandKind> _noEffects = [];

    private readonly FxLayer _effects;
    private readonly List<TitleSpriteView> _sprites = [];
    private readonly List<TitleShadowSpot> _shadows = [];
    private readonly List<Hint> _hints = [];
    private readonly Action<TimeSpan> _onFrame;
    private TitleSpriteView? _logo;
    private IWorldProgress? _followed;
    private IDisposable? _membership;
    private TitleLayout? _layout;
    private bool _frameRequested;

    /// <summary>
    /// Initializes a new instance of the <see cref="TitleStage"/> class.
    /// </summary>
    public TitleStage()
    {
        ClipToBounds = true;
        Focusable = false;
        _onFrame = OnFrame;
        _effects = new FxLayer { EngineOptions = new FxEngineOptions { Presets = TitlePresets.CreateLibrary() } };
        Add(_effects);
    }

    /// <summary>Gets or sets the title art to show; <see langword="null"/> shows the fallback.</summary>
    public TitleArt? Art
    {
        get => GetValue(ArtProperty);
        set => SetValue(ArtProperty, value);
    }

    /// <summary>Gets or sets the worlds the player has reached; <see langword="null"/> counts every world as reached.</summary>
    public IWorldProgress? WorldProgress
    {
        get => GetValue(WorldProgressProperty);
        set => SetValue(WorldProgressProperty, value);
    }

    /// <summary>Gets or sets a value indicating whether reduced motion is on: hints glow and nothing moves.</summary>
    public bool ReducedMotion
    {
        get => GetValue(ReducedMotionProperty);
        set => SetValue(ReducedMotionProperty, value);
    }

    /// <summary>Gets or sets the menu, placed below the logo.</summary>
    public Control? Menu
    {
        get => GetValue(MenuProperty);
        set => SetValue(MenuProperty, value);
    }

    /// <summary>Gets or sets the footer, placed at the bottom center.</summary>
    public Control? Footer
    {
        get => GetValue(FooterProperty);
        set => SetValue(FooterProperty, value);
    }

    /// <summary>Gets or sets what shows in the logo's place when there is no title art (the live wordmark).</summary>
    public Control? Fallback
    {
        get => GetValue(FallbackProperty);
        set => SetValue(FallbackProperty, value);
    }

    /// <summary>Gets the sprites on the table now, in draw order (the logo is not among them).</summary>
    public IReadOnlyList<TitleSpriteView> Sprites => _sprites;

    /// <summary>Gets the logo sprite, or <see langword="null"/> without title art.</summary>
    public TitleSpriteView? Logo => _logo;

    /// <summary>Gets the layout the stage last arranged its sprites with, or <see langword="null"/>.</summary>
    public TitleLayout? Layout => _layout;

    /// <summary>Gets the effects layer the hints play on.</summary>
    public FxLayer Effects => _effects;

    /// <summary>Gets the contact shadows under the sprites, as the stage last arranged them.</summary>
    public IReadOnlyList<TitleShadowSpot> Shadows => _shadows;

    /// <summary>Gets the number of hints playing now.</summary>
    public int PlayingCount => _hints.Count;

    /// <summary>Gets the number of hints started since the stage was created, for diagnostics and tests.</summary>
    public int HintsStarted { get; private set; }

    /// <summary>
    /// Takes the effects preferences the app broadcasts (reduced motion and quality) and hands them to the hints'
    /// effects layer; other commands are ignored.
    /// </summary>
    /// <param name="command">The command.</param>
    public void Post(FxCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        switch (command)
        {
            case SetReducedMotionCommand motion:
                ReducedMotion = motion.IsEnabled;
                break;
            case SetQualityCommand:
                _effects.Post(command);
                break;
            default:
                break;
        }
    }

    /// <summary>
    /// Plays a prop's world hint, as a click does. A sprite that isn't a prop, or a prop already playing, does nothing.
    /// </summary>
    /// <param name="sprite">The sprite.</param>
    /// <returns><see langword="true"/> when a hint started.</returns>
    public bool PlayHint(TitleSpriteView sprite)
    {
        ArgumentNullException.ThrowIfNull(sprite);
        if (!sprite.Piece.IsProp || sprite.Piece.Spot is not { } spot || _hints.Exists(hint => ReferenceEquals(hint.Sprite, sprite)))
        {
            return false;
        }

        bool reduced = ReducedMotion;
        var hint = new Hint(sprite, spot.Motion, reduced, TitleMotionPlanner.Duration(spot.Motion, reduced));
        _hints.Add(hint);
        HintsStarted++;

        // The particles play on the part of the prop the window shows (the hourglass and the flowers run off its top).
        Rect box = sprite.Bounds.Intersect(new Rect(Bounds.Size));
        if (!reduced && box.Width > 0 && box.Height > 0)
        {
            _effects.Post(new PresetPlayedCommand(spot.Effect, new FxRect((float)box.X, (float)box.Y, (float)box.Width, (float)box.Height)));
        }

        RequestFrame();
        return true;
    }

    /// <inheritdoc/>
    public override void Render(DrawingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        base.Render(context);
        if (Art is not { } art || _layout is null)
        {
            return;
        }

        // The contact shadows go under every sprite: the sprites carry none of their own, so they can move.
        byte alpha = (byte)Math.Round(255 * art.Shadow.Opacity);
        foreach (TitleShadowSpot shadow in _shadows)
        {
            var brush = new RadialGradientBrush
            {
                GradientStops =
                {
                    new GradientStop(Color.FromArgb(alpha, 0, 0, 0), 0),
                    new GradientStop(Color.FromArgb((byte)(alpha / 2), 0, 0, 0), 0.55),
                    new GradientStop(Color.FromArgb(0, 0, 0, 0), 1),
                },
            };
            context.DrawEllipse(brush, null, shadow.Center, shadow.RadiusX, shadow.RadiusY);
        }
    }

    /// <inheritdoc/>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        ArgumentNullException.ThrowIfNull(change);
        base.OnPropertyChanged(change);
        if (change.Property == ArtProperty || change.Property == WorldProgressProperty)
        {
            Follow(WorldProgress);
            Rebuild();
        }
        else if (change.Property == MenuProperty || change.Property == FooterProperty || change.Property == FallbackProperty)
        {
            Swap(change.GetOldValue<Control?>(), change.GetNewValue<Control?>());
            InvalidateMeasure();
        }
        else if (change.Property == ReducedMotionProperty)
        {
            _effects.Post(new SetReducedMotionCommand(ReducedMotion));
            if (ReducedMotion)
            {
                // Anything still moving stops at rest; the reduced-motion glow takes over from the next click.
                StopHints();
            }
        }
    }

    /// <inheritdoc/>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (_membership is null && FxScope.GetBroadcaster(this) is { } broadcaster)
        {
            _membership = broadcaster.Join(this, _noEffects);
        }

        Follow(WorldProgress);
    }

    /// <inheritdoc/>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _membership?.Dispose();
        _membership = null;
        Follow(null);
        StopHints();
        base.OnDetachedFromVisualTree(e);
    }

    /// <inheritdoc/>
    protected override Size MeasureOverride(Size availableSize)
    {
        // The narrow menu follows the scene's scale on this screen, before the menu is measured.
        double scale = Art is { } art && double.IsFinite(availableSize.Width) && double.IsFinite(availableSize.Height)
            ? TitleLayout.For(art.Definition.Size, art.SceneLayout, availableSize, PixelScale()).Scale
            : 0;
        PseudoClasses.Set(":compact", scale > 0 && scale < CompactScale);
        foreach (Visual visual in VisualChildren)
        {
            if (visual is Control child)
            {
                child.Measure(child is TitleSpriteView ? Size.Infinity : availableSize);
            }
        }

        double width = double.IsInfinity(availableSize.Width) ? 0 : availableSize.Width;
        double height = double.IsInfinity(availableSize.Height) ? 0 : availableSize.Height;
        return new Size(width, height);
    }

    /// <inheritdoc/>
    protected override Size ArrangeOverride(Size finalSize)
    {
        _effects.Arrange(new Rect(finalSize));
        double menuTop;
        if (Art is { } art)
        {
            // The same crop the title's living scene draws its painting with (it fills the same cell of the view).
            _layout = TitleLayout.For(art.Definition.Size, art.SceneLayout, finalSize, PixelScale());
            _shadows.Clear();
            foreach (TitleSpriteView sprite in _sprites)
            {
                Place(sprite, _layout.Shift(sprite.Piece.PinBox, sprite.Piece.Pin));
                AddShadow(art.Shadow, sprite);
            }

            Rect logo = default;
            if (_logo is not null)
            {
                logo = _layout.LogoToScreen(art.Definition.Logo.Box, art.Definition.LogoPin);
                _logo.Arrange(logo);
                _logo.Place(logo.Width / art.Definition.Logo.Box.Width, new Point(logo.Width / 2, logo.Height));
            }

            menuTop = logo.Bottom + MenuGap;
            Fallback?.Arrange(default);
        }
        else
        {
            _layout = null;
            _shadows.Clear();
            Size wordmark = Fallback?.DesiredSize ?? default;
            Fallback?.Arrange(new Rect((finalSize.Width - wordmark.Width) / 2, FallbackTop, wordmark.Width, wordmark.Height));
            menuTop = FallbackTop + wordmark.Height + MenuGap;
        }

        double footerTop = finalSize.Height;
        if (Footer is { } footer)
        {
            Size size = footer.DesiredSize;
            footerTop = finalSize.Height - FooterMargin - size.Height;
            footer.Arrange(new Rect((finalSize.Width - size.Width) / 2, footerTop, size.Width, size.Height));
        }

        if (Menu is { } menu)
        {
            Size size = menu.DesiredSize;
            double height = Math.Max(0, Math.Min(size.Height, footerTop - menuTop));
            menu.Arrange(new Rect((finalSize.Width - size.Width) / 2, menuTop, size.Width, height));
        }

        InvalidateVisual();
        return finalSize;
    }

    private static TitleSpriteView Create(TitleArt art, TitlePiece piece)
    {
        IImage image = art.Image(piece.Item);
        double scale = piece.Item.Box.Width > 0 ? image.Size.Width / piece.Item.Box.Width : 1;
        return new TitleSpriteView(piece, image, scale);
    }

    // Device pixels per layout unit (the render scaling times the UI scale), as the scene's picture is composed at.
    private double PixelScale() => UiScaleHost.DevicePixelsPerUnit(this);

    // A shadow at the sprite's base point, sized by its footprint and falling away from the scene's light.
    private void AddShadow(LookTitleShadow shadow, TitleSpriteView sprite)
    {
        double footprint = sprite.Piece.Item.Footprint * _layout!.Scale;
        Point basePoint = sprite.Bounds.TopLeft + sprite.BasePoint;
        var spot = new TitleShadowSpot(
            basePoint,
            new Point(basePoint.X + (shadow.Offset.X * footprint), basePoint.Y + (shadow.Offset.Y * footprint)),
            shadow.Size.Width * footprint / 2,
            shadow.Size.Height * footprint / 2);
        if (spot.RadiusX >= 0.5 && spot.RadiusY >= 0.5)
        {
            _shadows.Add(spot);
        }
    }

    private void Place(TitleSpriteView sprite, Vector shift)
    {
        LookTitleItem item = sprite.Piece.Item;
        Rect box = _layout!.ToScreen(item.Box, shift);
        sprite.Arrange(box);
        sprite.Place(_layout.Scale, _layout.ToScreen(item.Base, shift) - box.TopLeft);
    }

    // Puts a menu, footer or fallback into the panel, after the sprites and effects, so it draws on top.
    private void Swap(Control? previous, Control? next)
    {
        if (previous is not null)
        {
            Remove(previous);
        }

        if (next is not null)
        {
            Add(next);
        }

        if (Fallback is { } fallback)
        {
            fallback.IsVisible = Art is null;
        }
    }

    private void Follow(IWorldProgress? progress)
    {
        IWorldProgress? next = VisualRoot is null ? null : progress;
        if (ReferenceEquals(next, _followed))
        {
            return;
        }

        _followed?.Changed -= OnProgressChanged;
        _followed = next;
        _followed?.Changed += OnProgressChanged;
    }

    private void OnProgressChanged(object? sender, EventArgs e) => Rebuild();

    // Lays out the table again for the art and progress: every sprite is made anew in draw order, under the logo,
    // the effects and the menu.
    private void Rebuild()
    {
        StopHints();
        foreach (TitleSpriteView sprite in _sprites)
        {
            sprite.PointerPressed -= OnSpritePressed;
            Remove(sprite);
        }

        _sprites.Clear();
        if (_logo is not null)
        {
            Remove(_logo);
            _logo = null;
        }

        if (Fallback is { } fallback)
        {
            fallback.IsVisible = Art is null;
        }

        if (Art is { } art && !art.IsDisposed)
        {
            int at = 0;
            IWorldProgress progress = WorldProgress ?? new AllWorldsReached();
            foreach (TitlePiece piece in TitleScene.Pieces(art.Definition, progress))
            {
                // Every sprite takes its clicks: a stand-in or a creature in front of a prop plays nothing and keeps the
                // click from reaching the prop behind it.
                TitleSpriteView sprite = Create(art, piece);
                sprite.Classes.Set("prop", piece.IsProp);
                sprite.PointerPressed += OnSpritePressed;
                _sprites.Add(sprite);
                Insert(at++, sprite);
            }

            LookTitleItem logo = art.Definition.Logo;
            _logo = Create(art, new TitlePiece(logo, art.Definition.LogoPin, logo.Box, Spot: null, IsProp: false, Letter: null));
            _logo.IsHitTestVisible = false;
            Insert(at, _logo);
        }

        InvalidateMeasure();
        InvalidateVisual();
    }

    // The stage's children draw in their order: sprites, the logo, the effects, then the menu, footer and fallback.
    private void Add(Control child)
    {
        LogicalChildren.Add(child);
        VisualChildren.Add(child);
    }

    private void Insert(int index, Control child)
    {
        LogicalChildren.Insert(index, child);
        VisualChildren.Insert(index, child);
    }

    private void Remove(Control child)
    {
        LogicalChildren.Remove(child);
        VisualChildren.Remove(child);
    }

    private void OnSpritePressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is TitleSpriteView sprite && e.GetCurrentPoint(sprite).Properties.IsLeftButtonPressed)
        {
            PlayHint(sprite);
            e.Handled = true;
        }
    }

    private void RequestFrame()
    {
        if (_frameRequested || _hints.Count == 0 || TopLevel.GetTopLevel(this) is not { } top)
        {
            return;
        }

        _frameRequested = true;
        top.RequestAnimationFrame(_onFrame);
    }

    private void OnFrame(TimeSpan time)
    {
        if (!_frameRequested)
        {
            return;
        }

        _frameRequested = false;
        TimeSpan now = FxLayer.GetTimeProvider(this)?.GetElapsedTime(0) ?? time;
        for (int i = _hints.Count - 1; i >= 0; i--)
        {
            Hint hint = _hints[i];
            hint.Start ??= now;
            TimeSpan elapsed = now - hint.Start.Value;
            hint.Sprite.Apply(TitleMotionPlanner.Sample(hint.Motion, elapsed, hint.Reduced));
            if (elapsed >= hint.Duration)
            {
                hint.Sprite.Apply(TitleKeyframe.Rest);
                _hints.RemoveAt(i);
            }
        }

        RequestFrame();
    }

    private void StopHints()
    {
        foreach (Hint hint in _hints)
        {
            hint.Sprite.Apply(TitleKeyframe.Rest);
        }

        _hints.Clear();

        // A frame already requested finds nothing to play and is ignored.
        _frameRequested = false;
    }

    // One hint playing: its clock starts on its first frame.
    private sealed class Hint(TitleSpriteView sprite, TitleMotion motion, bool reduced, TimeSpan duration)
    {
        public TitleSpriteView Sprite { get; } = sprite;

        public TitleMotion Motion { get; } = motion;

        public bool Reduced { get; } = reduced;

        public TimeSpan Duration { get; } = duration;

        public TimeSpan? Start { get; set; }
    }
}
