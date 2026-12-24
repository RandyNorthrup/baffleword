// <copyright file="TrickTileTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Arcade;

using AwesomeAssertions;
using Baffleword.Core.Arcade;
using Baffleword.Core.Dictionary;
using Baffleword.Core.Random;
using Baffleword.Core.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

/// <summary>
/// A Spinner's letter turns to the next face of its die every 3 s, and a word uses the faces shown when it is
/// submitted; a Fading tile's letter fades to "?" after 4 s and still counts as its letter; a Locked tile's first valid
/// word breaks its chain and leaves it on the board, and its second bursts it. All three can be traced. The board is
/// seed 42's deal, T P S W / V A N E / I N N E / U P M D; a spawn chance of 1 puts the tile on T.
/// </summary>
public sealed class TrickTileTests
{
    private static readonly TilePosition _t = new(0, 0);

    [Fact]
    public void ASpinner_TurnsToTheNextFaceOfItsDie_Every3s_InTheDiesOrder()
    {
        (ArcadeSession session, _) = Session(SpinnerModifier.ModifierId);
        ArcadeTile spinner = session.Board.TileAt(_t);
        string[] faces = [.. session.Board.Dice[spinner.Die].Faces];

        BombTileTests.Play(session, TimeSpan.FromSeconds(2.95));
        string before = session.Board.TileAt(_t).Face;
        List<AppliedModifierEffect> turns = BombTileTests.Play(session, TimeSpan.FromSeconds(3.05));
        string[] shown = [before, .. turns.Select(effect => effect.Effect).OfType<ChangeFaceEffect>().Select(turn => turn.Face)];

        shown.Should().HaveCount(3, "a turn at 3 s and another at 6 s");
        for (int i = 1; i < shown.Length; i++)
        {
            shown[i].Should().Be(Next(faces, shown[i - 1]), "each turn shows the next face of the die that differs");
        }

        session.Board.TileAt(_t).Id.Should().Be(spinner.Id);
        session.Board.CanTrace(_t).Should().BeTrue("a spinner can be traced");
    }

    [Fact]
    public void AWordThroughASpinner_UsesTheFaceShownWhenItIsSubmitted()
    {
        (ArcadeSession early, _) = Session(SpinnerModifier.ModifierId, "TAV");
        (ArcadeSession late, _) = Session(SpinnerModifier.ModifierId, "TAV");
        TilePosition[] tav = ArcadeSessionTests.Path((0, 0), (1, 1), (1, 0));

        BombTileTests.Play(early, TimeSpan.FromSeconds(2.9));
        BombTileTests.Play(late, TimeSpan.FromSeconds(3.1));

        early.Submit(tav).Status.Should().Be(ArcadeWordStatus.Valid, "T was still shown");
        ArcadeSessionTests.Letters(late, tav).Should().NotStartWith("T", "the spinner had turned");
        late.Submit(tav).Status.Should().Be(ArcadeWordStatus.NotAWord, "the word reads the face shown, not the one traced earlier");
    }

    [Fact]
    public void AFadingTile_FadesOnceAfter4s_AndStillCountsAsItsLetter()
    {
        (ArcadeSession session, _) = Session(FadingModifier.ModifierId, "TAV");
        TileTuning tiles = session.Rules.Tuning.Tiles;

        List<AppliedModifierEffect> early = BombTileTests.Play(session, TimeSpan.FromSeconds(3.95));
        bool fadedEarly = FadingModifier.HasFaded(session.Board.TileAt(_t).ModifierState, tiles);
        List<AppliedModifierEffect> later = BombTileTests.Play(session, TimeSpan.FromSeconds(4));

        early.Select(effect => effect.Effect).OfType<TileFadedEffect>().Should().BeEmpty();
        fadedEarly.Should().BeFalse();
        later.Select(effect => effect.Effect).OfType<TileFadedEffect>().Should().ContainSingle().Which.Position.Should().Be(_t);
        FadingModifier.HasFaded(session.Board.TileAt(_t).ModifierState, tiles).Should().BeTrue();
        session.Board.TileAt(_t).Face.Should().Be("T", "the fade is the screen's; the board keeps the letter");
        session.Submit(ArcadeSessionTests.Path((0, 0), (1, 1), (1, 0))).Status.Should().Be(ArcadeWordStatus.Valid, "it still counts as its letter");
    }

    [Fact]
    public void ALockedTile_ItsFirstWordBreaksItsChain_AndLeavesIt_ItsSecondBurstsIt()
    {
        (ArcadeSession session, TrieDictionaryProvider dictionary) = Session(LockedModifier.ModifierId, "TAV");
        int locked = session.Board.TileAt(_t).Id;

        ArcadeWordResult first = session.Submit(ArcadeSessionTests.Path((0, 0), (1, 1), (1, 0)));
        session.Board.TryFind(locked, out TilePosition square).Should().BeTrue("the first word leaves it on the board, fallen with its column");
        ArcadeTile after = session.Board.TileAt(square);
        TilePosition[] again = ArcadeSessionTests.Path((square.Row, 0), (square.Row, 1), (square.Row, 2));
        dictionary.LoadWords([ArcadeSessionTests.Letters(session, again)]);
        ArcadeWordResult second = session.Submit(again);

        first.Status.Should().Be(ArcadeWordStatus.Valid);
        first.Effects.Select(effect => effect.Effect).Should().Contain(new ChainBrokenEffect(_t));
        first.Cascade.Burst.Select(burst => burst.TileId).Should().NotContain(locked);
        square.Column.Should().Be(0);
        (after.Id, after.Has(LockedModifier.ModifierId), LockedModifier.IsChained(after.ModifierState)).Should().Be((locked, true, false));
        second.Status.Should().Be(ArcadeWordStatus.Valid);
        second.Effects.Select(effect => effect.Effect).OfType<ChainBrokenEffect>().Should().BeEmpty();
        second.Cascade.Burst.Select(burst => burst.TileId).Should().Contain(locked, "the second word bursts it");
    }

    [Theory]
    [InlineData(SpinnerModifier.ModifierId)]
    [InlineData(FadingModifier.ModifierId)]
    [InlineData(LockedModifier.ModifierId)]
    public void TheTricks_CanBeTraced_AndCountAsLettersForTheSolverAndTheHint(string modifier)
    {
        (ArcadeSession session, _) = Session(modifier, "TAV");

        session.Board.ToGameBoard()[0, 0].IsBlocked.Should().BeFalse();
        session.LightHint()!.Word.Should().Be("TAV");
    }

    // The face after one: the next face of the die, in its order, that differs from it.
    private static string Next(string[] faces, string face)
    {
        int at = Array.IndexOf(faces, face);
        for (int step = 1; step < faces.Length; step++)
        {
            string next = faces[(at + step) % faces.Length];
            if (next.Length > 0 && next != face)
            {
                return next;
            }
        }

        return face;
    }

    private static (ArcadeSession Session, TrieDictionaryProvider Dictionary) Session(string modifier, params string[] words)
    {
        var dictionary = new TrieDictionaryProvider();
        dictionary.LoadWords(words);
        ArcadeSessionRules rules = ArcadeSessionTests.Level(timer: 60, spawns: [new(modifier, 1.0, 1)]);
        return (new ArcadeSession(rules, new BoardSeed(42), dictionary, new BoardSolver(dictionary, NullLogger<BoardSolver>.Instance)), dictionary);
    }
}
