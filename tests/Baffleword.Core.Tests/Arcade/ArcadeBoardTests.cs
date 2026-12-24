// <copyright file="ArcadeBoardTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Arcade;

using AwesomeAssertions;
using Baffleword.Core.Arcade;
using Baffleword.Core.Models;
using Baffleword.Core.Random;
using Baffleword.Core.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

/// <summary>
/// An arcade board is the classic deal of its seed, one die per tile, and knows each tile's die so a cascade
/// can roll it again.
/// </summary>
public sealed class ArcadeBoardTests
{
    public static TheoryData<GameMode, ulong> BoardsAndSeeds
    {
        get
        {
            var data = new TheoryData<GameMode, ulong>();
            foreach (GameMode mode in Enum.GetValues<GameMode>())
            {
                foreach (ulong seed in new ulong[] { 0, 1, 42, 0x0A4D_6E5F_3B2C_1907, ulong.MaxValue })
                {
                    data.Add(mode, seed);
                }
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(BoardsAndSeeds))]
    public void TheDealOfASeed_IsTheClassicBoardOfThatSeed_WithEveryDieOnce(GameMode mode, ulong value)
    {
        var seed = new BoardSeed(value);
        GameBoard classic = new BoardGenerator(NullLogger<BoardGenerator>.Instance).Generate(mode, seed);

        ArcadeBoard board = ArcadeBoardFactory.Deal(mode, seed);

        board.Tiles.Select(tile => tile.Face).Should().Equal(classic.AllCells.Select(cell => cell.Letter));
        board.Tiles.Select(tile => tile.Die).Should().BeEquivalentTo(Enumerable.Range(0, board.Dice.Count), "each die is on the board once");
        board.Tiles.Should().AllSatisfy(tile => board.Dice[tile.Die].Faces.Should().Contain(tile.Face));
        board.Tiles.Select(tile => tile.Id).Should().Equal(Enumerable.Range(0, board.Tiles.Count));
        board.Tiles.Should().AllSatisfy(tile => tile.Modifier.Should().BeNull());
    }

    [Fact]
    public void ABoard_KnowsItsSquaresAndNeighbours()
    {
        ArcadeBoard board = ArcadeBoardFactory.Deal(GameMode.Standard, new BoardSeed(7));

        board.Rows.Should().Be(4);
        board.Columns.Should().Be(4);
        board.Positions.Should().HaveCount(16).And.StartWith(new TilePosition(0, 0)).And.EndWith(new TilePosition(3, 3));
        board.NeighborsOf(new TilePosition(0, 0)).Should().Equal(new TilePosition(0, 1), new TilePosition(1, 0), new TilePosition(1, 1));
        board.NeighborsOf(new TilePosition(1, 1)).Should().HaveCount(8);
        board.Contains(new TilePosition(3, 3)).Should().BeTrue();
        board.Contains(new TilePosition(4, 0)).Should().BeFalse();
        board.Contains(new TilePosition(0, -1)).Should().BeFalse();
        FluentActions.Invoking(() => board.TileAt(new TilePosition(4, 0))).Should().Throw<ArgumentOutOfRangeException>();
        board.TryFind(5, out TilePosition found).Should().BeTrue();
        found.Should().Be(new TilePosition(1, 1));
        board.TryFind(99, out _).Should().BeFalse();
    }

    [Fact]
    public void ABoard_RefusesTilesThatBreakTheDiceSet()
    {
        ArcadeTile[] tiles = [.. ArcadeBoardFactory.Deal(GameMode.Standard, new BoardSeed(3)).Tiles];

        Action tooFew = () => _ = new ArcadeBoard(GameMode.Standard, tiles.Take(15));
        Action dieTwice = () => _ = new ArcadeBoard(GameMode.Standard, [.. tiles.Take(15), tiles[0] with { Id = 100 }]);
        Action wrongFace = () => _ = new ArcadeBoard(GameMode.Standard, [tiles[0] with { Face = "ZZ" }, .. tiles.Skip(1)]);
        Action idTwice = () => _ = new ArcadeBoard(GameMode.Standard, [tiles[0], tiles[1] with { Id = tiles[0].Id }, .. tiles.Skip(2)]);

        tooFew.Should().Throw<ArgumentException>().WithMessage("*has 16 tiles, not 15*");
        dieTwice.Should().Throw<ArgumentException>().WithMessage("*on the board twice*");
        wrongFace.Should().Throw<ArgumentException>().WithMessage("*has no face 'ZZ'*");
        idTwice.Should().Throw<ArgumentException>().WithMessage("*share the id*");
    }

    [Fact]
    public void AsAClassicBoard_WildcardsAndUntraceableTilesAreBlockedSquares()
    {
        ArcadeTile[] tiles = [.. ArcadeBoardFactory.Deal(GameMode.Standard, new BoardSeed(11)).Tiles];
        tiles[0] = tiles[0] with { Modifier = new WildcardModifier() };
        tiles[1] = tiles[1] with { Modifier = new GoldModifier() };
        tiles[2] = tiles[2] with { Modifier = new FrozenModifier(), ModifierState = new ModifierState(2, TimeSpan.Zero) };
        tiles[3] = tiles[3] with { Modifier = new VineModifier() };
        var board = new ArcadeBoard(GameMode.Standard, tiles);

        GameBoard classic = board.ToGameBoard();

        classic[0, 0].IsBlocked.Should().BeTrue("a wildcard has no fixed letter to count words with");
        classic[0, 1].IsBlocked.Should().BeFalse();
        classic[0, 2].IsBlocked.Should().BeTrue("a frozen square counts as blocked, so board health never counts a word through ice");
        classic[0, 3].IsBlocked.Should().BeTrue("and so does an overgrown one");
        classic[0, 1].Letter.Should().Be(tiles[1].Face);
        board.Count(GoldModifier.ModifierId).Should().Be(1);
        board.TileAt(new TilePosition(0, 0)).IsWildcard.Should().BeTrue();
    }

    [Fact]
    public void TilePositions_AreAdjacentToTheirEightNeighboursOnly()
    {
        var centre = new TilePosition(2, 2);

        centre.IsAdjacentTo(new TilePosition(1, 1)).Should().BeTrue();
        centre.IsAdjacentTo(new TilePosition(3, 2)).Should().BeTrue();
        centre.IsAdjacentTo(centre).Should().BeFalse();
        centre.IsAdjacentTo(new TilePosition(0, 2)).Should().BeFalse();
        centre.IsAdjacentTo(new TilePosition(2, 4)).Should().BeFalse();
        centre.IndexOn(4).Should().Be(10);
    }
}
