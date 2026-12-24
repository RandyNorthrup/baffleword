// <copyright file="SharedCodeFuzzTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Fuzzing;

using AwesomeAssertions;
using Baffleword.Core.Models;
using Baffleword.Core.Numeracy;
using Baffleword.Core.Random;
using Baffleword.Core.Setup;
using FsCheck;
using FsCheck.Fluent;
using Xunit;

/// <summary>Codes that players type, paste and send each other.</summary>
public sealed class SharedCodeFuzzTests
{
    private const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";

    private static readonly Gen<BoardCode> _boards =
        from board in Gen.Elements(Enum.GetValues<GameMode>())
        from variant in Gen.Elements(GameVariants.None, GameVariants.Numbers, GameVariants.Cipher)
        from seed in Fuzz.Seeds
        select new BoardCode(board, seed, variant);

    private static readonly Gen<MathBoardCode> _puzzles =
        from mode in Gen.Elements(Enum.GetValues<MathPuzzleMode>())
        from size in Gen.Choose(4, 6)
        from difficulty in Gen.Elements(Enum.GetValues<MathDifficulty>())
        from seed in Fuzz.Seeds
        select new MathBoardCode(mode, size, difficulty, MathPractice.None, seed);

    private static readonly Gen<MathBoardCode> _practice =
        from practice in Gen.Elements(MathPractice.Kids, MathPractice.MakeTen, MathPractice.AddToTwenty, MathPractice.TimesTables)
        from seed in Fuzz.Seeds
        select new MathBoardCode(practice == MathPractice.TimesTables ? MathPuzzleMode.MakeTheTarget : MathPuzzleMode.SumHunt, 4, MathDifficulty.Easy, practice, seed);

    private static readonly Gen<string?> _nearlyCodes = Gen.OneOf(
        Fuzz.AnyText,
        Gen.Elements((Alphabet + "abcxyzILOilou- _").ToCharArray()).ArrayOf().Select(letters => (string?)new string(letters)),
        Gen.Elements("M1", "SE", "S4EN", "T4ET", "W6HN", "N4", "C6", "-", "0000000000000", "ZZZZZZZZZZZZZ", "0", " ").ArrayOf().Select(parts => (string?)string.Concat(parts)));

    [Fact]
    public void EveryBoardCode_ReadsBackAsTheSameBoard_HoweverItIsTyped() => Fuzz.Check(_boards, code =>
    {
        BoardCode.Parse(code.Text).Should().Be(code);
        BoardCode.Parse(code.Text.Replace("-", string.Empty, StringComparison.Ordinal).ToLowerCase()).Should().Be(code);
    });

    [Fact]
    public void ABoardCodeWithOneWrongCharacter_IsNeverAnotherBoard()
    {
        Gen<string> typos =
            from code in _boards
            let letters = code.Text.Replace("-", string.Empty, StringComparison.Ordinal)
            from place in Gen.Choose(0, BoardCode.SymbolCount - 1)
            from step in Gen.Choose(1, Alphabet.Length - 1)
            let wrong = Alphabet[(Alphabet.IndexOf(letters[place], StringComparison.Ordinal) + step) % Alphabet.Length]
            select $"{letters[..place]}{wrong}{letters[(place + 1)..]}";

        Fuzz.Check(typos, typo => BoardCode.Check(typo).Code.Should().BeNull());
    }

    [Fact]
    public void EveryMathCode_ReadsBackAsTheSamePuzzle() => Fuzz.Check(Gen.OneOf(_puzzles, _practice), code =>
    {
        MathBoardCode.TryParse($" {code} ".ToLowerCase(), out MathBoardCode? read).Should().BeTrue();
        read.Should().Be(code);
    });

    [Fact]
    public void AnyOtherText_IsRefusedOrReadAsACodeTheGameWrites() => Fuzz.Check(
        _nearlyCodes,
        text =>
        {
            if (BoardCode.TryParse(text, out BoardCode board))
            {
                BoardCode.Parse(board.Text).Should().Be(board);
            }

            if (BoardSeed.TryParse(text, out BoardSeed seed))
            {
                BoardSeed.Parse(seed.Code).Should().Be(seed);
            }

            if (MathBoardCode.TryParse(text, out MathBoardCode? puzzle))
            {
                MathBoardCode.TryParse(puzzle.ToString(), out MathBoardCode? again).Should().BeTrue();
                again.Should().Be(puzzle);
            }
        },
        runs: 5000);
}
