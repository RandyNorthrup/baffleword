// <copyright file="TutorialView.axaml.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Views;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using Baffleword.App.ViewModels;

/// <summary>
/// The tracing tutorial: a press on a tile starts the trace, moving over touching tiles extends it, and letting go
/// plays it, as on the game's board.
/// </summary>
public sealed partial class TutorialView : UserControl
{
    private IPointer? _pointer;

    /// <summary>
    /// Initializes a new instance of the <see cref="TutorialView"/> class.
    /// </summary>
    public TutorialView()
    {
        InitializeComponent();
    }

    private TutorialViewModel? Tutorial => DataContext as TutorialViewModel;

    private void OnBoardKey(object? sender, KeyEventArgs e)
    {
        if (_pointer is null && Tutorial is { } tutorial)
        {
            void Select(TutorialTileViewModel tile)
            {
                if (tutorial.TracedWord.Length == 0)
                {
                    tutorial.BeginTrace(tile);
                }
                else
                {
                    tutorial.ExtendTrace(tile);
                }
            }

            Behaviors.BoardTraceKeys.Handle<TutorialTileViewModel>(Board, e, Select, tutorial.EndTrace, tutorial.CancelTrace);
        }
    }

    private void OnBoardPressed(object? sender, PointerPressedEventArgs e)
    {
        if (_pointer is null && e.GetCurrentPoint(Board).Properties.IsLeftButtonPressed && Tutorial is { } tutorial && TileAt(e.GetPosition(Board)) is { } tile)
        {
            _pointer = e.Pointer;
            tutorial.BeginTrace(tile);
            e.Pointer.Capture(Board);
            e.Handled = true;
        }
    }

    private void OnBoardMoved(object? sender, PointerEventArgs e)
    {
        if (Tutorial is { } tutorial && ReferenceEquals(e.Pointer, _pointer) && TileAt(e.GetPosition(Board)) is { } tile)
        {
            tutorial.ExtendTrace(tile);
        }
    }

    private void OnBoardReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (ReferenceEquals(e.Pointer, _pointer))
        {
            _pointer = null;
            e.Pointer.Capture(null);
            Tutorial?.EndTrace();
            e.Handled = true;
        }
    }

    private void OnBoardCaptureLost(object? sender, PointerCaptureLostEventArgs e)
    {
        if (ReferenceEquals(e.Pointer, _pointer))
        {
            _pointer = null;
            Tutorial?.CancelTrace();
        }
    }

    // The tile whose cell holds the point, a little inside its edges, so a drag along a diagonal doesn't clip a corner.
    private TutorialTileViewModel? TileAt(Point point) =>
        Board.GetVisualDescendants().OfType<Border>()
            .Where(cell => cell.Tag is TutorialTileViewModel)
            .FirstOrDefault(cell => new Rect(cell.Bounds.Size).TransformToAABB(cell.TransformToVisual(Board) ?? Matrix.Identity).Deflate(6).Contains(point))
            ?.Tag as TutorialTileViewModel;
}
