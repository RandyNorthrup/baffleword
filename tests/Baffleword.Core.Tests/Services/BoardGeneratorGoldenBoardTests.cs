// <copyright file="BoardGeneratorGoldenBoardTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Services;

using AwesomeAssertions;
using Baffleword.Core.Models;
using Baffleword.Core.Random;
using Baffleword.Core.Services;
using Baffleword.Core.Tests.Random;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

/// <summary>
/// Golden boards: fixed seeds must give exactly these layouts on every OS, architecture and .NET version.
/// </summary>
/// <remarks>
/// A failure here means shared board codes would now produce different boards. Only update these layouts when that
/// break is intended. The layouts were produced by an independent Python port of the PCG reference code that
/// follows the documented draw order (shuffle, then one roll per die), and they match this C# implementation.
/// Cells read left to right, top to bottom; <c>#</c> is a blocked cell.
/// </remarks>
public sealed class BoardGeneratorGoldenBoardTests
{
    private const ulong BaffleSeed = 0xB53DE17701868443UL;

    public static TheoryData<ulong, GameMode, string[]> GoldenBoards => new()
    {
        { 0UL, GameMode.Standard, ["T E N R", "V I F Z", "C R O J", "Y I T M"] },
        { 0UL, GameMode.BigBoard, ["H O G R R", "R K A A A", "U C O N A", "A C T A U", "O I A T R"] },
        {
            0UL,
            GameMode.SuperBoard,
            ["QU S N A H C", "U O O O I A", "S O K A T S", "N C I O L U", "C W H A C I", "O N S U A E"]
        },
        { 42UL, GameMode.Standard, ["T P S W", "V A N E", "I N N E", "U P M D"] },
        { 42UL, GameMode.BigBoard, ["S R D Y X", "I C M T O", "M O E T I", "V A T N G", "N E N I E"] },
        {
            42UL,
            GameMode.SuperBoard,
            ["S A T E O I", "N N E T I I", "E S T A I I", "N U N N Y IN", "I A R O W R", "C B E E I T"]
        },
        { BaffleSeed, GameMode.Standard, ["A J O H", "T L I I", "P S O H", "V S R T"] },
        { BaffleSeed, GameMode.BigBoard, ["R E C S E", "E R O C M", "I E E E K", "A O U T V", "T L R Y O"] },
        {
            BaffleSeed,
            GameMode.SuperBoard,
            ["A I T QU A HE", "O T U T S S", "R A D E S R", "M D # O E R", "U C P E O J", "O N F Y T D"]
        },
    };

    [Theory]
    [MemberData(nameof(GoldenBoards))]
    public void Generate_FixedSeed_ReturnsTheGoldenBoard(ulong seed, GameMode mode, string[] expectedRows)
    {
        var generator = new BoardGenerator(NullLogger<BoardGenerator>.Instance);

        GameBoard board = generator.Generate(mode, new BoardSeed(seed));

        Describe(board).Should().Equal(expectedRows, "seed {0:X16} on {1} is a published board", seed, mode);
    }

    [Fact]
    public void Generate_SharedCode_ReturnsTheGoldenBoard()
    {
        var generator = new BoardGenerator(NullLogger<BoardGenerator>.Instance);

        GameBoard board = generator.Generate(GameMode.Standard, BoardSeed.Parse("baffleword123"));

        Describe(board).Should().Equal("A J O H", "T L I I", "P S O H", "V S R T");
    }

    [Fact]
    public void Generate_FixedSeed_IgnoresTheGeneratorsOwnRandomSource()
    {
        var seed = new BoardSeed(42);
        var unseeded = new BoardGenerator(NullLogger<BoardGenerator>.Instance);
        var legacy = new BoardGenerator(NullLogger<BoardGenerator>.Instance, new System.Random(5));
        var empty = new ScriptedRandomSource();
        var scripted = new BoardGenerator(NullLogger<BoardGenerator>.Instance, empty);

        foreach (GameMode mode in Enum.GetValues<GameMode>())
        {
            string[] expected = Describe(unseeded.Generate(mode, seed));
            Describe(legacy.Generate(mode, seed)).Should().Equal(expected);
            Describe(scripted.Generate(mode, seed)).Should().Equal(expected);
        }

        empty.DrawCount.Should().Be(0, "a seeded board never draws from the generator's own source");
    }

    private static string[] Describe(GameBoard board)
    {
        string[] rows = new string[board.Rows];
        for (int row = 0; row < board.Rows; row++)
        {
            rows[row] = string.Join(
                ' ',
                Enumerable.Range(0, board.Columns).Select(col => board[row, col].IsBlocked ? "#" : board[row, col].Letter));
        }

        return rows;
    }
}
