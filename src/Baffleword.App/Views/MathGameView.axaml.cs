// <copyright file="MathGameView.axaml.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Views;

using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Baffleword.App.ViewModels;

/// <summary>Captures one pointer per trace and provides a directional keyboard path on the same cells.</summary>
public sealed partial class MathGameView : UserControl
{
    private IPointer? _pointer;
    private MathGameViewModel? _game;
    private Control? _primary;

    /// <summary>Initializes a new instance of the <see cref="MathGameView"/> class.</summary>
    public MathGameView()
    {
        InitializeComponent();
    }

    /// <inheritdoc/>
    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        Watch(this.IsAttachedToVisualTree() ? DataContext as MathGameViewModel : null);
    }

    /// <inheritdoc/>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Watch(DataContext as MathGameViewModel);
    }

    /// <inheritdoc/>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _pointer?.Capture(null);
        _pointer = null;
        _game?.CancelTrace();
        Watch(null);
        base.OnDetachedFromVisualTree(e);
    }

    private void Watch(MathGameViewModel? game)
    {
        _game?.PropertyChanged -= OnChanged;
        _game = game;
        _game?.PropertyChanged += OnChanged;
    }

    private void OnChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(MathGameViewModel.Trace))
        {
            TraceLayer.InvalidateVisual();
        }

        if (!string.IsNullOrEmpty(args.PropertyName) || _game is null)
        {
            return;
        }

        Control? primary = _game switch { { Paused: true } => ResumeButton, { Results: true } => NextButton, { Playing: true } => Board, _ => StartButton };
        SizeBoard();
        if (_primary != primary)
        {
            _primary = primary;
            void FocusPrimary()
            {
                Control? target = primary == Board ? Cells().FirstOrDefault(c => c.Focusable) : primary;
                if (target?.IsEffectivelyVisible == true)
                {
                    target.Focus();
                }
            }

            Dispatcher.UIThread.Post(FocusPrimary, DispatcherPriority.Loaded);
        }
    }

    private void OnBoardSpaceChanged(object? sender, SizeChangedEventArgs args) => SizeBoard();

    private void SizeBoard()
    {
        if (_game?.Playing != true || BoardSpace.Bounds.Width <= 0 || BoardSpace.Bounds.Height <= 0)
        {
            return;
        }

        Thickness padding = Tray.ContentPadding + InnerTray.ContentPadding;
        double width = BoardSpace.Bounds.Width - padding.Left - padding.Right;
        double height = BoardSpace.Bounds.Height - padding.Top - padding.Bottom;
        double cell = Math.Clamp(Math.Floor(Math.Min(width, height) / _game.Columns), 1, 154);
        Board.Width = cell * _game.Columns;
        Board.Height = Board.Width;
        Board.FontSize = Math.Clamp(Math.Floor(cell * 0.48), 18, 62);
    }

    private IEnumerable<Border> Cells() => Board.GetVisualDescendants().OfType<Border>().Where(b => b.Tag is MathTileViewModel);

    private MathTileViewModel? TileAt(Point point) =>
        Cells().FirstOrDefault(b => new Rect(b.Bounds.Size).TransformToAABB(b.TransformToVisual(Board) ?? Matrix.Identity).Deflate(5).Contains(point))?.Tag as MathTileViewModel;

    private void OnPressed(object? sender, PointerPressedEventArgs e)
    {
        if (_game?.Playing == true && _pointer is null && e.GetCurrentPoint(Board).Properties.IsLeftButtonPressed
            && TileAt(e.GetPosition(Board)) is { Cell.IsBlocked: false } tile)
        {
            _game.CancelTrace();
            _game.Extend(tile);
            _pointer = e.Pointer;
            e.Pointer.Capture(Board);
            e.Handled = true;
        }
    }

    private void OnMoved(object? sender, PointerEventArgs e)
    {
        if (ReferenceEquals(e.Pointer, _pointer) && TileAt(e.GetPosition(Board)) is { } tile)
        {
            _game?.Extend(tile);
        }
    }

    private void OnReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (ReferenceEquals(e.Pointer, _pointer))
        {
            if (TileAt(e.GetPosition(Board)) is { } tile)
            {
                _game?.Extend(tile);
            }

            _pointer = null;
            e.Pointer.Capture(null);
            _game?.Submit();
            e.Handled = true;
        }
    }

    private void OnLost(object? sender, PointerCaptureLostEventArgs e)
    {
        if (ReferenceEquals(e.Pointer, _pointer))
        {
            _pointer = null;
            _game?.CancelTrace();
        }
    }

    private void OnBoardKey(object? sender, KeyEventArgs e)
    {
        if (_game is { Playing: true } game && _pointer is null)
        {
            Behaviors.BoardTraceKeys.Handle<MathTileViewModel>(Board, e, game.Extend, game.Submit, game.CancelTrace);
        }
    }

    private void OnBoardFocusLost(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (_pointer is null && _game is { Path.Count: > 0 })
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (_pointer is null && !Board.IsKeyboardFocusWithin)
                {
                    _game?.CancelTrace();
                }
            });
        }
    }
}
