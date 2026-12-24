// <copyright file="GameSetupJsonTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Setup;

using AwesomeAssertions;
using Baffleword.Core.Models;
using Baffleword.Core.Random;
using Baffleword.Core.Setup;
using Xunit;

/// <summary>
/// The saved form of a setup (the player's last setup): a fixed, versioned JSON object that round-trips exactly and
/// refuses anything it does not recognize.
/// </summary>
public sealed class GameSetupJsonTests
{
    private static readonly GameSetup[] _setups =
    [
        GameSetup.Tournament(GameMode.Standard),
        GameSetup.Tournament(GameMode.BigBoard),
        GameSetup.Tournament(GameMode.SuperBoard),
        GameSetup.Tournament(GameMode.BigBoard, new BoardSeed(0xB53DE17701868443UL)),
        GameSetup.Custom(GameMode.Standard, TimeSpan.FromMinutes(5), 4, hintsEnabled: true),
        GameSetup.Custom(GameMode.SuperBoard, timerDuration: null, 5, hintsEnabled: false),
        GameSetup.Casual(GameMode.BigBoard),
        GameSetup.Tournament(GameMode.Standard, GameVariants.Numbers),
        GameSetup.Tournament(GameMode.SuperBoard, new BoardSeed(0x1234UL), GameVariants.Cipher),
        GameSetup.Custom(GameMode.SuperBoard, timerDuration: null, 4, hintsEnabled: true, GameVariants.Cipher),
        GameSetup.Daily(GameMode.Standard, new DateOnly(2026, 10, 20)),
        GameSetup.Daily(GameMode.SuperBoard, new DateOnly(2028, 2, 29)),
        GameSetup.Practice(GameMode.BigBoard, new BoardSeed(7UL)),
    ];

    [Fact]
    public void ToJson_ThenTryParse_GivesAnEqualSetup()
    {
        foreach (GameSetup setup in _setups)
        {
            string json = GameSetupJson.ToJson(setup);

            GameSetupJson.TryParse(json, out GameSetup? parsed).Should().BeTrue(json);
            parsed.Should().Be(setup, json);
        }
    }

    [Fact]
    public void ToJson_WritesTheDocumentedFormat()
    {
        GameSetupJson.ToJson(GameSetup.Tournament(GameMode.BigBoard)).Should().Be(
            """{"version":3,"board":"BigBoard","style":"Tournament","variants":"","seed":null,"timerSeconds":180,"minimumWordLength":4,"hints":false,"date":null}""");
        GameSetupJson.ToJson(GameSetup.Tournament(GameMode.Standard, new BoardSeed(42UL))).Should().Be(
            """{"version":3,"board":"Standard","style":"Tournament","variants":"Seeded","seed":"000000000001A","timerSeconds":180,"minimumWordLength":3,"hints":false,"date":null}""");
        GameSetupJson.ToJson(GameSetup.Casual(GameMode.Standard)).Should().Be(
            """{"version":3,"board":"Standard","style":"Casual","variants":"","seed":null,"timerSeconds":null,"minimumWordLength":3,"hints":true,"date":null}""");
        GameSetupJson.ToJson(GameSetup.Custom(GameMode.SuperBoard, TimeSpan.FromMinutes(10), 5, hintsEnabled: false)).Should().Be(
            """{"version":3,"board":"SuperBoard","style":"Custom","variants":"","seed":null,"timerSeconds":600,"minimumWordLength":5,"hints":false,"date":null}""");
        GameSetup daily = GameSetup.Daily(GameMode.Standard, new DateOnly(2026, 10, 20));
        GameSetupJson.ToJson(daily).Should().Be(
            $$"""{"version":3,"board":"Standard","style":"Daily","variants":"","seed":"{{daily.BoardSeed!.Value.Code}}","timerSeconds":180,"minimumWordLength":3,"hints":false,"date":"2026-10-20"}""");
        GameSetupJson.ToJson(GameSetup.Practice(GameMode.BigBoard, new BoardSeed(42UL))).Should().Be(
            """{"version":3,"board":"BigBoard","style":"Practice","variants":"Seeded","seed":"000000000001A","timerSeconds":180,"minimumWordLength":4,"hints":false,"date":null}""");
    }

    [Fact]
    public void TryParse_ReadsVersionOne_WithHintsOnForCasualOnly()
    {
        // M2 saved the last setup in format version 1, before hints existed.
        GameSetupJson.TryParse(
                """{"version":1,"board":"BigBoard","style":"Tournament","variants":"","seed":null,"timerSeconds":180,"minimumWordLength":4}""",
                out GameSetup? tournament)
            .Should().BeTrue();
        GameSetupJson.TryParse(
                """{"version":1,"board":"Standard","style":"Casual","variants":"","seed":null,"timerSeconds":null,"minimumWordLength":3}""",
                out GameSetup? casual)
            .Should().BeTrue();
        GameSetupJson.TryParse(
                """{"version":1,"board":"Standard","style":"Custom","variants":"","seed":null,"timerSeconds":300,"minimumWordLength":4}""",
                out GameSetup? custom)
            .Should().BeTrue();

        tournament.Should().Be(GameSetup.Tournament(GameMode.BigBoard));
        casual.Should().Be(GameSetup.Casual(GameMode.Standard));
        custom.Should().Be(GameSetup.Custom(GameMode.Standard, TimeSpan.FromMinutes(5), 4, hintsEnabled: false));
    }

    [Fact]
    public void TryParse_ReadsVersionTwo_AsASetupWithNoDate()
    {
        // M3 saved the last setup in format version 2, before Daily existed: no setup had a date.
        GameSetupJson.TryParse(
                """{"version":2,"board":"SuperBoard","style":"Custom","variants":"","seed":null,"timerSeconds":600,"minimumWordLength":5,"hints":true}""",
                out GameSetup? custom)
            .Should().BeTrue();

        custom.Should().Be(GameSetup.Custom(GameMode.SuperBoard, TimeSpan.FromMinutes(10), 5, hintsEnabled: true));
        custom!.DailyDate.Should().BeNull();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("\"Standard\"")]
    [InlineData("""{"version":3,"board":"Standard","style":"Tournament","variants":"","seed":null,"timerSeconds":180,"minimumWordLength":3,"hints":false}""")]
    [InlineData("""{"version":4,"board":"Standard","style":"Tournament","variants":"","seed":null,"timerSeconds":180,"minimumWordLength":3,"hints":false,"date":null}""")]
    [InlineData("""{"version":3,"board":"Standard","style":"Tournament","variants":"","seed":null,"timerSeconds":180,"minimumWordLength":3,"hints":false,"date":"2026-10-20"}""")]
    [InlineData("""{"version":3,"board":"Standard","style":"Daily","variants":"","seed":null,"timerSeconds":180,"minimumWordLength":3,"hints":false,"date":"2026-10-20"}""")]
    [InlineData("""{"version":3,"board":"Standard","style":"Daily","variants":"","seed":"000000000001A","timerSeconds":180,"minimumWordLength":3,"hints":false,"date":"2026-10-20"}""")]
    [InlineData("""{"version":3,"board":"Standard","style":"Daily","variants":"","seed":"000000000001A","timerSeconds":180,"minimumWordLength":3,"hints":false,"date":"20/10/2026"}""")]
    [InlineData("""{"version":3,"board":"Standard","style":"Daily","variants":"","seed":"000000000001A","timerSeconds":180,"minimumWordLength":3,"hints":false,"date":20261020}""")]
    [InlineData("""{"version":3,"board":"BigBoard","style":"Practice","variants":"","seed":null,"timerSeconds":180,"minimumWordLength":4,"hints":false,"date":null}""")]
    [InlineData("""{"version":0,"board":"Standard","style":"Tournament","variants":"","seed":null,"timerSeconds":180,"minimumWordLength":3}""")]
    [InlineData("""{"version":2,"board":"Standard","style":"Tournament","variants":"","seed":null,"timerSeconds":180,"minimumWordLength":3}""")]
    [InlineData("""{"version":2,"board":"Standard","style":"Tournament","variants":"","seed":null,"timerSeconds":180,"minimumWordLength":3,"hints":"no"}""")]
    [InlineData("""{"version":2,"board":"Standard","style":"Tournament","variants":"","seed":null,"timerSeconds":180,"minimumWordLength":3,"hints":true}""")]
    [InlineData("""{"version":2,"board":"Standard","style":"Custom","variants":"","seed":null,"timerSeconds":90,"minimumWordLength":3,"hints":true}""")]
    [InlineData("""{"version":2,"board":"Standard","style":"Custom","variants":"","seed":null,"timerSeconds":180,"minimumWordLength":6,"hints":true}""")]
    [InlineData("""{"version":2,"board":"Standard","style":"Casual","variants":"","seed":null,"timerSeconds":180,"minimumWordLength":3,"hints":true}""")]
    [InlineData("""{"board":"Standard","style":"Tournament","variants":"","seed":null,"timerSeconds":180,"minimumWordLength":3}""")]
    [InlineData("""{"version":1,"board":"Huge","style":"Tournament","variants":"","seed":null,"timerSeconds":180,"minimumWordLength":3}""")]
    [InlineData("""{"version":1,"board":"1","style":"Tournament","variants":"","seed":null,"timerSeconds":180,"minimumWordLength":4}""")]
    [InlineData("""{"version":1,"board":"Standard","style":"Ranked","variants":"","seed":null,"timerSeconds":180,"minimumWordLength":3}""")]
    [InlineData("""{"version":1,"board":"Standard","style":"Tournament","variants":"Seeded,Cipher","seed":"000000000001A","timerSeconds":180,"minimumWordLength":3}""")]
    [InlineData("""{"version":1,"board":"Standard","style":"Tournament","variants":"Seeded","seed":"NOT-A-CODE","timerSeconds":180,"minimumWordLength":3}""")]
    [InlineData("""{"version":1,"board":"Standard","style":"Tournament","variants":"","timerSeconds":180,"minimumWordLength":3}""")]
    [InlineData("""{"version":1,"board":"Standard","style":"Tournament","variants":"","seed":null,"timerSeconds":"180","minimumWordLength":3}""")]
    [InlineData("""{"version":1,"board":"Standard","style":"Tournament","variants":"","seed":null,"timerSeconds":1e300,"minimumWordLength":3}""")]
    [InlineData("""{"version":1,"board":"Standard","style":"Custom","variants":"","seed":null,"timerSeconds":-5,"minimumWordLength":3}""")]
    [InlineData("""{"version":1,"board":"Standard","style":"Tournament","variants":"","seed":null,"timerSeconds":60,"minimumWordLength":3}""")]
    [InlineData("""{"version":1,"board":"Standard","style":"Tournament","variants":"","seed":null,"timerSeconds":180,"minimumWordLength":3.5}""")]
    public void TryParse_RejectsAnythingThatIsNotAValidSetup(string? json)
    {
        GameSetupJson.TryParse(json, out GameSetup? setup).Should().BeFalse();
        setup.Should().BeNull();
    }

    [Fact]
    public void ToJson_WithNull_Throws()
    {
        Action act = () => GameSetupJson.ToJson(null!);

        act.Should().Throw<ArgumentNullException>();
    }
}
