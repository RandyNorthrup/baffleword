// <copyright file="StatisticsServiceTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Services;

using AwesomeAssertions;
using Baffleword.Core.Models;
using Baffleword.Core.Services;
using Baffleword.Core.Setup;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

/// <summary>
/// Lifetime statistics are kept per setup scope (play style, board, variants): a round only adds to its own scope, and
/// reading combines scopes.
/// </summary>
public sealed class StatisticsServiceTests
{
    private static readonly StatisticsScope _standardTournament = StatisticsScope.For(GameSetup.Tournament(GameMode.Standard));
    private static readonly StatisticsScope _standardCasual = StatisticsScope.For(GameSetup.Casual(GameMode.Standard));

    private readonly InMemoryStatisticsRepository _repository = new();
    private readonly StatisticsService _sut;

    public StatisticsServiceTests()
    {
        _sut = new StatisticsService(_repository, NullLogger<StatisticsService>.Instance);
    }

    [Fact]
    public async Task GetStatisticsAsync_WhenEmpty_ReturnsDefaults()
    {
        GameStatistics stats = await _sut.GetStatisticsAsync();

        stats.TotalRoundsPlayed.Should().Be(0);
        stats.TotalScore.Should().Be(0);
        stats.HighestRoundScore.Should().Be(0);
        stats.TotalWordsFound.Should().Be(0);
        stats.LongestWordEver.Should().BeEmpty();
    }

    [Fact]
    public async Task GetStatisticsAsync_WithStoredValues_ReturnsCorrectValues()
    {
        _repository.Seed(_standardTournament, "TotalRoundsPlayed", "10");
        _repository.Seed(_standardTournament, "TotalScore", "500");
        _repository.Seed(_standardTournament, "HighestRoundScore", "120");
        _repository.Seed(_standardTournament, "LongestWordEver", "TESTING");

        GameStatistics stats = await _sut.GetStatisticsAsync();

        stats.TotalRoundsPlayed.Should().Be(10);
        stats.RankedRoundsPlayed.Should().Be(10);
        stats.TotalScore.Should().Be(500);
        stats.HighestRoundScore.Should().Be(120);
        stats.LongestWordEver.Should().Be("TESTING");
    }

    [Fact]
    public async Task UpdateStatisticsAsync_IncrementsTotalRounds()
    {
        await _sut.UpdateStatisticsAsync(CreateRound(50, "CAT"));

        _repository.Value(_standardTournament, "TotalRoundsPlayed").Should().Be("1");
    }

    [Fact]
    public async Task UpdateStatisticsAsync_AccumulatesScore()
    {
        _repository.Seed(_standardTournament, "TotalScore", "100");

        await _sut.UpdateStatisticsAsync(CreateRound(50, "CAT"));

        _repository.Value(_standardTournament, "TotalScore").Should().Be("150");
    }

    [Fact]
    public async Task UpdateStatisticsAsync_UpdatesHighestRoundScore_WhenNew()
    {
        _repository.Seed(_standardTournament, "HighestRoundScore", "30");

        await _sut.UpdateStatisticsAsync(CreateRound(50, "CAT"));

        _repository.Value(_standardTournament, "HighestRoundScore").Should().Be("50");
    }

    [Fact]
    public async Task UpdateStatisticsAsync_DoesNotUpdateHighest_WhenLower()
    {
        _repository.Seed(_standardTournament, "HighestRoundScore", "100");

        await _sut.UpdateStatisticsAsync(CreateRound(50, "CAT"));

        _repository.Value(_standardTournament, "HighestRoundScore").Should().Be("100");
    }

    [Fact]
    public async Task UpdateStatisticsAsync_UpdatesLongestWord_WhenLonger()
    {
        _repository.Seed(_standardTournament, "LongestWordEver", "CAT");

        await _sut.UpdateStatisticsAsync(CreateRound(50, "TESTING"));

        _repository.Value(_standardTournament, "LongestWordEver").Should().Be("TESTING");
    }

    [Fact]
    public async Task UpdateStatisticsAsync_KeepsLongestWord_WhenShorter()
    {
        _repository.Seed(_standardTournament, "LongestWordEver", "TESTING");

        await _sut.UpdateStatisticsAsync(CreateRound(50, "CAT"));

        _repository.Value(_standardTournament, "LongestWordEver").Should().Be("TESTING");
    }

    [Fact]
    public async Task UpdateStatisticsAsync_UpdatesBestCompletion_WhenHigher()
    {
        _repository.Seed(_standardTournament, "BestCompletionPercentage", "25");
        GameRound round = CreateRound(50, "CAT");
        round.TotalPossibleWords = 2;

        await _sut.UpdateStatisticsAsync(round);

        _repository.Value(_standardTournament, "BestCompletionPercentage").Should().Be("50");
    }

    [Fact]
    public async Task UpdateStatisticsAsync_AccumulatesActivePlayTimeNotTimerDuration()
    {
        // A 3-minute round with 40 s of active play (25 s, pause, 15 s) adds 40 s.
        _repository.Seed(_standardTournament, "TotalPlayTimeSeconds", "180");
        var clock = new ManualTimeProvider();
        GameRound round = new(CreateTestBoard(), TimeSpan.FromMinutes(3), 3, GameMode.Standard, clock);
        clock.Advance(TimeSpan.FromSeconds(25));
        round.State = GameRoundState.Paused;
        clock.Advance(TimeSpan.FromSeconds(300));
        round.State = GameRoundState.Playing;
        clock.Advance(TimeSpan.FromSeconds(15));
        round.State = GameRoundState.Ended;

        await _sut.UpdateStatisticsAsync(round);

        _repository.Value(_standardTournament, "TotalPlayTimeSeconds").Should().Be("220");
    }

    [Fact]
    public async Task UpdateStatisticsAsync_WritesTheWholeScopeInOneCall()
    {
        await _sut.UpdateStatisticsAsync(CreateRound(50, "CAT"));

        _repository.Writes.Select(write => write.Scope).Should().OnlyContain(scope => scope == _standardTournament);
        _repository.Writes.Select(write => write.Key).Should().BeEquivalentTo(
            "TotalRoundsPlayed", "TotalScore", "HighestRoundScore", "TotalWordsFound", "LongestWordEver", "BestCompletionPercentage", "TotalPlayTimeSeconds");
    }

    [Theory]
    [InlineData(PlayStyle.Casual)]
    [InlineData(PlayStyle.Custom)]
    public async Task AnUnrankedRound_NeverMovesTournamentTotals(PlayStyle style)
    {
        // Scope addition (deferred from M2): statistics are keyed by setup, so Casual and Custom rounds only add to their
        // own scope.
        await _sut.UpdateStatisticsAsync(CreateRound(40, "TRAIN"));
        GameStatistics tournamentBefore = await _sut.GetStatisticsAsync(PlayStyle.Tournament, board: null);
        GameSetup unranked = style == PlayStyle.Casual
            ? GameSetup.Casual(GameMode.Standard)
            : GameSetup.Custom(GameMode.Standard, TimeSpan.FromMinutes(3), 3, hintsEnabled: true);

        await _sut.UpdateStatisticsAsync(CreateRound(900, "QUIXOTICALLY", unranked));

        GameStatistics tournamentAfter = await _sut.GetStatisticsAsync(PlayStyle.Tournament, board: null);
        tournamentAfter.Should().BeEquivalentTo(tournamentBefore, "an unranked round never changes Tournament statistics");
        _repository.Writes.Where(write => write.Scope.PlayStyleKey == "Tournament").Should().HaveCount(7, "only the Tournament round wrote Tournament rows");
        GameStatistics own = await _sut.GetStatisticsAsync(style, board: null);
        own.TotalRoundsPlayed.Should().Be(1);
        own.TotalScore.Should().Be(900);
        own.HighestRoundScore.Should().Be(900, "read for its own style, the unranked best is shown");
        own.RankedRoundsPlayed.Should().Be(0);
    }

    [Fact]
    public async Task EveryStyleTogether_AddsTotals_ButTakesTheHighestScoreAndRankedCountFromRankedRoundsOnly()
    {
        await _sut.UpdateStatisticsAsync(CreateRound(60, "TRAIN"));
        await _sut.UpdateStatisticsAsync(CreateRound(900, "QUIXOTICALLY", GameSetup.Casual(GameMode.Standard)));

        GameStatistics all = await _sut.GetStatisticsAsync();

        all.TotalRoundsPlayed.Should().Be(2, "lifetime totals count every style");
        all.TotalScore.Should().Be(960);
        all.TotalWordsFound.Should().Be(2);
        all.LongestWordEver.Should().Be("QUIXOTICALLY");
        all.RankedRoundsPlayed.Should().Be(1);
        all.HighestRoundScore.Should().Be(60, "an unranked round has no ceiling on its score, so it never sets the ranked best");
    }

    [Fact]
    public async Task LegacyRows_CountAsTournament_AndForEveryStyle_ButForNoSingleBoard()
    {
        // Rows from before statistics were kept by setup were Tournament play on an unrecorded board.
        _repository.Seed(StatisticsScope.Legacy, "TotalRoundsPlayed", "42");
        _repository.Seed(StatisticsScope.Legacy, "TotalScore", "9876");
        _repository.Seed(StatisticsScope.Legacy, "HighestRoundScore", "412");
        await _sut.UpdateStatisticsAsync(CreateRound(50, "CAT"));

        GameStatistics tournament = await _sut.GetStatisticsAsync(PlayStyle.Tournament, board: null);
        GameStatistics all = await _sut.GetStatisticsAsync();
        GameStatistics standardOnly = await _sut.GetStatisticsAsync(PlayStyle.Tournament, GameMode.Standard);
        GameStatistics casual = await _sut.GetStatisticsAsync(PlayStyle.Casual, board: null);

        tournament.TotalRoundsPlayed.Should().Be(43);
        tournament.TotalScore.Should().Be(9926);
        tournament.HighestRoundScore.Should().Be(412);
        all.TotalRoundsPlayed.Should().Be(43);
        all.RankedRoundsPlayed.Should().Be(43, "every legacy round was ranked");
        standardOnly.TotalRoundsPlayed.Should().Be(1, "legacy rows have no board");
        casual.TotalRoundsPlayed.Should().Be(0);
    }

    [Fact]
    public async Task OneBoard_CombinesEveryStyleOnThatBoard()
    {
        await _sut.UpdateStatisticsAsync(CreateRound(50, "CAT"));
        await _sut.UpdateStatisticsAsync(CreateRound(70, "TRAIN", GameSetup.Casual(GameMode.Standard)));
        await _sut.UpdateStatisticsAsync(CreateRound(80, "TRAINS", GameSetup.Casual(GameMode.BigBoard)));

        GameStatistics standard = await _sut.GetStatisticsAsync(style: null, GameMode.Standard);

        standard.TotalRoundsPlayed.Should().Be(2);
        standard.TotalScore.Should().Be(120);
        standard.HighestRoundScore.Should().Be(50, "across styles the highest score is still the ranked best");
        _repository.Value(_standardCasual, "TotalScore").Should().Be("70");
    }

    [Fact]
    public async Task ADailyRound_AddsToTheDailyScopeOnly_NeverToTournament()
    {
        GameSetup daily = GameSetup.Daily(GameMode.BigBoard, new DateOnly(2026, 10, 20));
        await _sut.UpdateStatisticsAsync(CreateRound(80, "TRAINS", GameSetup.Tournament(GameMode.BigBoard)));

        await _sut.UpdateStatisticsAsync(CreateRound(150, "STRAINER", daily));

        (await _sut.GetStatisticsAsync(PlayStyle.Tournament, board: null)).Should().Match<GameStatistics>(s => s.TotalRoundsPlayed == 1 && s.TotalScore == 80 && s.HighestRoundScore == 80);
        GameStatistics dailyStats = await _sut.GetStatisticsAsync(PlayStyle.Daily, GameMode.BigBoard);
        dailyStats.TotalRoundsPlayed.Should().Be(1);
        dailyStats.TotalScore.Should().Be(150);
        dailyStats.LongestWordEver.Should().Be("STRAINER");
        (await _sut.GetStatisticsAsync(PlayStyle.Daily, GameMode.Standard)).TotalRoundsPlayed.Should().Be(0);
        _repository.Writes.Select(write => write.Scope).Distinct().Should().Equal(
            [StatisticsScope.For(GameSetup.Tournament(GameMode.BigBoard)), new StatisticsScope("Daily", "BigBoard", string.Empty)],
            "every Daily of a board shares one scope, whatever its date");
    }

    [Fact]
    public async Task AcrossEveryStyle_ADailyIsRanked_AndAPracticeIsNot()
    {
        await _sut.UpdateStatisticsAsync(CreateRound(150, "STRAINER", GameSetup.Daily(GameMode.Standard, new DateOnly(2026, 10, 20))));
        await _sut.UpdateStatisticsAsync(CreateRound(900, "QUIXOTIC", GameSetup.Practice(GameMode.Standard, new Baffleword.Core.Random.BoardSeed(3UL))));

        GameStatistics all = await _sut.GetStatisticsAsync();

        all.TotalRoundsPlayed.Should().Be(2, "Practice still counts toward lifetime totals");
        all.RankedRoundsPlayed.Should().Be(1);
        all.HighestRoundScore.Should().Be(150, "a Practice replays a known board, so it never sets the best ranked score");
        (await _sut.GetStatisticsAsync(PlayStyle.Daily, board: null)).TotalRoundsPlayed.Should().Be(1, "Practice never touches the Daily figures");
    }

    [Fact]
    public async Task AVariantRound_AddsToItsOwnVariantScope_NeverThePlainOne()
    {
        await _sut.UpdateStatisticsAsync(CreateRound(80, "TRAINS"));

        await _sut.UpdateStatisticsAsync(CreateRound(120, "STRAINED", GameSetup.Tournament(GameMode.Standard, GameVariants.Cipher)));
        await _sut.UpdateStatisticsAsync(CreateRound(40, "TEN", GameSetup.Custom(GameMode.Standard, null, 3, hintsEnabled: true, GameVariants.Numbers)));

        _repository.Writes.Select(write => write.Scope).Distinct().Should().Equal(
            _standardTournament,
            new StatisticsScope("Tournament", "Standard", "Cipher"),
            new StatisticsScope("Custom", "Standard", "Numbers"));
        GameStatistics plainTournament = await _sut.GetStatisticsAsync(PlayStyle.Tournament, board: null, GameVariants.None);
        plainTournament.TotalRoundsPlayed.Should().Be(1, "the Cipher round never moved plain Tournament figures");
        plainTournament.TotalScore.Should().Be(80);
    }

    [Fact]
    public async Task TheVariantFilter_PicksRoundsByHowTheirLettersWereShown()
    {
        await _sut.UpdateStatisticsAsync(CreateRound(80, "TRAINS"));
        await _sut.UpdateStatisticsAsync(CreateRound(60, "STAIN", GameSetup.Tournament(GameMode.Standard, new Baffleword.Core.Random.BoardSeed(1UL))));
        await _sut.UpdateStatisticsAsync(CreateRound(120, "STRAINED", GameSetup.Tournament(GameMode.BigBoard, GameVariants.Cipher)));
        await _sut.UpdateStatisticsAsync(CreateRound(90, "TRAINED", GameSetup.Tournament(GameMode.Standard, new Baffleword.Core.Random.BoardSeed(2UL), GameVariants.Cipher)));
        await _sut.UpdateStatisticsAsync(CreateRound(40, "TEN", GameSetup.Custom(GameMode.Standard, null, 3, hintsEnabled: true, GameVariants.Numbers)));

        GameStatistics plain = await _sut.GetStatisticsAsync(style: null, board: null, GameVariants.None);
        GameStatistics cipher = await _sut.GetStatisticsAsync(style: null, board: null, GameVariants.Cipher);
        GameStatistics numbers = await _sut.GetStatisticsAsync(style: null, board: null, GameVariants.Numbers);
        GameStatistics cipherOnStandard = await _sut.GetStatisticsAsync(PlayStyle.Tournament, GameMode.Standard, GameVariants.Cipher);
        GameStatistics everything = await _sut.GetStatisticsAsync(style: null, board: null, displayVariant: null);

        plain.TotalRoundsPlayed.Should().Be(2, "plain letters include a plain board code");
        plain.TotalScore.Should().Be(140);
        cipher.TotalRoundsPlayed.Should().Be(2, "a Cipher code counts as Cipher");
        cipher.HighestRoundScore.Should().Be(120);
        numbers.TotalRoundsPlayed.Should().Be(1);
        numbers.HighestRoundScore.Should().Be(0, "with every style shown, an unranked round never sets the best");
        cipherOnStandard.TotalScore.Should().Be(90);
        everything.TotalRoundsPlayed.Should().Be(5);
        everything.Should().BeEquivalentTo(await _sut.GetStatisticsAsync());
    }

    private static GameBoard CreateTestBoard()
    {
        string[] letters = ["A", "B", "C", "D", "E", "F", "G", "H", "I", "J", "K", "L", "M", "N", "O", "P"];
        BoardCell[][] cells = new BoardCell[4][];
        for (int row = 0; row < 4; row++)
        {
            cells[row] = new BoardCell[4];
            for (int col = 0; col < 4; col++)
            {
                int i = (row * 4) + col;
                cells[row][col] = new BoardCell(letters[i], row, col);
            }
        }

        return new GameBoard(cells);
    }

    private static GameRound CreateRound(int score, string longestWord, GameSetup? setup = null)
    {
        GameRound round = new(CreateTestBoard(), setup ?? GameSetup.Tournament(GameMode.Standard), new ManualTimeProvider());
        round.AddWordResult(new WordResult(longestWord, WordStatus.Valid, score));
        return round;
    }
}
