// <copyright file="MathGameRenderTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.VisualTree;
using AwesomeAssertions;
using Baffleword.App.Services;
using Baffleword.App.ViewModels;
using Baffleword.App.Views;
using Baffleword.Audio;
using Baffleword.Core.Dictionary;
using Baffleword.Core.Models;
using Baffleword.Core.Numeracy;
using Baffleword.Core.Random;
using Baffleword.Core.Services;
using Baffleword.Data;
using Baffleword.Data.Repositories;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

/// <summary>Exercises real input, the shipped dictionary, local scores, daily reservations and compact layouts.</summary>
[Collection(HeadlessRenderGroup.Name)]
public sealed class MathGameRenderTests
{
    [Theory(Timeout = 90_000)]
    [InlineData(800, 600, true)]
    [InlineData(800, 600, false)]
    [InlineData(1280, 720, true)]
    [InlineData(1280, 800, false)]
    [InlineData(1920, 1080, false)]
    [InlineData(1920, 1080, true)]
    public async Task BoardFitsAndScoresADragWithThemedTiles(int width, int height, bool dark)
    {
        await RenderHost.Session.Dispatch(
            () =>
            {
                string file = Path.Combine(Path.GetTempPath(), $"baffleword-math-{Guid.NewGuid():N}.db");
                using var database = new BafflewordDatabase($"Data Source={file};Pooling=False", NullLogger<BafflewordDatabase>.Instance);
                Complete(database.InitializeAsync());
                var history = new MathHistory(database);
                var factory = Factory();
                var today = new DateOnly(2026, 11, 26);
                var clock = new Mock<TimeProvider> { CallBase = true };
                clock.Setup(c => c.GetUtcNow()).Returns(() => new DateTimeOffset(today, new TimeOnly(12, 0), TimeSpan.Zero));
                clock.SetupGet(c => c.LocalTimeZone).Returns(TimeZoneInfo.Utc);
                using var game = new MathGameViewModel(Screens.Navigation(), factory, history, clock.Object, Mock.Of<IClipboardService>(), Mock.Of<ISoundEffectPlayer>(), HeadlessTestApp.Looks, new MathAwards(new AchievementService(NullLogger<AchievementService>.Instance), Mock.Of<IToastService>()));
                var view = new MathGameView { DataContext = game };
                var theme = dark ? ThemeVariant.Dark : ThemeVariant.Light;
                Window window = RenderHost.Show(view, theme, width, height);
                try
                {
                    var problems = new List<string>();
                    void Inspect(string state)
                    {
                        RenderHost.Pump(3);
                        problems.AddRange(TextProblems(window, state));
                        RenderHost.SaveCapture(window, $"math/{width}x{height}/{RenderHost.Name(theme)}-{state}.png");
                    }

                    Inspect("setup");
                    var code = new MathBoardCode(MathPuzzleMode.SumHunt, dark ? 6 : 4, MathDifficulty.Medium, MathPractice.None, new BoardSeed(42));
                    game.CodeInput = code.ToString();
                    Complete(game.StartAsync(false, true));
                    game.Playing.Should().BeTrue(game.Feedback);
                    RenderHost.Pump();
                    var cells = view.GetVisualDescendants().OfType<Border>().Where(b => b.Tag is MathTileViewModel).ToList();
                    cells.Should().HaveCount(code.Size * code.Size);
                    Rect Bounds(Border border) => new Rect(border.Bounds.Size).TransformToAABB(border.TransformToVisual(window)!.Value);
                    var viewport = new Rect(window.ClientSize);
                    cells.Select(Bounds).Should().OnlyContain(rect => viewport.Contains(rect) && rect.Width >= 42 && rect.Height >= 42);
                    MathRound round = factory.Create(code.Mode, code.Size, code.Difficulty, code.Seed);
                    var path = new List<BoardCell>();
                    bool Find(BoardCell cell, int sum)
                    {
                        if (path.Contains(cell))
                        {
                            return false;
                        }

                        sum += cell.Letter[0] - '0';
                        path.Add(cell);
                        if ((path.Count >= 2 && round.Targets.Contains(sum)) || (sum < round.Targets.Max() && round.Board.GetNeighbors(cell).Any(next => Find(next, sum))))
                        {
                            return true;
                        }

                        path.RemoveAt(path.Count - 1);
                        return false;
                    }

                    round.Board.AllCells.Any(cell => Find(cell, 0)).Should().BeTrue();
                    Point At(int i) => Bounds(cells[(path[i].Row * code.Size) + path[i].Column]).Center;
                    window.MouseDown(At(0), MouseButton.Left);
                    for (int i = 1; i < path.Count; i++)
                    {
                        window.MouseMove(At(i), RawInputModifiers.LeftMouseButton);
                    }

                    window.MouseUp(At(path.Count - 1), MouseButton.Left);
                    RenderHost.Pump();
                    game.Finds.Should().ContainSingle();
                    game.Progress.Should().StartWith("1 of");
                    Inspect("sum-hunt");
                    Border first = cells.First(cell => cell.Focusable && cell.Tag is MathTileViewModel tile &&
                        tile.Cell.Column + 1 < code.Size && cells[(tile.Cell.Row * code.Size) + tile.Cell.Column + 1].Focusable);
                    first.Focus(NavigationMethod.Tab);
                    void KeyStroke(Key key, PhysicalKey physical)
                    {
                        window.KeyPress(key, RawInputModifiers.None, physical, null);
                        window.KeyRelease(key, RawInputModifiers.None, physical, null);
                        RenderHost.Pump(1);
                    }

                    KeyStroke(Key.Space, PhysicalKey.Space);
                    KeyStroke(Key.Right, PhysicalKey.ArrowRight);
                    KeyStroke(Key.Space, PhysicalKey.Space);
                    game.Path.Should().HaveCount(2);
                    KeyStroke(Key.Tab, PhysicalKey.Tab);
                    game.Path.Should().BeEmpty("leaving the board cancels an unfinished keyboard trace");
                    cells.Should().NotContain(cell => cell.IsFocused, "the board is a single Tab stop");
                    game.HandleEscape();
                    game.Paused.Should().BeTrue();
                    Inspect("paused");
                    game.FinishCommand.Execute(null);
                    game.Results.Should().BeTrue();
                    Inspect("results");
                    game.SaveFailed.Should().BeFalse();
                    history.StandingsAsync(code.Mode, code.Size).GetAwaiter().GetResult().Rounds.Should().Be(1);
                    game.SetupCommand.Execute(null);
                    Complete(game.StartAsync(true, false));
                    game.BoardLabel.Should().StartWith("Daily ·");
                    string dailyCode = game.BoardCode;
                    game.PauseWhenInactive().Should().BeTrue();
                    game.WindowActivated();
                    game.Paused.Should().BeTrue();
                    game.ResumeCommand.Execute(null);
                    MathBoardCode.TryParse(dailyCode, out MathBoardCode? dailyRules).Should().BeTrue();
                    MathRound daily = factory.Create(dailyRules!.Mode, dailyRules.Size, dailyRules.Difficulty, dailyRules.Seed);
                    foreach (BoardCell cell in FirstGoal(daily))
                    {
                        game.Extend(game.Tiles[(cell.Row * game.Columns) + cell.Column]);
                    }

                    game.Submit();
                    game.Progress.Should().StartWith("1 of");
                    game.FinishCommand.Execute(null);
                    game.Feedback.Should().Contain("1-day");
                    game.SetupCommand.Execute(null);
                    game.DailyAction.Should().StartWith("Practice");
                    Complete(game.StartAsync(true, false));
                    game.BoardCode.Should().Be(dailyCode);
                    game.BoardLabel.Should().StartWith("Daily practice");
                    Inspect("daily-practice");
                    game.FinishCommand.Execute(null);
                    game.SetupCommand.Execute(null);
                    game.DailyAction.Should().StartWith("Practice");
                    today = today.AddDays(1);
                    Complete(game.StartAsync(true, false));
                    game.IsSetup.Should().BeTrue("yesterday's Practice button cannot spend today's ranked try");
                    game.DailyAction.Should().StartWith("Play");
                    history.DailyPlayedAsync(today).GetAwaiter().GetResult().Should().BeFalse();
                    round.Submit(path);
                    Complete(history.FinishAsync(Guid.NewGuid(), code, "Tournament", round, new DateOnly(2026, 11, 26)));
                    var standings = new MathRecordsViewModel(history, Screens.Navigation());
                    standings.Sizes[code.Size - 4].SelectCommand.Execute(null);
                    RenderHost.PumpUntil(() => standings.Scores.Count == 1, "the saved Tournament result");
                    var recordsView = new MathRecordsView { DataContext = standings };
                    Window records = RenderHost.Show(recordsView, theme, width, height);
                    try
                    {
                        RenderHost.Pump(3);
                        problems.AddRange(TextProblems(records, "records"));
                        RenderHost.SaveCapture(records, $"math/{width}x{height}/{RenderHost.Name(theme)}-records.png");
                        standings.Scores[0].Score.Should().Be(round.Score);
                    }
                    finally
                    {
                        records.Close();
                    }

                    problems.Should().BeEmpty();
                }
                finally
                {
                    window.Close();
                    HeadlessTestApp.Looks.Show(Looks.LookContext.Menus);
                    File.Delete(file);
                }
            },
            TestContext.Current.CancellationToken);
    }

    [Theory(Timeout = 60_000)]
    [InlineData(MathPuzzleMode.SumHunt, MathPractice.MakeTen)]
    [InlineData(MathPuzzleMode.EquationPath, MathPractice.None)]
    [InlineData(MathPuzzleMode.MakeTheTarget, MathPractice.TimesTables)]
    [InlineData(MathPuzzleMode.WordSums, MathPractice.None)]
    public async Task TracingARealGoalScoresAndReplayingItDoesNotScoreTwice(MathPuzzleMode mode, MathPractice practice)
    {
        await RenderHost.Session.Dispatch(
            () =>
            {
                MathBoardFactory factory = Factory();
                var seed = new BoardSeed(13579);
                MathRound round = factory.Create(mode, 4, MathDifficulty.Easy, seed, practice);
                MathRound search = factory.Create(mode, 4, MathDifficulty.Easy, seed, practice);
                BoardCell[] path = FirstGoal(search);
                BoardCell[] cells = [.. path.Select(c => round.Board[c.Row, c.Column])];
                string find = round.Submit(cells);
                round.Progress.Should().Be(1, find);
                int score = round.Score;
                round.Submit(cells);
                round.Score.Should().Be(score);
                var service = new AchievementService(NullLogger<AchievementService>.Instance);
                new MathAwards(service, Mock.Of<IToastService>()).Record(round, cells, false);
                if (mode == MathPuzzleMode.EquationPath || mode == MathPuzzleMode.WordSums)
                {
                    service.GetCounterValue(mode == MathPuzzleMode.EquationPath ? "math.equations" : "math.word-targets").Should().Be(1);
                }
            },
            TestContext.Current.CancellationToken);
    }

    private static IEnumerable<string> TextProblems(Window window, string state)
    {
        foreach (string issue in TextContrast.SmallText(window).Concat(TextContrast.LowContrast(window)))
        {
            yield return $"{state}: {issue}";
        }

        foreach (TextBlock label in window.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible && !string.IsNullOrWhiteSpace(t.Text)))
        {
            if (label.TextLayout.Width > label.Bounds.Width + 1 || label.TextLayout.Height > label.Bounds.Height + 1)
            {
                yield return $"{state}: '{label.Text}' exceeds its text box";
            }
        }
    }

    private static BoardCell[] FirstGoal(MathRound search)
    {
        List<BoardCell> path = [];
        bool Visit(BoardCell cell)
        {
            if (cell.IsBlocked || path.Contains(cell))
            {
                return false;
            }

            path.Add(cell);
            if (path.Count > 1)
            {
                search.Submit(path);
            }

            if (search.Progress > 0 || (path.Count < 7 && search.Board.GetNeighbors(cell).Any(Visit)))
            {
                return true;
            }

            path.RemoveAt(path.Count - 1);
            return false;
        }

        search.Board.AllCells.Any(Visit).Should().BeTrue();
        return [.. path];
    }

    private static void Complete(Task task)
    {
        var timeout = System.Diagnostics.Stopwatch.StartNew();
        while (!task.IsCompleted && timeout.Elapsed < TimeSpan.FromSeconds(15))
        {
            RenderHost.Pump(1);
            Thread.Sleep(2);
        }

        task.IsCompleted.Should().BeTrue("the board must open while the UI dispatcher pumps");
        task.GetAwaiter().GetResult();
    }

    private static MathBoardFactory Factory()
    {
        var dictionary = new TrieDictionaryProvider();
        using Stream stream = typeof(App).Assembly.GetManifestResourceStream(typeof(App).Assembly.GetManifestResourceNames().Single(n => n.EndsWith("WordLists.english.txt", StringComparison.Ordinal)))!;
        dictionary.LoadWords(new WordListLoader(NullLogger<WordListLoader>.Instance).LoadFromStream(stream));
        return new MathBoardFactory(new BoardGenerator(NullLogger<BoardGenerator>.Instance), new BoardSolver(dictionary, NullLogger<BoardSolver>.Instance), new ScoringService());
    }
}
