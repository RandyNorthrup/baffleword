// <copyright file="KeyboardTraceTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.VisualTree;
using AwesomeAssertions;
using Baffleword.App.Controls;
using Baffleword.App.ViewModels;
using Baffleword.App.Views;
using Baffleword.Fx;
using Xunit;

[Collection(HeadlessRenderGroup.Name)]
public sealed class KeyboardTraceTests
{
    [Fact(Timeout = 60_000)]
    public async Task ArrowsSelectAndScoreOneClassicWordWithoutTypingLetters()
    {
        await RenderHost.Session.Dispatch(
            () =>
            {
                using GameViewModel game = Screens.NewGame(NullFxService.Instance, out _);
                var view = new GameView { DataContext = game };
                Window window = RenderHost.Show(view, ThemeVariant.Light, 800, 600);
                try
                {
                    NineSliceFrame start = view.GetVisualDescendants().OfType<NineSliceFrame>().Single(f => f.Tag is TileViewModel { Row: 0, Column: 0 });
                    start.Focus(NavigationMethod.Tab).Should().BeTrue();
                    Press(window, Key.Left, PhysicalKey.ArrowLeft);
                    Press(window, Key.Space, PhysicalKey.Space);
                    Press(window, Key.Back, PhysicalKey.Backspace);
                    game.IsDragging.Should().BeFalse();
                    Press(window, Key.Space, PhysicalKey.Space);
                    for (int i = 0; i < 3; i++)
                    {
                        Press(window, Key.Right, PhysicalKey.ArrowRight);
                        Press(window, Key.Space, PhysicalKey.Space);
                    }

                    Press(window, Key.Enter, PhysicalKey.Enter);
                    game.FoundWords.Select(w => w.Word).Should().ContainSingle(w => w == "STAR");
                }
                finally
                {
                    window.Close();
                }
            },
            TestContext.Current.CancellationToken);
    }

    [Fact(Timeout = 60_000)]
    public async Task ArcadeKeyboardTraceUsesTheSameCascadeAsAPointerWord()
    {
        await RenderHost.Session.Dispatch(
            () =>
            {
                var stage = new ArcadeStage();
                ArcadeGameView view = stage.Game();
                using var game = (ArcadeGameViewModel)view.DataContext!;
                Window window = RenderHost.Show(view, ThemeVariant.Dark, 1280, 800);
                try
                {
                    ArcadeTileViewModel[] row = [
                        .. game.Tiles.GroupBy(tile => tile.Row)
                            .Select(group => group.OrderBy(tile => tile.Column).Take(3).ToArray())
                            .First(group => group.Length == 3 && group.All(tile => !tile.IsBlocked && !tile.IsWildcard))
                    ];
                    string word = string.Concat(row.Select(tile => tile.Face));
                    stage.Words.LoadWords([word]);
                    view.GetVisualDescendants().OfType<NineSliceFrame>().Single(f => f.Tag == row[0]).Focus(NavigationMethod.Tab).Should().BeTrue();
                    Press(window, Key.Space, PhysicalKey.Space);
                    for (int i = 1; i < row.Length; i++)
                    {
                        Press(window, Key.Right, PhysicalKey.ArrowRight);
                        Press(window, Key.Space, PhysicalKey.Space);
                    }

                    Press(window, Key.Enter, PhysicalKey.Enter);
                    game.Session!.Words.Select(w => w.Word).Should().ContainSingle(w => w == word);
                    row.Should().OnlyContain(tile => tile.IsBursting);
                }
                finally
                {
                    window.Close();
                }
            },
            TestContext.Current.CancellationToken);
    }

    [Fact(Timeout = 60_000)]
    public async Task FirstRunTutorialWorksWithTheSameSpatialKeys()
    {
        await RenderHost.Session.Dispatch(
            () =>
            {
                TutorialViewModel tutorial = Screens.Tutorial(TutorialStep.Trace);
                var view = new TutorialView { DataContext = tutorial };
                Window window = RenderHost.Show(view, ThemeVariant.Dark, 800, 600);
                try
                {
                    Border first = view.GetVisualDescendants().OfType<Border>().Single(b => b.Tag is TutorialTileViewModel { Row: 0, Column: 0 });
                    first.Focus(NavigationMethod.Tab).Should().BeTrue();
                    Press(window, Key.Space, PhysicalKey.Space);
                    Press(window, Key.Right, PhysicalKey.ArrowRight);
                    Press(window, Key.Space, PhysicalKey.Space);
                    Press(window, Key.Right, PhysicalKey.ArrowRight);
                    Press(window, Key.Space, PhysicalKey.Space);
                    tutorial.TracedWord.Should().Be("CAT");
                    Press(window, Key.Enter, PhysicalKey.Enter);
                    tutorial.Step.Should().Be(TutorialStep.Rotate);
                }
                finally
                {
                    window.Close();
                }
            },
            TestContext.Current.CancellationToken);
    }

    [Theory(Timeout = 60_000)]
    [InlineData("03-game-paused", "PauseOverlay")]
    [InlineData("02c-game-casual-finish", "FinishOverlay")]
    [InlineData("02d-daily-ready", "ReadyOverlay")]
    [InlineData("17b-arcade-primer", "PrimerOverlay")]
    [InlineData("18e-arcade-paused", "PauseOverlay")]
    [InlineData("18d-arcade-shop", "ShopOverlay")]
    [InlineData("18k-arcade-intro-card", "IntroCardHost")]
    public async Task TabInEitherDirectionStaysInsideTheActiveDialog(string screenId, string dialogName)
    {
        await RenderHost.Session.Dispatch(
            () =>
            {
                ScreenSpec screen = Screens.All.Single(s => s.Id == screenId);
                Control view = screen.Create(ThemeVariant.Dark);
                Window window = RenderHost.Show(view, ThemeVariant.Dark, 800, 600);
                try
                {
                    screen.AfterShow?.Invoke(window);
                    Control dialog = RenderHost.Find<Control>(view, c => c.Name == dialogName);
                    List<Button> actions = [.. dialog.GetVisualDescendants().OfType<Button>().Where(b => b.IsEffectivelyVisible && b.IsEffectivelyEnabled && b.Focusable)];
                    actions.Should().NotBeEmpty();
                    foreach (RawInputModifiers modifiers in new[] { RawInputModifiers.None, RawInputModifiers.Shift })
                    {
                        (modifiers == RawInputModifiers.None ? actions[^1] : actions[0]).Focus(NavigationMethod.Tab);
                        for (int i = 0; i <= actions.Count; i++)
                        {
                            window.KeyPress(Key.Tab, modifiers, PhysicalKey.Tab, null);
                            window.KeyRelease(Key.Tab, modifiers, PhysicalKey.Tab, null);
                            RenderHost.Pump(1);
                            var focused = window.FocusManager?.GetFocusedElement() as Control;
                            focused.Should().NotBeNull();
                            dialog.IsVisualAncestorOf(focused).Should().BeTrue($"{screenId} must keep focus inside {dialogName}");
                        }
                    }
                }
                finally
                {
                    window.Close();
                    (view.DataContext as IDisposable)?.Dispose();
                }
            },
            TestContext.Current.CancellationToken);
    }

    private static void Press(Window window, Key key, PhysicalKey physical)
    {
        window.KeyPress(key, RawInputModifiers.None, physical, null);
        window.KeyRelease(key, RawInputModifiers.None, physical, null);
        RenderHost.Pump(1);
    }
}
