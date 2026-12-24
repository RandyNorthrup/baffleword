// <copyright file="DailySeedTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Daily;

using AwesomeAssertions;
using Baffleword.Core.Daily;
using Baffleword.Core.Models;
using Baffleword.Core.Random;
using Baffleword.Core.Services;
using Baffleword.Core.Setup;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

/// <summary>
/// Golden Daily boards: everyone gets the same board for a date and board size, on every platform, now and in every
/// later release. The seeds and layouts below come from an independent Python port (hashlib SHA-256 over
/// <c>baffleword-daily-v1|date|NxN</c>, then PCG32, the Fisher-Yates deal and one roll per die), the same port that
/// reproduces the M2 golden boards. A failure here means players on different versions would get different Dailies.
/// </summary>
public sealed class DailySeedTests
{
    public static TheoryData<string, GameMode, ulong, string, string[]> GoldenDailies => new()
    {
        { "2026-10-20", GameMode.Standard, 0xF422093553453884UL, "F88G96N9MAE44", ["J I V Y", "Y L T T", "A O G I", "W I N A"] },
        { "2026-10-20", GameMode.BigBoard, 0xA74CAFFBCDE132CAUL, "AEK5FZF6Y2CPA", ["M N T I O", "L E O A C", "N T N I L", "S I E W I", "I P X I O"] },
        { "2026-10-20", GameMode.SuperBoard, 0x5D4C62B71E01156CUL, "5TK32PWF025BC", ["O X D O O O", "E N E P O O", "F M O O C S", "I T M I QU L", "L T A I D U", "N I X E O E"] },
        { "2027-01-01", GameMode.Standard, 0xA94201A80557CD14UL, "AJGG1N02NFK8M", ["A C E T", "G B K E", "T E Y I", "I I R T"] },
        { "2027-01-01", GameMode.BigBoard, 0x2A17687A7FDF5878UL, "2M5V8F9ZXYP3R", ["N F R E S", "V N O M E", "A J G T Y", "N T R T S", "T N I A H"] },
        { "2027-01-01", GameMode.SuperBoard, 0xBA87F2C5223FC5C7UL, "BN1ZJRMH3ZHE7", ["# W S E B N", "A E E E C Y", "O T E U H D", "B W N N R IN", "E O S R D T", "O W E A W E"] },
        { "2028-02-29", GameMode.Standard, 0xA13E45FEECFC3C65UL, "A2FJ5ZVPFRF35", ["I I I S", "N R A R", "O Y Z T", "A C H T"] },
        { "2028-02-29", GameMode.BigBoard, 0xA1D87E13E8F7BF2AUL, "A3P3Y2FMFFFSA", ["F A E D I", "M S L C D", "E F C E T", "N P G E T", "W D M X D"] },
        { "2028-02-29", GameMode.SuperBoard, 0x8DBC14F74FB9561BUL, "8VF0MYX7VJNGV", ["N N E I L E", "R G L A E D", "E D P E A I", "H O N I N S", "N T J N HE S", "# L C T R X"] },
    };

    [Theory]
    [MemberData(nameof(GoldenDailies))]
    public void TheDailySeed_OfADateAndBoard_IsTheGoldenSeed(string isoDate, GameMode board, ulong seed, string code, string[] rows)
    {
        _ = rows;
        BoardSeed daily = DailySeed.For(DateOnly.Parse(isoDate, System.Globalization.CultureInfo.InvariantCulture), board);

        daily.Value.Should().Be(seed);
        daily.Code.Should().Be(code);
    }

    [Theory]
    [MemberData(nameof(GoldenDailies))]
    public void TheDailyBoard_OfADateAndBoard_IsTheGoldenBoard_ThroughTheGameEngine(string isoDate, GameMode board, ulong seed, string code, string[] rows)
    {
        _ = seed;
        _ = code;
        var date = DateOnly.Parse(isoDate, System.Globalization.CultureInfo.InvariantCulture);
        var solver = new Moq.Mock<IBoardSolver>();
        solver.Setup(s => s.Solve(Moq.It.IsAny<GameBoard>(), Moq.It.IsAny<int>())).Returns(["WORD"]);
        var engine = new GameEngine(
            new BoardGenerator(NullLogger<BoardGenerator>.Instance),
            new Moq.Mock<IWordValidator>().Object,
            solver.Object,
            new Moq.Mock<IScoringService>().Object,
            new ManualTimeProvider(),
            NullLogger<GameEngine>.Instance);

        GameRound round = engine.StartRound(GameSetup.Daily(board, date));

        Rows(round.Board).Should().Equal(rows, "every player gets this exact board on {0}", isoDate);
        round.BoardSeed.Should().Be(DailySeed.For(date, board));
        round.AllPossibleWords.Should().Equal(["WORD"], "a Daily is solved as it starts, so its record knows the board's word count");
        round.TotalPossibleWords.Should().Be(1);
    }

    [Fact]
    public void EveryBoardAndEveryDay_HasItsOwnSeed()
    {
        var start = new DateOnly(2026, 1, 1);
        HashSet<BoardSeed> seeds = [];
        for (int day = 0; day < 366; day++)
        {
            foreach (GameMode board in Enum.GetValues<GameMode>())
            {
                seeds.Add(DailySeed.For(start.AddDays(day), board));
            }
        }

        seeds.Should().HaveCount(366 * 3, "no two Dailies in a year share a board");
    }

    [Fact]
    public void TheSeed_DependsOnlyOnTheDateAndBoard_NotOnTheTimeZoneOrClock()
    {
        // The same call on any machine, at any time, gives the same seed: there is no hidden input.
        var date = new DateOnly(2026, 10, 20);

        BoardSeed first = DailySeed.For(date, GameMode.BigBoard);
        BoardSeed second = DailySeed.For(new DateOnly(2026, 10, 20), GameMode.BigBoard);

        second.Should().Be(first);
        GameSetup.Daily(GameMode.BigBoard, date).BoardSeed.Should().Be(first);
    }

    [Theory]
    [InlineData(2026, 10, 20, "2026-10-20")]
    [InlineData(2028, 2, 29, "2028-02-29")]
    [InlineData(1, 1, 1, "0001-01-01")]
    [InlineData(9999, 12, 31, "9999-12-31")]
    public void Dates_AreWrittenAsIsoDates_InInvariantDigits(int year, int month, int day, string expected)
    {
        DailySeed.FormatDate(new DateOnly(year, month, day)).Should().Be(expected);
    }

    [Theory]
    [InlineData(GameMode.Standard, "4x4")]
    [InlineData(GameMode.BigBoard, "5x5")]
    [InlineData(GameMode.SuperBoard, "6x6")]
    public void Boards_AreWrittenAsTheirSize(GameMode board, string token)
    {
        DailySeed.BoardToken(board).Should().Be(token);
    }

    [Fact]
    public void AnUnknownBoard_IsRefused()
    {
        Action act = () => DailySeed.For(new DateOnly(2026, 10, 20), (GameMode)99);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    private static string[] Rows(GameBoard board) =>
        [.. Enumerable.Range(0, board.Rows).Select(row => string.Join(' ', Enumerable.Range(0, board.Columns).Select(col => board[row, col].IsBlocked ? "#" : board[row, col].Letter)))];
}
