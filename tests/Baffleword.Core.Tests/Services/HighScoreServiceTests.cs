// <copyright file="HighScoreServiceTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Services;

using AwesomeAssertions;
using Baffleword.Core.Models;
using Baffleword.Core.Random;
using Baffleword.Core.Services;
using Baffleword.Core.Setup;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

/// <summary>
/// High scores are recorded and read per setup: each round lands in its own setup's table, and tables never mix.
/// </summary>
public sealed class HighScoreServiceTests
{
    private readonly FakeHighScoreTables _tables = new();
    private readonly HighScoreService _sut;

    public HighScoreServiceTests()
    {
        _sut = new HighScoreService(_tables, NullLogger<HighScoreService>.Instance);
    }

    [Fact]
    public void Constructor_WithNullRepository_Throws()
    {
        Action act = () => _ = new HighScoreService(null!, NullLogger<HighScoreService>.Instance);

        act.Should().Throw<ArgumentNullException>().WithParameterName("repository");
    }

    [Fact]
    public async Task TryRecordScoreAsync_QualifyingScore_RecordsAndReturnsEntry()
    {
        GameRound round = CreateRound(GameSetup.Tournament(GameMode.Standard), 100, "TESTING");

        HighScoreEntry? result = await _sut.TryRecordScoreAsync(round);

        result.Should().NotBeNull();
        result!.Score.Should().Be(100);
        result.LongestWord.Should().Be("TESTING");
        result.GameMode.Should().Be(GameMode.Standard);
        result.TimerDuration.Should().Be(TimeSpan.FromMinutes(3));
        _tables.Added.Should().ContainSingle();
    }

    [Theory]
    [InlineData(GameMode.Standard)]
    [InlineData(GameMode.BigBoard)]
    [InlineData(GameMode.SuperBoard)]
    public async Task TryRecordScoreAsync_TournamentRound_RoundTripsThroughItsTournamentTable(GameMode board)
    {
        GameRound round = CreateRound(GameSetup.Tournament(board), 77, "STRAINER");

        await _sut.TryRecordScoreAsync(round);
        IReadOnlyList<HighScoreEntry> top = await _sut.GetTopScoresAsync(HighScoreTable.Tournament(board));

        _tables.Added.Should().ContainSingle().Which.Should().Be(
            (HighScoreTable.Tournament(board), (string?)null),
            "a Tournament round is stored under the play style 'Tournament', no variants and no seed");
        HighScoreTable.Tournament(board).Should().Be(new HighScoreTable(board, "Tournament", string.Empty));
        top.Should().ContainSingle().Which.Score.Should().Be(77);
    }

    [Fact]
    public async Task TryRecordScoreAsync_SeededRound_IsStoredUnderItsSetupWithTheSeedCode()
    {
        var seed = new BoardSeed(42UL);
        GameRound round = CreateRound(GameSetup.Tournament(GameMode.BigBoard, seed), 55, "TRAINS");

        await _sut.TryRecordScoreAsync(round);

        _tables.Added.Should().ContainSingle().Which.Should().Be(
            (new HighScoreTable(GameMode.BigBoard, "Tournament", "Seeded"), (string?)"000000000001A"),
            "a seeded round is ranked in its own setup's table, with the board code stored beside the score");
        (await _sut.GetTopScoresAsync(HighScoreTable.Tournament(GameMode.BigBoard))).Should().BeEmpty(
            "a seeded score never appears in the unseeded Tournament table");
        (await _sut.GetTopScoresAsync(HighScoreTable.For(round.Setup))).Should().ContainSingle().Which.Score.Should().Be(55);
    }

    [Fact]
    public async Task TryRecordScoreAsync_QualifiesAgainstItsOwnTableOnly()
    {
        // The Standard Tournament table is full of high scores; the Big Board table is empty.
        HighScoreTable standard = HighScoreTable.Tournament(GameMode.Standard);
        for (int i = 0; i < 50; i++)
        {
            _tables.Seed(standard, 500);
        }

        HighScoreEntry? standardResult = await _sut.TryRecordScoreAsync(CreateRound(GameSetup.Tournament(GameMode.Standard), 100, "CAT"));
        HighScoreEntry? bigBoardResult = await _sut.TryRecordScoreAsync(CreateRound(GameSetup.Tournament(GameMode.BigBoard), 100, "CATS"));

        standardResult.Should().BeNull("100 does not beat the 50th Standard score of 500");
        bigBoardResult.Should().NotBeNull("the Big Board table has room, whatever the Standard table holds");
        _tables.QueriedMinimums.Should().Equal(standard, HighScoreTable.Tournament(GameMode.BigBoard));
    }

    [Fact]
    public async Task TryRecordScoreAsync_CustomRoundFromRules_IsUnranked_AndNeverRecorded()
    {
        // M3: Casual and Custom are unranked. A round from non-official rules is Custom, so it never enters a table.
        GameRound round = new(CreateTestBoard(), TimeSpan.FromMinutes(2), 3);
        round.AddWordResult(new WordResult("CAT", WordStatus.Valid, 9));

        HighScoreEntry? entry = await _sut.TryRecordScoreAsync(round);

        round.Setup.Style.Should().Be(PlayStyle.Custom);
        entry.Should().BeNull();
        _tables.Added.Should().BeEmpty();
    }

    [Theory]
    [InlineData(PlayStyle.Casual, GameMode.Standard, 0, 3)]
    [InlineData(PlayStyle.Casual, GameMode.BigBoard, 0, 4)]
    [InlineData(PlayStyle.Casual, GameMode.SuperBoard, 0, 4)]
    [InlineData(PlayStyle.Custom, GameMode.Standard, 10, 3)]
    [InlineData(PlayStyle.Custom, GameMode.SuperBoard, 0, 5)]
    public async Task TryRecordScoreAsync_UnrankedRound_NeverReadsOrWritesATable_HoweverHighItScores(PlayStyle style, GameMode board, int timerMinutes, int minimumWordLength)
    {
        TimeSpan? timer = timerMinutes == 0 ? null : TimeSpan.FromMinutes(timerMinutes);
        GameSetup setup = style == PlayStyle.Casual
            ? GameSetup.Casual(board)
            : GameSetup.Custom(board, timer, minimumWordLength, hintsEnabled: true);
        setup.MinimumWordLength.Should().Be(minimumWordLength);
        GameRound round = CreateRound(setup, 9999, "QUIXOTICALLY");

        HighScoreEntry? entry = await _sut.TryRecordScoreAsync(round);

        entry.Should().BeNull("Casual and Custom are unranked");
        _tables.Added.Should().BeEmpty();
        _tables.QueriedMinimums.Should().BeEmpty("an unranked round does not even look at a table");
    }

    [Fact]
    public async Task TryRecordScoreAsync_NonQualifyingScore_ReturnsNull()
    {
        HighScoreTable table = HighScoreTable.Tournament(GameMode.Standard);
        for (int i = 0; i < 50; i++)
        {
            _tables.Seed(table, 50);
        }

        HighScoreEntry? result = await _sut.TryRecordScoreAsync(CreateRound(GameSetup.Tournament(GameMode.Standard), 10, "CAT"));

        result.Should().BeNull();
        _tables.Added.Should().BeEmpty();
    }

    [Fact]
    public async Task TryRecordScoreAsync_EmptyLeaderboard_RecordsScore()
    {
        HighScoreEntry? result = await _sut.TryRecordScoreAsync(CreateRound(GameSetup.Tournament(GameMode.Standard), 1, "CAT"));

        result.Should().NotBeNull();
    }

    [Fact]
    public async Task TryRecordScoreAsync_NoValidWords_IsNotRecorded()
    {
        GameRound round = new(CreateTestBoard(), TimeSpan.FromMinutes(3), 3);
        round.AddWordResult(new WordResult("XY", WordStatus.TooShort, 0));

        HighScoreEntry? result = await _sut.TryRecordScoreAsync(round);

        result.Should().BeNull();
    }

    [Fact]
    public async Task TryRecordScoreAsync_SetsCompletionPercentage()
    {
        GameRound round = CreateRound(GameSetup.Tournament(GameMode.Standard), 100, "TESTING");
        round.TotalPossibleWords = 10;

        HighScoreEntry? result = await _sut.TryRecordScoreAsync(round);

        result.Should().NotBeNull();
        result!.CompletionPercentage.Should().Be(round.CompletionPercentage);
    }

    [Fact]
    public async Task GetTopScoresAsync_ReadsTheRequestedTable()
    {
        HighScoreTable superBoard = HighScoreTable.Tournament(GameMode.SuperBoard);
        _tables.Seed(superBoard, 30);
        _tables.Seed(superBoard, 90);
        _tables.Seed(HighScoreTable.Tournament(GameMode.Standard), 999);

        IReadOnlyList<HighScoreEntry> top = await _sut.GetTopScoresAsync(superBoard, 10);

        top.Select(entry => entry.Score).Should().Equal(90, 30);
    }

    [Fact]
    public async Task TryRecordScoreAsync_ADaily_NeverReadsOrWritesAHighScoreTable_TheDailyRecordsRankIt()
    {
        GameRound daily = CreateRound(GameSetup.Daily(GameMode.Standard, new DateOnly(2026, 10, 20)), 999, "QUIXOTIC");

        HighScoreEntry? entry = await _sut.TryRecordScoreAsync(daily);

        entry.Should().BeNull();
        _tables.Added.Should().BeEmpty();
        _tables.QueriedMinimums.Should().BeEmpty("a Daily is ranked by date and board in the Daily records, never here");
    }

    [Fact]
    public async Task TryRecordScoreAsync_APractice_NeverReadsOrWritesATable()
    {
        GameRound practice = CreateRound(GameSetup.Practice(GameMode.BigBoard, new BoardSeed(9UL)), 999, "QUIXOTIC");

        (await _sut.TryRecordScoreAsync(practice)).Should().BeNull("Practice is unranked");
        _tables.Added.Should().BeEmpty();
        _tables.QueriedMinimums.Should().BeEmpty();
    }

    [Theory]
    [InlineData(GameMode.Standard)]
    [InlineData(GameMode.BigBoard)]
    [InlineData(GameMode.SuperBoard)]
    public async Task TryRecordScoreAsync_BoardCodeRounds_NeverTouchThePlainTournamentTable(GameMode board)
    {
        // Two codes on the same board share the board's Seeded table, each score keeping its own code.
        await _sut.TryRecordScoreAsync(CreateRound(GameSetup.Tournament(board, new BoardSeed(1UL)), 300, "TRAINS"));
        await _sut.TryRecordScoreAsync(CreateRound(GameSetup.Tournament(board, new BoardSeed(2UL)), 200, "STAIN"));

        _tables.QueriedMinimums.Should().OnlyContain(table => table == HighScoreTable.Seeded(board));
        _tables.Added.Select(added => added.Table).Should().OnlyContain(table => table == HighScoreTable.Seeded(board));
        (await _sut.GetTopScoresAsync(HighScoreTable.Tournament(board))).Should().BeEmpty("the plain Tournament table never sees a known board");
        IReadOnlyList<HighScoreEntry> seeded = await _sut.GetTopScoresAsync(HighScoreTable.Seeded(board));
        seeded.Select(entry => (entry.Score, entry.Seed)).Should().Equal((300, new BoardSeed(1UL).Code), (200, new BoardSeed(2UL).Code));
    }

    [Theory]
    [InlineData(GameMode.Standard, GameVariants.Numbers)]
    [InlineData(GameMode.BigBoard, GameVariants.Cipher)]
    [InlineData(GameMode.SuperBoard, GameVariants.Numbers)]
    [InlineData(GameMode.SuperBoard, GameVariants.Cipher)]
    public async Task TryRecordScoreAsync_RankedVariantRounds_RankInTheirOwnTables_NeverThePlainOnes(GameMode board, GameVariants variant)
    {
        // A variant card plays a fresh board, a variant code a known one: each ranks in the variant's own table.
        HighScoreEntry? fresh = await _sut.TryRecordScoreAsync(CreateRound(GameSetup.Tournament(board, variant), 300, "TRAINS"));
        HighScoreEntry? coded = await _sut.TryRecordScoreAsync(CreateRound(GameSetup.Tournament(board, new BoardSeed(5UL), variant), 200, "STAIN"));

        fresh.Should().NotBeNull("a variant round is ranked");
        coded.Should().NotBeNull();
        _tables.QueriedMinimums.Should().Equal(HighScoreTable.Tournament(board, variant), HighScoreTable.Seeded(board, variant));
        _tables.Added.Select(added => added.Table).Should().Equal(HighScoreTable.Tournament(board, variant), HighScoreTable.Seeded(board, variant));
        (await _sut.GetTopScoresAsync(HighScoreTable.Tournament(board))).Should().BeEmpty("a variant round never writes the plain Tournament table");
        (await _sut.GetTopScoresAsync(HighScoreTable.Seeded(board))).Should().BeEmpty("nor the plain Seeded table");
        GameVariants other = variant == GameVariants.Numbers ? GameVariants.Cipher : GameVariants.Numbers;
        (await _sut.GetTopScoresAsync(HighScoreTable.Tournament(board, other))).Should().BeEmpty("nor the other variant's table");
        (await _sut.GetTopScoresAsync(HighScoreTable.Seeded(board, variant))).Single().Seed.Should().Be(new BoardSeed(5UL).Code);
    }

    [Fact]
    public async Task TryRecordScoreAsync_ACustomVariantRound_StaysUnranked()
    {
        HighScoreEntry? entry = await _sut.TryRecordScoreAsync(
            CreateRound(GameSetup.Custom(GameMode.Standard, TimeSpan.FromMinutes(3), 3, hintsEnabled: false, GameVariants.Cipher), 900, "TRAINS"));

        entry.Should().BeNull();
        _tables.QueriedMinimums.Should().BeEmpty("an unranked round never reads a table");
        _tables.Added.Should().BeEmpty();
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

    private static GameRound CreateRound(GameSetup setup, int score, string longestWord)
    {
        GameRound round = new(CreateTestBoard(), setup);
        round.AddWordResult(new WordResult(longestWord, WordStatus.Valid, score));
        return round;
    }

    /// <summary>
    /// An in-memory high-score store keyed exactly as the data layer keys it.
    /// </summary>
    private sealed class FakeHighScoreTables : IHighScoreTableRepository
    {
        private readonly Dictionary<HighScoreTable, List<HighScoreEntry>> _tables = [];

        public List<(HighScoreTable Table, string? Seed)> Added { get; } = [];

        public List<HighScoreTable> QueriedMinimums { get; } = [];

        public void Seed(HighScoreTable table, int score) => TableFor(table).Add(new HighScoreEntry { Score = score, GameMode = table.Board });

        public Task AddAsync(HighScoreEntry entry, string playStyle, string variants, string? seed)
        {
            var table = new HighScoreTable(entry.GameMode, playStyle, variants);
            Added.Add((table, seed));
            TableFor(table).Add(entry);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<HighScoreEntry>> GetTopAsync(HighScoreTable table, int count) =>
            Task.FromResult<IReadOnlyList<HighScoreEntry>>(TableFor(table).OrderByDescending(e => e.Score).Take(count).ToList());

        public Task<int> GetMinimumTopScoreAsync(HighScoreTable table, int topN)
        {
            QueriedMinimums.Add(table);
            List<HighScoreEntry> top = TableFor(table).OrderByDescending(e => e.Score).Take(topN).ToList();
            return Task.FromResult(top.Count < topN ? 0 : top[^1].Score);
        }

        private List<HighScoreEntry> TableFor(HighScoreTable table)
        {
            if (!_tables.TryGetValue(table, out List<HighScoreEntry>? entries))
            {
                entries = [];
                _tables[table] = entries;
            }

            return entries;
        }
    }
}
