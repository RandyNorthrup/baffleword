// <copyright file="PlayViewModelDailyTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.ViewModels;

using AwesomeAssertions;
using Baffleword.App.Navigation;
using Baffleword.App.ViewModels;
using Baffleword.Core.Daily;
using Baffleword.Core.Models;
using Baffleword.Core.Random;
using Baffleword.Core.Setup;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

/// <summary>
/// The Play hub's Daily section and board code: today's three Dailies with their state, result and streak, the
/// countdown and the change of day, Share and Practice on a played Daily, and a board code checked as it is typed.
/// </summary>
public sealed class PlayViewModelDailyTests : IAsyncLifetime
{
    private static readonly DateOnly _today = new(2026, 10, 20);

    private readonly Mock<INavigationService> _navigation = new();
    private readonly FakeGameSession _session = new();
    private readonly FakeClipboard _clipboard = new();
    private readonly List<PlayViewModel> _created = [];
    private DailyStore _store = null!;

    public async ValueTask InitializeAsync()
    {
        _store = await DailyStore.OpenAsync(new DateTimeOffset(2026, 10, 20, 19, 47, 51, TimeSpan.Zero));
    }

    public ValueTask DisposeAsync()
    {
        foreach (PlayViewModel created in _created)
        {
            created.Dispose();
        }

        _store.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task TodaysThreeDailies_LeadTheHub_UnplayedWithTheirRules()
    {
        PlayViewModel sut = await HubAsync();

        sut.DailyDate.Should().Be(_today);
        sut.DailyDateText.Should().Be("Tuesday, October 20");
        sut.CountdownText.Should().Be("New boards in 4:12:09");
        sut.StreakText.Should().Be("No streak yet");
        sut.HasBestStreak.Should().BeFalse();
        sut.DailyCards.Select(c => (c.Board, c.Title, c.GridText, c.RulesText, c.StatusText)).Should().Equal(
            (GameMode.Standard, "Standard", "4 × 4", "3:00 timer · 3+ letters", "Not played"),
            (GameMode.BigBoard, "Big Board", "5 × 5", "3:00 timer · 4+ letters", "Not played"),
            (GameMode.SuperBoard, "Super Board", "6 × 6", "4:00 timer · 4+ letters", "Not played"));
        sut.DailyCards.Should().OnlyContain(c => c.IsUnplayed && c.PlayCommand.CanExecute(null) && !c.ShareCommand.CanExecute(null));
    }

    [Fact]
    public async Task PlayingADaily_StartsTodaysBoard()
    {
        PlayViewModel sut = await HubAsync();

        sut.DailyCards[1].PlayCommand.Execute(null);

        _session.Selected.Should().Equal(GameSetup.Daily(GameMode.BigBoard, _today));
        _navigation.Verify(n => n.NavigateTo<GameViewModel>(), Times.Once);
    }

    // One point reads "1 pt", more read "pts".
    [Fact]
    public async Task ADailyWorthOnePoint_ReadsOnePt()
    {
        await PlayAsync(GameMode.Standard, _today, DailyOutcome.Completed, ("STAR", 1));

        PlayViewModel sut = await HubAsync();

        sut.DailyCards[0].ScoreText.Should().Be("1 pt");
    }

    [Fact]
    public async Task APlayedDaily_ShowsItsResult_WithShareAndPractice_AndTheStreak()
    {
        await PlayAsync(GameMode.Standard, _today.AddDays(-1), DailyOutcome.Completed, ("STAR", 1));
        await PlayAsync(GameMode.Standard, _today, DailyOutcome.Completed, ("STRAIN", 3), ("STAR", 1));
        await PlayAsync(GameMode.BigBoard, _today, DailyOutcome.Quit, ("TRAIN", 1));

        PlayViewModel sut = await HubAsync();

        sut.StreakText.Should().Be("2-day streak");
        sut.BestStreakText.Should().Be("Best 2");
        sut.HasBestStreak.Should().BeTrue();
        DailyCardViewModel standard = sut.DailyCards[0];
        standard.IsPlayed.Should().BeTrue();
        standard.IsCompleted.Should().BeTrue();
        standard.StatusText.Should().Be("Completed");
        standard.ScoreText.Should().Be("4 pts");
        standard.WordsText.Should().Be("2 of 50 words · 4%");
        standard.LongestText.Should().Be("Longest: 6 letters", "the word itself is never shown");
        standard.PlayCommand.CanExecute(null).Should().BeFalse("one try a day");
        sut.DailyCards[1].StatusText.Should().Be("Quit early");
        sut.DailyCards[1].ScoreText.Should().Be("1 pt");
        sut.DailyCards[2].IsUnplayed.Should().BeTrue();

        standard.ShareCommand.Execute(null);
        _clipboard.Text.Should().Be(DailyShareText.Build(standard.Result!, 2));
        standard.ShareStatusText.Should().Be("Copied!");
        standard.ShareLabel.Should().Be("Copied!", "the button itself confirms the copy");

        standard.PracticeCommand.Execute(null);
        _session.Selected.Should().Equal(GameSetup.Practice(GameMode.Standard, DailySeed.For(_today, GameMode.Standard)));
    }

    [Fact]
    public async Task AtMidnight_TheHubMovesOnToTheNewDailies()
    {
        await PlayAsync(GameMode.Standard, _today, DailyOutcome.Completed, ("STAR", 1));
        PlayViewModel sut = await HubAsync();
        sut.DailyCards[0].IsPlayed.Should().BeTrue();

        _store.Clock.Advance(new TimeSpan(4, 12, 8));
        sut.Tick();
        sut.CountdownText.Should().Be("New boards in 0:00:01");
        sut.DailyDate.Should().Be(_today);

        _store.Clock.Advance(TimeSpan.FromSeconds(2));
        sut.Tick();
        await sut.LoadTask;

        sut.DailyDate.Should().Be(_today.AddDays(1));
        sut.DailyDateText.Should().Be("Wednesday, October 21");
        sut.DailyCards.Should().OnlyContain(c => c.IsUnplayed && c.Date == _today.AddDays(1));
        sut.StreakText.Should().Be("1-day streak", "yesterday's Daily keeps the streak alive today");
        sut.CountdownText.Should().Be("New boards in 23:59:59");
    }

    [Fact]
    public async Task AClockBehindTheLastDaily_IsExplained()
    {
        await PlayAsync(GameMode.Standard, _today, DailyOutcome.Completed, ("STAR", 1));
        _store.Clock.SetUtcNow(new DateTimeOffset(2026, 10, 12, 12, 0, 0, TimeSpan.Zero));

        PlayViewModel sut = await HubAsync();

        sut.IsClockBehind.Should().BeTrue();
        sut.StreakText.Should().Be("1-day streak", "the streak is not broken by a clock set back");
        sut.DailyDate.Should().Be(new DateOnly(2026, 10, 12));
    }

    [Fact]
    public async Task ABoardCode_IsCheckedAsItIsTyped_AndPlaysThatExactBoard_UnderTournamentRules()
    {
        PlayViewModel sut = await HubAsync();
        BoardCodeEntryViewModel entry = sut.BoardCode;
        var code = new BoardCode(GameMode.SuperBoard, new BoardSeed(0xDEADBEEF12345678UL));

        entry.StatusText.Should().Be(BoardCodeEntryViewModel.Prompt);
        entry.PlayCommand.CanExecute(null).Should().BeFalse();

        entry.Text = code.Text[..6];
        entry.IsError.Should().BeFalse("an unfinished code is not a mistake");
        entry.StatusText.Should().Be("5 of 15 characters");

        entry.Text = "7" + code.Text[1..];
        entry.IsError.Should().BeTrue();
        entry.StatusText.Should().Be("A board code starts with its board size (4, 5 or 6), or with N or C and then the size for a Numbers or Cipher board.");
        entry.PlayCommand.CanExecute(null).Should().BeFalse();

        entry.Text = new string([.. code.Text.Select(c => c == '-' ? ' ' : char.ToLowerInvariant(c))]);
        entry.IsValid.Should().BeTrue();
        entry.StatusText.Should().Be("Super Board 6 × 6, ready to play: " + code.Text);
        entry.PlayCommand.CanExecute(null).Should().BeTrue();

        entry.PlayCommand.Execute(null);

        _session.Selected.Should().Equal(GameSetup.Tournament(GameMode.SuperBoard, code.Seed));
        _navigation.Verify(n => n.NavigateTo<GameViewModel>(), Times.Once);
    }

    [Fact]
    public async Task AMistypedCode_SaysSo_AndNeverPlays()
    {
        PlayViewModel sut = await HubAsync();
        string good = new BoardCode(GameMode.Standard, new BoardSeed(42UL)).Text;
        string typo = good[..^1] + (good[^1] == '0' ? '1' : '0');

        sut.BoardCode.Text = typo;
        sut.BoardCode.PlayCommand.Execute(null);

        sut.BoardCode.IsError.Should().BeTrue();
        sut.BoardCode.StatusText.Should().Be("That code doesn't add up. Check it for a typo.");
        _session.Selected.Should().BeEmpty();
    }

    private async Task PlayAsync(GameMode board, DateOnly date, DailyOutcome outcome, params (string Word, int Points)[] words)
    {
        GameSetup daily = GameSetup.Daily(board, date);
        (await _store.Service.TryBeginAsync(daily)).Should().BeTrue();
        BoardCell[][] cells = [.. Enumerable.Range(0, 4).Select(r => Enumerable.Range(0, 4).Select(c => new BoardCell("A", r, c)).ToArray())];
        var round = new GameRound(new GameBoard(cells), daily, _store.Clock) { TotalPossibleWords = 50 };
        foreach ((string word, int points) in words)
        {
            round.AddWordResult(new WordResult(word, WordStatus.Valid, points));
        }

        if (outcome == DailyOutcome.Completed)
        {
            await _store.Service.CompleteAsync(round);
        }
        else
        {
            await _store.Service.QuitAsync(round);
        }
    }

    private async Task<PlayViewModel> HubAsync()
    {
        var sut = new PlayViewModel(_navigation.Object, _session, _store.Service, _clipboard, Baffleword.App.Tests.Looks.NoLooks.Service(), NullLogger<PlayViewModel>.Instance);
        _created.Add(sut);
        await sut.LoadTask;
        return sut;
    }
}
