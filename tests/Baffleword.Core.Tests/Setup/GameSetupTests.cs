// <copyright file="GameSetupTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Setup;

using System.Reflection;
using AwesomeAssertions;
using Baffleword.Core.Daily;
using Baffleword.Core.Models;
using Baffleword.Core.Random;
using Baffleword.Core.Setup;
using Xunit;

/// <summary>
/// The setup model: the Tournament factory reproduces the legacy mode configuration, keys are canonical, and invalid
/// setups are refused with a clear message.
/// </summary>
public sealed class GameSetupTests
{
    private static readonly BoardSeed _seed = new(42UL);

    public static TheoryData<GameVariants, string> EveryVariantsKey => new()
    {
        { GameVariants.None, string.Empty },
        { GameVariants.Numbers, "Numbers" },
        { GameVariants.Cipher, "Cipher" },
        { GameVariants.Seeded, "Seeded" },
        { GameVariants.Numbers | GameVariants.Cipher, "Cipher,Numbers" },
        { GameVariants.Numbers | GameVariants.Seeded, "Numbers,Seeded" },
        { GameVariants.Cipher | GameVariants.Seeded, "Cipher,Seeded" },
        { GameVariants.Numbers | GameVariants.Cipher | GameVariants.Seeded, "Cipher,Numbers,Seeded" },
    };

    [Theory]
    [InlineData(GameMode.Standard)]
    [InlineData(GameMode.BigBoard)]
    [InlineData(GameMode.SuperBoard)]
    public void Tournament_ReproducesTheLegacyModeConfigExactly(GameMode board)
    {
        GameModeConfig legacy = GameModeConfig.ForMode(board);

        GameSetup setup = FluentActions.Invoking(() => GameSetup.Tournament(board))
            .Should().NotThrow("the Tournament factory must build a setup with the board's official rules").Subject;

        setup.Board.Should().Be(board);
        setup.Style.Should().Be(PlayStyle.Tournament);
        setup.Variants.Should().Be(GameVariants.None);
        setup.BoardSeed.Should().BeNull("Tournament boards are random");
        setup.TimerDuration.Should().Be(TimeSpan.FromSeconds(legacy.DefaultTimerSeconds), "the timer is the mode's official timer");
        setup.MinimumWordLength.Should().Be(legacy.MinWordLength, "the minimum length is the mode's official one");
        setup.PlayStyleKey.Should().Be("Tournament");
        setup.VariantsKey.Should().BeEmpty();
    }

    [Theory]
    [InlineData(GameMode.Standard, 180, 3)]
    [InlineData(GameMode.BigBoard, 180, 4)]
    [InlineData(GameMode.SuperBoard, 240, 4)]
    public void Tournament_KeepsTheShippedRules(GameMode board, int timerSeconds, int minimumWordLength)
    {
        // The values the game shipped with, pinned independently of GameModeConfig.
        GameSetup setup = GameSetup.Tournament(board);

        setup.TimerDuration.Should().Be(TimeSpan.FromSeconds(timerSeconds));
        setup.MinimumWordLength.Should().Be(minimumWordLength);
    }

    [Fact]
    public void Tournament_ForTheSameBoard_IsEqual()
    {
        GameSetup.Tournament(GameMode.BigBoard).Should().Be(GameSetup.Tournament(GameMode.BigBoard));
        GameSetup.Tournament(GameMode.BigBoard).Should().NotBe(GameSetup.Tournament(GameMode.Standard));
    }

    [Fact]
    public void TournamentWithSeed_IsSeededWithTheOfficialRules()
    {
        GameSetup setup = GameSetup.Tournament(GameMode.SuperBoard, _seed);

        setup.Style.Should().Be(PlayStyle.Tournament);
        setup.Variants.Should().Be(GameVariants.Seeded);
        setup.BoardSeed.Should().Be(_seed);
        setup.TimerDuration.Should().Be(GameSetup.Tournament(GameMode.SuperBoard).TimerDuration);
        setup.MinimumWordLength.Should().Be(GameSetup.Tournament(GameMode.SuperBoard).MinimumWordLength);
        setup.VariantsKey.Should().Be("Seeded");
        setup.Should().NotBe(GameSetup.Tournament(GameMode.SuperBoard, new BoardSeed(43UL)));
    }

    [Fact]
    public void Setup_IsImmutable()
    {
        typeof(GameSetup).GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Should().OnlyContain(property => property.SetMethod == null, "a setup never changes once created");
    }

    [Theory]
    [InlineData(GameMode.Standard)]
    [InlineData(GameMode.BigBoard)]
    [InlineData(GameMode.SuperBoard)]
    public void ForRules_WithTheOfficialRules_IsTheTournamentSetup(GameMode board)
    {
        GameSetup tournament = GameSetup.Tournament(board);

        GameSetup.ForRules(board, tournament.TimerDuration!.Value, tournament.MinimumWordLength).Should().Be(tournament);
    }

    [Fact]
    public void ForRules_WithOtherRules_IsACustomSetupWithThoseRules()
    {
        GameSetup setup = GameSetup.ForRules(GameMode.BigBoard, TimeSpan.FromMinutes(5), 3);

        setup.Style.Should().Be(PlayStyle.Custom);
        setup.Board.Should().Be(GameMode.BigBoard);
        setup.TimerDuration.Should().Be(TimeSpan.FromMinutes(5));
        setup.MinimumWordLength.Should().Be(3);
        setup.Variants.Should().Be(GameVariants.None);
        setup.BoardSeed.Should().BeNull();
    }

    [Theory]
    [MemberData(nameof(EveryVariantsKey))]
    public void VariantsKey_IsTheSortedCommaSeparatedFlagNames(GameVariants variants, string expected)
    {
        GameSetup.FormatVariantsKey(variants).Should().Be(expected);
    }

    [Fact]
    public void VariantsKey_ListsNamesInOrdinalOrder_NotDeclarationOrder()
    {
        // Numbers is declared first, but the key sorts by name. Enum.ToString would give "Numbers, Cipher, Seeded".
        const GameVariants AllVariants = GameVariants.Numbers | GameVariants.Cipher | GameVariants.Seeded;

        string key = GameSetup.FormatVariantsKey(AllVariants);

        key.Should().Be("Cipher,Numbers,Seeded", "the key sorts variant names ordinally, whatever order they are declared in");
        key.Split(',').Should().BeInAscendingOrder(StringComparer.Ordinal);
        key.Should().NotContain(" ");
    }

    [Fact]
    public void VariantsKey_OfASetup_UsesTheCanonicalKey()
    {
        var setup = new GameSetup(GameMode.Standard, PlayStyle.Custom, GameVariants.Seeded | GameVariants.Cipher, _seed, TimeSpan.FromMinutes(3), 3);

        setup.VariantsKey.Should().Be("Cipher,Seeded");
    }

    [Theory]
    [MemberData(nameof(EveryVariantsKey))]
    public void TryParseVariantsKey_ReadsEveryCanonicalKeyBack(GameVariants variants, string key)
    {
        GameSetup.TryParseVariantsKey(key, out GameVariants parsed).Should().BeTrue();
        parsed.Should().Be(variants);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Seeded,Cipher")]
    [InlineData("Cipher, Seeded")]
    [InlineData("cipher")]
    [InlineData("Cipher,Cipher")]
    [InlineData("Cipher,")]
    [InlineData(",")]
    [InlineData("None")]
    [InlineData("Bogus")]
    [InlineData("4")]
    public void TryParseVariantsKey_RejectsAnythingButTheCanonicalKey(string? key)
    {
        GameSetup.TryParseVariantsKey(key, out GameVariants parsed).Should().BeFalse();
        parsed.Should().Be(GameVariants.None);
    }

    [Fact]
    public void FormatVariantsKey_WithAnUnknownFlag_Throws()
    {
        Action act = () => GameSetup.FormatVariantsKey((GameVariants)64);

        act.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("variants");
    }

    [Theory]
    [InlineData(PlayStyle.Tournament, "Tournament")]
    [InlineData(PlayStyle.Casual, "Casual")]
    [InlineData(PlayStyle.Custom, "Custom")]
    [InlineData(PlayStyle.Daily, "Daily")]
    [InlineData(PlayStyle.Arcade, "Arcade")]
    public void PlayStyleKey_IsTheMemberName_AndReadsBack(PlayStyle style, string key)
    {
        GameSetup.FormatPlayStyleKey(style).Should().Be(key);
        GameSetup.TryParsePlayStyleKey(key, out PlayStyle parsed).Should().BeTrue();
        parsed.Should().Be(style);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("tournament")]
    [InlineData(" Tournament")]
    [InlineData("0")]
    [InlineData("9")]
    [InlineData("Tournament,Casual")]
    public void TryParsePlayStyleKey_RejectsAnythingButAMemberName(string? key)
    {
        GameSetup.TryParsePlayStyleKey(key, out _).Should().BeFalse();
    }

    [Fact]
    public void Constructor_WithAnUnknownBoard_Throws()
    {
        Action act = () => _ = new GameSetup((GameMode)9, PlayStyle.Custom, GameVariants.None, null, TimeSpan.FromMinutes(3), 3);

        act.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("board").WithMessage("Unknown board.*");
    }

    [Fact]
    public void Constructor_WithAnUnknownPlayStyle_Throws()
    {
        Action act = () => _ = new GameSetup(GameMode.Standard, (PlayStyle)9, GameVariants.None, null, TimeSpan.FromMinutes(3), 3);

        act.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("style").WithMessage("Unknown play style.*");
    }

    [Fact]
    public void Constructor_WithAnUnknownVariant_Throws()
    {
        Action act = () => _ = new GameSetup(GameMode.Standard, PlayStyle.Custom, (GameVariants)8, null, TimeSpan.FromMinutes(3), 3);

        act.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("variants").WithMessage("Unknown variant flags.*");
    }

    [Theory]
    [InlineData(GameMode.Standard, 2)]
    [InlineData(GameMode.Standard, 17)]
    [InlineData(GameMode.SuperBoard, 37)]
    public void Constructor_WithAMinimumLengthOutOfRange_SaysTheRange(GameMode board, int minimumWordLength)
    {
        int dice = GameModeConfig.ForMode(board).GridSize * GameModeConfig.ForMode(board).GridSize;

        Action act = () => _ = new GameSetup(board, PlayStyle.Custom, GameVariants.None, null, TimeSpan.FromMinutes(3), minimumWordLength);

        act.Should().Throw<ArgumentOutOfRangeException>()
            .WithParameterName(nameof(minimumWordLength))
            .WithMessage($"The minimum word length must be from 3 to {dice}, the number of dice on the {board} board.*");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-30)]
    public void Constructor_WithANonPositiveTimer_Throws(int seconds)
    {
        Action act = () => _ = new GameSetup(GameMode.Standard, PlayStyle.Custom, GameVariants.None, null, TimeSpan.FromSeconds(seconds), 3);

        act.Should().Throw<ArgumentOutOfRangeException>()
            .WithParameterName("timerDuration")
            .WithMessage("A timed round needs a timer longer than zero.*");
    }

    [Fact]
    public void Constructor_Untimed_IsAllowedOutsideTournament()
    {
        var casual = new GameSetup(GameMode.Standard, PlayStyle.Casual, GameVariants.None, null, null, 3);

        casual.TimerDuration.Should().BeNull();
    }

    [Fact]
    public void Constructor_SeededWithoutASeed_Throws()
    {
        Action act = () => _ = new GameSetup(GameMode.Standard, PlayStyle.Custom, GameVariants.Seeded, null, TimeSpan.FromMinutes(3), 3);

        act.Should().Throw<ArgumentException>().WithParameterName("boardSeed").WithMessage("The Seeded variant needs a board seed.*");
    }

    [Theory]
    [InlineData(PlayStyle.Tournament)]
    [InlineData(PlayStyle.Custom)]
    [InlineData(PlayStyle.Casual)]
    public void Constructor_ASeedWithoutTheSeededVariant_Throws(PlayStyle style)
    {
        // Otherwise a known board could be played into an unseeded high-score table.
        GameSetup official = GameSetup.Tournament(GameMode.Standard);

        Action act = () => _ = new GameSetup(GameMode.Standard, style, GameVariants.None, _seed, official.TimerDuration, official.MinimumWordLength);

        act.Should().Throw<ArgumentException>().WithParameterName("boardSeed").WithMessage("A board seed needs the Seeded variant*");
    }

    [Fact]
    public void Constructor_DailyWithItsDatesSeed_IsAllowed_WithoutTheSeededVariant()
    {
        var date = new DateOnly(2026, 10, 20);
        BoardSeed seed = DailySeed.For(date, GameMode.Standard);

        var daily = new GameSetup(GameMode.Standard, PlayStyle.Daily, GameVariants.None, seed, TimeSpan.FromMinutes(3), 3, dailyDate: date);

        daily.Should().Be(GameSetup.Daily(GameMode.Standard, date));
        daily.BoardSeed.Should().Be(seed);
        daily.IsSeeded.Should().BeFalse("a Daily's seed comes from its date, not a shared code");
    }

    [Fact]
    public void Constructor_TournamentWithAnotherTimer_SaysTheOfficialTimer()
    {
        Action act = () => _ = new GameSetup(GameMode.SuperBoard, PlayStyle.Tournament, GameVariants.None, null, TimeSpan.FromMinutes(3), 4);

        act.Should().Throw<ArgumentException>()
            .WithParameterName("timerDuration")
            .WithMessage("A Tournament round on the SuperBoard board uses the official 4:00 timer, not 3:00. Use the Custom play style for other timers.*");
    }

    [Fact]
    public void Constructor_TournamentUntimed_SaysTheOfficialTimer()
    {
        Action act = () => _ = new GameSetup(GameMode.Standard, PlayStyle.Tournament, GameVariants.None, null, null, 3);

        act.Should().Throw<ArgumentException>()
            .WithParameterName("timerDuration")
            .WithMessage("*official 3:00 timer, not no timer*");
    }

    [Fact]
    public void Constructor_TournamentWithAnotherMinimumLength_SaysTheOfficialLength()
    {
        Action act = () => _ = new GameSetup(GameMode.BigBoard, PlayStyle.Tournament, GameVariants.None, null, TimeSpan.FromMinutes(3), 3);

        act.Should().Throw<ArgumentException>()
            .WithParameterName("minimumWordLength")
            .WithMessage("A Tournament round on the BigBoard board counts words of 4 or more letters, not 3.*");
    }

    [Fact]
    public void Tournament_WithAnUnknownBoard_Throws()
    {
        Action act = () => GameSetup.Tournament((GameMode)9);

        act.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("board");
    }
}
