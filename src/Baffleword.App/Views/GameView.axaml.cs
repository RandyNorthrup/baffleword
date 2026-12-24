// <copyright file="GameView.axaml.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Views;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Baffleword.App.Controls;
using Baffleword.App.Effects;
using Baffleword.App.ViewModels;
using Baffleword.Fx;
using Baffleword.Fx.Avalonia;

/// <summary>
/// Interactive game board view. The board is drawn in four layers: the tile faces, the effects beneath the letters
/// (path trail, select pops and hints), the letters, and the effects above everything (bursts, shakes and score pops).
/// The view publishes where each tile is to the effects service, joins its effect layers, the tile juice and the
/// board-turn animation to the app's effect stream while it is on screen, and warms the layers up right after its
/// first frame.
/// </summary>
/// <remarks>
/// Both tile grids are <see cref="BoardPanel"/>s turned by the round's quarter turns, so after a rotation the published
/// tile rectangles (and hit testing) are where the tiles are shown. <see cref="BoardRotationAnimator"/> swings the tiles
/// there on top of that layout.
/// </remarks>
public sealed partial class GameView : UserControl
{
    /// <summary>The class the view root takes while reduced motion is on: the HUD's small pops do not play.</summary>
    public const string StillClass = "still";

    private const float LayoutTolerance = 0.01f;

    // Casual's Words-left card and the Cipher key were designed this wide; the side column is never narrower.
    private const double SidePanelWidth = 196;

    private readonly BoardJuiceAnimator _juice;
    private readonly BoardRotationAnimator _rotation;
    private readonly List<IDisposable> _memberships = [];
    private FxBoardLayout _publishedLayout = FxBoardLayout.Empty;
    private GameViewModel? _publishedTo;
    private GameViewModel? _watched;

    private IPointer? _tracePointer;

    /// <summary>
    /// Initializes a new instance of the <see cref="GameView"/> class.
    /// </summary>
    public GameView()
    {
        InitializeComponent();

        // The view warms both layers itself once the board is on screen, so the engines do not warm on their first frame.
        UnderlayFx.EngineOptions = FxLayerRole.BoardUnderlay.CreateEngineOptions(warmupOnFirstFrame: false);
        OverlayFx.EngineOptions = FxLayerRole.BoardOverlay.CreateEngineOptions(warmupOnFirstFrame: false);
        _juice = new BoardJuiceAnimator(TileVisuals, callback => TopLevel.GetTopLevel(this)?.RequestAnimationFrame(callback));
        _rotation = new BoardRotationAnimator(TileContainers, callback => TopLevel.GetTopLevel(this)?.RequestAnimationFrame(callback));
        BoardGrid.LayoutUpdated += OnBoardLayoutUpdated;
        PlayArea.SizeChanged += (_, _) => ApplyRoundLayout();
    }

    /// <summary>
    /// Gets the animation that swings the tiles when the board turns, for captures and tests.
    /// </summary>
    internal BoardRotationAnimator RotationAnimator => _rotation;

    /// <inheritdoc/>
    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);
        JoinEffects();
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
        Watch(DataContext as GameViewModel);
        PublishBoardLayout();
    }

    /// <inheritdoc/>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        // The tiles move on the clock the board's effect layers run on, so the two stay in step on any clock.
        if (change.Property == FxLayer.TimeProviderProperty)
        {
            TimeProvider? clock = change.GetNewValue<TimeProvider?>();
            _juice.TimeProvider = clock;
            _rotation.TimeProvider = clock;
        }
    }

    private static TileViewModel? GetTileFromElement(object? element)
    {
        if (element is not Visual visual)
        {
            return null;
        }

        return visual
            .GetSelfAndVisualAncestors()
            .OfType<Control>()
            .Select(control => control.Tag as TileViewModel ?? control.DataContext as TileViewModel)
            .FirstOrDefault(tile => tile is not null);
    }

    private static NineSliceFrame? GetTileFace(object? element)
    {
        if (element is not Visual visual)
        {
            return null;
        }

        return visual
            .GetSelfAndVisualAncestors()
            .OfType<NineSliceFrame>()
            .FirstOrDefault(face => face.Tag is TileViewModel);
    }

    private static bool IsPointerInsideTileCenter(Control face, PointerEventArgs e)
    {
        double width = face.Bounds.Width;
        double height = face.Bounds.Height;
        if (width <= 0 || height <= 0)
        {
            return false;
        }

        double marginX = width * 0.16;
        double marginY = height * 0.16;
        Point position = e.GetPosition(face);

        return position.X >= marginX &&
            position.X <= width - marginX &&
            position.Y >= marginY &&
            position.Y <= height - marginY;
    }

    private static Control? ItemAt(ItemsControl items, int index) =>
        (items.ContainerFromIndex(index) as ContentPresenter)?.Child;

    /// <summary>
    /// Sums the layout offsets from a visual up to an ancestor. Render transforms (the tile juice) are deliberately
    /// left out, so a tile keeps its rectangle while it hops or shakes.
    /// </summary>
    private static bool TryGetLayoutOffset(Visual visual, Visual ancestor, out double x, out double y)
    {
        x = 0;
        y = 0;
        Visual? current = visual;
        while (current is not null && !ReferenceEquals(current, ancestor))
        {
            x += current.Bounds.X;
            y += current.Bounds.Y;
            current = current.GetVisualParent();
        }

        return current is not null;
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

    private TileViewModel? GetTileAtPointer(PointerEventArgs e)
    {
        IInputElement? hitElement = BoardGrid.InputHitTest(e.GetPosition(BoardGrid));
        return GetTileFromElement(hitElement);
    }

    private void OnTraceKey(object? sender, KeyEventArgs e)
    {
        if (_tracePointer is null && DataContext is GameViewModel game)
        {
            void Select(TileViewModel tile)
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

            Behaviors.BoardTraceKeys.Handle<TileViewModel>(BoardGrid, e, Select, game.EndDragSelection, game.CancelTrace);
        }
    }

    private void OnTraceFocusLost(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (_tracePointer is null)
        {
            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                if (_tracePointer is null && !BoardGrid.IsKeyboardFocusWithin && DataContext is GameViewModel { IsDragging: true } game)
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
            (DataContext as GameViewModel)?.CancelTrace();
        }
    }

    private void OnBoardPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (DataContext is not GameViewModel viewModel ||
            !e.GetCurrentPoint(BoardGrid).Properties.IsLeftButtonPressed)
        {
            return;
        }

        TileViewModel? tile = GetTileAtPointer(e);
        if (tile is null)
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
        if (DataContext is not GameViewModel viewModel || !ReferenceEquals(e.Pointer, _tracePointer) || !viewModel.IsDragging)
        {
            return;
        }

        if (!e.GetCurrentPoint(BoardGrid).Properties.IsLeftButtonPressed)
        {
            EndDragSelection(e);
            return;
        }

        IInputElement? hitElement = BoardGrid.InputHitTest(e.GetPosition(BoardGrid));
        NineSliceFrame? tileFace = GetTileFace(hitElement);
        TileViewModel? tile = GetTileFromElement(hitElement);

        if (tileFace is not null && tile is not null && IsPointerInsideTileCenter(tileFace, e))
        {
            viewModel.ExtendDragSelection(tile);
        }
    }

    private void OnBoardPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        EndDragSelection(e);
    }

    private void OnPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        EndDragSelection(e);
    }

    private void EndDragSelection(PointerEventArgs e)
    {
        if (ReferenceEquals(e.Pointer, _tracePointer) && DataContext is GameViewModel viewModel)
        {
            _tracePointer = null;
            viewModel.EndDragSelection();
            e.Pointer.Capture(null);
            e.Handled = true;
        }
    }

    private void JoinEffects()
    {
        if (_memberships.Count > 0 || FxScope.GetBroadcaster(this) is not { } broadcaster)
        {
            return;
        }

        _memberships.Add(broadcaster.Join(UnderlayFx, FxLayerRole.BoardUnderlay));
        _memberships.Add(broadcaster.Join(OverlayFx, FxLayerRole.BoardOverlay));
        _memberships.Add(broadcaster.Join(_juice, BoardJuiceAnimator.Effects));
        _memberships.Add(broadcaster.Join(_rotation, BoardRotationAnimator.Effects));
        Root.Classes.Set(StillClass, broadcaster.ReducedMotion);
        PublishBoardLayout();
        RequestWarmup();
    }

    private void LeaveEffects()
    {
        foreach (IDisposable membership in _memberships)
        {
            membership.Dispose();
        }

        _memberships.Clear();
        _juice.Stop();
        _rotation.Snap();
    }

    private void Watch(GameViewModel? viewModel)
    {
        if (ReferenceEquals(viewModel, _watched))
        {
            return;
        }

        _watched?.PropertyChanged -= OnViewModelPropertyChanged;
        _watched = viewModel;
        _rotation.Reset();
        if (viewModel is null)
        {
            return;
        }

        viewModel.PropertyChanged += OnViewModelPropertyChanged;
        _rotation.TurnTo(viewModel.RotationCount);
        _rotation.Snap();
        ApplyRoundLayout();
    }

    private void OnViewModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(GameViewModel.RotationCount) && sender is GameViewModel viewModel)
        {
            ConfigureRotation(viewModel);
            _rotation.TurnTo(viewModel.RotationCount);
        }
        else if (e.PropertyName is nameof(GameViewModel.BoardStageSize) or nameof(GameViewModel.TileSize)
                 or nameof(GameViewModel.TileFontSize) or nameof(GameViewModel.HintsEnabled)
                 or nameof(GameViewModel.ShowsWordsLeft) or nameof(GameViewModel.ShowsCipherKey))
        {
            ApplyRoundLayout();
        }
    }

    // The board fitted to the play area (BoardSizing), with the found words beside it on a landscape layout
    // and under it on a portrait one. Only the play area's size and the round's parts decide, so this never feeds back.
    private void ApplyRoundLayout()
    {
        if (DataContext is not GameViewModel viewModel)
        {
            return;
        }

        Thickness tray = BoardTray.Padding;
        Thickness inner = BoardInnerTray.Padding;
        var board = new BoardDesign(
            viewModel.BoardStageSize,
            tray.Left + tray.Right + inner.Left + inner.Right,
            viewModel.TileSize,
            viewModel.TileFontSize);
        double sidePanel = viewModel.ShowsWordsLeft || viewModel.ShowsCipherKey ? SidePanelWidth : 0;
        double below = TraceArea.Height + TraceArea.Margin.Top + (viewModel.HintsEnabled ? HintRow.Height : 0);
        ToolRail.Width = Math.Clamp(148 + ((PlayArea.Bounds.Width - 776) * 0.15), 148, 204);
        BoardPlan plan = BoardSizing.ForClassic(PlayArea.Bounds.Size, board, ToolRail.Width + ToolRail.Margin.Right, sidePanel, below);

        BoardScaler.Scale = plan.Scale;
        BoardColumn.Width = plan.TrayEdge;
        SideColumn.Width = plan.SideWidth;
        SideColumn.IsVisible = plan.SideWidth > 0;
        Panel home = plan.IsLandscape ? SideColumn : RoundGroup;
        if (!ReferenceEquals(WordsPanel.Parent, home))
        {
            (WordsPanel.Parent as Panel)?.Children.Remove(WordsPanel);
            home.Children.Add(WordsPanel);
        }

        Grid.SetRow(WordsPanel, 1);
        Grid.SetColumn(WordsPanel, 0);
        Grid.SetColumnSpan(WordsPanel, plan.IsLandscape ? 1 : 3);
        WordsPanel.Height = plan.IsLandscape ? double.NaN : plan.ListHeight;
        WordsPanel.Margin = plan.IsLandscape ? default : new Thickness(0, BoardSizing.Gap, 0, 0);
        SideColumn.Height = plan.IsLandscape ? plan.ListHeight : double.NaN;
    }

    private void ConfigureRotation(GameViewModel viewModel)
    {
        // Every cell of the board panel is the same size, so the first tile's container gives the cell edge.
        if (BoardGrid.ContainerFromIndex(0) is Control container && container.Bounds.Width > 0)
        {
            _rotation.Configure(viewModel.BoardRows, viewModel.BoardColumns, container.Bounds.Width);
        }
    }

    private List<Visual> TileContainers(int index)
    {
        List<Visual> containers = new(2);
        if (BoardGrid.ContainerFromIndex(index) is { } face)
        {
            containers.Add(face);
        }

        if (LetterGrid.ContainerFromIndex(index) is { } letter)
        {
            containers.Add(letter);
        }

        return containers;
    }

    private void RequestWarmup()
    {
        // Let the board's first frame reach the screen, then warm both layers on the render thread. The board is
        // static for that frame (nobody can have touched it yet), so the one-off cost never shows as a stutter.
        if (TopLevel.GetTopLevel(this) is { } topLevel)
        {
            topLevel.RequestAnimationFrame(_ => Dispatcher.UIThread.Post(WarmUp, DispatcherPriority.Background));
        }
        else
        {
            WarmUp();
        }
    }

    private void WarmUp()
    {
        if (_memberships.Count == 0)
        {
            return;
        }

        UnderlayFx.Warmup();
        OverlayFx.Warmup();
    }

    private void OnBoardLayoutUpdated(object? sender, EventArgs e) => PublishBoardLayout();

    private void PublishBoardLayout()
    {
        if (DataContext is not GameViewModel viewModel || !TryMeasureBoard(viewModel, out FxBoardLayout? layout))
        {
            return;
        }

        if (ReferenceEquals(viewModel, _publishedTo) && SameTiles(layout, _publishedLayout))
        {
            return;
        }

        _publishedLayout = layout;
        _publishedTo = viewModel;
        _juice.Layout = layout;
        ConfigureRotation(viewModel);
        viewModel.UpdateBoardLayout(layout);
    }

    private bool TryMeasureBoard(GameViewModel viewModel, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out FxBoardLayout? layout)
    {
        layout = null;
        int count = viewModel.Tiles.Count;
        if (count == 0)
        {
            return false;
        }

        // Both effect layers share the board's cell, offset by the same margin, so one layout serves both.
        double layerX = BoardGrid.Bounds.X - UnderlayFx.Bounds.X;
        double layerY = BoardGrid.Bounds.Y - UnderlayFx.Bounds.Y;
        var tiles = new FxRect[count];
        for (int i = 0; i < count; i++)
        {
            if (ItemAt(BoardGrid, i) is not NineSliceFrame face || face.Bounds.Width <= 0
                || !TryGetLayoutOffset(face, BoardGrid, out double x, out double y))
            {
                return false;
            }

            tiles[i] = new FxRect((float)(x + layerX), (float)(y + layerY), (float)face.Bounds.Width, (float)face.Bounds.Height);
        }

        layout = new FxBoardLayout([.. tiles]);
        return true;
    }

    private List<Visual> TileVisuals(int index)
    {
        List<Visual> visuals = new(2);
        if (ItemAt(BoardGrid, index) is { } face)
        {
            visuals.Add(face);
        }

        if (ItemAt(LetterGrid, index) is { } letter)
        {
            visuals.Add(letter);
        }

        return visuals;
    }
}
