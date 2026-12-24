// <copyright file="ArcadeGameViewModelWeatherTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.ViewModels;

using AwesomeAssertions;
using Baffleword.App.ViewModels;
using Baffleword.Core.Arcade;
using Baffleword.Fx;
using Baffleword.Fx.Engine;
using Moq;
using Xunit;

/// <summary>
/// The tiles and weather on the game screen: a bomb that explodes plays its blast (sheet, sparks, shake and
/// hit-stop), none of the blast's motion under reduced motion, says what it cost, and the run's ninth counts for Nine
/// Lives; a bomb's fuse burns faster on screen in its last 3 s, with an urgent tint;
/// Defuse and Pump clear the bombs and the water or are refused and kept, Pump leaving a lit hint lit;
/// the flood's submerged tiles can't be traced; a wind gust marks its line; a level's
/// weather is announced by its banner and sky before it starts, then lays its particles over the board and lifts them as
/// it ends, a gust blows leaves off the tiles it turns and cut vines scatter theirs, none under reduced motion;
/// and a level whose weather draws the storm's sheets takes the Storm pack.
/// </summary>
public sealed class ArcadeGameViewModelWeatherTests
{
    [Fact]
    public async Task ABombThatExplodes_PlaysItsBlast_AndSaysWhatItCost()
    {
        var host = new ArcadeTestHost(ArcadeTestHost.ShortWorld("""[{ "modifier": "bomb", "chance": 1, "maximum": 1 }]"""));
        using ArcadeGameViewModel game = await host.GameAsync();
        game.Geometry = new Geometry();

        await host.PlayForAsync(game, TimeSpan.FromSeconds(10.5));

        host.Effects.CommandsOf<SpritePlayedCommand>().Select(command => command.Sheet).Should().Contain("bomb_explosion");
        host.Effects.CommandsOf<PresetPlayedCommand>().Should().ContainSingle().Which.PresetId.Should().Be(FxPresetIds.BombBlast);
        (game.FeedbackText, game.IsFeedbackBad).Should().Be(("Boom! −5 s", true));
        game.Tiles.Should().NotContain(tile => tile.HazardSkin == "bomb_fuse_loop", "the bomb is gone");
    }

    [Fact]
    public async Task UnderReducedMotion_AnExplosion_PlaysNoBlastOfItsOwn()
    {
        var host = new ArcadeTestHost(ArcadeTestHost.ShortWorld("""[{ "modifier": "bomb", "chance": 1, "maximum": 1 }]"""));
        host.EffectsSettings.SetupGet(settings => settings.ReducedMotion).Returns(true);
        using ArcadeGameViewModel game = await host.GameAsync();
        game.Geometry = new Geometry();

        await host.PlayForAsync(game, TimeSpan.FromSeconds(10.5));

        host.Effects.CommandsOf<PresetPlayedCommand>().Should().BeEmpty("no sparks, shockwave, shake or hit-stop under reduced motion");
        host.Effects.CommandsOf<SpritePlayedCommand>().Select(command => command.Sheet).Should().Contain("bomb_explosion", "the sheet crossfades instead");
    }

    [Fact]
    public async Task TheRunsNinthExplosion_CountsForNineLives_Once()
    {
        var host = new ArcadeTestHost(ArcadeTestHost.ShortWorld("""[{ "modifier": "bomb", "chance": 1, "maximum": 10 }]"""));
        using ArcadeGameViewModel game = await host.GameAsync();

        await host.PlayForAsync(game, TimeSpan.FromSeconds(12));

        game.Session!.Explosions.Should().BeGreaterThanOrEqualTo(9);
        host.Achievements.Verify(service => service.RecordEvent(ArcadeEvents.NineExplosionRuns, 1), Times.Once());
    }

    [Fact]
    public async Task InItsLast3s_ABombsFuse_BurnsFasterOnScreen_WithItsUrgentTint()
    {
        // No word or effect redraws the board in between: the fuse's last seconds show as play time passes.
        var host = new ArcadeTestHost(ArcadeTestHost.ShortWorld("""[{ "modifier": "bomb", "chance": 1, "maximum": 1 }]"""));
        using ArcadeGameViewModel game = await host.GameAsync();
        ArcadeTileViewModel bomb = game.Tiles.Single(tile => tile.ModifierId == BombModifier.ModifierId);

        await host.PlayForAsync(game, TimeSpan.FromSeconds(6.5));
        (bool Short, SpriteClip? Clip) early = (bomb.IsFuseShort, bomb.HazardSkinClip);
        await host.PlayForAsync(game, TimeSpan.FromSeconds(1));

        early.Should().Be((false, SpriteClip.Loop));
        (bomb.IsFuseShort, bomb.HazardSkinClip).Should().Be((true, SpriteClip.Loop.Faster(2)), "3.5 s down to 2.5 s left");
    }

    [Fact]
    public async Task Defuse_DisarmsTheBombs_PlayingEachDefuse_AndWithNoneIsRefusedAndKept()
    {
        var host = new ArcadeTestHost(ArcadeTestHost.ShortWorld("""[{ "modifier": "bomb", "chance": 1, "maximum": 2 }]"""), bank: [new("defuse", 2)]);
        host.EconomyStore.State = host.EconomyStore.State! with { Loadout = ["defuse", null, null] };
        using ArcadeGameViewModel game = await host.GameAsync();
        game.Geometry = new Geometry();

        game.Slots[0].UseCommand.Execute(null);
        string used = game.FeedbackText;
        game.Slots[0].UseCommand.Execute(null);

        used.Should().Be("Defuse: 2 bombs disarmed");
        host.Effects.CommandsOf<SpritePlayedCommand>().Count(command => command.Sheet == "bomb_defuse").Should().Be(2);
        (game.FeedbackText, game.IsFeedbackBad).Should().Be(("No bombs to defuse", true));
        host.Achievements.Verify(service => service.RecordEvent(ArcadeEvents.BombsDefused, 2), Times.Once());
    }

    [Fact]
    public async Task TheFlood_SubmergesTheBottomRow_WhoseTilesCantBeTraced_AndPumpDrainsIt()
    {
        var host = new ArcadeTestHost(ArcadeTestHost.ShortWorld("[]", weather: """[{ "event": "flood", "at": 2 }]"""), bank: [new("pump", 2)]);
        host.EconomyStore.State = host.EconomyStore.State! with { Loadout = ["pump", null, null] };
        using ArcadeGameViewModel game = await host.GameAsync();
        game.Slots[0].UseCommand.Execute(null);
        string dry = game.FeedbackText;

        await host.PlayForAsync(game, TimeSpan.FromSeconds(2.5));
        ArcadeTileViewModel[] bottom = [ArcadeTestHost.TileAt(game, 3, 0), ArcadeTestHost.TileAt(game, 3, 1), ArcadeTestHost.TileAt(game, 3, 2)];
        bool submerged = bottom.All(tile => tile.IsSubmerged && tile.IsBlocked);
        game.BeginDragSelection(bottom[0]);
        string traced = game.CurrentWord;
        game.EndDragSelection();
        game.Slots[0].UseCommand.Execute(null);

        dry.Should().Be("No water to drain");
        submerged.Should().BeTrue("the water rose a row as the flood started");
        traced.Should().BeEmpty("a submerged tile can't be traced");
        game.FeedbackText.Should().Be("Pump: the water drained away");
        game.Tiles.Should().NotContain(tile => tile.IsSubmerged);
        host.Economy.Bank.CountOf("pump").Should().Be(1, "the refused Pump was kept");
    }

    [Fact]
    public async Task Pump_LeavesALitHintLit_AndAnotherHintIsRefusedOnlyWhileItShows()
    {
        // The hint's path was found with the submerged rows blocked, so draining them doesn't break it: it stays lit, the
        // session's hint and the lit tiles agree, and once it is traced Hint is no longer refused for it.
        var host = new ArcadeTestHost(ArcadeTestHost.ShortWorld("[]", weather: """[{ "event": "flood", "at": 2 }]"""), bank: [new("hint", 2), new("pump", 1)]);
        host.EconomyStore.State = host.EconomyStore.State! with { Loadout = ["hint", "pump", null] };
        using ArcadeGameViewModel game = await host.GameAsync();
        ArcadeSlotViewModel hint = game.Slots.Single(slot => slot.Name == "Hint");
        ArcadeSlotViewModel pump = game.Slots.Single(slot => slot.Name == "Pump");
        await host.PlayForAsync(game, TimeSpan.FromSeconds(2.5));
        ArcadeTileViewModel[] run = ArcadeTestHost.FreshRun(game);
        host.Words.LoadWords([string.Concat(run.Select(tile => tile.Face))]);
        hint.UseCommand.Execute(null);

        pump.UseCommand.Execute(null);
        string pumped = game.FeedbackText;
        TilePosition[] hinted = [.. game.Session!.LitHint?.Path ?? []];
        TilePosition[] lit = [.. game.Tiles.Where(tile => tile.IsHinted).Select(tile => new TilePosition(tile.Row, tile.Column))];
        hint.UseCommand.Execute(null);
        string whileLit = game.FeedbackText;
        ArcadeTestHost.Trace(game, run);
        hint.UseCommand.Execute(null);

        pumped.Should().Be("Pump: the water drained away");
        hinted.Should().HaveCount(3);
        lit.Should().BeEquivalentTo(hinted, "the lit tiles are the session's hint");
        whileLit.Should().Be("Trace the lit tiles first");
        game.FeedbackText.Should().Be("No word is left to hint", "the traced hint is out, so Hint is no longer refused for it");
    }

    [Fact]
    public async Task AWindGust_MarksItsLine_UntilItHasBlown()
    {
        var host = new ArcadeTestHost(ArcadeTestHost.ShortWorld("[]", weather: """[{ "event": "wind-gust", "at": 3 }]"""));
        using ArcadeGameViewModel game = await host.GameAsync();

        await host.PlayForAsync(game, TimeSpan.FromSeconds(1.5));
        WeatherLine line = game.Weather.MarkedLine!;
        ArcadeTileViewModel[] marked = [.. game.Tiles.Where(tile => tile.IsMarked)];
        await host.PlayForAsync(game, TimeSpan.FromSeconds(3));

        marked.Should().HaveCount(4).And.AllSatisfy(tile => (line.IsRow ? tile.Row : tile.Column).Should().Be(line.Index));
        game.Weather.MarkedLine.Should().BeNull("the gust has blown");
        game.Tiles.Should().NotContain(tile => tile.IsMarked);
    }

    [Fact]
    public async Task ALevelsWeather_IsAnnouncedByItsBannerAndSky_ThenLaysItsParticles_AndLiftsThemAsItEnds()
    {
        var host = new ArcadeTestHost(ArcadeTestHost.ShortWorld("[]", weather: """[{ "event": "thunderstorm", "at": 5 }]"""));
        using ArcadeGameViewModel game = await host.GameAsync();
        game.Geometry = new Geometry();

        await host.PlayForAsync(game, TimeSpan.FromSeconds(3.5));
        (bool Showing, string Title, string? Icon, WeatherKind? Sky) announced =
            (game.Weather.IsBannerShowing, game.Weather.BannerTitle, game.Weather.BannerIcon, game.Weather.Sky);
        bool rainingEarly = host.Effects.CommandsOf<SetAmbientCommand>().Any(command => command.PresetId is not null);
        await host.PlayForAsync(game, TimeSpan.FromSeconds(1.5));
        string started = game.Weather.BannerTitle;
        bool storming = game.Weather.IsStorming;
        await host.PlayForAsync(game, TimeSpan.FromSeconds(7));

        announced.Should().Be((true, "Thunderstorm in 2 s", "weather_thunderstorm", WeatherKind.Thunderstorm));
        rainingEarly.Should().BeFalse("the rain waits for the storm");
        started.Should().Be("Thunderstorm!");
        storming.Should().BeTrue();
        host.Effects.CommandsOf<SetAmbientCommand>().Select(command => command.PresetId).Should().Equal(WeatherPresets.ThunderstormId, null);
        (game.Weather.IsBannerShowing, game.Weather.Sky, game.Weather.IsStorming).Should().Be((false, null, false));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AGust_BlowsLeavesOffEachTileItTurns_ButNoneUnderReducedMotion(bool reducedMotion)
    {
        var host = new ArcadeTestHost(ArcadeTestHost.ShortWorld("[]", weather: """[{ "event": "wind-gust", "at": 3 }]"""));
        host.EffectsSettings.SetupGet(settings => settings.ReducedMotion).Returns(reducedMotion);
        using ArcadeGameViewModel game = await host.GameAsync();
        game.Geometry = new Geometry();

        await host.PlayForAsync(game, TimeSpan.FromSeconds(4.5));

        host.Effects.CommandsOf<PresetPlayedCommand>().Count(command => command.PresetId == FxPresetIds.GustLeaves).Should().Be(reducedMotion ? 0 : 4);
    }

    [Fact]
    public async Task ShearsCuttingVines_ScatterTheirLeaves()
    {
        var host = new ArcadeTestHost(ArcadeTestHost.ShortWorld("""[{ "modifier": "vine", "chance": 1, "maximum": 2 }]"""), bank: [new("shears", 1)]);
        host.EconomyStore.State = host.EconomyStore.State! with { Loadout = ["shears", null, null] };
        using ArcadeGameViewModel game = await host.GameAsync();
        game.Geometry = new Geometry();

        game.Slots[0].UseCommand.Execute(null);

        host.Effects.CommandsOf<PresetPlayedCommand>().Count(command => command.PresetId == FxPresetIds.VineLeaves).Should().Be(2);
    }

    [Fact]
    public async Task ALevelWithAStorm_TakesTheStormPack()
    {
        string folder = Path.Combine(Path.GetTempPath(), "baffleword-app-tests", Guid.NewGuid().ToString("N"));
        ArcadeGameViewModelTileTests.WritePackedSheet(folder, "storm_cloud_loop", "storm");
        using SpriteLibrary sprites = SpriteLibrary.LoadFolder(folder, out _);
        try
        {
            var host = new ArcadeTestHost(ArcadeTestHost.ShortWorld("[]", weather: """[{ "event": "thunderstorm", "at": 5 }]""")) { Sprites = sprites };
            ArcadeGameViewModel game = await host.GameAsync();
            bool loadedInPlay = sprites.TryGet("storm_cloud_loop", out _);

            game.Dispose();

            loadedInPlay.Should().BeTrue("a level with a Thunderstorm takes the pack its clouds draw from");
            sprites.TryGet("storm_cloud_loop", out _).Should().BeFalse();
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private sealed class Geometry : IArcadeOverlayGeometry
    {
        public FxPoint? CoinCounter => new FxPoint(500f, 20f);

        public FxRect? TileRect(TilePosition square) => new FxRect(square.Column * 100f, square.Row * 100f, 90f, 90f);
    }
}
