// <copyright file="M3ModesRenderTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using AwesomeAssertions;
using Baffleword.App.Behaviors;
using Baffleword.App.Controls;
using Baffleword.App.Effects;
using Baffleword.App.ViewModels;
using Baffleword.App.Views;
using Baffleword.Core.Models;
using Baffleword.Core.Setup;
using Baffleword.Fx;
using SkiaSharp;
using Xunit;

/// <summary>
/// M3, rendered headlessly in both themes: the Casual HUD (no timer, words left by length), the Custom setup screen
/// (fits 800 x 600, keyboard driven), the hint glow pulse and ghost trail, the board turning mid-animation with upright
/// letters and effects that follow the new layout, and the Play hub with its Casual and Custom sections. Captures go to
/// <see cref="RenderHost.CaptureDirectory"/> (the folder in BAFFLEWORD_UI_CAPTURE_DIR when it is set).
/// </summary>
[Collection(HeadlessRenderGroup.Name)]
public sealed class M3ModesRenderTests
{
    private const double MinimumWidth = 800;
    private const double MinimumHeight = 600;

    [Fact(Timeout = 60_000)]
    public async Task CasualHud_HidesTheTimer_AndShowsTheWordsLeftByLength_InBothThemes()
    {
        List<string> failures = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> problems = [];
                RenderLogSink.Instance.Drain();
                foreach (ThemeVariant theme in RenderHost.Themes)
                {
                    string name = RenderHost.Name(theme);
                    using GameFxScene scene = GameFxScene.Show(theme, setup: GameSetup.Casual(GameMode.Standard), width: MinimumWidth, height: MinimumHeight);
                    scene.Trace([[3, 1], [2, 1], [2, 0], [1, 0], [0, 0]]);
                    scene.ViewModel.EndDragSelection();
                    scene.Trace([[0, 0], [0, 1], [0, 2], [0, 3]]);
                    scene.ViewModel.EndDragSelection();

                    // The celebration's confetti may cross the HUD on its way down: the text is judged once it has landed.
                    GameFxScene.Run(30);
                    RenderHost.PumpUntil(() => scene.Overlay.Diagnostics.ParticleCount == 0, "the confetti to land");

                    Expect(problems, name, !Named<TextBlock>(scene.View, "TimerText").IsEffectivelyVisible, "the timer is hidden in an untimed round");
                    Expect(problems, name, !Named<ProgressBar>(scene.View, "TimeProgressBar").IsEffectivelyVisible, "the timer bar is hidden");
                    Expect(problems, name, Named<StackPanel>(scene.View, "FoundCounter").IsEffectivelyVisible, "the found counter takes the timer's place");
                    Expect(problems, name, Named<Button>(scene.View, "FinishButton").IsEffectivelyVisible, "Finish is offered");
                    Expect(problems, name, Named<Button>(scene.View, "HintButton").IsEffectivelyVisible, "Hint is offered");
                    Expect(problems, name, Named<Button>(scene.View, "RotateButton").IsEffectivelyVisible, "Rotate is offered");
                    NineSliceFrame panel = Named<NineSliceFrame>(scene.View, "WordsLeftPanel");
                    Expect(problems, name, panel.IsEffectivelyVisible, "the words-left panel shows");

                    List<string> rows = [.. RenderHost.FindAll<Border>(panel, b => b.Classes.Contains("words-left-row")).Select(b => AutomationProperties.GetName(b) ?? string.Empty)];
                    if (!rows.SequenceEqual(["3-letter words: 7 of 7 left", "4-letter words: 6 of 7 left", "5-letter words: 3 of 3 left", "6-letter words: all 1 found"]))
                    {
                        problems.Add($"{name}: words-left rows are [{string.Join(", ", rows)}]");
                    }

                    Border six = RenderHost.FindAll<Border>(panel, b => b.Classes.Contains("words-left-row"))[^1];
                    Expect(problems, name, six.Classes.Contains("complete"), "the completed length is marked complete");
                    Expect(problems, name, RenderHost.FindAll<Viewbox>(six, v => v.Classes.Contains("tick")).Single().IsEffectivelyVisible, "the completed length shows its tick");

                    var window = new Rect(scene.Window.ClientSize);
                    foreach (Control part in new Control[] { panel, Named<StackPanel>(scene.View, "ToolRail"), Named<Grid>(scene.View, "BoardStage") })
                    {
                        Rect rect = new Rect(part.Bounds.Size).TransformToAABB(part.TransformToVisual(scene.Window)!.Value);
                        Expect(problems, name, window.Contains(rect), $"{part.Name} at {rect} fits the 800 x 600 window");
                    }

                    problems.AddRange(ThemeRenderTests.LowContrastText(scene.Window).Select(p => $"{name}: {p}"));
                    RenderHost.SaveCapture(scene.Window, $"{name}-casual-hud-800x600.png");
                }

                foreach (ThemeVariant theme in RenderHost.Themes)
                {
                    using GameFxScene scene = GameFxScene.Show(theme);
                    string name = RenderHost.Name(theme);
                    Expect(problems, name, Named<TextBlock>(scene.View, "TimerText").IsEffectivelyVisible, "Tournament keeps its timer");
                    Expect(problems, name, Named<Button>(scene.View, "RotateButton").IsEffectivelyVisible, "Tournament can rotate");
                    Expect(problems, name, !Named<Button>(scene.View, "HintButton").IsEffectivelyVisible, "Tournament has no hints");
                    Expect(problems, name, !Named<Button>(scene.View, "FinishButton").IsEffectivelyVisible, "Tournament has no Finish");
                    Expect(problems, name, !Named<NineSliceFrame>(scene.View, "WordsLeftPanel").IsEffectivelyVisible, "the words-left panel is Casual only");
                    RenderHost.SaveCapture(scene.Window, $"{name}-tournament-hud.png");
                }

                problems.AddRange(RenderLogSink.Instance.Drain());
                return problems;
            },
            TestContext.Current.CancellationToken);

        failures.Should().BeEmpty();
    }

    [Fact(Timeout = 60_000)]
    public async Task CustomSetupScreen_FitsTheMinimumWindow_AndIsKeyboardDriven_InBothThemes()
    {
        List<string> failures = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> problems = [];
                RenderLogSink.Instance.Drain();
                foreach (ThemeVariant theme in RenderHost.Themes)
                {
                    string name = RenderHost.Name(theme);
                    CustomSetupViewModel viewModel = Screens.CustomSetup(null);
                    Window window = RenderHost.Show(new CustomSetupView { DataContext = viewModel }, theme, MinimumWidth, MinimumHeight);
                    try
                    {
                        var bounds = new Rect(window.ClientSize);
                        problems.AddRange(RenderHost.FindAll<Control>(window, c => c is Button or RadioButton or CheckBox || (c is TextBlock t && !string.IsNullOrEmpty(t.Text)))
                            .Where(c => c.IsEffectivelyVisible)
                            .Select(c => (Control: c, Rect: new Rect(c.TranslatePoint(default, window)!.Value, c.Bounds.Size)))
                            .Where(x => !bounds.Contains(x.Rect))
                            .Select(x => $"{name}: {x.Control.GetType().Name} '{(x.Control as TextBlock)?.Text}' at {x.Rect} is outside 800 x 600"));
                        ScrollViewer scroller = RenderHost.Find<ScrollViewer>(window);
                        Expect(problems, name, scroller.Extent.Height <= scroller.Viewport.Height + 0.5, $"the setup fits without scrolling ({scroller.Extent.Height:F0} > {scroller.Viewport.Height:F0})");

                        List<RadioButton> chips = RenderHost.FindAll<RadioButton>(window, r => r.Classes.Contains("chip"));
                        Expect(problems, name, chips.Count == 3 + 11 + 3, $"17 chips ({chips.Count})");
                        Expect(problems, name, chips.TrueForAll(c => c.Focusable && c.IsEffectivelyEnabled), "every chip can take focus");
                        Expect(problems, name, Named<CheckBox>(window, "HintsToggle").Focusable, "the hints toggle can take focus");
                        Expect(problems, name, chips.TrueForAll(ButtonSoundBehavior.GetEnableSounds), "every chip plays the button sounds");
                        Expect(problems, name, ButtonSoundBehavior.GetEnableSounds(Named<CheckBox>(window, "HintsToggle")), "the hints toggle plays the button sounds");
                        problems.AddRange(ThemeRenderTests.LowContrastText(window).Select(p => $"{name}: {p}"));
                        RenderHost.SaveCapture(window, $"{name}-custom-setup-800x600.png");

                        // Keyboard: focus the 6 x 6 chip as Tab would and pick it with Space.
                        RadioButton superBoard = chips[2];
                        superBoard.Focus(NavigationMethod.Tab);
                        RenderHost.Pump();
                        window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");
                        window.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");
                        GameFxScene.RunFor(TimeSpan.FromMilliseconds(250));
                        Expect(problems, name, viewModel.Board == GameMode.SuperBoard, "Space picks the focused board chip");
                        NineSliceFrame chipFrame = RenderHost.Find<NineSliceFrame>(superBoard, f => f.Name == "ChipBorder");
                        string? ring = FocusRings.Problem(window, chipFrame, theme);
                        Expect(problems, name, ring is null, $"keyboard focus draws the two-tone focus ring around the chip ({ring})");
                        RenderHost.SaveCapture(window, $"{name}-custom-setup-keyboard-focus-800x600.png");

                        window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
                        window.KeyRelease(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
                        RenderHost.Pump();
                        Expect(problems, name, !ReferenceEquals(window.FocusManager?.GetFocusedElement(), superBoard), "Tab moves on from the chip");
                    }
                    finally
                    {
                        window.Close();
                        RenderHost.Pump(1);
                    }
                }

                problems.AddRange(RenderLogSink.Instance.Drain());
                return problems;
            },
            TestContext.Current.CancellationToken);

        failures.Should().BeEmpty();
    }

    [Fact(Timeout = 60_000)]
    public async Task Hint_PulsesTheStartTile_ThenDrawsTheGhostTrail_InBothThemes()
    {
        List<string> failures = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> problems = [];
                RenderLogSink.Instance.Drain();
                foreach (ThemeVariant theme in RenderHost.Themes)
                {
                    string name = RenderHost.Name(theme);
                    using GameFxScene scene = GameFxScene.Show(theme, setup: GameSetup.Casual(GameMode.Standard));
                    using SKBitmap before = scene.Capture();

                    scene.ViewModel.HintCommand.Execute(null);
                    int start = Index(scene.ViewModel.CurrentHint!.StartTile);
                    RenderHost.PumpUntil(() => scene.Underlay.Diagnostics.HintGlow > 0.3f, "the hint glow");
                    using SKBitmap pulsing = scene.Capture();
                    RenderHost.SaveCapture(scene.Window, $"{name}-hint-pulse.png");

                    Rect tile = scene.FaceInWindow(start);
                    int changed = ChangedPixels(before, pulsing, tile.Inflate(6));
                    Expect(problems, name, changed > 80, $"the glow pulse paints around the start tile ({changed} pixels changed)");
                    Expect(problems, name, scene.Face(start).Classes.Contains("hint-start"), "the start tile keeps its hint rim");

                    scene.ViewModel.HintCommand.Execute(null);
                    scene.ViewModel.HintCommand.Execute(null);
                    int pathLength = scene.ViewModel.CurrentHint!.Path.Count;
                    RenderHost.PumpUntil(() => scene.Underlay.Diagnostics.GhostTrailPoints == pathLength, "the full ghost trail");
                    RenderHost.SaveCapture(scene.Window, $"{name}-hint-ghost-trail.png");
                    Expect(problems, name, scene.ViewModel.CurrentWord.Length == 0, "the trail never selects or enters the word");
                    Expect(problems, name, scene.Engine.Invocations.All(i => i.Method.Name != "SubmitWord"), "a hint is never submitted");
                }

                problems.AddRange(RenderLogSink.Instance.Drain());
                return problems;
            },
            TestContext.Current.CancellationToken);

        failures.Should().BeEmpty();
    }

    [Fact(Timeout = 60_000)]
    public async Task Rotate_SwingsTheTilesMidTurn_KeepsLettersUpright_AndTheEffectsFollowTheNewLayout()
    {
        List<string> failures = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> problems = [];
                RenderLogSink.Instance.Drain();
                foreach (ThemeVariant theme in RenderHost.Themes)
                {
                    string name = RenderHost.Name(theme);
                    using GameFxScene scene = GameFxScene.Show(theme);
                    FxBoardLayout before = scene.Effects.BoardLayout;
                    BoardRotationAnimator animator = scene.View.RotationAnimator;

                    scene.ViewModel.RotateCommand.Execute(null);
                    animator.HoldAt(0.5);
                    RenderHost.Pump(3);
                    RenderHost.SaveCapture(scene.Window, $"{name}-rotate-mid-turn.png");

                    double cell = Container(scene.BoardGrid, 0).Bounds.Width;
                    double eased = 90 * BoardRotationMotion.Ease(0.5);
                    for (int index = 0; index < 16; index++)
                    {
                        (double x, double y) = BoardRotationMotion.Offset(index / 4, index % 4, 4, 4, cell, eased, 90);
                        foreach (ItemsControl grid in new[] { scene.BoardGrid, scene.LetterGrid })
                        {
                            if (Container(grid, index).RenderTransform is not TranslateTransform shift
                                || Math.Abs(shift.X - x) > 0.01 || Math.Abs(shift.Y - y) > 0.01)
                            {
                                problems.Add($"{name}: {grid.Name} tile {index} is not swung to ({x:F1}, {y:F1}) mid-turn");
                            }
                        }
                    }

                    Expect(problems, name, Math.Abs(((TranslateTransform)Container(scene.BoardGrid, 0).RenderTransform!).X) > 1, "the corner tile is visibly moving");
                    Expect(problems, name, !scene.View.GetVisualDescendants().Any(v => v.RenderTransform is RotateTransform), "nothing rotates the letters: they stay upright");

                    animator.Snap();
                    RenderHost.PumpUntil(() => !SameTile(scene.Effects.BoardLayout, before, 0), "the rotated board layout");
                    RenderHost.Pump(2);
                    RenderHost.SaveCapture(scene.Window, $"{name}-rotated.png");
                    FxBoardLayout after = scene.Effects.BoardLayout;
                    for (int index = 0; index < 16; index++)
                    {
                        (int row, int column) = BoardRotation.ToDisplay(index / 4, index % 4, 4, 4, 1);
                        if (!SameRect(after.Tiles[index], before.Tiles[(row * 4) + column]))
                        {
                            problems.Add($"{name}: after the turn the effects place tile {index} at {after.Tiles[index]}, not its new cell {before.Tiles[(row * 4) + column]}");
                        }

                        if (Container(scene.BoardGrid, index).RenderTransform is TranslateTransform rest && (Math.Abs(rest.X) > 0.001 || Math.Abs(rest.Y) > 0.001))
                        {
                            problems.Add($"{name}: tile {index} is still offset after the turn");
                        }
                    }

                    // The effects follow: a selection pop on the S tile lands on its new cell (top-right).
                    scene.Trace([[0, 0], [0, 1]]);
                    GameFxScene.Run(4);
                    RenderHost.SaveCapture(scene.Window, $"{name}-rotated-trace.png");
                    Expect(problems, name, scene.ViewModel.CurrentWord == "ST", "selection still uses logical adjacency after the turn");
                    scene.ViewModel.EndDragSelection();
                }

                using (GameFxScene still = GameFxScene.Show(ThemeVariant.Light, reducedMotion: true))
                {
                    still.ViewModel.RotateCommand.Execute(null);
                    RenderHost.Pump(2);
                    Expect(problems, "reduced motion", !still.View.RotationAnimator.IsTurning, "a turn is instant with reduced motion");
                    Expect(problems, "reduced motion", Container(still.BoardGrid, 0).RenderTransform is not TranslateTransform { X: not 0 }, "no tile is left swinging");
                }

                problems.AddRange(RenderLogSink.Instance.Drain());
                return problems;
            },
            TestContext.Current.CancellationToken);

        failures.Should().BeEmpty();
    }

    [Fact(Timeout = 60_000)]
    public async Task PlayHubAndTheM3Screens_AreCapturedInBothThemes()
    {
        List<string> failures = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> problems = [];
                RenderLogSink.Instance.Drain();
                foreach (ThemeVariant theme in RenderHost.Themes)
                {
                    string name = RenderHost.Name(theme);
                    Capture(new PlayView { DataContext = Screens.Play(GameSetup.Casual(GameMode.BigBoard)) }, theme, 900, 700, $"{name}-play-hub.png", problems, null);
                    Capture(new PlayView { DataContext = Screens.Play() }, theme, MinimumWidth, MinimumHeight, $"{name}-play-hub-800x600.png", problems, null);
                    Capture(new PlayView { DataContext = Screens.Play() }, theme, MinimumWidth, MinimumHeight, $"{name}-play-hub-casual-custom-800x600.png", problems, ScrollToBottom);
                    Capture(new GameView { DataContext = Screens.CasualGame(hint: false, confirmFinish: true) }, theme, MinimumWidth, MinimumHeight, $"{name}-finish-confirm-800x600.png", problems, null);
                    Capture(new RoundResultsView { DataContext = Screens.CasualResults() }, theme, 900, 700, $"{name}-results-casual.png", problems, null);
                    Capture(new RoundResultsView { DataContext = Screens.CustomResults() }, theme, 900, 700, $"{name}-results-custom.png", problems, null);
                    Capture(new StatisticsView { DataContext = Screens.Statistics() }, theme, MinimumWidth, MinimumHeight, $"{name}-statistics-tabs-800x600.png", problems, null);
                    Capture(new AchievementsView { DataContext = Screens.Achievements() }, theme, 900, 700, $"{name}-achievements-modes.png", problems, w => ScrollToText(w, "Modes"));
                    Capture(new HowToPlayView { DataContext = Screens.HowToPlayAt("Play Styles") }, theme, 900, 700, $"{name}-how-to-play-modes.png", problems, null);
                    Capture(new HowToPlayView { DataContext = Screens.HowToPlayAt("Play Styles") }, theme, MinimumWidth, MinimumHeight, $"{name}-how-to-play-modes-800x600.png", problems, null);
                    Capture(new HowToPlayView { DataContext = Screens.HowToPlayAt("Basics") }, theme, MinimumWidth, MinimumHeight, $"{name}-how-to-play-rotate-800x600.png", problems, w => ScrollToText(w, "Rotate"));
                }

                problems.AddRange(RenderLogSink.Instance.Drain());
                return problems;
            },
            TestContext.Current.CancellationToken);

        failures.Should().BeEmpty();
    }

    private static void Capture(Control view, ThemeVariant theme, double width, double height, string file, List<string> problems, Action<Window>? afterShow)
    {
        Window window = RenderHost.Show(view, theme, width, height);
        try
        {
            afterShow?.Invoke(window);
            RenderHost.Pump(4);
            problems.AddRange(ThemeRenderTests.LowContrastText(window).Select(p => $"{file}: {p}"));
            string path = RenderHost.SaveCapture(window, file);
            if (!File.Exists(path) || new FileInfo(path).Length == 0)
            {
                problems.Add($"{file}: no capture written");
            }
        }
        finally
        {
            window.Close();
            (view.DataContext as IDisposable)?.Dispose();
            RenderHost.Pump(1);
        }
    }

    private static void ScrollToBottom(Window window)
    {
        ScrollViewer scroller = RenderHost.Find<ScrollViewer>(window);
        scroller.Offset = new Vector(0, Math.Max(0, scroller.Extent.Height - scroller.Viewport.Height));
        RenderHost.Pump(4);
    }

    private static void ScrollToText(Window window, string text)
    {
        // Scroll so the heading sits at the top of the view.
        TextBlock target = RenderHost.Find<TextBlock>(window, t => t.Text == text);
        ScrollViewer scroller = target.GetVisualAncestors().OfType<ScrollViewer>().First();
        Point top = target.TranslatePoint(default, (Visual)scroller.Content!) ?? default;
        scroller.Offset = new Vector(0, Math.Clamp(top.Y - 8, 0, Math.Max(0, scroller.Extent.Height - scroller.Viewport.Height)));
        RenderHost.Pump(6);
    }

    private static T Named<T>(Visual root, string name)
        where T : Control =>
        RenderHost.Find<T>(root, control => control.Name == name);

    private static Control Container(ItemsControl items, int index) =>
        (ContentPresenter)items.ContainerFromIndex(index)!;

    private static int Index(BoardCell cell) => (cell.Row * 4) + cell.Column;

    private static bool SameRect(FxRect a, FxRect b) =>
        Math.Abs(a.X - b.X) < 0.5f && Math.Abs(a.Y - b.Y) < 0.5f && Math.Abs(a.Width - b.Width) < 0.5f && Math.Abs(a.Height - b.Height) < 0.5f;

    private static bool SameTile(FxBoardLayout a, FxBoardLayout b, int index) => SameRect(a.Tiles[index], b.Tiles[index]);

    private static int ChangedPixels(SKBitmap a, SKBitmap b, Rect area)
    {
        int changed = 0;
        for (int y = Math.Max(0, (int)area.Top); y < Math.Min(a.Height, (int)area.Bottom); y++)
        {
            for (int x = Math.Max(0, (int)area.Left); x < Math.Min(a.Width, (int)area.Right); x++)
            {
                SKColor p = a.GetPixel(x, y);
                SKColor q = b.GetPixel(x, y);
                if (Math.Abs(p.Red - q.Red) + Math.Abs(p.Green - q.Green) + Math.Abs(p.Blue - q.Blue) > 40)
                {
                    changed++;
                }
            }
        }

        return changed;
    }

    private static void Expect(List<string> problems, string name, bool condition, string what)
    {
        if (!condition)
        {
            problems.Add(string.Create(CultureInfo.InvariantCulture, $"{name}: expected {what}"));
        }
    }
}
