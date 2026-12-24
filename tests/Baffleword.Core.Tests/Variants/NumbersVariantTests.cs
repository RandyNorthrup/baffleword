// <copyright file="NumbersVariantTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Variants;

using AwesomeAssertions;
using Baffleword.Core.Models;
using Baffleword.Core.Variants;
using Xunit;

/// <summary>
/// The Numbers mapping: A = 1 to Z = 26, fixed. A two-letter die shows both numbers joined by a middle dot, a traced
/// word shows each tile's numbers, and a found word is spelled letter by letter.
/// </summary>
public sealed class NumbersVariantTests
{
    public static TheoryData<string, string> TwoLetterDice => new()
    {
        { "TH", "20·8" },
        { "IN", "9·14" },
        { "ER", "5·18" },
        { "HE", "8·5" },
        { "AN", "1·14" },
        { "QU", "17·21" },
    };

    [Fact]
    public void EveryLetter_IsItsPlaceInTheAlphabet_InEitherCase()
    {
        const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
        for (int i = 0; i < Alphabet.Length; i++)
        {
            NumbersVariant.NumberOf(Alphabet[i]).Should().Be(i + 1, $"{Alphabet[i]} is letter {i + 1}");
            NumbersVariant.NumberOf(char.ToLowerInvariant(Alphabet[i])).Should().Be(i + 1);
        }

        NumbersVariant.NumberOf('A').Should().Be(NumbersVariant.FirstNumber);
        NumbersVariant.NumberOf('Z').Should().Be(NumbersVariant.LastNumber);
    }

    [Theory]
    [InlineData('1')]
    [InlineData('-')]
    [InlineData(' ')]
    [InlineData('É')]
    public void AnythingButALetter_HasNoNumber(char character)
    {
        Action act = () => NumbersVariant.NumberOf(character);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Theory]
    [MemberData(nameof(TwoLetterDice))]
    public void ATwoLetterDie_ShowsBothNumbers_JoinedByAMiddleDot(string face, string shown)
    {
        NumbersVariant.FaceText(face).Should().Be(shown);
        NumbersVariant.FaceText(new string([.. face.Select(char.ToLowerInvariant)])).Should().Be(shown, "a tile's case never matters");
    }

    [Fact]
    public void EveryFaceOfEveryDie_OnEveryBoard_ShowsItsLettersNumbers()
    {
        // Each face reads back: split at the dots, every number names the face's letter in order.
        foreach (GameMode board in Enum.GetValues<GameMode>())
        {
            foreach (string face in GameModeConfig.ForMode(board).Dice.SelectMany(die => die.Faces).Distinct(StringComparer.Ordinal))
            {
                string shown = NumbersVariant.FaceText(face);
                if (face.Length == 0)
                {
                    shown.Should().BeEmpty("a blocked face shows nothing");
                    continue;
                }

                string[] numbers = shown.Split(NumbersVariant.LetterSeparator);
                numbers.Should().HaveCount(face.Length, $"{face} shows one number per letter");
                string readBack = string.Concat(numbers.Select(n => (char)('A' + int.Parse(n, System.Globalization.CultureInfo.InvariantCulture) - 1)));
                readBack.Should().Be(face, $"{shown} reads back as {face}");
                shown.Should().NotContain(" ", "a tile's numbers never have spaces");
            }
        }
    }

    [Fact]
    public void AWordBeingTraced_ShowsEachTilesNumbers_KeepingATwoLetterTileTogether()
    {
        NumbersVariant.TraceText(["TH", "E", "N"]).Should().Be("20·8 5 14");
        NumbersVariant.TraceText(["QU", "I", "T"]).Should().Be("17·21 9 20");
        NumbersVariant.TraceText(["S", "T", "A", "R"]).Should().Be("19 20 1 18");
        NumbersVariant.TraceText([]).Should().BeEmpty();
    }

    [Fact]
    public void AFoundWord_IsSpelledLetterByLetter()
    {
        NumbersVariant.Spell("THEN").Should().Be("20 8 5 14");
        NumbersVariant.Spell("QUEST").Should().Be("17 21 5 19 20");
        NumbersVariant.Spell("zebra").Should().Be("26 5 2 18 1");
        NumbersVariant.Spell(string.Empty).Should().BeEmpty();
    }
}
