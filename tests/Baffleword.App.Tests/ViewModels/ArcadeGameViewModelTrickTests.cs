// <copyright file="ArcadeGameViewModelTrickTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.ViewModels;

using AwesomeAssertions;
using Baffleword.App.Effects;
using Baffleword.App.ViewModels;
using Baffleword.Core.Arcade;
using Baffleword.Fx;
using Baffleword.Fx.Engine;
using Xunit;

/// <summary>
/// Increment C on the game screen: a targeted consumable lights the tiles it can take, a pick uses it, and Escape or a
/// right click cancels and keeps it without opening the pause menu; one with nothing to take is refused and kept.
/// Every consumable plays its own effect and feedback, and under reduced motion only the feedback. The
/// spinner flips as it turns, a fading tile's letter shows "?" with its wisps, and a locked tile's chains break on its
/// first word. The board turn slides every tile to its new square, and the Anchor's chains drop, hold and keep
/// the turn off the board.
/// </summary>
public sealed class ArcadeGameViewModelTrickTests
{
    private static readonly FxRect _clock = new(300f, 10f, 80f, 40f);

    [Fact]
    public async Task AHammer_LightsTheAshAndIce_TakesItsPick_AndSmashesIt()
    {
        (ArcadeTestHost host, ArcadeGameViewModel game) = await GameAsync("""[{ "modifier": "frozen", "chance": 1, "maximum": 1 }]""", ["hammer"]);
        using (game)
        {
            ArcadeTileViewModel ice = ArcadeTestHost.TileAt(game, 0, 0);

            game.Slots[0].UseCommand.Execute(null);
            ArcadeTileViewModel[] lit = [.. game.Tiles.Where(tile => tile.IsTargetable)];
            bool targeting = game.Targeting.IsActive;
            game.BeginDragSelection(ice);
            await Task.Yield();

            targeting.Should().BeTrue();
            lit.Should().Equal([ice], "only the ice can be smashed");
            host.Effects.CommandsOf<SpritePlayedCommand>().Should().Contain(command => command.Sheet == ArcadeTileArt.HammerSmash);
            ice.IsBursting.Should().BeTrue("the smashed tile leaves with the cascade");
            game.FeedbackText.Should().Be("Hammer: smashed");
            host.Economy.Bank.CountOf("hammer").Should().Be(0);
            game.Tiles.Should().NotContain(tile => tile.IsTargetable, "nothing is lit once it is used");
        }
    }

    [Theory]
    [InlineData("wild")]
    [InlineData("swap")]
    [InlineData("hammer")]
    [InlineData("lightning-rod")]
    public async Task APick_StaysWithItsTile_WhenTheBoardTurnsWhileThePlayerAims(string id)
    {
        // The clock runs while the player aims, so a board turn can move a picked tile; the pick
        // follows its tile, and the consumable acts on the tiles the player picked, wherever they are now.
        string spawns = id == "hammer" ? """[{ "modifier": "frozen", "chance": 1, "maximum": 1 }]""" : "[]";
        (ArcadeTestHost host, ArcadeGameViewModel game) = await GameAsync(spawns, [id], """[{ "event": "board-turn", "at": 4 }]""");
        using (game)
        {
            await host.PlayForAsync(game, TimeSpan.FromSeconds(1));
            game.Slots[0].UseCommand.Execute(null);
            await Task.Yield();
            ArcadeTileViewModel[] lit = [.. game.Tiles.Where(tile => tile.IsTargetable)];
            ArcadeTileViewModel[] chosen = id is "swap" or "lightning-rod" ? [lit[0], lit[5]] : [lit[0]];
            int before = id switch { "swap" => 1, "lightning-rod" => 2, _ => 0 };
            foreach (ArcadeTileViewModel tile in chosen.Take(before))
            {
                game.BeginDragSelection(tile);
            }

            TilePosition[] where = [.. chosen.Select(tile => tile.Position)];
            await host.PlayForAsync(game, TimeSpan.FromSeconds(3.5));
            bool moved = !chosen.Select(tile => tile.Position).SequenceEqual(where);
            TilePosition[] turned = [.. chosen.Select(tile => tile.Position)];
            foreach (ArcadeTileViewModel tile in chosen.Skip(before))
            {
                game.BeginDragSelection(tile);
            }

            if (id == "lightning-rod")
            {
                game.Targeting.ConfirmCommand.Execute(null);
            }

            await Task.Yield();

            moved.Should().BeTrue("control: the board turned while the player aimed");
            game.Targeting.IsActive.Should().BeFalse("the consumable was used");
            switch (id)
            {
                case "wild":
                    game.Tiles.Where(tile => tile.IsWildcard).Select(tile => tile.Id).Should().Equal([chosen[0].Id], "the tile picked became the wildcard");
                    break;
                case "hammer":
                    chosen[0].IsBursting.Should().BeTrue("the tile picked was smashed");
                    break;
                case "swap":
                    (chosen[0].Position, chosen[1].Position).Should().Be((turned[1], turned[0]), "the two tiles picked swapped squares");
                    break;
                default:
                    game.Session!.LightningRod.Should().Equal([chosen[0].Id, chosen[1].Id], "the storm waits for the tiles picked");
                    break;
            }
        }
    }

    [Fact]
    public async Task EscapeOrARightClick_CancelsTargeting_AndKeepsTheConsumable_WithoutPausing()
    {
        (ArcadeTestHost host, ArcadeGameViewModel game) = await GameAsync("""[{ "modifier": "frozen", "chance": 1, "maximum": 1 }]""", ["hammer"]);
        using (game)
        {
            game.Slots[0].UseCommand.Execute(null);
            bool escaped = game.HandleEscape();
            bool pausedByEscape = game.IsPaused;
            game.Slots[0].UseCommand.Execute(null);
            bool rightClicked = game.CancelTargeting();

            (escaped, pausedByEscape, rightClicked).Should().Be((true, false, true), "Escape cancels the targeting and never opens the pause menu then");
            game.Targeting.IsActive.Should().BeFalse();
            game.FeedbackText.Should().Be("Canceled: the consumable is kept");
            host.Economy.Bank.CountOf("hammer").Should().Be(1);
            game.Tiles.Should().NotContain(tile => tile.IsTargetable);
            game.HandleEscape().Should().BeTrue();
            game.IsPaused.Should().BeTrue("with nothing targeted, Escape pauses as before");
        }
    }

    [Fact]
    public async Task AHammerWithNothingToSmash_IsRefused_AndKept()
    {
        (ArcadeTestHost host, ArcadeGameViewModel game) = await GameAsync("[]", ["hammer"]);
        using (game)
        {
            game.Slots[0].UseCommand.Execute(null);

            (game.FeedbackText, game.IsFeedbackBad, game.Targeting.IsActive).Should().Be(("No Ash, stone or ice to smash", true, false));
            host.Economy.Bank.CountOf("hammer").Should().Be(1);
        }
    }

    [Fact]
    public async Task ASwap_SlidesItsTwoTiles_ToEachOthersSquare()
    {
        (ArcadeTestHost host, ArcadeGameViewModel game) = await GameAsync("[]", ["swap"]);
        using (game)
        {
            var moves = new List<ArcadeTileMovesEventArgs>();
            game.TileMovesPlayed += (_, e) => moves.Add(e);
            ArcadeTileViewModel first = ArcadeTestHost.TileAt(game, 0, 0);
            ArcadeTileViewModel second = ArcadeTestHost.TileAt(game, 3, 3);

            game.Slots[0].UseCommand.Execute(null);
            game.BeginDragSelection(first);
            game.BeginDragSelection(second);
            await Task.Yield();

            (first.Position, second.Position).Should().Be((new TilePosition(3, 3), new TilePosition(0, 0)));
            moves.Should().ContainSingle().Which.Moves.Should().HaveCount(2);
            host.Effects.CommandsOf<PresetPlayedCommand>().Count(command => command.PresetId == FxPresetIds.SwapSparks).Should().Be(2);
            host.Economy.Bank.CountOf("swap").Should().Be(0);
        }
    }

    [Fact]
    public async Task ALightningRod_MarksItsPicks_AndItsStormStrikesThem()
    {
        (ArcadeTestHost host, ArcadeGameViewModel game) = await GameAsync("[]", ["lightning-rod"], """[{ "event": "thunderstorm", "at": 5 }]""");
        using (game)
        {
            ArcadeTileViewModel[] picks = [ArcadeTestHost.TileAt(game, 1, 1), ArcadeTestHost.TileAt(game, 2, 2)];

            game.Slots[0].UseCommand.Execute(null);
            game.BeginDragSelection(picks[0]);
            game.BeginDragSelection(picks[1]);
            game.Targeting.ConfirmCommand.Execute(null);
            await Task.Yield();
            bool[] marked = [.. picks.Select(tile => tile.IsRodTarget)];
            await host.PlayForAsync(game, TimeSpan.FromSeconds(12));

            marked.Should().Equal(true, true);
            picks.Should().AllSatisfy(tile => (tile.ModifierId, tile.IsRodTarget).Should().Be((LightningModifier.ModifierId, false), "the storm struck the picks and took the rod"));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TheClocksConsumables_PlayTheirEffectsOverTheClock_AndUnderReducedMotionOnlyTheirFeedback(bool reducedMotion)
    {
        (ArcadeTestHost host, ArcadeGameViewModel game) = await GameAsync("[]", ["slow-mo", "clock-freeze", "plus-15"], reducedMotion: reducedMotion);
        using (game)
        {
            await host.PlayForAsync(game, TimeSpan.FromSeconds(1));
            var feedback = new List<string>();
            foreach (ArcadeSlotViewModel slot in game.Slots)
            {
                slot.UseCommand.Execute(null);
                await Task.Yield();
                feedback.Add(game.FeedbackText);
            }

            feedback.Should().Equal("Slow-mo: the clock runs at half speed for 15 s", "Clock frozen for 10 s", "+15 s on the clock");
            host.Effects.CommandsOf<SpritePlayedCommand>().Should().ContainSingle(command => command.Sheet == "clock_bonus").Which.Tile.Should().Be(_clock);
            host.Effects.CommandsOf<PresetPlayedCommand>().Select(command => (command.PresetId, command.Target)).Should().Equal(
                reducedMotion
                    ? []
                    : [(FxPresetIds.TimeRipple, _clock), (FxPresetIds.FrostCrust, _clock), (FxPresetIds.ClockBurst, _clock)],
                reducedMotion ? "under reduced motion only their feedback shows, with no particle" : "each plays its own particles over the clock");
        }
    }

    [Fact]
    public async Task TheTorch_SweepsItsFlameWallAcrossTheBoard_AndShakeTumblesItsDice()
    {
        (ArcadeTestHost host, ArcadeGameViewModel game) = await GameAsync("""[{ "modifier": "frozen", "chance": 1, "maximum": 2 }]""", ["torch", "shake"]);
        using (game)
        {
            game.Slots[0].UseCommand.Execute(null);
            game.Slots[1].UseCommand.Execute(null);
            await Task.Yield();

            SpritePlayedCommand sweep = host.Effects.CommandsOf<SpritePlayedCommand>().Single(command => command.Sheet == ArcadeTileArt.TorchWall);
            sweep.SweptTo.Should().NotBeNull();
            sweep.SweptTo!.Value.X.Should().BeGreaterThan(sweep.Tile.X, "the wall crosses the board left to right");
            (sweep.Tile.Y + (sweep.Tile.Height / 2)).Should().BeApproximately(390f, 6f, "the flames stand on the board's bottom edge (their art's base), so they never rise over the HUD");
            host.Effects.CommandsOf<PresetPlayedCommand>().Count(command => command.PresetId == FxPresetIds.DiceTumble).Should().BeGreaterThan(0);
        }
    }

    [Fact]
    public async Task Anchor_ShowsItsChainsAtOnce_AndKeepsTheTurnOffTheBoard()
    {
        (ArcadeTestHost host, ArcadeGameViewModel game) = await GameAsync("[]", ["anchor"], """[{ "event": "board-turn", "at": 5 }]""");
        using (game)
        {
            var moves = new List<ArcadeTileMovesEventArgs>();
            game.TileMovesPlayed += (_, e) => moves.Add(e);
            TilePosition[] before = [.. game.Tiles.Select(tile => tile.Position)];

            game.Slots[0].UseCommand.Execute(null);
            await Task.Yield();
            bool holdingAtOnce = game.IsAnchorHolding;
            await host.PlayForAsync(game, TimeSpan.FromSeconds(6));

            host.Effects.CommandsOf<SpritePlayedCommand>().Should().BeEmpty("the board view drops the chain border itself; the overlay plays nothing");
            (holdingAtOnce, game.IsAnchorHolding).Should().Be((true, true), "the chain border shows from the moment the Anchor is used");
            game.Tiles.Select(tile => tile.Position).Should().Equal(before, "the anchored board didn't turn");
            moves.Should().BeEmpty();
        }
    }

    [Fact]
    public async Task ABoardTurn_SlidesEveryTileToItsNewSquare()
    {
        (ArcadeTestHost host, ArcadeGameViewModel game) = await GameAsync("[]", [], """[{ "event": "board-turn", "at": 5 }]""");
        using (game)
        {
            var moves = new List<ArcadeTileMovesEventArgs>();
            game.TileMovesPlayed += (_, e) => moves.Add(e);
            ArcadeTileViewModel corner = ArcadeTestHost.TileAt(game, 0, 0);

            await host.PlayForAsync(game, TimeSpan.FromSeconds(5.5));

            corner.Position.Should().Be(new TilePosition(0, game.Columns - 1), "the top-left tile turns to the top right");
            moves.Should().ContainSingle().Which.Moves.Should().HaveCount(game.Rows * game.Columns, "a quarter turn of a square board moves every tile");
            game.Weather.BannerTitle.Should().Be("Board Turn!");
        }
    }

    [Fact]
    public async Task ASpinnerThatTurnsInTheTickTheBoardTurns_FlipsItself_NotTheTileNowOnItsOldSquare()
    {
        // The spinner's turn comes before the board turn in the same tick, so its square is
        // the one it left; the flip must find the spinner itself.
        (ArcadeTestHost host, ArcadeGameViewModel game) = await GameAsync(
            """[{ "modifier": "spinner", "chance": 1, "maximum": 1 }]""", [], """[{ "event": "board-turn", "at": 3 }]""");
        using (game)
        {
            var flips = new List<int>();
            bool turned = false;
            game.TileMovesPlayed += (_, e) =>
            {
                flips.AddRange(e.Flipped);
                turned |= e.Moves.Count > 0;
            };
            ArcadeTileViewModel spinner = game.Tiles.Single(tile => tile.IsSpinner);

            await host.PlayForAsync(game, TimeSpan.FromSeconds(3));

            turned.Should().BeTrue("control: the board turned in the tick the spinner turned");
            flips.Should().Equal([spinner.Id], "the spinner flips itself, wherever the turn took it");
        }
    }

    [Fact]
    public async Task TheTricks_ASpinnerFlips_AFadingTileShowsQuestionMark_AndALockedTilesChainsBreak()
    {
        (ArcadeTestHost host, ArcadeGameViewModel game) = await GameAsync(
            """[{ "modifier": "spinner", "chance": 1, "maximum": 1 }, { "modifier": "fading", "chance": 1, "maximum": 1 }, { "modifier": "locked", "chance": 1, "maximum": 1 }]""",
            []);
        using (game)
        {
            game.Geometry = new Geometry();
            var flips = new List<int>();
            game.TileMovesPlayed += (_, e) => flips.AddRange(e.Flipped);
            ArcadeTileViewModel spinner = game.Tiles.Single(tile => tile.IsSpinner);
            ArcadeTileViewModel fading = game.Tiles.Single(tile => tile.ModifierId == FadingModifier.ModifierId);
            ArcadeTileViewModel locked = game.Tiles.Single(tile => tile.ModifierId == LockedModifier.ModifierId);
            string skin = locked.HazardSkin!;

            await host.PlayForAsync(game, TimeSpan.FromSeconds(4.5));

            flips.Should().Contain(spinner.Id, "the spinner flipped as it turned at 3 s");
            (fading.IsFaded, fading.Letter).Should().Be((true, ArcadeTileViewModel.WildcardText));
            host.Effects.CommandsOf<PresetPlayedCommand>().Should().Contain(command => command.PresetId == FxPresetIds.FadeWisps);
            skin.Should().Be(ArcadeTileArt.ChainSkin);
        }
    }

    [Fact]
    public async Task AWordInHand_ShowsTheFaceASpinnerTurnsTo_AsItsSubmissionWillRead()
    {
        (ArcadeTestHost host, ArcadeGameViewModel game) = await GameAsync("""[{ "modifier": "spinner", "chance": 1, "maximum": 1 }]""", []);
        using (game)
        {
            ArcadeTileViewModel spinner = game.Tiles.Single(tile => tile.IsSpinner);
            ArcadeTileViewModel next = game.Tiles.First(tile => spinner.IsAdjacentTo(tile));
            game.BeginDragSelection(spinner);
            game.ExtendDragSelection(next);
            string traced = game.CurrentWord;
            string face = spinner.Letter;

            await host.PlayForAsync(game, TimeSpan.FromSeconds(3.5));

            spinner.Letter.Should().NotBe(face, "the spinner turned under the trace");
            traced.Should().Be(face + next.Letter);
            game.CurrentWord.Should().Be(spinner.Letter + next.Letter, "the word in hand shows the face the spinner turned to, as its submission will read");
        }
    }

    // A game on the short world whose levels spawn and schedule these, with these consumables in the bank and slots, and
    // a geometry that knows the clock.
    private static async Task<(ArcadeTestHost Host, ArcadeGameViewModel Game)> GameAsync(string spawns, string[] loadout, string weather = "[]", bool reducedMotion = false)
    {
        var host = new ArcadeTestHost(ArcadeTestHost.ShortWorld(spawns, weather: weather), bank: [.. loadout.Select(id => KeyValuePair.Create(id, 1))]);
        host.EconomyStore.State = host.EconomyStore.State! with { Loadout = [.. loadout.Cast<string?>().Concat(Enumerable.Repeat<string?>(null, 3)).Take(3)] };
        host.EffectsSettings.SetupGet(settings => settings.ReducedMotion).Returns(reducedMotion);
        ArcadeGameViewModel game = await host.GameAsync();
        game.Geometry = new Geometry();
        return (host, game);
    }

    private sealed class Geometry : IArcadeOverlayGeometry
    {
        public FxPoint? CoinCounter => new FxPoint(500f, 20f);

        public FxRect? ClockRect => _clock;

        public FxRect? TileRect(TilePosition square) => new FxRect(square.Column * 100f, square.Row * 100f, 90f, 90f);
    }
}
