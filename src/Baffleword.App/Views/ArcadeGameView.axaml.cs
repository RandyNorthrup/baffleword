// <copyright file="ArcadeGameView.axaml.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Views;

using System.Collections.Immutable;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.VisualTree;
using Baffleword.App.Controls;
using Baffleword.App.Effects;
using Baffleword.App.ViewModels;
using Baffleword.Core.Arcade;
using Baffleword.Fx;
using Baffleword.Fx.Avalonia;
using Baffleword.Fx.Engine;

/// <summary>
/// The Arcade game screen. The board is drawn in four layers like the classic board's (the faces with the Gold and
/// wildcard skins, the effects under the letters, the letters, the effects over everything), with each tile placed by
/// its square so a cascade can animate it (<see cref="ArcadeBoardAnimator"/>); the arcade's own overlay (Gold bursts,
/// wildcard reveals, flying coins) draws above the whole screen. The view joins its layers to the app's effects while
/// it is on screen, tells the view model where things are, and takes the pointer's traces. Keys 1 to 3 (top row or
/// keypad) use the consumable slots once per press: a held key's repeats are ignored until it is released, or until
/// the screen loses the keyboard or the window is deactivated (when the release may never arrive). Nothing types
/// letters.
/// </summary>
public sealed partial class ArcadeGameView : UserControl, IArcadeOverlayGeometry
{
    /// <summary>The class the view root takes while reduced motion is on: the cards don't scale in.</summary>
    public const string StillClass = "still";

    /// <summary>Defines the <see cref="GoldSkin"/> property.</summary>
    public static readonly StyledProperty<SpriteSheet?> GoldSkinProperty =
        AvaloniaProperty.Register<ArcadeGameView, SpriteSheet?>(nameof(GoldSkin));

    /// <summary>Defines the <see cref="WildcardSkin"/> property.</summary>
    public static readonly StyledProperty<SpriteSheet?> WildcardSkinProperty =
        AvaloniaProperty.Register<ArcadeGameView, SpriteSheet?>(nameof(WildcardSkin));

    /// <summary>Defines the <see cref="ReducedMotion"/> property.</summary>
    public static readonly StyledProperty<bool> ReducedMotionProperty =
        AvaloniaProperty.Register<ArcadeGameView, bool>(nameof(ReducedMotion));

    private const float LayoutTolerance = 0.01f;

    private const double NarrowRailWidth = 184;
    private const double WideRailWidth = 210;
    private const double RowRoundingAllowance = 2;

    // Clearance between the falling Anchor border and nearby UI.
    private const double AnchorClearance = 4;

    // The keys that use the consumable slots, by slot.
    private static readonly Dictionary<Key, int> _slotKeys = new()
    {
        [Key.D1] = 0,
        [Key.D2] = 1,
        [Key.D3] = 2,
        [Key.NumPad1] = 0,
        [Key.NumPad2] = 1,
        [Key.NumPad3] = 2,
    };

    private readonly ArcadeBoardAnimator _animator;
    private readonly AnchorDropAnimator _anchorDrop;
    private readonly List<IDisposable> _memberships = [];
    private readonly HashSet<Key> _heldKeys = [];
    private ArcadeGameViewModel? _watched;
    private WindowBase? _window;
    private FxBoardLayout _publishedLayout = FxBoardLayout.Empty;
    private (Rect Tiles, Rect Tray) _anchorPlaced;

    private IPointer? _tracePointer;

    /// <summary>
    /// Initializes a new instance of the <see cref="ArcadeGameView"/> class.
    /// </summary>
    public ArcadeGameView()
    {
        InitializeComponent();
        UnderlayFx.EngineOptions = FxLayerRole.BoardUnderlay.CreateEngineOptions(warmupOnFirstFrame: true);
        OverlayFx.EngineOptions = FxLayerRole.BoardOverlay.CreateEngineOptions(warmupOnFirstFrame: true);
        _animator = new ArcadeBoardAnimator(TileVisuals, callback => TopLevel.GetTopLevel(this)?.RequestAnimationFrame(callback));
        _anchorDrop = new AnchorDropAnimator(callback => TopLevel.GetTopLevel(this)?.RequestAnimationFrame(callback));
        BoardGrid.LayoutUpdated += OnBoardLayoutUpdated;
        IntroCardHost.PropertyChanged += OnIntroCardHostChanged;
        PlayArea.SizeChanged += (_, _) => ApplyRoundLayout();
    }

    /// <summary>Gets or sets the Gold tiles' skin (<c>gold_shimmer</c>), from the shared sprite library.</summary>
    public SpriteSheet? GoldSkin
    {
        get => GetValue(GoldSkinProperty);
        set => SetValue(GoldSkinProperty, value);
    }

    /// <summary>Gets or sets the wildcard tiles' loop (<c>wildcard_swirl_loop</c>), from the shared sprite library.</summary>
    public SpriteSheet? WildcardSkin
    {
        get => GetValue(WildcardSkinProperty);
        set => SetValue(WildcardSkinProperty, value);
    }

    /// <summary>Gets or sets a value indicating whether reduced motion is on (the skins hold still).</summary>
    public bool ReducedMotion
    {
        get => GetValue(ReducedMotionProperty);
        set => SetValue(ReducedMotionProperty, value);
    }

    /// <inheritdoc/>
    public FxPoint? CoinCounter =>
        CoinIcon.Bounds.Width > 0 && CoinIcon.TranslatePoint(new Point(CoinIcon.Bounds.Width / 2, CoinIcon.Bounds.Height / 2), ArcadeOverlayFx) is { } center
            ? new FxPoint((float)center.X, (float)center.Y)
            : null;

    /// <inheritdoc/>
    public FxRect? ClockRect =>
        ClockText.Bounds.Width > 0 && ClockText.TranslatePoint(default, ArcadeOverlayFx) is { } corner
            ? new FxRect((float)corner.X, (float)corner.Y, (float)ClockText.Bounds.Width, (float)ClockText.Bounds.Height)
            : null;

    /// <summary>Gets the animation that moves the tiles when the board changes, for captures and tests.</summary>
    internal ArcadeBoardAnimator Animator => _animator;

    /// <summary>Gets the animation that drops the Anchor's chains into place, for captures and tests.</summary>
    internal AnchorDropAnimator AnchorDrop => _anchorDrop;

    /// <inheritdoc/>
    public FxRect? TileRect(TilePosition square)
    {
        if (DataContext is not ArcadeGameViewModel viewModel || BoardGrid.Bounds.Width <= 0)
        {
            return null;
        }

        // The board is drawn at its board scale: the square is taken through the whole transform, its size included.
        double step = viewModel.TileSize + viewModel.TileGap;
        var tile = new Rect(square.Column * step, square.Row * step, viewModel.TileSize, viewModel.TileSize);
        return BoardGrid.TransformToVisual(ArcadeOverlayFx) is { } transform && tile.TransformToAABB(transform) is var shown
            ? new FxRect((float)shown.X, (float)shown.Y, (float)shown.Width, (float)shown.Height)
            : null;
    }

    /// <inheritdoc/>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        // The arcade overlay draws from the shared sprite library, which must be in its options before it joins the tree.
        SpriteLibrary? sprites = ArcadeScope.GetSprites(this);
        ArcadeOverlayFx.EngineOptions = FxLayerRole.ArcadeOverlay.CreateEngineOptions(warmupOnFirstFrame: true, sprites, ArcadeParticles.Leaves);
        GoldSkin = sprites is not null && sprites.TryGet(FxSpriteNames.GoldShimmer, out SpriteSheet? gold) ? gold : null;
        WildcardSkin = sprites is not null && sprites.TryGet(FxSpriteNames.WildcardSwirl, out SpriteSheet? wildcard) ? wildcard : null;
        base.OnAttachedToVisualTree(e);
        _window = TopLevel.GetTopLevel(this) as WindowBase;
        _window?.Deactivated += OnWindowDeactivated;
    }

    /// <inheritdoc/>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _window?.Deactivated -= OnWindowDeactivated;
        _window = null;
        _heldKeys.Clear();
        base.OnDetachedFromVisualTree(e);
    }

    /// <inheritdoc/>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyModifiers != KeyModifiers.None || !_slotKeys.TryGetValue(e.Key, out int slot))
        {
            base.OnKeyDown(e);
            return;
        }

        // A held key repeats its key-down with no release between: only the first press uses the slot.
        e.Handled = true;
        bool firstPress = _heldKeys.Add(e.Key);
        if (!firstPress || DataContext is not ArcadeGameViewModel viewModel || slot >= viewModel.Slots.Count)
        {
            return;
        }

        RelayCommand use = viewModel.Slots[slot].UseCommand;
        if (use.CanExecute(null))
        {
            use.Execute(null);
        }
    }

    /// <inheritdoc/>
    protected override void OnKeyUp(KeyEventArgs e)
    {
        _heldKeys.Remove(e.Key);
        base.OnKeyUp(e);
    }

    /// <inheritdoc/>
    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);
        JoinEffects();
        Focus();
    }

    /// <inheritdoc/>
    protected override void OnUnloaded(RoutedEventArgs e)
    {
        LeaveEffects();
        base.OnUnloaded(e);
    }

    /// <inheritdoc/>
    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        _heldKeys.Clear();
        Watch(DataContext as ArcadeGameViewModel);
        ClipTileLayers();
        PublishBoardLayout();
    }

    /// <inheritdoc/>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        // The tiles move on the clock the effect layers run on, so the two stay in step on any clock.
        if (change.Property == FxLayer.TimeProviderProperty)
        {
            _animator.TimeProvider = change.GetNewValue<TimeProvider?>();
            _anchorDrop.TimeProvider = change.GetNewValue<TimeProvider?>();
        }

        // Once the keyboard is elsewhere, a key held now is released where this screen can't hear it.
        if (change.Property == IsKeyboardFocusWithinProperty && !change.GetNewValue<bool>())
        {
            _heldKeys.Clear();
        }
    }

    private static ArcadeTileViewModel? TileOf(object? element) =>
        (element as Visual)?.GetSelfAndVisualAncestors()
            .OfType<Control>()
            .Select(control => control.Tag as ArcadeTileViewModel)
            .FirstOrDefault(tile => tile is not null);

    private static NineSliceFrame? FaceOf(object? element) =>
        (element as Visual)?.GetSelfAndVisualAncestors()
            .OfType<NineSliceFrame>()
            .FirstOrDefault(face => face.Tag is ArcadeTileViewModel);

    private static bool IsInsideTileCentre(Control face, PointerEventArgs e)
    {
        double width = face.Bounds.Width;
        double height = face.Bounds.Height;
        if (width <= 0 || height <= 0)
        {
            return false;
        }

        // Like the classic board: a diagonal only counts once the pointer is well inside the next tile.
        double marginX = width * 0.16;
        double marginY = height * 0.16;
        Point position = e.GetPosition(face);
        return position.X >= marginX && position.X <= width - marginX && position.Y >= marginY && position.Y <= height - marginY;
    }

    private static bool SameTiles(FxBoardLayout a, FxBoardLayout b)
    {
        if (a.Tiles.Length != b.Tiles.Length)
        {
            return false;
        }

        for (int i = 0; i < a.Tiles.Length; i++)
        {
            FxRect p = a.Tiles[i];
            FxRect q = b.Tiles[i];
            if (Math.Abs(p.X - q.X) > LayoutTolerance || Math.Abs(p.Y - q.Y) > LayoutTolerance
                || Math.Abs(p.Width - q.Width) > LayoutTolerance || Math.Abs(p.Height - q.Height) > LayoutTolerance)
            {
                return false;
            }
        }

        return true;
    }

    private (Visual? Face, Visual? Letter) TileVisuals(int tileId)
    {
        if (DataContext is not ArcadeGameViewModel viewModel || viewModel.Tiles.FirstOrDefault(tile => tile.Id == tileId) is not { } tile)
        {
            return (null, null);
        }

        return ((BoardGrid.ContainerFromItem(tile) as ContentPresenter)?.Child, (LetterGrid.ContainerFromItem(tile) as ContentPresenter)?.Child);
    }

    private void Watch(ArcadeGameViewModel? viewModel)
    {
        if (ReferenceEquals(viewModel, _watched))
        {
            return;
        }

        if (_watched is not null)
        {
            _watched.CascadePlayed -= OnCascadePlayed;
            _watched.TileMovesPlayed -= OnTileMovesPlayed;
            _watched.Weather.PropertyChanged -= OnWeatherChanged;
            _watched.PropertyChanged -= OnGameChanged;
            _watched.Geometry = null;
        }

        _watched?.PropertyChanged -= OnViewModelPropertyChanged;
        _animator.Stop();
        _anchorDrop.Stop();
        _publishedLayout = FxBoardLayout.Empty;
        _watched = viewModel;
        if (viewModel is not null)
        {
            viewModel.CascadePlayed += OnCascadePlayed;
            viewModel.TileMovesPlayed += OnTileMovesPlayed;
            viewModel.Weather.PropertyChanged += OnWeatherChanged;
            viewModel.PropertyChanged += OnViewModelPropertyChanged;
            viewModel.PropertyChanged += OnGameChanged;
            viewModel.Geometry = this;
            ApplyRoundLayout();
        }
    }

    private void OnViewModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(ArcadeGameViewModel.BoardSize) or nameof(ArcadeGameViewModel.TileSize)
            or nameof(ArcadeGameViewModel.HasBossStage))
        {
            ApplyRoundLayout();
        }
    }

    // The board fitted to the play area (BoardSizing) between its rails, under the boss stage while the level
    // has a boss. Only the play area's size and the level's board decide, so this never feeds back.
    private void ApplyRoundLayout()
    {
        if (DataContext is not ArcadeGameViewModel viewModel)
        {
            return;
        }

        Thickness tray = BoardTray.ContentPadding;
        Thickness inner = BoardInnerTray.ContentPadding;
        Thickness feedback = FeedbackCard.ContentPadding;
        double feedbackHeight = Math.Max(FeedbackCard.MinHeight, (Feedback.LineHeight * Feedback.MaxLines) + feedback.Top + feedback.Bottom);
        FeedbackArea.Height = feedbackHeight;
        double bossGap = viewModel.HasBossStage ? BossStage.Margin.Bottom : 0;
        double horizontalChrome = tray.Left + tray.Right + inner.Left + inner.Right;
        double verticalChrome = tray.Top + tray.Bottom + inner.Top + inner.Bottom;
        var board = new BoardDesign(
            viewModel.BoardSize,
            Math.Max(horizontalChrome, verticalChrome),
            viewModel.TileSize,
            viewModel.TileFontSize);
        Size area = PlayArea.Bounds.Size;
        double railWidth = Math.Clamp(area.Width / 4, NarrowRailWidth, WideRailWidth);
        ComboRail.Width = railWidth;
        SlotRail.Width = railWidth;
        WeeklyRail.Width = railWidth;
        WalletFrame.Width = railWidth;
        TargetingPrompt.Width = railWidth;
        WeatherBanner.Width = railWidth;
        double leftRail = ComboRail.Width + ComboRail.Margin.Right;
        double rightRail = SlotRail.Width + SlotRail.Margin.Left;
        BoardPlan plan = BoardSizing.ForArcade(
            area,
            board,
            leftRail,
            rightRail,
            Math.Ceiling(feedbackHeight + FeedbackArea.Margin.Top + bossGap + RowRoundingAllowance),
            viewModel.HasBossStage);
        BoardScaler.Scale = plan.Scale;
        double trayWidth = (board.Edge * plan.Scale) + horizontalChrome;
        BoardColumn.Width = trayWidth;
        BossStage.Height = Math.Floor(plan.BossHeight);
        FeedbackCard.Width = trayWidth;
        ClipTileLayers();
    }

    // When the last intro card closes, the keyboard comes back to the screen (from the card's button, or from nowhere), so
    // Escape pauses and keys 1 to 3 use the slots.
    private void OnIntroCardHostChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property != IsVisibleProperty || IntroCardHost.IsVisible || TopLevel.GetTopLevel(this) is not { } top)
        {
            return;
        }

        if (top.FocusManager?.GetFocusedElement() is not Visual focused || IntroCardHost.IsVisualAncestorOf(focused))
        {
            Focus();
        }
    }

    private void OnCascadePlayed(object? sender, ArcadeCascadeEventArgs e)
    {
        if (sender is not ArcadeGameViewModel viewModel)
        {
            return;
        }

        // The new tiles get their containers now, so their first pose (above the board) is set before they are drawn.
        BoardGrid.UpdateLayout();
        LetterGrid.UpdateLayout();
        ImmutableArray<ArcadeTileMotion> motions = ArcadeCascadePlanner.Plan(
            e.Cascade,
            e.RevealedWildcards,
            e.Shaken,
            viewModel.TileSize + viewModel.TileGap,
            ReducedMotion || viewModel.ReducedMotion);
        _animator.Play(motions);
    }

    // Tiles moved without a word (a board turn, a Swap) slide from where they were; spinners flip as they turn.
    private void OnTileMovesPlayed(object? sender, ArcadeTileMovesEventArgs e)
    {
        if (sender is not ArcadeGameViewModel viewModel)
        {
            return;
        }

        bool still = ReducedMotion || viewModel.ReducedMotion;
        LetterGrid.UpdateLayout();
        _animator.Play([
            .. ArcadeCascadePlanner.PlanMoves(e.Moves, viewModel.TileSize + viewModel.TileGap, still),
            .. ArcadeCascadePlanner.PlanFlips(e.Flipped, still),
        ]);
    }

    private void JoinEffects()
    {
        if (_memberships.Count > 0 || FxScope.GetBroadcaster(this) is not { } broadcaster)
        {
            return;
        }

        _memberships.Add(broadcaster.Join(UnderlayFx, FxLayerRole.BoardUnderlay));
        _memberships.Add(broadcaster.Join(OverlayFx, FxLayerRole.BoardOverlay));
        _memberships.Add(broadcaster.Join(ArcadeOverlayFx, FxLayerRole.ArcadeOverlay));
        ReducedMotion = broadcaster.ReducedMotion;
        Root.Classes.Set(StillClass, broadcaster.ReducedMotion);
        PublishBoardLayout();
    }

    private void LeaveEffects()
    {
        foreach (IDisposable membership in _memberships)
        {
            membership.Dispose();
        }

        _memberships.Clear();
        _animator.Stop();
        _anchorDrop.Stop();
    }

    private void OnWindowDeactivated(object? sender, EventArgs e) => _heldKeys.Clear();

    private void OnBoardLayoutUpdated(object? sender, EventArgs e)
    {
        ClipTileLayers();
        ClipBoardEffects();
        PublishBoardLayout();
        PlaceWindBand();
        PlaceAnchor();
    }

    // The Anchor's chain border along the board tray's border: it covers the tray's outer frame, and its chains are laid
    // between the board's squares and the tray's edge (AnchorChainLayout). It lives in the board stage, which the board
    // scaler draws at the board's scale, so everything is measured in the stage's own units: the border then grows and
    // shrinks with the board, the tray's frame and its gap round the tiles with it.
    private void PlaceAnchor()
    {
        if (TrayInStage() is not { } tray)
        {
            return;
        }

        // The tiles' whole squares (their rings and marks reach the square's edge, past the face).
        Rect? squares = null;
        foreach (Control square in BoardGrid.GetRealizedContainers())
        {
            if (square.TranslatePoint(default, BoardStage) is { } at)
            {
                var bounds = new Rect(at, square.Bounds.Size);
                squares = squares is { } all ? all.Union(bounds) : bounds;
            }
        }

        if (squares is not { } stageSquares)
        {
            return;
        }

        AnchorHold.Margin = new Thickness(tray.X, tray.Y, 0, 0);
        AnchorHold.Width = tray.Width;
        AnchorHold.Height = tray.Height;
        var board = stageSquares.Translate(new Vector(-tray.X, -tray.Y));
        var frame = new Rect(tray.Size);
        if (_anchorPlaced != (board, frame))
        {
            _anchorPlaced = (board, frame);
            AnchorHold.Layout = AnchorChainLayout.Lay(board, frame);
        }
    }

    // The board tray's outer frame in the board stage's units (the tray is drawn unscaled round the scaled stage).
    private Rect? TrayInStage() =>
        BoardTray.TranslatePoint(default, BoardStage) is { } topLeft
        && BoardTray.TranslatePoint(new Point(BoardTray.Bounds.Width, BoardTray.Bounds.Height), BoardStage) is { } bottomRight
            ? new Rect(topLeft, bottomRight)
            : null;

    // The Anchor drops into place between the rails and below any boss stage.
    private void OnGameChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(ArcadeGameViewModel.IsAnchorHolding) || sender is not ArcadeGameViewModel game)
        {
            return;
        }

        Point? ceiling = game.HasBossStage
            ? BossStage.TranslatePoint(new Point(0, BossStage.Bounds.Height), BoardStage)
            : PlayArea.TranslatePoint(default, BoardStage);
        if (!game.IsAnchorHolding || ReducedMotion || game.ReducedMotion || TrayInStage() is not { Width: > 0 } border
            || ceiling is not { } top
            || ComboRail.TranslatePoint(new Point(ComboRail.Bounds.Width, 0), BoardStage) is not { } left
            || WalletFrame.TranslatePoint(default, BoardStage) is not { } right)
        {
            _anchorDrop.Stop();
            return;
        }

        double sideRoom = Math.Max(0, Math.Min(border.Left - left.X, right.X - border.Right) - AnchorClearance);
        double scale = Math.Min(AnchorDropAnimator.LargestScale(border, top.Y + AnchorClearance), 1 + (2 * sideRoom / border.Width));
        _anchorDrop.Play(AnchorHold, scale, AnchorHold.Layout?.Scale ?? 0);
    }

    private void OnWeatherChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ArcadeWeatherViewModel.MarkedLine))
        {
            PlaceWindBand();
        }
    }

    // A Wind Gust's streaks lie along the row it marked, or turn a quarter turn down its column, placed from the board's
    // published tiles (their real bounds, however the board is measured). The sheet spans four board steps of 204 of its
    // pixels; drawn with no tile, it scales by the band's thickness over 192, so a thickness of 192/204 of a step along
    // the line gives four steps' length, centered on the line.
    private void PlaceWindBand()
    {
        if (DataContext is not ArcadeGameViewModel viewModel || viewModel.Weather.MarkedLine is not { } line)
        {
            return;
        }

        ImmutableArray<FxRect> tiles = _publishedLayout.Tiles;
        int rows = viewModel.Rows;
        int columns = viewModel.Columns;
        if (tiles.Length != rows * columns || tiles.Length < 2)
        {
            return;
        }

        // The published tiles are in the effect layers' coordinates; the band sits in the board's cell beside them.
        FxRect first = tiles[0];
        FxRect last = tiles[^1];
        double left = first.X + UnderlayFx.Bounds.X;
        double top = first.Y + UnderlayFx.Bounds.Y;
        double right = last.Right + UnderlayFx.Bounds.X;
        double bottom = last.Bottom + UnderlayFx.Bounds.Y;
        double columnStep = columns > 1 ? tiles[1].X - first.X : first.Width;
        double rowStep = rows > 1 ? tiles[columns].Y - first.Y : first.Height;
        if (line.IsRow)
        {
            double thickness = columnStep * ArcadeWeatherViewModel.BandTileShare;
            double middle = top + (line.Index * rowStep) + (first.Height / 2);
            WindBand.Width = right - left;
            WindBand.Height = thickness;
            WindBand.Margin = new Thickness(left, middle - (thickness / 2), 0, 0);
            WindBand.RenderTransform = null;
            return;
        }

        // A column's band is laid out across, then turned about its center onto the column.
        double across = rowStep * ArcadeWeatherViewModel.BandTileShare;
        double length = bottom - top;
        double centre = left + (line.Index * columnStep) + (first.Width / 2);
        WindBand.Width = length;
        WindBand.Height = across;
        WindBand.Margin = new Thickness(centre - (length / 2), ((top + bottom) / 2) - (across / 2), 0, 0);
        WindBand.RenderTransform = new RotateTransform(90);
    }

    // A popping tile swells past its square (ArcadeTileMotion.SwellScale), so the two tile layers clip a little outside
    // the board: by the swell, rounded up with a pixel spare, and never past the inner tray around the board, which
    // keeps tiles dropping in hidden until they come into the tray.
    private void ClipTileLayers()
    {
        if (DataContext is not ArcadeGameViewModel viewModel || BoardGrid.Bounds.Width <= 0)
        {
            return;
        }

        // The inner tray's padding is drawn at its own size around the scaled board: in the board's units it is that
        // much smaller.
        Thickness tray = BoardInnerTray.ContentPadding;
        double room = Math.Min(Math.Min(tray.Left, tray.Top), Math.Min(tray.Right, tray.Bottom)) / BoardScaler.Scale;
        double swell = Math.Ceiling(viewModel.TileSize * (ArcadeTileMotion.SwellScale - 1) / 2) + 1;
        double margin = Math.Max(0, Math.Min(swell, room));
        var area = new Rect(-margin, -margin, BoardGrid.Bounds.Width + (2 * margin), BoardGrid.Bounds.Height + (2 * margin));
        if (BoardGrid.Clip is RectangleGeometry { Rect: var current } && current == area)
        {
            return;
        }

        BoardGrid.Clip = new RectangleGeometry(area);
        LetterGrid.Clip = new RectangleGeometry(area);
    }

    private void ClipBoardEffects()
    {
        if (BoardTray.Bounds.Width <= 0 || BoardTray.TransformToVisual(UnderlayFx) is not { } transform)
        {
            return;
        }

        Rect tray = new Rect(BoardTray.Bounds.Size).TransformToAABB(transform);
        if (UnderlayFx.Clip is RectangleGeometry { Rect: var current } && current == tray)
        {
            return;
        }

        var clip = new RectangleGeometry(tray);
        UnderlayFx.Clip = clip;
        OverlayFx.Clip = clip;
    }

    private void PublishBoardLayout()
    {
        if (DataContext is not ArcadeGameViewModel viewModel || viewModel.Rows <= 0 || BoardGrid.Bounds.Width <= 0)
        {
            return;
        }

        // The board's two effect layers share the board's cell, offset by the same margin, so one layout serves both.
        double layerX = BoardGrid.Bounds.X - UnderlayFx.Bounds.X;
        double layerY = BoardGrid.Bounds.Y - UnderlayFx.Bounds.Y;
        double step = viewModel.TileSize + viewModel.TileGap;
        var tiles = new FxRect[viewModel.Rows * viewModel.Columns];
        for (int row = 0; row < viewModel.Rows; row++)
        {
            for (int column = 0; column < viewModel.Columns; column++)
            {
                tiles[(row * viewModel.Columns) + column] = new FxRect(
                    (float)((column * step) + layerX),
                    (float)((row * step) + layerY),
                    (float)viewModel.TileSize,
                    (float)viewModel.TileSize);
            }
        }

        var layout = new FxBoardLayout([.. tiles]);
        if (SameTiles(layout, _publishedLayout))
        {
            return;
        }

        _publishedLayout = layout;
        viewModel.UpdateBoardLayout(layout);
    }

    private void OnTraceKey(object? sender, KeyEventArgs e)
    {
        if (_tracePointer is null && DataContext is ArcadeGameViewModel game)
        {
            void Select(ArcadeTileViewModel tile)
            {
                if (game.IsDragging)
                {
                    game.ExtendDragSelection(tile);
                }
                else
                {
                    game.BeginDragSelection(tile);
                }
            }

            Behaviors.BoardTraceKeys.Handle<ArcadeTileViewModel>(BoardGrid, e, Select, game.EndDragSelection, game.CancelTrace);
        }
    }

    private void OnInspectTile(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (sender is NineSliceFrame { Tag: ArcadeTileViewModel tile } face && DataContext is ArcadeGameViewModel game)
        {
            game.InspectTile(face.IsPointerOver || face.IsFocused ? tile : null);
        }
    }

    private void OnTraceFocusLost(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (_tracePointer is null)
        {
            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                if (_tracePointer is null && !BoardGrid.IsKeyboardFocusWithin && DataContext is ArcadeGameViewModel { IsDragging: true } game)
                {
                    game.CancelTrace();
                }
            });
        }
    }

    private void OnTraceCaptureLost(object? sender, PointerCaptureLostEventArgs e)
    {
        if (ReferenceEquals(e.Pointer, _tracePointer))
        {
            _tracePointer = null;
            (DataContext as ArcadeGameViewModel)?.CancelTrace();
        }
    }

    private void OnBoardPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (DataContext is not ArcadeGameViewModel viewModel)
        {
            return;
        }

        // A right click cancels a consumable's targeting and keeps it.
        if (e.GetCurrentPoint(BoardGrid).Properties.IsRightButtonPressed && viewModel.CancelTargeting())
        {
            e.Handled = true;
            return;
        }

        if (!e.GetCurrentPoint(BoardGrid).Properties.IsLeftButtonPressed)
        {
            return;
        }

        if (TileOf(BoardGrid.InputHitTest(e.GetPosition(BoardGrid))) is not { } tile)
        {
            return;
        }

        if (_tracePointer is not null)
        {
            return;
        }

        viewModel.BeginDragSelection(tile);
        _tracePointer = e.Pointer;
        e.Pointer.Capture(BoardGrid);
        e.Handled = true;
    }

    private void OnBoardPointerMoved(object? sender, PointerEventArgs e)
    {
        if (DataContext is not ArcadeGameViewModel viewModel || !ReferenceEquals(e.Pointer, _tracePointer) || !viewModel.IsDragging)
        {
            return;
        }

        if (!e.GetCurrentPoint(BoardGrid).Properties.IsLeftButtonPressed)
        {
            EndDragSelection(e);
            return;
        }

        IInputElement? hit = BoardGrid.InputHitTest(e.GetPosition(BoardGrid));
        if (FaceOf(hit) is { } face && TileOf(hit) is { } tile && IsInsideTileCentre(face, e))
        {
            viewModel.ExtendDragSelection(tile);
        }
    }

    private void OnBoardPointerReleased(object? sender, PointerReleasedEventArgs e) => EndDragSelection(e);

    private void OnPointerReleased(object? sender, PointerReleasedEventArgs e) => EndDragSelection(e);

    private void EndDragSelection(PointerEventArgs e)
    {
        if (ReferenceEquals(e.Pointer, _tracePointer) && DataContext is ArcadeGameViewModel viewModel)
        {
            _tracePointer = null;
            viewModel.EndDragSelection();
            e.Pointer.Capture(null);
            e.Handled = true;
        }
    }
}
