// <copyright file="IntroCardTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Arcade;

using AwesomeAssertions;
using Baffleword.Core.Arcade;
using Xunit;

/// <summary>
/// The cards' data: every tile and weather event this build ships, Gold and Wildcard included, has an
/// intro card with its name, what it does, how to beat it and a preview; the text says the tuning's own numbers; the
/// mechanics a level brings are its tiles, what they leave, its weather and what that places; the cards a level calls
/// for are the unseen ones, each once, in order; and a broken card file is refused with every problem named.
/// </summary>
public sealed class IntroCardTests
{
    // States other tiles and the bosses put on the board, which their cards explain: lava's burning tile, a discharge's
    // stun, the Mole King's hole and the Fire Dragon's flames.
    private static readonly string[] _states = [BurningModifier.ModifierId, StunnedModifier.ModifierId, HoleModifier.ModifierId, FlamingModifier.ModifierId];

    [Fact]
    public void EveryShippedTileAndWeatherEvent_HasACompleteIntroCard()
    {
        IntroCardCatalog cards = IntroCardCatalog.Default;
        string[] mechanics =
        [
            .. ModifierCatalog.Default.All.Select(modifier => modifier.Id).Except(_states),
            .. Enum.GetValues<WeatherKind>().Select(WeatherKinds.IdOf),
        ];

        mechanics.Should().HaveCount(83);
        foreach (string id in mechanics)
        {
            cards.TryGet(id, out IntroCard? card).Should().BeTrue(id);
            card!.Name.Should().NotBeNullOrWhiteSpace();
            card.Does.Should().NotBeNullOrWhiteSpace();
            card.Tip.Should().NotBeNullOrWhiteSpace();
            card.Preview.Should().NotBeNullOrWhiteSpace();
            (card.Does + card.Tip).Should().NotContain("{", "every number is filled in");
        }

        cards.TryGet("flood", out IntroCard? flood).Should().BeTrue();
        flood!.Does.Should().Contain("every 12 seconds");
        flood.Tip.Should().Contain("5 letters");
    }

    [Fact]
    public void TheMechanicsALevelBrings_AreItsTiles_WhatTheyLeave_ItsWeather_AndWhatThatPlaces()
    {
        ArcadeMechanics.Of(
            [new(LavaModifier.ModifierId, 0.1, 2), new(BombModifier.ModifierId, 0.1, 1), new(FireOpalModifier.ModifierId, 0.1, 1)],
            [new(WeatherKind.Eruption, TimeSpan.FromSeconds(20)), new(WeatherKind.Thunderstorm, TimeSpan.FromSeconds(40)), new(WeatherKind.Eruption, TimeSpan.FromSeconds(60))])
            .Should().Equal("lava", "ash", "bomb", "opal", "eruption", "thunderstorm", "lightning");
        ArcadeMechanics.Of([], [new(WeatherKind.GoldenHour, TimeSpan.FromSeconds(20)), new(WeatherKind.Blizzard, TimeSpan.FromSeconds(40))])
            .Should().Equal("golden-hour", "coin", "blizzard", "frozen");
    }

    [Fact]
    public void ACardsText_SaysTheTuningsOwnNumbers()
    {
        IntroCardCatalog.Default.TryGet(ClockModifier.ModifierId, out IntroCard? clock).Should().BeTrue();
        IntroCardCatalog.Default.TryGet(VineModifier.ModifierId, out IntroCard? vine).Should().BeTrue();

        clock!.Does.Should().Contain("adds 5 seconds");
        vine!.Does.Should().Contain("every 8 seconds");

        ArcadeTuning slower = ArcadeTuning.Shipped with { Tiles = ArcadeTuning.Shipped.Tiles with { ClockTime = TimeSpan.FromSeconds(7.5) } };
        IntroCardCatalog.Parse(Json(Card("clock", "Adds {clockSeconds} seconds.")), slower).Cards.Single().Does.Should().Be("Adds 7.5 seconds.");
    }

    [Fact]
    public void TheCardsALevelCallsFor_AreTheUnseenOnes_EachOnce_InOrder()
    {
        IntroCardCatalog cards = IntroCardCatalog.Default;
        var seen = new HashSet<string>(StringComparer.Ordinal) { GoldModifier.ModifierId };

        IReadOnlyList<IntroCard> shown = cards.Unseen(["gold", "frozen", "unknown-tile", "clock", "frozen"], seen);

        shown.Select(card => card.Id).Should().Equal("frozen", "clock");
    }

    [Theory]
    [InlineData("""{ "schemaVersion": 2, "cards": [] }""", "schema version 2")]
    [InlineData("""{ "schemaVersion": 1, "cards": [{ "id": "frozen", "name": "Frozen", "does": "Ice.", "tip": "", "preview": "ice_shatter" }] }""", "Intro card 'frozen' needs an id, a name, what it does, a tip and a preview.")]
    [InlineData("""{ "schemaVersion": 1, "cards": [{ "id": "clock", "name": "Clock", "does": "Adds {clockMinutes}.", "tip": "Use it.", "preview": "clock_tick_loop" }] }""", "Intro card 'clock': '{clockMinutes}' names no tile number.")]
    [InlineData("""{ "schemaVersion": 1, "cards": [{ "id": "gem", "name": "Gem", "does": "A.", "tip": "B.", "preview": "gem" }, { "id": "gem", "name": "Gem", "does": "A.", "tip": "B.", "preview": "gem" }] }""", "Intro card 'gem' is listed twice.")]
    [InlineData("""{ "schemaVersion": 1, "cards": [{ "id": "gem", "name": "Gem", "does": "A.", "tip": "B.", "preview": "gem", "art": "x" }] }""", "not valid JSON")]
    public void ABrokenCardFile_IsRefused_NamingWhatIsWrong(string json, string expected)
    {
        Action load = () => IntroCardCatalog.Parse(json, ArcadeTuning.Shipped);

        load.Should().Throw<InvalidDataException>().Which.Message.Should().Contain(expected);
    }

    private static string Card(string id, string does) =>
        $$"""{ "id": "{{id}}", "name": "Card", "does": "{{does}}", "tip": "Tip.", "preview": "sheet" }""";

    private static string Json(params string[] cards) => $$"""{ "schemaVersion": 1, "cards": [{{string.Join(", ", cards)}}] }""";
}
