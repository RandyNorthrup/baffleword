// <copyright file="MathGameViewModelTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.ViewModels;

using AwesomeAssertions;
using Baffleword.App.Navigation;
using Baffleword.App.Services;
using Baffleword.App.Tests.Looks;
using Baffleword.App.ViewModels;
using Baffleword.Audio;
using Baffleword.Core.Dictionary;
using Baffleword.Core.Models;
using Baffleword.Core.Numeracy;
using Baffleword.Core.Random;
using Baffleword.Core.Services;
using Baffleword.Data;
using Baffleword.Data.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

/// <summary>
/// The Math mode away from the screen: what each game and practice says and allows, tracing and scoring, the clock,
/// the ranked Daily puzzle and its practice, board codes, sharing, and a result kept when the save fails.
/// </summary>
public sealed class MathGameViewModelTests : IAsyncLifetime
{
    private const int LongestTrace = 7;
    private static readonly Lazy<MathBoardFactory> _factory = new(Factory);

    private readonly string _file = Path.Combine(Path.GetTempPath(), $"baffleword-math-{Guid.NewGuid():N}.db");
    private readonly ManualTimeProvider _clock = new(new DateTimeOffset(2026, 12, 24, 9, 0, 0, TimeSpan.Zero));
    private readonly FakeClipboard _clipboard = new();
    private readonly Mock<INavigationService> _navigation = new();
    private readonly Mock<ISoundEffectPlayer> _sound = new();
    private readonly BafflewordDatabase _database;
    private readonly MathHistory _history;
    private readonly List<MathGameViewModel> _games = [];

    public MathGameViewModelTests()
    {
        _database = new BafflewordDatabase($"Data Source={_file};Pooling=False", NullLogger<BafflewordDatabase>.Instance);
        _history = new MathHistory(_database);
    }

    /// <inheritdoc/>
    public async ValueTask InitializeAsync() => await _database.InitializeAsync();

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        foreach (MathGameViewModel game in _games)
        {
            await game.FlushForExitAsync();
            game.Dispose();
        }

        _database.Dispose();
        File.Delete(_file);
    }

    [Fact]
    public void TheSetup_SaysWhatEachChoiceDeals()
    {
        MathGameViewModel game = Game();

        (game.SetupNote, game.CanSetDifficulty, game.CanSetTimer).Should().Be(("Untimed · Hints on · Unranked", true, false));
        game.StyleIndex = 1;
        (game.SetupNote, game.CanSetDifficulty, game.CanSetTimer).Should().Be(("Medium · 3 minutes · Ranked locally", false, false));
        game.SizeIndex = 2;
        game.SetupNote.Should().Be("Medium · 4 minutes · Ranked locally");
        game.StyleIndex = 2;
        (game.SetupNote, game.CanSetDifficulty, game.CanSetTimer).Should().Be(("Your rules · Hints on · Unranked", true, true));
        game.Choice = 4;
        (game.SetupNote, game.StandardRules, game.CanSetTimer).Should().Be(("Easy · 4 × 4 · Untimed · Hints on", false, false));
        game.Choice = 99;
        game.Choice.Should().Be(4, "a choice that isn't on the list changes nothing");
    }

    [Theory]
    [InlineData(0, "Sum Hunt", "Target Sums", "Add touching tiles to reach a target.")]
    [InlineData(1, "Equation Path", "Equations", "Balance both sides of =.")]
    [InlineData(2, "Make the Target", "Make This Number", "Make the target in up to seven tiles.")]
    [InlineData(3, "Word Sums", "Target Sums", "Double a word by matching its letter sum.")]
    [InlineData(4, "Kids", "Target Sums", "Add touching tiles to reach a target.")]
    [InlineData(5, "Make 10", "Target Sums", "Find six different ways to make 10.")]
    [InlineData(6, "Add to 20", "Target Sums", "Add touching tiles to reach a target.")]
    [InlineData(7, "Times Tables", "Make This Number", "Trace two factors and a ×.")]
    public async Task EveryGame_IsDealt_ScoresATrace_AndSaves(int choice, string title, string goal, string tip)
    {
        MathGameViewModel game = Game();
        game.Choice = choice;
        game.DifficultyIndex = 0;
        string rules = game.Rules;

        await game.StartAsync(daily: false, replay: false);

        game.Playing.Should().BeTrue(game.Feedback);
        (game.Title, game.GoalTitle, game.RoundTip, game.Rules).Should().Be((title, goal, tip, rules));
        game.ClockText.Should().Be("Untimed");
        game.Tiles.Should().HaveCount(16);
        IReadOnlyList<MathTileViewModel> path = Scoring(game);
        Trace(game, path);
        game.Trace.Should().StartWith(choice is 0 or 4 or 5 or 6 ? string.Join(" + ", path.Select(tile => tile.Cell.Letter)) : string.Concat(path.Select(tile => tile.Cell.Letter)));
        game.StatusText.Should().Be(game.Trace, "the live trace takes the message's place");
        game.Submit();

        game.Finds.Should().ContainSingle();
        game.Path.Should().BeEmpty();
        game.Score.Should().NotBe("0");
        bool cleared = game.Progress == "1 of 1 found";
        await Finish(game);
        (game.ResultTitle, game.SaveFailed, game.CanShare).Should().Be((cleared ? "Board Cleared!" : "Round Complete!", false, choice < 4), "a times table dealt only one way is cleared by its first find");
        MathBoardCode.TryParse(game.BoardCode, out MathBoardCode? code).Should().BeTrue();
        (await _history.StandingsAsync(code!.Mode, 4)).Rounds.Should().Be(1);
    }

    [Fact]
    public async Task ATrace_StepsBack_CancelsAndRefusesWhatDoesNotTouch()
    {
        MathGameViewModel game = await Playing(MathPuzzleMode.SumHunt);
        MathTileViewModel At(int row, int column) => game.Tiles[(row * game.Columns) + column];

        game.Extend(At(0, 0));
        game.Extend(At(3, 3));
        game.Extend(At(0, 1));
        game.Extend(At(1, 1));
        game.Extend(At(0, 0));
        game.Path.Should().Equal([At(0, 0), At(0, 1), At(1, 1)], "a tile across the board and a tile used already don't join");
        At(1, 1).Step.Should().Be(3);
        game.Extend(At(0, 1));
        game.Path.Should().Equal([At(0, 0), At(0, 1)], "going back undoes the last step");
        At(1, 1).Selected.Should().BeFalse();

        game.CancelTrace();
        game.Trace.Should().BeEmpty();
        game.Tiles.Should().OnlyContain(tile => tile.Step == 0);
        game.Submit();
        game.Finds.Should().BeEmpty("an empty trace is no answer");
    }

    [Fact]
    public async Task AWrongTrace_SaysSo_AndAHint_LightsAStart_UntilTheNextFind()
    {
        MathGameViewModel game = await Playing(MathPuzzleMode.SumHunt);

        game.Extend(game.Tiles[0]);
        game.Submit();
        game.Feedback.Should().Contain("at least two touching tiles");
        _sound.Verify(sound => sound.Play(SoundEffect.WordInvalid), Times.Once);

        game.HintCommand.Execute(null);
        game.Tiles.Should().ContainSingle(tile => tile.Hint);
        game.Feedback.Should().StartWith("Start from ");
        IReadOnlyList<MathTileViewModel> path = Scoring(game);
        Trace(game, path);
        game.Submit();
        game.Tiles.Should().NotContain(tile => tile.Hint);
        game.TargetLabels.Should().ContainSingle(label => label.StartsWith('✓'));
        game.Progress.Should().StartWith("1 of ");
    }

    [Fact]
    public async Task APracticeBoard_CountsDown_AndClearingIt_EndsTheRound()
    {
        MathGameViewModel game = Game();
        game.Choice = 4;
        await game.StartAsync(daily: false, replay: false);
        game.Progress.Should().EndWith(" more to find!");

        while (game.Playing)
        {
            Trace(game, Scoring(game));
            game.Submit();
        }

        await Until(() => game.Ready);
        (game.Results, game.ResultTitle, game.CanShare).Should().Be((true, "Board Cleared!", false), "a practice board has no code to share");
        _sound.Verify(sound => sound.Play(SoundEffect.BoardCleared), Times.Once);
    }

    [Fact]
    public async Task ATournamentRound_HasNoHints_StopsItsClockInAPause_AndEndsOnTime()
    {
        MathGameViewModel game = Game();
        game.StyleIndex = 1;
        await game.StartAsync(daily: false, replay: false);
        (game.CanHint, game.ClockText).Should().Be((false, "3:00"));
        game.HintCommand.Execute(null);
        game.Tiles.Should().NotContain(tile => tile.Hint);

        _clock.Advance(TimeSpan.FromSeconds(30));
        game.PauseCommand.Execute(null);
        _clock.Advance(TimeSpan.FromMinutes(10));
        (game.Paused, game.ClockText).Should().Be((true, "2:30"));
        game.ResumeCommand.Execute(null);
        _clock.Advance(TimeSpan.FromSeconds(151));
        game.Extend(game.Tiles[0]);
        game.Submit();

        await Until(() => game.Results && game.Ready);
        (await _history.StandingsAsync(MathPuzzleMode.SumHunt, 4)).Leaders.Should().ContainSingle();
    }

    [Theory]
    [InlineData(0, "Untimed")]
    [InlineData(1, "3:00")]
    [InlineData(2, "5:00")]
    [InlineData(3, "10:00")]
    public async Task ACustomRound_HasTheClockThePlayerChose(int timer, string clock)
    {
        MathGameViewModel game = Game();
        game.StyleIndex = 2;
        game.TimerIndex = timer;

        await game.StartAsync(daily: false, replay: false);

        game.ClockText.Should().Be(clock);
    }

    [Fact]
    public async Task TheDailyPuzzle_IsRankedOnce_ThenPractice_AndANewDayBringsANewOne()
    {
        MathGameViewModel game = Game();
        await Until(() => game.DailyDescription.StartsWith("Find as many", StringComparison.Ordinal));
        await game.StartAsync(daily: true, replay: false);
        (game.Title, game.CanHint, game.ClockText).Should().Be(("Daily Math", false, "3:00"));
        string code = game.BoardCode;
        Trace(game, Scoring(game));
        game.Submit();
        await Finish(game);
        game.Feedback.Should().Be("1-day Daily Math streak");
        game.ShareCommand.Execute(null);
        _clipboard.Text.Should().StartWith("Daily Math 2026-12-24 · 1 ways to make ").And.EndWith("1-day streak\n" + code);
        game.Feedback.Should().Be("Result and board code copied.");

        game.SetupCommand.Execute(null);
        await Until(() => game.DailyStreak == "1-day Math streak");
        game.DailyAction.Should().Be("Practice Today’s Puzzle");
        await game.StartAsync(daily: true, replay: false);
        (game.BoardCode, game.ClockText, game.CanHint).Should().Be((code, "Untimed", true), "the second go is practice on the same board");
        game.Feedback.Should().Contain("ranked attempt was used");
        await Finish(game);
        game.SetupCommand.Execute(null);
        await Until(() => game.DailyAction == "Practice Today’s Puzzle");

        _clock.Advance(TimeSpan.FromDays(1));
        await game.StartAsync(daily: true, replay: false);
        (game.IsSetup, game.Feedback, game.DailyAction).Should().Be((true, "A new Daily Math puzzle is ready.", "Play Today’s Puzzle"), "practice picked yesterday doesn't spend today's attempt");
        await game.StartAsync(daily: true, replay: false);
        game.BoardCode.Should().NotBe(code);
    }

    [Fact]
    public async Task ABoardCode_IsReplayedUnranked_AndAWrongOneIsExplained()
    {
        MathGameViewModel game = Game();
        game.CodeInput = "M1-NOPE";
        game.ReplayCommand.Execute(null);
        (game.IsSetup, game.Feedback).Should().Be((true, "Check the Math board code and try again."));

        var code = new MathBoardCode(MathPuzzleMode.EquationPath, 5, MathDifficulty.Hard, MathPractice.None, new BoardSeed(7));
        game.CodeInput = code.ToString();
        await game.StartAsync(daily: false, replay: true);

        (game.BoardCode, game.Columns, game.BoardLabel).Should().Be((code.ToString(), 5, "Replay · 5\u00A0×\u00A05 · Hard"));
        await Finish(game);
        game.ShareCommand.Execute(null);
        _clipboard.Text.Should().StartWith("Equation Path · 0 points · 0 of ").And.EndWith(code.ToString());
        _clipboard.Fails = true;
        game.ShareCommand.Execute(null);
        game.Feedback.Should().StartWith("Copy failed.");
    }

    [Fact]
    public async Task AResultThatCantBeSaved_IsKept_AndSavedOnTheRetry()
    {
        MathGameViewModel game = await Playing(MathPuzzleMode.SumHunt);
        await LoseTheRecords(lost: true);

        await Finish(game);

        game.SaveFailed.Should().BeTrue();
        game.Feedback.Should().Contain("couldn’t be saved");
        await LoseTheRecords(lost: false);
        game.RetryCommand.Execute(null);
        await Until(() => !game.SaveFailed && game.Ready);
        (await _history.StandingsAsync(MathPuzzleMode.SumHunt, 4)).Rounds.Should().Be(1, "the retry saves the round once");
    }

    [Fact]
    public async Task WithoutItsRecords_TheSetupStillOpens_AndADailyExplainsItself()
    {
        await LoseTheRecords(lost: true);
        MathGameViewModel game = Game();

        await Until(() => game.Feedback == "Today’s Math record couldn’t be read.");
        await game.StartAsync(daily: true, replay: false);

        (game.IsSetup, game.Ready, game.Feedback).Should().Be((true, true, "This board couldn’t start. Try again."));
    }

    [Fact]
    public async Task Escape_PausesResumesAndLeaves_OneStepAtATime()
    {
        MathGameViewModel game = await Playing(MathPuzzleMode.SumHunt);

        game.HandleEscape().Should().BeTrue();
        game.Paused.Should().BeTrue();
        game.HandleEscape();
        game.Playing.Should().BeTrue();
        await Finish(game);
        game.HandleEscape();
        game.IsSetup.Should().BeTrue();
        _navigation.Verify(navigation => navigation.NavigateTo<PlayViewModel>(), Times.Never);
        game.HandleEscape();
        _navigation.Verify(navigation => navigation.NavigateTo<PlayViewModel>(), Times.Once);
    }

    [Fact]
    public async Task LeavingTheWindow_PausesATimedRoundOnly_AndReturning_ReadsTheNewDay()
    {
        MathGameViewModel untimed = await Playing(MathPuzzleMode.SumHunt);
        untimed.PauseWhenInactive().Should().BeFalse("nothing is running out");
        untimed.Playing.Should().BeTrue();

        MathGameViewModel timed = Game();
        timed.StyleIndex = 1;
        await timed.StartAsync(daily: false, replay: false);
        timed.PauseWhenInactive().Should().BeTrue();
        timed.Paused.Should().BeTrue();
        timed.WindowActivated();
        timed.Paused.Should().BeTrue("the player resumes when ready");

        MathGameViewModel away = Game();
        away.StyleIndex = 1;
        away.PauseWhenInactive();
        await away.StartAsync(daily: false, replay: false);
        away.Paused.Should().BeTrue("a timed board dealt behind another window waits");
    }

    private static MathBoardFactory Factory()
    {
        var dictionary = new TrieDictionaryProvider();
        using Stream stream = typeof(App).Assembly.GetManifestResourceStream(typeof(App).Assembly.GetManifestResourceNames().Single(name => name.EndsWith("WordLists.english.txt", StringComparison.Ordinal)))!;
        dictionary.LoadWords(new WordListLoader(NullLogger<WordListLoader>.Instance).LoadFromStream(stream));
        return new MathBoardFactory(new BoardGenerator(NullLogger<BoardGenerator>.Instance), new BoardSolver(dictionary, NullLogger<BoardSolver>.Instance), new ScoringService());
    }

    private static void Trace(MathGameViewModel game, IReadOnlyList<MathTileViewModel> path)
    {
        foreach (MathTileViewModel tile in path)
        {
            game.Extend(tile);
        }
    }

    // A path that brings the round on, found on a twin of the board that has made the same finds.
    private static IReadOnlyList<MathTileViewModel> Scoring(MathGameViewModel game)
    {
        MathBoardCode.TryParse(game.BoardCode, out MathBoardCode? code).Should().BeTrue();
        MathRound twin = _factory.Value.Create(code!.Mode, code.Size, code.Difficulty, code.Seed, code.Practice);
        int wanted = game.Finds.Count + 1;
        List<BoardCell> path = [];
        List<BoardCell>? found = null;

        void Search(BoardCell cell)
        {
            path.Add(cell);
            if (path.Count > 1)
            {
                int before = twin.Progress;
                twin.Submit(path);
                if (twin.Progress > before && --wanted == 0)
                {
                    found = [.. path];
                }
            }

            foreach (BoardCell next in twin.Board.GetNeighbors(cell).Where(next => found is null && path.Count < LongestTrace && !next.IsBlocked && !path.Contains(next)))
            {
                Search(next);
            }

            path.RemoveAt(path.Count - 1);
        }

        foreach (BoardCell cell in twin.Board.AllCells.Where(cell => !cell.IsBlocked))
        {
            if (found is null)
            {
                Search(cell);
            }
        }

        found.Should().NotBeNull($"{game.BoardCode} has another find of up to {LongestTrace} tiles");
        return [.. found!.Select(cell => game.Tiles.Single(tile => (tile.Cell.Row, tile.Cell.Column) == (cell.Row, cell.Column)))];
    }

    private static async Task Finish(MathGameViewModel game)
    {
        game.FinishCommand.Execute(null);
        await Until(() => game.Results && game.Ready);
    }

    private static async Task Until(Func<bool> condition)
    {
        DateTime deadline = DateTime.UtcNow + TimeSpan.FromSeconds(20);
        while (!condition())
        {
            (DateTime.UtcNow < deadline).Should().BeTrue("the game gets there");
            await Task.Delay(5, TestContext.Current.CancellationToken);
        }
    }

    private async Task<MathGameViewModel> Playing(MathPuzzleMode mode)
    {
        MathGameViewModel game = Game();
        game.Choice = (int)mode;
        await game.StartAsync(daily: false, replay: false);
        game.Playing.Should().BeTrue(game.Feedback);
        return game;
    }

    // Takes the table of results away, so reading and saving fail, or brings it back.
    private async Task LoseTheRecords(bool lost)
    {
        await using var connection = new SqliteConnection($"Data Source={_file};Pooling=False");
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using SqliteCommand command = connection.CreateCommand();
        if (lost)
        {
            command.CommandText = "ALTER TABLE MathRounds RENAME TO Elsewhere";
        }
        else
        {
            command.CommandText = "ALTER TABLE Elsewhere RENAME TO MathRounds";
        }

        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }

    private MathGameViewModel Game()
    {
        var awards = new MathAwards(new AchievementService(NullLogger<AchievementService>.Instance), Mock.Of<IToastService>());
        var game = new MathGameViewModel(_navigation.Object, _factory.Value, _history, _clock, _clipboard, _sound.Object, NoLooks.Service(), awards);
        _games.Add(game);
        return game;
    }
}
