// <copyright file="WordResolverTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Arcade;

using AwesomeAssertions;
using Baffleword.Core.Arcade;
using Baffleword.Core.Dictionary;
using Baffleword.Core.Models;
using Baffleword.Core.Random;
using Xunit;

/// <summary>
/// The arcade judges the exact tiles traced. A path must be traceable; a wildcard is any one letter, and the
/// best valid word not found yet wins (most points, then alphabetical). The board is seed 42's classic deal:
/// T P S W / V A N E / I N N E / U P M D.
/// </summary>
public sealed class WordResolverTests
{
    private static readonly IReadOnlySet<string> _nothingFound = new HashSet<string>();

    [Fact]
    public void ATracedWord_IsReadFromItsTiles()
    {
        WordResolver resolver = Resolver("PAN", "SANE", "SPAN");
        ArcadeBoard board = Board();

        Read(resolver.Resolve(board, Path((0, 1), (1, 1), (1, 2)), _nothingFound, Rank)).Should().Be((ArcadeWordStatus.Valid, "PAN", string.Empty));
        resolver.Resolve(board, Path((0, 2), (1, 1), (1, 2), (1, 3)), _nothingFound, Rank).Status.Should().Be(ArcadeWordStatus.Valid);
        resolver.Resolve(board, Path((0, 2), (0, 1), (1, 1), (2, 1)), _nothingFound, Rank).Word.Should().Be("SPAN");
    }

    [Fact]
    public void AWordThatIsntOne_OrIsTooShort_OrWasFound_SaysSo()
    {
        WordResolver resolver = Resolver("PAN");
        ArcadeBoard board = Board();

        Read(resolver.Resolve(board, Path((0, 0), (1, 1), (0, 1)), _nothingFound, Rank)).Should().Be((ArcadeWordStatus.NotAWord, "TAP", string.Empty));
        Read(resolver.Resolve(board, Path((0, 1), (1, 1)), _nothingFound, Rank)).Should().Be((ArcadeWordStatus.TooShort, "PA", string.Empty));
        resolver.Resolve(board, Path((0, 1), (1, 1), (1, 2)), new HashSet<string> { "PAN" }, Rank).Status.Should().Be(ArcadeWordStatus.AlreadyFound);
    }

    [Theory]
    [InlineData(0, 0, 4, 0)]
    [InlineData(0, 1, 0, 1)]
    [InlineData(0, 0, 0, 2)]
    public void APathTheBoardCantTrace_IsRejected(int row1, int column1, int row2, int column2)
    {
        WordResolver resolver = Resolver("TPS");

        WordResolution read = resolver.Resolve(Board(), Path((row1, column1), (row2, column2), (0, 2)), _nothingFound, Rank);

        Read(read).Should().Be((ArcadeWordStatus.Rejected, string.Empty, string.Empty));
    }

    [Fact]
    public void ATileThatCantBeTraced_RejectsThePath()
    {
        ArcadeBoard board = Board((1, 1, new BlockingModifier()));

        Resolver("PAN").Resolve(board, Path((0, 1), (1, 1), (1, 2)), _nothingFound, Rank).Status.Should().Be(ArcadeWordStatus.Rejected);
        WordResolver.IsTraceable(board, []).Should().BeFalse();
    }

    [Fact]
    public void ATwoLetterFace_CountsBothLetters()
    {
        // Die 14 (H I M N QU U) sits at (3, 2) showing M; turn it to its QU face.
        ArcadeTile[] tiles = [.. ArcadeBoardFactory.Deal(GameMode.Standard, new BoardSeed(42)).Tiles];
        tiles[14] = tiles[14] with { Face = "QU" };
        var board = new ArcadeBoard(GameMode.Standard, tiles);

        WordResolver resolver = Resolver("QUEN");

        Read(resolver.Resolve(board, Path((3, 2), (2, 3), (2, 2)), _nothingFound, Rank)).Should().Be((ArcadeWordStatus.Valid, "QUEN", string.Empty));
        resolver.Resolve(board, Path((3, 2), (2, 3)), _nothingFound, Rank).Status.Should().Be(ArcadeWordStatus.NotAWord, "QU and E are three letters, enough for a word");
    }

    [Fact]
    public void AWildcard_BecomesTheLetterOfTheBestWord_ThenTheNextBestNotFoundYet()
    {
        ArcadeBoard board = Board((1, 1, new WildcardModifier()));
        WordResolver resolver = Resolver("PAN", "PEN", "PIN", "PUN");
        IReadOnlyList<TilePosition> path = Path((0, 1), (1, 1), (1, 2));

        // PAN, PIN and PUN score 160 each (A, I and U are rarity 10, E is 0); PEN 150. The first in alphabetical order wins.
        Read(resolver.Resolve(board, path, _nothingFound, Rank)).Should().Be((ArcadeWordStatus.Valid, "PAN", "A"));
        Read(resolver.Resolve(board, path, new HashSet<string> { "PAN" }, Rank)).Should().Be((ArcadeWordStatus.Valid, "PIN", "I"));
        resolver.Resolve(board, path, new HashSet<string> { "PAN", "PIN", "PUN" }, Rank).Word.Should().Be("PEN");
        resolver.Resolve(board, path, new HashSet<string> { "PAN", "PEN", "PIN", "PUN" }, Rank).Status.Should().Be(ArcadeWordStatus.AlreadyFound);
    }

    [Fact]
    public void AWildcard_PrefersARareLetter_ThatScoresMore()
    {
        ArcadeBoard board = Board((0, 1, new WildcardModifier()));

        // ?AN: J is rarity 90, F 40.
        WordResolution read = Resolver("FAN", "JAN").Resolve(board, Path((0, 1), (1, 1), (1, 2)), _nothingFound, Rank);

        Read(read).Should().Be((ArcadeWordStatus.Valid, "JAN", "J"));
    }

    [Fact]
    public void AWildcard_IsOneLetter_ForTheMinimumAndWhenNoWordFits()
    {
        ArcadeBoard board = Board((1, 1, new WildcardModifier()), (1, 2, new WildcardModifier()));
        WordResolver resolver = Resolver("PAT");

        Read(resolver.Resolve(board, Path((0, 1), (1, 1)), _nothingFound, Rank)).Should().Be((ArcadeWordStatus.TooShort, "P?", string.Empty));
        Read(resolver.Resolve(board, Path((0, 1), (1, 1), (1, 2)), _nothingFound, Rank)).Should().Be((ArcadeWordStatus.Valid, "PAT", "AT"), "two wildcards each pick a letter");
        Read(Resolver("ZZZ").Resolve(board, Path((0, 1), (1, 1), (1, 2)), _nothingFound, Rank)).Should().Be((ArcadeWordStatus.NotAWord, "P??", string.Empty));
    }

    private static int Rank(string word) => new ArcadeScoring(GameMode.Standard).PointsBeforeMultipliers(word);

    // A resolution as plain values: its status, its word and its wildcard letters in order.
    private static (ArcadeWordStatus Status, string Word, string Letters) Read(WordResolution resolution) =>
        (resolution.Status, resolution.Word, new string([.. resolution.WildcardLetters]));

    private static WordResolver Resolver(params string[] words)
    {
        var dictionary = new TrieDictionaryProvider();
        dictionary.LoadWords(words);
        return new WordResolver(dictionary, 3);
    }

    private static ArcadeBoard Board(params (int Row, int Column, TileModifier Modifier)[] modifiers)
    {
        ArcadeTile[] tiles = [.. ArcadeBoardFactory.Deal(GameMode.Standard, new BoardSeed(42)).Tiles];
        foreach ((int row, int column, TileModifier modifier) in modifiers)
        {
            tiles[(row * 4) + column] = tiles[(row * 4) + column] with { Modifier = modifier };
        }

        return new ArcadeBoard(GameMode.Standard, tiles);
    }

    private static TilePosition[] Path(params (int Row, int Column)[] squares) => [.. squares.Select(square => new TilePosition(square.Row, square.Column))];

    private sealed class BlockingModifier() : TileModifier("test-block", ModifierKind.Hazard)
    {
        public override bool BlocksSelection(ModifierState state) => true;
    }
}
