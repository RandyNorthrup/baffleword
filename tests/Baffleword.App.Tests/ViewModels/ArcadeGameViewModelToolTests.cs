// <copyright file="ArcadeGameViewModelToolTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.ViewModels;

using AwesomeAssertions;
using Baffleword.App.ViewModels;
using Baffleword.Audio;
using Baffleword.Core.Arcade;
using Moq;
using Xunit;

/// <summary>
/// The worlds' own tools in play: each says what it did as it is used, says why when there is nothing for it, and is
/// kept in the bank when it did nothing. The Lantern also lights a board an eclipse or a power surge darkened, and a
/// trace over buried sand digs it.
/// </summary>
public sealed class ArcadeGameViewModelToolTests
{
    [Theory]
    [InlineData("shield", "No dragon or meteors to guard against here")]
    [InlineData("remote", "No Retro TV needs retuning")]
    [InlineData("brace", "No earthquake is approaching")]
    [InlineData("vacuum", "No sand or fog to clear")]
    [InlineData("torch", "No ice to melt")]
    [InlineData("shears", "No vines to cut")]
    [InlineData("defuse", "No bombs to defuse")]
    [InlineData("pump", "No water to drain")]
    [InlineData("hammer", "No Ash, stone or ice to smash")]
    [InlineData("hint", "No word is left to hint")]
    public async Task ATool_WithNothingToDo_SaysWhy_AndIsKept(string id, string says)
    {
        (ArcadeTestHost host, ArcadeGameViewModel game) = await GameAsync("[]", id);
        using (game)
        {
            Use(game);

            (game.FeedbackText, game.IsFeedbackBad).Should().Be((says, true));
            host.Economy.Bank.CountOf(id).Should().Be(2);
        }
    }

    [Theory]
    [InlineData("wild", "No plain tile to make wild")]
    [InlineData("lightning-rod", "No plain tile for the storm")]
    public async Task ATargetedTool_WithNoTileToTake_SaysWhy_AndPicksNothing(string id, string says)
    {
        const string Spawns = """[{ "modifier": "gold", "chance": 1, "maximum": 16 }]""";
        (ArcadeTestHost host, ArcadeGameViewModel game) = await GameAsync(Spawns, id);
        using (game)
        {
            Use(game);

            (game.FeedbackText, game.Targeting.IsActive).Should().Be((says, false));
            host.Economy.Bank.CountOf(id).Should().Be(2);
        }
    }

    [Theory]
    [InlineData("lantern", "[]", "Lantern lit · hidden letters revealed", "The Lantern is already lit")]
    [InlineData("anchor", "[]", "Anchor: the board holds still for 20 s", "The board is already anchored")]
    [InlineData("shield", """[{ "event": "meteor-shower", "at": 40 }]""", "Shield ready · guards one breath or Meteor Shower", "A Shield is already up")]
    [InlineData("clock-freeze", "[]", "Clock frozen for 10 s", "The clock is already frozen")]
    [InlineData("slow-mo", "[]", "Slow-mo: the clock runs at half speed for 15 s", "Slow-mo is already on")]
    public async Task ATool_UsedTwice_IsRefusedTheSecondTime_ByItsOwnName(string id, string weather, string first, string second)
    {
        (ArcadeTestHost host, ArcadeGameViewModel game) = await GameAsync("[]", id, weather);
        using (game)
        {
            Use(game);
            string used = game.FeedbackText;
            Use(game);

            used.Should().Be(first);
            (game.FeedbackText, game.IsFeedbackBad).Should().Be((second, true));
            host.Economy.Bank.CountOf(id).Should().Be(1, "the second one did nothing");
        }
    }

    [Theory]
    [InlineData("brace", "[]", """[{ "event": "earthquake", "at": 20 }]""", "Board braced · earthquake stopped", SoundEffect.AnchorHold)]
    [InlineData("vacuum", """[{ "modifier": "fog", "chance": 1, "maximum": 2 }]""", "[]", "Vacuum cleared the sand and fog", SoundEffect.WindGust)]
    public async Task AWorldsTool_DoesItsWork_AndSaysSo(string id, string spawns, string weather, string says, SoundEffect sound)
    {
        (ArcadeTestHost host, ArcadeGameViewModel game) = await GameAsync(spawns, id, weather);
        using (game)
        {
            Use(game);

            (game.FeedbackText, game.IsFeedbackGood).Should().Be((says, true));
            host.Sounds.Verify(sounds => sounds.Play(sound), Times.AtLeastOnce());
            host.Economy.Bank.CountOf(id).Should().Be(1);
            game.Tiles.Should().NotContain(tile => tile.ModifierId == "fog");
        }
    }

    [Fact]
    public async Task TheRemote_TurnsEveryTelevisionLive()
    {
        (ArcadeTestHost host, ArcadeGameViewModel game) = await GameAsync("""[{ "modifier": "retro-tv", "chance": 1, "maximum": 2 }]""", "remote");
        using (game)
        {
            // Left alone, the sets change channel.
            for (int i = 0; i < 40 && game.Session!.Board.Positions.All(square => game.Session.Board.TileAt(square).ModifierState.Charges % 3 == 0); i++)
            {
                await host.PlayForAsync(game, TimeSpan.FromSeconds(1));
            }

            Use(game);

            game.FeedbackText.Should().Be("Every Retro TV is LIVE");
            game.Session!.Board.Positions.Select(square => game.Session.Board.TileAt(square)).Where(tile => tile.Has("retro-tv"))
                .Should().NotBeEmpty().And.OnlyContain(tile => tile.ModifierState.Charges % 3 == 0);
        }
    }

    [Theory]
    [InlineData("eclipse", 7)]
    [InlineData("power-surge", 16)]
    public async Task ADarkenedBoard_IsLitAgainByTheLantern(string weather, int fewestDark)
    {
        (ArcadeTestHost host, ArcadeGameViewModel game) = await GameAsync("[]", "lantern", $$"""[{ "event": "{{weather}}", "at": 4 }]""");
        using (game)
        {
            await host.PlayForAsync(game, TimeSpan.FromSeconds(5));
            int dark = game.Tiles.Count(tile => tile.IsFaded);

            Use(game);

            dark.Should().BeGreaterThanOrEqualTo(fewestDark, "an eclipse leaves light only around the middle or the tile looked at; a surge leaves none");
            game.Tiles.Should().NotContain(tile => tile.IsFaded);
        }
    }

    [Fact]
    public async Task InAnEclipse_TheLightFollowsTheTileLookedAt()
    {
        (ArcadeTestHost host, ArcadeGameViewModel game) = await GameAsync("[]", "lantern", """[{ "event": "eclipse", "at": 4 }]""");
        using (game)
        {
            await host.PlayForAsync(game, TimeSpan.FromSeconds(5));
            ArcadeTileViewModel corner = ArcadeTestHost.TileAt(game, 0, 0);
            bool before = corner.IsFaded;

            game.InspectTile(corner);

            before.Should().BeTrue("control: the light starts in the middle");
            foreach (ArcadeTileViewModel tile in game.Tiles)
            {
                bool lit = tile is { Row: <= 1, Column: <= 1 } && tile.ModifierId != "curse";
                tile.IsFaded.Should().Be(!lit, $"row {tile.Row}, column {tile.Column}: the light reaches the squares around the corner, and a cursed letter stays hidden in it");
            }
        }
    }

    [Fact]
    public async Task ATraceOverBuriedSand_DigsIt_UntilTheLetterShows()
    {
        (_, ArcadeGameViewModel game) = await GameAsync("""[{ "modifier": "buried-sand", "chance": 1, "maximum": 1 }]""", "vacuum");
        using (game)
        {
            ArcadeTileViewModel sand = game.Tiles.Single(tile => tile.ModifierId == "buried-sand");
            var says = new List<string>();
            for (int i = 0; i < 5 && sand.ModifierId == "buried-sand"; i++)
            {
                game.BeginDragSelection(sand);
                game.EndDragSelection();
                says.Add(game.FeedbackText);
            }

            says[^1].Should().Be("Letter uncovered");
            says.SkipLast(1).Should().AllBe("Brush this space once more");
            game.CurrentWord.Should().BeEmpty("digging is no trace");
            sand.ModifierId.Should().NotBe("buried-sand");
        }
    }

    [Fact]
    public async Task CancelingAPick_KeepsTheTool_AndSaysSo()
    {
        (ArcadeTestHost host, ArcadeGameViewModel game) = await GameAsync("[]", "wild");
        using (game)
        {
            Use(game);
            bool picking = game.Targeting.IsActive;
            game.Targeting.Cancel();

            picking.Should().BeTrue("control: the Wild waits for its tile");
            (game.FeedbackText, game.Tiles.Any(tile => tile.IsTargetable)).Should().Be(("Canceled: the consumable is kept", false));
            host.Economy.Bank.CountOf("wild").Should().Be(2);
            host.Sounds.Verify(sounds => sounds.Play(SoundEffect.TargetCancel), Times.Once());
        }
    }

    private static void Use(ArcadeGameViewModel game) => game.Slots[0].UseCommand.Execute(null);

    // The short world with the shipped tools, two of one of them in the first slot.
    private static async Task<(ArcadeTestHost Host, ArcadeGameViewModel Game)> GameAsync(string spawns, string id, string weather = "[]")
    {
        ArcadeCatalog world = ArcadeTestHost.ShortWorld(spawns, weather: weather);
        var catalog = new ArcadeCatalog(world.Worlds, world.Endless, world.Tuning, ArcadeCatalog.Default.Economy);
        var host = new ArcadeTestHost(catalog, bank: [new(id, 2)]);
        return (host, await host.GameAsync());
    }
}
