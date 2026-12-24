// <copyright file="BoardLayoutRenderTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Styling;
using Avalonia.VisualTree;
using AwesomeAssertions;
using Baffleword.App.Controls;
using Baffleword.App.Services;
using Baffleword.App.ViewModels;
using Baffleword.App.Views;
using Baffleword.Core.Arcade;
using Baffleword.Core.Models;
using Baffleword.Core.Setup;
using Baffleword.Fx;
using Baffleword.Fx.Avalonia;
using Xunit;

/// <summary>
/// The classic round's board fills the space its layout gives it, from 800 x 600 to 3840 x 2160, capped at
/// 150 px a tile, with the found words beside it on a landscape window, the trace and feedback line and Casual's hint
/// under it; the published effects layout stays the tiles' real bounds at every size, and the weather (a Wind Gust's
/// band) follows the fitted board.
/// </summary>
[Collection(HeadlessRenderGroup.Name)]
public sealed class BoardLayoutRenderTests
{
    private const double Tolerance = 0.75;

    private static readonly bool[] _withAndWithoutBoss = [false, true];

    /// <summary>Gets the window sizes the round is laid out at.</summary>
    public static TheoryData<int, int> Sizes => new()
    {
        { 800, 600 }, { 1024, 768 }, { 1280, 800 }, { 1920, 1080 }, { 2560, 1440 }, { 3440, 1440 }, { 3840, 2160 },
    };

    [Theory(Timeout = 180_000)]
    [MemberData(nameof(Sizes))]
    public async Task AClassicBoard_FillsItsSpace_WithTheFoundWordsBesideIt(int width, int height)
    {
        List<string> problems = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> found = [];
                foreach (GameMode mode in new[] { GameMode.Standard, GameMode.BigBoard, GameMode.SuperBoard })
                {
                    foreach (ThemeVariant theme in RenderHost.Themes)
                    {
                        CheckClassic(found, mode, theme, width, height);
                    }
                }

                return found;
            },
            TestContext.Current.CancellationToken);

        problems.Should().BeEmpty();
    }

    [Theory(Timeout = 120_000)]
    [MemberData(nameof(Sizes))]
    public async Task ACasualRound_KeepsItsHintUnderTheBoard_AndTheBoardStill_WhenAHintShows(int width, int height)
    {
        List<string> problems = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> found = [];
                GameViewModel viewModel = Screens.CasualGame(hint: false);
                var view = new GameView { DataContext = viewModel };
                Window window = RenderHost.Show(view, ThemeVariant.Light, width, height);
                try
                {
                    RenderHost.Pump();
                    Rect before = InWindow(Named<NineSliceFrame>(view, "BoardTray"), window);
                    viewModel.HintCommand.Execute(null);
                    RenderHost.Pump();
                    Rect tray = InWindow(Named<NineSliceFrame>(view, "BoardTray"), window);
                    NineSliceFrame hint = Named<NineSliceFrame>(view, "HintNote");
                    Rect note = InWindow(hint, window);
                    string name = string.Create(CultureInfo.InvariantCulture, $"casual {width}x{height}");
                    Expect(found, name, hint.IsEffectivelyVisible, "the hint shows");
                    Expect(found, name, Close(before, tray), $"the board stays where it was when the hint shows ({before} then {tray})");
                    Expect(found, name, note.Top >= tray.Bottom - Tolerance, $"the hint {note} sits under the board {tray}");
                    Expect(found, name, Math.Abs(note.Width - tray.Width) <= Tolerance, $"the hint is the board's width ({note.Width:F1} for {tray.Width:F1})");
                    Expect(found, name, new Rect(window.ClientSize).Contains(note), $"the hint {note} is on screen");
                    NineSliceFrame wordsLeft = Named<NineSliceFrame>(view, "WordsLeftPanel");
                    Expect(found, name, wordsLeft.IsEffectivelyVisible && new Rect(window.ClientSize).Contains(InWindow(wordsLeft, window)), "Casual's Words-left card is on screen");
                    RenderHost.SaveCapture(window, string.Create(CultureInfo.InvariantCulture, $"board/{width}x{height}/light-casual-hint.png"));
                }
                finally
                {
                    window.Close();
                    viewModel.Dispose();
                }

                return found;
            },
            TestContext.Current.CancellationToken);

        problems.Should().BeEmpty();
    }

    [Fact(Timeout = 60_000)]
    public async Task TheLastWordsFeedback_StepsAside_WhileTheNextWordIsTraced()
    {
        (bool afterAWord, bool whileTracing, bool afterCanceling) = await RenderHost.Session.Dispatch(
            () =>
            {
                GameViewModel viewModel = Screens.Game(paused: false);
                var view = new GameView { DataContext = viewModel };
                Window window = RenderHost.Show(view, ThemeVariant.Light, 1280, 800);
                try
                {
                    TextBlock feedback = Named<TextBlock>(view, "FeedbackLine");
                    RenderHost.Pump(2);
                    bool tracing = feedback.IsEffectivelyVisible;
                    viewModel.CancelTrace();
                    RenderHost.Pump(2);
                    bool canceled = feedback.IsEffectivelyVisible;
                    Screens.Trace(viewModel, [[0, 1], [0, 2], [1, 1]]);
                    viewModel.EndDragSelection();
                    RenderHost.Pump(2);
                    return (feedback.IsEffectivelyVisible, tracing, canceled);
                }
                finally
                {
                    window.Close();
                    viewModel.Dispose();
                }
            },
            TestContext.Current.CancellationToken);

        whileTracing.Should().BeFalse("points shown under a word in hand read as that word's points");
        afterCanceling.Should().BeTrue("the message returns when the trace is dropped");
        afterAWord.Should().BeTrue("a played word shows its own points");
    }

    [Fact(Timeout = 120_000)]
    public async Task OnAPortraitWindow_TheFoundWordsSitUnderTheBoard()
    {
        List<string> problems = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> found = [];
                GameViewModel viewModel = Screens.Game(paused: false);
                var view = new GameView { DataContext = viewModel };
                Window window = RenderHost.Show(view, ThemeVariant.Dark, 900, 1100);
                try
                {
                    RenderHost.Pump();
                    Rect tray = InWindow(Named<NineSliceFrame>(view, "BoardTray"), window);
                    Rect words = InWindow(Named<NineSliceFrame>(view, "WordsPanel"), window);
                    Expect(found, "portrait", words.Top >= InWindow(Named<NineSliceFrame>(view, "TraceArea"), window).Bottom - Tolerance, $"the found words {words} sit under the board {tray} and its trace line");
                    Expect(found, "portrait", new Rect(window.ClientSize).Contains(words), $"the found words {words} are on screen");
                    RenderHost.SaveCapture(window, "board/900x1100/dark-portrait.png");
                }
                finally
                {
                    window.Close();
                    viewModel.Dispose();
                }

                return found;
            },
            TestContext.Current.CancellationToken);

        problems.Should().BeEmpty();
    }

    [Theory(Timeout = 180_000)]
    [MemberData(nameof(Sizes))]
    public async Task AnArcadeBoard_FillsItsSpace_AndItsOverlayTileRectanglesAreTheTiles(int width, int height)
    {
        List<string> problems = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> found = [];
                foreach (bool boss in _withAndWithoutBoss)
                {
                    foreach (ThemeVariant theme in RenderHost.Themes)
                    {
                        CheckArcade(found, boss, theme, width, height);
                    }
                }

                return found;
            },
            TestContext.Current.CancellationToken);

        problems.Should().BeEmpty();
    }

    // The weather follows the fitted board: a Wind Gust's band is laid from the board's published tiles in the board's
    // own coordinates, so at every size it lies along the marked line's faces on screen, from the first to the last.
    [Theory(Timeout = 180_000)]
    [MemberData(nameof(Sizes))]
    public async Task AWindGustsBand_LiesAlongItsMarkedLine_OnTheFittedBoard(int width, int height)
    {
        List<string> problems = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> found = [];
                var stage = new ArcadeStage(catalog: ArcadeStage.WithSpawns("[]", """[{ "event": "wind-gust", "at": 2 }]"""));
                ArcadeGameView view = stage.Game();
                var game = (ArcadeGameViewModel)view.DataContext!;
                Window window = RenderHost.Show(view, ThemeVariant.Light, width, height);
                try
                {
                    RenderHost.Pump();
                    stage.PlayFor(game, TimeSpan.FromSeconds(2.5));
                    RenderHost.Pump(4);
                    string name = string.Create(CultureInfo.InvariantCulture, $"wind {width}x{height}");
                    if (game.Weather.MarkedLine is not { } line)
                    {
                        found.Add($"{name}: the gust marked no line");
                        return found;
                    }

                    ItemsControl faces = Named<ItemsControl>(view, "BoardGrid");
                    List<Rect> marked = [
                        .. game.Tiles
                            .Where(tile => line.IsRow ? tile.Position.Row == line.Index : tile.Position.Column == line.Index)
                            .Select(tile => InWindow(Face(faces.ContainerFromIndex(game.Tiles.IndexOf(tile))!), window))
                    ];
                    Rect along = marked.Aggregate((a, b) => a.Union(b));
                    Rect band = InWindow(Named<ArcadeSheetView>(view, "WindBand"), window);
                    double tile = marked[0].Width;
                    double slack = Math.Max(2, tile * 0.08);
                    Expect(found, name, Named<ArcadeSheetView>(view, "WindBand").IsEffectivelyVisible, "the band shows");
                    bool lies = line.IsRow
                        ? Math.Abs(band.Center.Y - along.Center.Y) <= slack && Math.Abs(band.Left - along.Left) <= slack && Math.Abs(band.Right - along.Right) <= slack
                        : Math.Abs(band.Center.X - along.Center.X) <= slack && Math.Abs(band.Top - along.Top) <= slack && Math.Abs(band.Bottom - along.Bottom) <= slack;
                    Expect(found, name, lies, $"the band {band} lies along the marked {(line.IsRow ? "row" : "column")} {along}");
                    double thickness = line.IsRow ? band.Height : band.Width;
                    Expect(found, name, thickness <= tile * 1.1 && thickness >= tile * 0.8, $"the band is about a tile thick ({thickness:F1} for {tile:F1})");
                    RenderHost.SaveCapture(window, string.Create(CultureInfo.InvariantCulture, $"board/{width}x{height}/light-arcade-wind.png"));
                }
                finally
                {
                    window.Close();
                    game.Dispose();
                }

                return found;
            },
            TestContext.Current.CancellationToken);

        problems.Should().BeEmpty();
    }

    private static void CheckArcade(List<string> problems, bool boss, ThemeVariant theme, int width, int height)
    {
        var stage = new ArcadeStage();
        ArcadeGameView view = stage.Game();
        var game = (ArcadeGameViewModel)view.DataContext!;
        stage.PlayFor(game, TimeSpan.FromSeconds(2));
        if (boss)
        {
            game.BossStage = new BossStand();
        }

        Window window = RenderHost.Show(view, theme, width, height);
        try
        {
            RenderHost.Pump();
            string name = string.Create(CultureInfo.InvariantCulture, $"arcade{(boss ? " boss" : string.Empty)} {width}x{height} {RenderHost.Name(theme)}");
            double ui = UiScaleHost.ScaleFor(window.ClientSize, UiSize.Auto);
            var screen = new Rect(window.ClientSize);
            ItemsControl faces = Named<ItemsControl>(view, "BoardGrid");
            Rect tray = InWindow(Named<NineSliceFrame>(view, "BoardTray"), window);
            Rect feedback = InWindow(Named<NineSliceFrame>(view, "FeedbackCard"), window);
            Rect area = InWindow(Named<Grid>(view, "PlayArea"), window);
            ContentControl bossStage = Named<ContentControl>(view, "BossStage");
            Rect bossRect = InWindow(bossStage, window);
            double tile = InWindow(Face(faces.ContainerFromIndex(0)!), window).Width;

            Expect(problems, name, tile <= (BoardSizing.MaxTileSize * ui) + Tolerance, $"a tile ({tile:F1} px) is no larger than 150 layout px");

            // Controls are laid out on whole layout units, so an odd width sits half a unit off the center.
            Expect(problems, name, Math.Abs(tray.Center.X - area.Center.X) <= ui, $"the board is centered between the Arcade rails ({tray.Center.X:F1} vs {area.Center.X:F1})");
            Expect(problems, name, screen.Contains(tray) && screen.Contains(feedback), $"the board {tray} and the feedback {feedback} are on screen");
            Expect(problems, name, feedback.Top >= tray.Bottom - Tolerance, $"the feedback {feedback} sits under the board {tray}");
            if (boss)
            {
                Expect(problems, name, bossStage.IsEffectivelyVisible && bossRect.Height > 0 && bossRect.Height <= (BoardSizing.BossStageShare * area.Height) + 1, $"the boss stage takes up to 30% of the play area ({bossRect.Height:F0} of {area.Height:F0})");
                Expect(problems, name, tray.Top >= bossRect.Bottom - Tolerance, $"the board {tray} sits under the boss stage {bossRect}");
            }
            else
            {
                Expect(problems, name, !bossStage.IsEffectivelyVisible, "without a boss the stage's region is collapsed");
                bool capped = tile >= (BoardSizing.MaxTileSize * ui) - Tolerance;
                Expect(problems, name, capped || tray.Height >= 0.6 * (height - (140 * ui)), $"the board ({tray.Height:F0} px) takes most of the height unless capped");
            }

            // The contract the weather and effect layers follow: the overlay's tile rectangles and the published
            // layout are the tiles' real bounds, at every size.
            FxLayer overlay = Named<FxLayer>(view, "ArcadeOverlayFx");
            FxLayer underlay = Named<FxLayer>(view, "UnderlayFx");
            for (int i = 0; i < game.Rows * game.Columns; i++)
            {
                var square = new TilePosition(i / game.Columns, i % game.Columns);
                ArcadeTileViewModel? at = game.Tiles.FirstOrDefault(t => t.Position == square);
                if (at is null || view.TileRect(square) is not { } r)
                {
                    problems.Add($"{name}: no tile rectangle for {square}");
                    continue;
                }

                Rect face = InWindow(Face(faces.ContainerFromIndex(game.Tiles.IndexOf(at))!), window);
                Rect shown = InWindow(overlay, new Rect(r.X, r.Y, r.Width, r.Height), window);
                Expect(problems, name, Close(shown, face), $"{square}'s overlay rectangle {shown} is its face {face}");
                FxRect p = stage.Effects.BoardLayout.Tiles[i];
                Rect published = InWindow(underlay, new Rect(p.X, p.Y, p.Width, p.Height), window);
                Expect(problems, name, Close(published, face), $"{square}'s published rectangle {published} is its face {face}");
            }

            RenderHost.SaveCapture(window, string.Create(CultureInfo.InvariantCulture, $"board/{width}x{height}/{RenderHost.Name(theme)}-arcade{(boss ? "-boss" : string.Empty)}.png"));
        }
        finally
        {
            window.Close();
            game.Dispose();
        }
    }

    private static void CheckClassic(List<string> problems, GameMode mode, ThemeVariant theme, int width, int height)
    {
        var effects = new FxService();
        GameViewModel viewModel = Screens.NewGame(effects, out _, GameSetup.Tournament(mode));
        var view = new GameView { DataContext = viewModel };
        Window window = RenderHost.Show(view, theme, width, height);
        try
        {
            RenderHost.Pump();
            string name = string.Create(CultureInfo.InvariantCulture, $"{mode} {width}x{height} {RenderHost.Name(theme)}");
            double ui = UiScaleHost.ScaleFor(window.ClientSize, UiSize.Auto);
            var screen = new Rect(window.ClientSize);
            ItemsControl faces = Named<ItemsControl>(view, "BoardGrid");
            List<Rect> tiles = [.. Enumerable.Range(0, viewModel.Tiles.Count).Select(i => InWindow(Face(faces.ContainerFromIndex(i)!), window))];
            Rect tray = InWindow(Named<NineSliceFrame>(view, "BoardTray"), window);
            Rect words = InWindow(Named<NineSliceFrame>(view, "WordsPanel"), window);
            Rect trace = InWindow(Named<NineSliceFrame>(view, "TraceArea"), window);
            double tile = tiles[0].Width;

            Expect(problems, name, tile <= (BoardSizing.MaxTileSize * ui) + Tolerance, $"a tile ({tile:F1} px) is no larger than 150 layout px ({BoardSizing.MaxTileSize * ui:F1})");
            Expect(problems, name, tile >= (viewModel.TileSize * ui) - Tolerance, $"a tile ({tile:F1} px) is no smaller than designed ({viewModel.TileSize * ui:F1})");
            bool capped = tile >= (BoardSizing.MaxTileSize * ui) - Tolerance;
            Expect(problems, name, capped || tray.Height >= 0.6 * (height - (140 * ui)), $"the board ({tray.Height:F0} px) takes most of the window's height ({height}) unless capped");
            Expect(problems, name, screen.Contains(tray) && screen.Contains(words) && screen.Contains(trace), $"the board {tray}, the trace line {trace} and the words {words} are on screen");
            Expect(problems, name, words.Left >= tray.Right - Tolerance, $"the found words {words} sit beside the board {tray}");
            Expect(problems, name, trace.Top >= tray.Bottom - Tolerance && trace.Left >= tray.Left - Tolerance && trace.Right <= tray.Right + Tolerance, $"the trace line {trace} sits under the board {tray}");
            Expect(problems, name, words.Height >= tray.Height, $"the found words run the board's height ({words.Height:F0} for {tray.Height:F0})");
            double letter = viewModel.TileFontSize * Named<BoardScaler>(view, "BoardScaler").Scale * ui;
            Expect(problems, name, letter >= (BoardSizing.MinimumLetterSize * ui) - 0.01, $"a letter is {letter:F1} px");

            // The contract the effect layers follow: the published layout is the tiles' real bounds.
            FxLayer layer = Named<FxLayer>(view, "UnderlayFx");
            var published = effects.BoardLayout.Tiles;
            Expect(problems, name, published.Length == tiles.Count, $"the layout has {published.Length} tiles for {tiles.Count}");
            for (int i = 0; i < Math.Min(published.Length, tiles.Count); i++)
            {
                Rect shown = InWindow(layer, new Rect(published[i].X, published[i].Y, published[i].Width, published[i].Height), window);
                Expect(problems, name, Close(shown, tiles[i]), $"tile {i}'s published rectangle {shown} is its face {tiles[i]}");
            }

            if (mode == GameMode.Standard)
            {
                RenderHost.SaveCapture(window, string.Create(CultureInfo.InvariantCulture, $"board/{width}x{height}/{RenderHost.Name(theme)}-tournament.png"));
            }
        }
        finally
        {
            window.Close();
            viewModel.Dispose();
        }
    }

    private static T Named<T>(Control root, string name)
        where T : Control =>
        root.GetVisualDescendants().OfType<T>().FirstOrDefault(c => c.Name == name)
        ?? throw new InvalidOperationException($"No {typeof(T).Name} named {name}.");

    // A tile's face: the look's tile skin inside its cell (the cell adds the tile's margin).
    private static NineSliceFrame Face(Control cell) =>
        cell as NineSliceFrame ?? cell.GetVisualDescendants().OfType<NineSliceFrame>().First();

    private static Rect InWindow(Control control, Window window) => InWindow(control, new Rect(control.Bounds.Size), window);

    private static Rect InWindow(Visual from, Rect rect, Window window) =>
        from.TransformToVisual(window) is { } transform ? rect.TransformToAABB(transform) : default;

    private static bool Close(Rect a, Rect b) =>
        Math.Abs(a.X - b.X) <= Tolerance && Math.Abs(a.Y - b.Y) <= Tolerance
        && Math.Abs(a.Width - b.Width) <= Tolerance && Math.Abs(a.Height - b.Height) <= Tolerance;

    private static void Expect(List<string> problems, string name, bool condition, string what)
    {
        if (!condition)
        {
            problems.Add($"{name}: {what}");
        }
    }

    // A stand-in for the boss stage: any view model the region shows.
    private sealed class BossStand : ViewModelBase;
}
