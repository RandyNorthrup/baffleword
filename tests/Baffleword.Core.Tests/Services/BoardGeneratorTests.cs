// <copyright file="BoardGeneratorTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Services;

using AwesomeAssertions;
using Baffleword.Core.Models;
using Baffleword.Core.Random;
using Baffleword.Core.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

/// <summary>
/// Tests for the <see cref="BoardGenerator"/> class.
/// </summary>
public sealed class BoardGeneratorTests
{
    private readonly BoardGenerator _sut = new(NullLogger<BoardGenerator>.Instance);

    [Fact]
    public void Generate_ReturnsValidBoard()
    {
        GameBoard board = _sut.Generate();

        board.AllCells.Should().HaveCount(16);
    }

    [Fact]
    public void Generate_AllCellsHaveLetters()
    {
        GameBoard board = _sut.Generate();

        foreach (BoardCell cell in board.AllCells)
        {
            cell.Letter.Should().NotBeNullOrEmpty();
        }
    }

    [Fact]
    public void Generate_AllLettersAreFromDiceFaces()
    {
        GameBoard board = _sut.Generate();
        HashSet<string> allValidFaces = DiceSet.StandardDice
            .SelectMany(d => d.Faces)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (BoardCell cell in board.AllCells)
        {
            allValidFaces.Should().Contain(cell.Letter);
        }
    }

    [Fact]
    public void Generate_WithSeedProducesDeterministicResults()
    {
        var gen1 = new BoardGenerator(NullLogger<BoardGenerator>.Instance, new System.Random(123));
        var gen2 = new BoardGenerator(NullLogger<BoardGenerator>.Instance, new System.Random(123));

        GameBoard board1 = gen1.Generate();
        GameBoard board2 = gen2.Generate();

        for (int r = 0; r < board1.Rows; r++)
        {
            for (int c = 0; c < board1.Columns; c++)
            {
                board1[r, c].Letter.Should().Be(board2[r, c].Letter);
            }
        }
    }

    [Fact]
    public void Generate_DifferentSeedsProduceDifferentBoards()
    {
        var gen1 = new BoardGenerator(NullLogger<BoardGenerator>.Instance, new System.Random(1));
        var gen2 = new BoardGenerator(NullLogger<BoardGenerator>.Instance, new System.Random(9999));

        GameBoard board1 = gen1.Generate();
        GameBoard board2 = gen2.Generate();

        // At least one cell should differ with very high probability
        bool anyDifferent = false;
        for (int r = 0; r < board1.Rows; r++)
        {
            for (int c = 0; c < board1.Columns; c++)
            {
                if (board1[r, c].Letter != board2[r, c].Letter)
                {
                    anyDifferent = true;
                }
            }
        }

        anyDifferent.Should().BeTrue();
    }

    [Fact]
    public void Generate_BigBoard_Returns5x5Board()
    {
        GameBoard board = _sut.Generate(GameMode.BigBoard);

        board.Rows.Should().Be(5);
        board.Columns.Should().Be(5);
        board.AllCells.Should().HaveCount(25);
    }

    [Fact]
    public void Generate_BigBoard_AllCellsHaveLetters()
    {
        GameBoard board = _sut.Generate(GameMode.BigBoard);

        foreach (BoardCell cell in board.AllCells)
        {
            cell.Letter.Should().NotBeNullOrEmpty();
        }
    }

    [Fact]
    public void Generate_SuperBoard_Returns6x6Board()
    {
        GameBoard board = _sut.Generate(GameMode.SuperBoard);

        board.Rows.Should().Be(6);
        board.Columns.Should().Be(6);
        board.AllCells.Should().HaveCount(36);
    }

    [Fact]
    public void Generate_SuperBoard_AllCellsHaveLettersOrAreBlocked()
    {
        GameBoard board = _sut.Generate(GameMode.SuperBoard);

        foreach (BoardCell cell in board.AllCells)
        {
            if (cell.IsBlocked)
            {
                cell.Letter.Should().BeEmpty();
            }
            else
            {
                cell.Letter.Should().NotBeNullOrEmpty();
            }
        }
    }

    [Fact]
    public void Generate_SuperBoard_MayContainBlockedCells()
    {
        // Generate many boards; at least one should have a blocked cell
        // (die #27 has 3 blocked faces out of 6, so probability is very high)
        bool foundBlocked = false;
        for (int i = 0; i < 20; i++)
        {
            var gen = new BoardGenerator(NullLogger<BoardGenerator>.Instance, new System.Random(i));
            GameBoard board = gen.Generate(GameMode.SuperBoard);
            if (board.AllCells.Any(c => c.IsBlocked))
            {
                foundBlocked = true;
                break;
            }
        }

        foundBlocked.Should().BeTrue();
    }

    [Fact]
    public void Generate_SuperBoard_MayContainDigraphs()
    {
        bool foundDigraph = false;
        for (int i = 0; i < 20; i++)
        {
            var gen = new BoardGenerator(NullLogger<BoardGenerator>.Instance, new System.Random(i));
            GameBoard board = gen.Generate(GameMode.SuperBoard);
            if (board.AllCells.Any(c => c.IsDigraph))
            {
                foundDigraph = true;
                break;
            }
        }

        foundDigraph.Should().BeTrue();
    }

    [Fact]
    public void Generate_Unseeded_VariesBetweenGeneratorsAndCalls()
    {
        string[] boards =
        [
            .. Enumerable.Range(0, 4).Select(_ => Describe(new BoardGenerator(NullLogger<BoardGenerator>.Instance).Generate())),
            .. Enumerable.Range(0, 4).Select(_ => Describe(_sut.Generate())),
        ];

        boards.Distinct().Should().HaveCount(boards.Length, "unseeded boards draw from fresh entropy");
    }

    [Fact]
    public void Generate_WithRandomSource_UsesTheInjectedSource()
    {
        var gen1 = new BoardGenerator(NullLogger<BoardGenerator>.Instance, SeededRandomSource.FromSeed(5));
        var gen2 = new BoardGenerator(NullLogger<BoardGenerator>.Instance, SeededRandomSource.FromSeed(5));

        foreach (GameMode mode in Enum.GetValues<GameMode>())
        {
            Describe(gen1.Generate(mode)).Should().Be(Describe(gen2.Generate(mode)));
        }
    }

    [Theory]
    [InlineData(GameMode.Standard)]
    [InlineData(GameMode.BigBoard)]
    [InlineData(GameMode.SuperBoard)]
    public void Generate_WithSystemRandom_KeepsTheDrawsItHadBeforeRandomSources(GameMode mode)
    {
        var generator = new BoardGenerator(NullLogger<BoardGenerator>.Instance, new System.Random(77));

        GameBoard board = generator.Generate(mode);

        Describe(board).Should().Be(LegacyBoard(mode, new System.Random(77)));
    }

    [Fact]
    public void Constructor_WithNullRandomSource_ThrowsArgumentNullException()
    {
        Action act = () => _ = new BoardGenerator(NullLogger<BoardGenerator>.Instance, (IRandomSource)null!);

        act.Should().Throw<ArgumentNullException>().WithParameterName("random");
    }

    [Fact]
    public void Constructor_WithNullSystemRandom_ThrowsArgumentNullException()
    {
        Action act = () => _ = new BoardGenerator(NullLogger<BoardGenerator>.Instance, (System.Random)null!);

        act.Should().Throw<ArgumentNullException>().WithParameterName("random");
    }

    [Fact]
    public void Constructor_WithNullLogger_ThrowsArgumentNullException()
    {
        Action act = () => _ = new BoardGenerator(null!, SeededRandomSource.FromSeed(1));

        act.Should().Throw<ArgumentNullException>().WithParameterName("logger");
    }

    private static string Describe(GameBoard board) =>
        string.Join(' ', board.AllCells.Select(c => c.IsBlocked ? "#" : c.Letter));

    // The generator as it was before IRandomSource: shuffle with Next(i + 1), then roll each die with Next(6).
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Security", "CA5394:Do not use insecure randomness", Justification = "Reproduces the legacy gameplay draws.")]
    private static string LegacyBoard(GameMode mode, System.Random random)
    {
        Die[] dice = GameModeConfig.ForMode(mode).Dice.ToArray();
        for (int i = dice.Length - 1; i > 0; i--)
        {
            int j = random.Next(i + 1);
            (dice[i], dice[j]) = (dice[j], dice[i]);
        }

        return string.Join(' ', dice.Select(d => d.Faces[random.Next(d.Faces.Count)]).Select(f => f.Length == 0 ? "#" : f));
    }
}
