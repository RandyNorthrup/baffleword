// <copyright file="M4DailyRenderTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.VisualTree;
using AwesomeAssertions;
using Baffleword.App.Controls;
using Baffleword.App.ViewModels;
using Baffleword.App.Views;
using Baffleword.Core.Models;
using Baffleword.Core.Random;
using Baffleword.Core.Setup;
using Xunit;

/// <summary>
/// M4, rendered headlessly in both themes at 800 x 600: the Play hub's Daily section unplayed and played, the board
/// code box valid and invalid (typed from the keyboard), the results with the board code, a Daily's results with
/// Share, the pause note of a Daily, the Seeded and Daily high-score tables, and How to Play. Captures go to
/// <see cref="RenderHost.CaptureDirectory"/> (the folder in BAFFLEWORD_UI_CAPTURE_DIR when it is set).
/// </summary>
[Collection(HeadlessRenderGroup.Name)]
public sealed class M4DailyRenderTests
{
    private const double Width = 800;
    private const double Height = 600;

    [Fact(Timeout = 60_000)]
    public async Task PlayHubDailySection_UnplayedAndPlayed_FitsTheMinimumWindow_InBothThemes()
    {
        List<string> failures = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> problems = [];
                RenderLogSink.Instance.Drain();
                foreach (ThemeVariant theme in RenderHost.Themes)
                {
                    string name = RenderHost.Name(theme);
                    Show(new PlayView { DataContext = Screens.Play() }, theme, $"{name}-play-hub-daily-unplayed-800x600.png", problems, window =>
                    {
                        List<NineSliceFrame> cards = DailyCards(window);
                        Expect(problems, name, cards.Count == 3, $"three Daily cards ({cards.Count})");
                        Expect(problems, name, cards.TrueForAll(card => Inside(window, card)), "every Daily card is on screen without scrolling");
                        Expect(problems, name, Texts(window).Contains("Tuesday, October 20"), "today's date shows");
                        Expect(problems, name, Named<TextBlock>(window, "CountdownText").Text == "New boards in 4:12:09", "the countdown shows");
                        Expect(problems, name, Texts(window).Contains("No streak yet"), "the streak shows");
                        Expect(problems, name, ButtonsIn(cards, "Play").Count == 3, "each unplayed Daily offers Play");
                        Expect(problems, name, ButtonsIn(cards, "Share").Count == 0, "nothing to share yet");
                    });

                    Show(new PlayView { DataContext = Screens.Play(daily: Screens.PlayedDaily()) }, theme, $"{name}-play-hub-daily-played-800x600.png", problems, window =>
                    {
                        List<NineSliceFrame> cards = DailyCards(window);
                        Expect(problems, name, cards.TrueForAll(card => Inside(window, card)), "every Daily card is on screen without scrolling");
                        Expect(problems, name, cards.Select(card => card.Bounds.Height).Distinct().Count() == 1, "played and unplayed cards line up");
                        List<string> standard = Texts(cards[0]);
                        Expect(problems, name, standard.Contains("47 pts") && standard.Contains("18 of 52 words · 35%") && standard.Contains("Longest: 6 letters") && standard.Contains("Completed"), $"the Standard card shows its result [{string.Join(", ", standard)}]");
                        Expect(problems, name, !standard.Contains("STRAIN"), "the longest word itself is never shown");
                        Expect(problems, name, Texts(cards[1]).Contains("Quit early"), "a quit Daily says so");
                        Expect(problems, name, ButtonsIn([cards[0]], "Share").Count == 1 && ButtonsIn([cards[0]], "Practice").Count == 1, "a played Daily offers Share and Practice");
                        Expect(problems, name, ButtonsIn([cards[2]], "Play").Count == 1, "the unplayed Daily still offers Play");
                        Expect(problems, name, Texts(window).Contains("5-day streak") && Texts(window).Contains("Best 12"), "the streak and best show");
                    });
                }

                problems.AddRange(RenderLogSink.Instance.Drain());
                return problems;
            },
            TestContext.Current.CancellationToken);

        failures.Should().BeEmpty();
    }

    [Fact(Timeout = 60_000)]
    public async Task BoardCodeBox_IsTypedIntoFromTheKeyboard_AndShowsInvalidThenValid_InBothThemes()
    {
        var valid = new BoardCode(GameMode.BigBoard, Screens.ExampleSeed);
        List<string> failures = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> problems = [];
                RenderLogSink.Instance.Drain();
                foreach (ThemeVariant theme in RenderHost.Themes)
                {
                    string name = RenderHost.Name(theme);
                    PlayViewModel hub = Screens.Play();
                    Window window = RenderHost.Show(new PlayView { DataContext = hub }, theme, Width, Height);
                    try
                    {
                        Screens.ScrollToBoardCode(window);
                        TextBox box = Named<TextBox>(window, "BoardCodeBox");
                        Button play = Named<Button>(window, "PlayCodeButton");
                        TextBlock status = Named<TextBlock>(window, "BoardCodeStatus");
                        Expect(problems, name, Inside(window, box) && Inside(window, play) && Inside(window, status), "the board code scrolls fully into view");

                        // Typed as a player would, with a typo in the check symbol: lower case and spaces are fine.
                        box.Focus(NavigationMethod.Tab);
                        RenderHost.Pump();
                        window.KeyTextInput("5 0k3m 9x2q ht7b 1x");
                        RenderHost.Pump(4);
                        Expect(problems, name, hub.BoardCode.Text == "5 0k3m 9x2q ht7b 1x", $"the box binds what is typed ('{hub.BoardCode.Text}')");
                        Expect(problems, name, box.Classes.Contains("error") && status.Classes.Contains("error"), "a mistake turns the box and its message red");
                        Expect(problems, name, status.Text == "That code doesn't add up. Check it for a typo.", $"the message says what is wrong ('{status.Text}')");
                        Expect(problems, name, !play.IsEffectivelyEnabled, "Play Code waits for a valid code");
                        problems.AddRange(ThemeRenderTests.LowContrastText(window).Select(p => $"{name} invalid: {p}"));
                        RenderHost.SaveCapture(window, $"{name}-board-code-invalid-800x600.png");

                        box.Text = string.Empty;
                        RenderHost.Pump();
                        window.KeyTextInput(valid.Text.ToUpperInvariant().Replace("-", " ", StringComparison.Ordinal));
                        RenderHost.Pump(4);
                        Expect(problems, name, hub.BoardCode.IsValid, "the corrected code is valid");
                        Expect(problems, name, box.Classes.Contains("valid") && status.Classes.Contains("valid"), "a valid code turns green");
                        Expect(problems, name, status.Text == "Big Board 5 × 5, ready to play: " + valid.Text, $"the message names the board ('{status.Text}')");
                        Expect(problems, name, play.IsEffectivelyEnabled, "Play Code is enabled");
                        problems.AddRange(ThemeRenderTests.LowContrastText(window).Select(p => $"{name} valid: {p}"));
                        RenderHost.SaveCapture(window, $"{name}-board-code-valid-800x600.png");
                    }
                    finally
                    {
                        window.Close();
                        hub.Dispose();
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
    public async Task Results_ShowTheBoardCode_AndADailyShowsItsStreakAndShare_InBothThemes()
    {
        List<string> failures = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> problems = [];
                RenderLogSink.Instance.Drain();
                foreach (ThemeVariant theme in RenderHost.Themes)
                {
                    string name = RenderHost.Name(theme);
                    Show(new RoundResultsView { DataContext = Screens.Results() }, theme, $"{name}-results-board-code-800x600.png", problems, window =>
                    {
                        ScrollTo(window, "BoardCodePanel");
                        NineSliceFrame panel = Named<NineSliceFrame>(window, "BoardCodePanel");
                        Expect(problems, name, panel.IsEffectivelyVisible && Inside(window, panel), "the board code shows");
                        string code = Named<TextBlock>(window, "BoardCodeText").Text ?? string.Empty;
                        Expect(problems, name, code == new BoardCode(GameMode.BigBoard, Screens.ExampleSeed).Text, $"the code is the round's board ({code})");
                        Expect(problems, name, Named<Button>(window, "CopyCodeButton").IsEffectivelyEnabled, "Copy is offered");
                        Expect(problems, name, !Named<StackPanel>(window, "DailyPanel").IsEffectivelyVisible, "no Daily panel for a Tournament round");
                        Expect(problems, name, Named<Button>(window, "NewRoundButton").IsEffectivelyVisible, "New Round stays for Tournament");
                    });

                    Show(new RoundResultsView { DataContext = Screens.DailyResults() }, theme, $"{name}-results-daily-share-800x600.png", problems, window =>
                    {
                        RenderHost.Pump(30);
                        Border chip = Named<Border>(window, "StreakChip");
                        Expect(problems, name, chip.IsEffectivelyVisible && Inside(window, chip), "the streak chip shows near the top");
                        Expect(problems, name, Texts(chip).Contains("5-day streak") && Texts(chip).Contains("Best 12"), "it shows the streak and the best");
                        Button share = Named<Button>(window, "ShareButton");
                        Expect(problems, name, share.IsEffectivelyVisible && share.IsEffectivelyEnabled && Inside(window, share), "Share is on screen");
                        Expect(problems, name, Texts(window).Contains("Daily Complete!"), "the title says Daily Complete!");
                        Expect(problems, name, !Named<Button>(window, "NewRoundButton").IsEffectivelyVisible, "a Daily has no New Round");
                        Expect(problems, name, Named<Button>(window, "PracticeButton").IsEffectivelyVisible, "Practice This Board is offered");
                        Expect(problems, name, !Named<NineSliceFrame>(window, "BoardCodePanel").IsEffectivelyVisible, "a Daily never shows its board as a code");
                    });

                    Show(new RoundResultsView { DataContext = Screens.DailyResults() }, theme, $"{name}-results-daily-actions-800x600.png", problems, window =>
                    {
                        ScrollTo(window, "PracticeButton");
                        Expect(problems, name, Inside(window, Named<Button>(window, "PracticeButton")) && Inside(window, Named<Button>(window, "PlayHubButton")), "Practice and Back to Play are on screen");
                    });
                }

                problems.AddRange(RenderLogSink.Instance.Drain());
                return problems;
            },
            TestContext.Current.CancellationToken);

        failures.Should().BeEmpty();
    }

    [Fact(Timeout = 60_000)]
    public async Task ADailysPauseMenu_WarnsThatQuittingUsesTheTry_InBothThemes()
    {
        List<string> failures = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> problems = [];
                RenderLogSink.Instance.Drain();
                foreach (ThemeVariant theme in RenderHost.Themes)
                {
                    string name = RenderHost.Name(theme);
                    GameViewModel daily = Screens.NewGame(Fx.NullFxService.Instance, out _, GameSetup.Daily(GameMode.Standard, Screens.DailyDate));
                    daily.PauseCommand.Execute(null);
                    Show(new GameView { DataContext = daily }, theme, $"{name}-daily-pause-800x600.png", problems, window =>
                    {
                        TextBlock note = Named<TextBlock>(window, "DailyQuitNote");
                        Expect(problems, name, note.IsEffectivelyVisible && Inside(window, note), "the pause menu explains that quitting uses the try");
                        Expect(problems, name, daily.StyleName == "Daily", "the HUD says Daily");
                    });

                    GameViewModel tournament = Screens.NewGame(Fx.NullFxService.Instance, out _);
                    tournament.PauseCommand.Execute(null);
                    Show(new GameView { DataContext = tournament }, theme, null, problems, window =>
                        Expect(problems, name, !Named<TextBlock>(window, "DailyQuitNote").IsEffectivelyVisible, "no Daily note outside a Daily"));
                }

                problems.AddRange(RenderLogSink.Instance.Drain());
                return problems;
            },
            TestContext.Current.CancellationToken);

        failures.Should().BeEmpty();
    }

    [Fact(Timeout = 60_000)]
    public async Task HowToPlayAndTheNewTables_AreCapturedInBothThemes()
    {
        List<string> failures = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> problems = [];
                RenderLogSink.Instance.Drain();
                foreach (ThemeVariant theme in RenderHost.Themes)
                {
                    string name = RenderHost.Name(theme);
                    Show(new HowToPlayView { DataContext = Screens.HowToPlayAt("Daily") }, theme, $"{name}-how-to-play-daily-800x600.png", problems, window =>
                    {
                        string all = string.Join(" ", Texts(window));
                        Expect(problems, name, all.Contains("One try each", StringComparison.Ordinal) && all.Contains("Streak:", StringComparison.Ordinal) && all.Contains("Share copies", StringComparison.Ordinal) && all.Contains("Practice replays", StringComparison.Ordinal), "How to Play explains Daily, streaks, sharing and Practice");
                    });
                    Show(new HowToPlayView { DataContext = Screens.HowToPlayAt("Play Styles") }, theme, $"{name}-how-to-play-board-codes-800x600.png", problems, window =>
                    {
                        string all = string.Join(" ", Texts(window));
                        Expect(problems, name, all.Contains("4-0K3M-9X2Q-HT7B-1K", StringComparison.Ordinal), "How to Play shows a real board code");
                        Expect(problems, name, BoardCode.TryParse("4-0K3M-9X2Q-HT7B-1K", out _), "the example code is valid");
                    });

                    HighScoresViewModel scores = Screens.HighScores();
                    scores.ShowSeededCommand.Execute(null);
                    RenderHost.PumpUntil(() => scores.LoadTask.IsCompleted, "the Seeded table");
                    Show(new HighScoresView { DataContext = scores }, theme, $"{name}-high-scores-seeded-800x600.png", problems, window =>
                    {
                        List<string> texts = Texts(window);
                        Expect(problems, name, texts.Contains("Board Code"), "the Seeded table has a Board Code column");
                        Expect(problems, name, texts.Count(t => t.Length > 2 && t[1] == '-' && BoardCode.TryParse(t, out _)) == scores.Scores.Count, "every Seeded row shows its board code");
                    });

                    StatisticsViewModel statistics = Screens.Statistics();
                    statistics.Styles.Single(tab => tab.Label == "Daily").SelectCommand.Execute(null);
                    RenderHost.PumpUntil(() => statistics.LoadTask.IsCompleted, "the Daily statistics");
                    Show(new StatisticsView { DataContext = statistics }, theme, $"{name}-statistics-daily-800x600.png", problems, window =>
                    {
                        List<string> texts = Texts(window);
                        Expect(problems, name, texts.Contains("Daily rounds on every board"), "the Daily tab shows");
                        Expect(problems, name, texts.Contains("12") && texts.Contains("131"), "it shows the Daily figures");
                    });
                }

                problems.AddRange(RenderLogSink.Instance.Drain());
                return problems;
            },
            TestContext.Current.CancellationToken);

        failures.Should().BeEmpty();
    }

    private static void Show(Control view, ThemeVariant theme, string? file, List<string> problems, Action<Window> inspect)
    {
        Window window = RenderHost.Show(view, theme, Width, Height);
        try
        {
            RenderHost.Pump(4);
            inspect(window);
            RenderHost.Pump(2);
            problems.AddRange(ThemeRenderTests.LowContrastText(window).Select(p => $"{file ?? view.GetType().Name}: {p}"));
            if (file is not null)
            {
                RenderHost.SaveCapture(window, file);
            }
        }
        finally
        {
            window.Close();
            (view.DataContext as IDisposable)?.Dispose();
            RenderHost.Pump(1);
        }
    }

    private static void ScrollTo(Window window, string name)
    {
        // A control pinned outside every scroller (the results' buttons) is on screen already.
        Control target = RenderHost.Find<Control>(window, c => c.Name == name);
        if (target.GetVisualAncestors().OfType<ScrollViewer>().FirstOrDefault() is not { } scroller)
        {
            return;
        }

        Point top = target.TranslatePoint(default, (Visual)scroller.Content!) ?? default;
        scroller.Offset = new Vector(0, Math.Clamp(top.Y - 8, 0, Math.Max(0, scroller.Extent.Height - scroller.Viewport.Height)));
        RenderHost.Pump(6);
    }

    private static List<NineSliceFrame> DailyCards(Visual root) => RenderHost.FindAll<NineSliceFrame>(root, f => f.Classes.Contains("daily-card"));

    private static List<Button> ButtonsIn(IEnumerable<Control> cards, string label) =>
        [.. cards.SelectMany(card => RenderHost.FindAll<Button>(card, b => b.IsEffectivelyVisible && (b.Content as string) == label))];

    private static List<string> Texts(Visual root) =>
        [.. RenderHost.FindAll<TextBlock>(root, t => t.IsEffectivelyVisible && !string.IsNullOrEmpty(t.Text)).Select(t => t.Text!)];

    private static bool Inside(Window window, Control control) =>
        new Rect(window.ClientSize).Contains(new Rect(control.TranslatePoint(default, window)!.Value, control.Bounds.Size));

    private static T Named<T>(Visual root, string name)
        where T : Control =>
        RenderHost.Find<T>(root, control => control.Name == name);

    private static void Expect(List<string> problems, string name, bool condition, string what)
    {
        if (!condition)
        {
            problems.Add(string.Create(CultureInfo.InvariantCulture, $"{name}: expected {what}"));
        }
    }
}
