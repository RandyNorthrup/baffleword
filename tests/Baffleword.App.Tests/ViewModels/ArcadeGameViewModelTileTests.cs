// <copyright file="ArcadeGameViewModelTileTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.ViewModels;

using AwesomeAssertions;
using Baffleword.App.Navigation;
using Baffleword.App.ViewModels;
using Baffleword.Core.Arcade;
using Baffleword.Fx;
using Baffleword.Fx.Engine;
using SkiaSharp;
using Xunit;

/// <summary>
/// The tiles on the game screen: a Gem's consumable goes into the bank and is saved; Torch and
/// Shears clear the board's ice and vines with their one-shots, or are refused and kept; a vine that
/// spreads puts out the lit hint and its tiles go dark; the tiles' counters reach the achievement service;
/// a level takes the sprite packs its tiles draw from, giving them back when it ends; and a Gem's
/// charge survives a quit and the hub's reload while its save is still writing, and a save that fails says so and is
/// kept.
/// </summary>
public sealed class ArcadeGameViewModelTileTests
{
    [Fact]
    public async Task ATraceReportsEachAwardedToolOnceWithItsActualQuantity()
    {
        var host = new ArcadeTestHost(ArcadeTestHost.ShortWorld("[]"));
        using ArcadeGameViewModel game = await host.GameAsync();
        AppliedModifierEffect Gem(string tool, bool applied = true) =>
            new(default, "gem", ModifierTrigger.Used, new ConsumableChargedEffect(tool), applied);
        game.ChargedText([Gem("shake"), Gem("hint"), Gem("shake"), Gem("hint", false)])
            .Should().Be(" · +2 Shake · +1 Hint");
    }

    [Fact]
    public async Task AGemUsedInAWord_ChargesTheBank_AndTheChargeIsSaved()
    {
        var host = new ArcadeTestHost(ArcadeTestHost.ShortWorld("""[{ "modifier": "gem", "chance": 1, "maximum": 1 }]"""));
        using ArcadeGameViewModel game = await host.GameAsync();
        game.Geometry = new Geometry();
        ArcadeTileViewModel[] run = [ArcadeTestHost.TileAt(game, 0, 0), ArcadeTestHost.TileAt(game, 0, 1), ArcadeTestHost.TileAt(game, 0, 2)];
        host.Words.LoadWords([string.Concat(run.Select(tile => tile.Face))]);

        ArcadeTestHost.Trace(game, run);
        await WaitForAsync(() => host.EconomyStore.State?.Bank.Count > 0);

        host.Economy.Bank.Total.Should().Be(1);
        string charged = host.Economy.Bank.Counts.Keys.Single();
        host.EconomyStore.State!.Bank.Should().ContainKey(charged, "the charge is saved at once");
        game.FeedbackText.Should().Contain("· +1 ");
        host.Effects.CommandsOf<SpritePlayedCommand>().Select(command => command.Sheet).Should().Contain("gem_shatter");
    }

    [Fact]
    public async Task AGemCharge_SurvivesAQuit_WhileItsSaveIsStillWriting_AndTheHubsReload()
    {
        var host = new ArcadeTestHost(ArcadeTestHost.ShortWorld("""[{ "modifier": "gem", "chance": 1, "maximum": 1 }]"""));
        using ArcadeGameViewModel game = await host.GameAsync();
        ArcadeTileViewModel[] run = [ArcadeTestHost.TileAt(game, 0, 0), ArcadeTestHost.TileAt(game, 0, 1), ArcadeTestHost.TileAt(game, 0, 2)];
        host.Words.LoadWords([string.Concat(run.Select(tile => tile.Face))]);
        host.EconomyStore.HoldNextWrite();

        ArcadeTestHost.Trace(game, run);
        string charged = host.Economy.Bank.Counts.Keys.Single();
        game.PauseCommand.Execute(null);
        game.QuitCommand.Execute(null);
        bool leftBeforeTheSave = host.Navigation.Invocations.Any(call => call.Method.Name == nameof(INavigationService.NavigateTo));
        Task reload = host.Economy.LoadAsync();
        host.EconomyStore.Release();
        await reload;
        await WaitForAsync(() => host.Navigation.Invocations.Any(call => call.Method.Name == nameof(INavigationService.NavigateTo)));

        leftBeforeTheSave.Should().BeFalse("the quit waits for the Gem's save before leaving the run");
        host.Economy.Bank.CountOf(charged).Should().Be(1, "the hub's reload waited for the Gem's save, so the charge survives");
        host.EconomyStore.State!.Bank.Should().ContainKey(charged);
    }

    [Fact]
    public async Task AGemChargeWhoseSaveFails_SaysSo_AndAReloadKeepsIt()
    {
        var host = new ArcadeTestHost(ArcadeTestHost.ShortWorld("""[{ "modifier": "gem", "chance": 1, "maximum": 1 }]"""));
        using ArcadeGameViewModel game = await host.GameAsync();
        ArcadeTileViewModel[] run = [ArcadeTestHost.TileAt(game, 0, 0), ArcadeTestHost.TileAt(game, 0, 1), ArcadeTestHost.TileAt(game, 0, 2)];
        host.Words.LoadWords([string.Concat(run.Select(tile => tile.Face))]);
        host.EconomyStore.FailingWrites = 2;

        ArcadeTestHost.Trace(game, run);
        await WaitForAsync(() => game.IsFeedbackBad);
        await host.Economy.LoadAsync();

        (game.FeedbackText, game.IsFeedbackBad).Should().Be(("Your bank couldn't be saved; it will be saved with your next change", true), "a save that failed isn't passed off as done");
        host.Economy.Bank.Total.Should().Be(1, "a reload never runs over the unsaved charge");
    }

    [Fact]
    public async Task Torch_MeltsTheIce_PlayingEachTilesMelt_AndCountsTheLayers()
    {
        var host = new ArcadeTestHost(
            ArcadeTestHost.ShortWorld("""[{ "modifier": "frozen", "chance": 1, "maximum": 2, "charges": 3 }]"""),
            bank: [new("torch", 1)]);
        host.EconomyStore.State = host.EconomyStore.State! with { Loadout = ["torch", null, null] };
        using ArcadeGameViewModel game = await host.GameAsync();
        game.Geometry = new Geometry();

        game.Slots[0].UseCommand.Execute(null);

        game.FeedbackText.Should().Be("Torch: 2 frozen tiles melted");
        game.Tiles.Should().AllSatisfy(tile => tile.IsBlocked.Should().BeFalse());
        host.Effects.CommandsOf<SpritePlayedCommand>().Count(command => command.Sheet == "ice_melt").Should().Be(2);
        await WaitForAsync(() => host.Economy.Bank.CountOf("torch") == 0);
        host.Achievements.Verify(service => service.RecordEvent(ArcadeEvents.IceLayersThawed, 6), Moq.Times.Once());
    }

    [Fact]
    public async Task ShearsWithNoVines_AreRefused_AndKept()
    {
        var host = new ArcadeTestHost(bank: [new("shears", 1)]);
        host.EconomyStore.State = host.EconomyStore.State! with { Loadout = ["shears", null, null] };
        using ArcadeGameViewModel game = await host.GameAsync();

        game.Slots[0].UseCommand.Execute(null);

        (game.FeedbackText, game.IsFeedbackBad).Should().Be(("No vines to cut", true));
        host.Economy.Bank.CountOf("shears").Should().Be(1);
    }

    [Fact]
    public async Task AVineThatSpreads_PutsTheLitHintOut_AndItsTilesGoDark()
    {
        var host = new ArcadeTestHost(
            ArcadeTestHost.ShortWorld("""[{ "modifier": "vine", "chance": 1, "maximum": 1 }]"""),
            bank: [new("hint", 1)]);
        host.EconomyStore.State = host.EconomyStore.State! with { Loadout = ["hint", null, null] };
        using ArcadeGameViewModel game = await host.GameAsync();
        ArcadeTileViewModel[] run = ArcadeTestHost.FreshRun(game);
        host.Words.LoadWords([string.Concat(run.Select(tile => tile.Face))]);
        game.Slots[0].UseCommand.Execute(null);
        game.Tiles.Should().Contain(tile => tile.IsHinted);

        await host.PlayForAsync(game, TimeSpan.FromSeconds(9));

        game.Session!.Board.Count(VineModifier.ModifierId).Should().Be(2, "the vine spread after 8 seconds");
        game.Session.LitHint.Should().BeNull();
        game.Tiles.Should().NotContain(tile => tile.IsHinted);
        game.Tiles.Count(tile => tile.HazardSkin == "vine_overgrow").Should().Be(2, "the screen shows the new vine");
    }

    [Fact]
    public async Task AVineAtItsCap_LeavesTheLitHintAndItsTilesLit_AndASecondHintWaits()
    {
        // A sixteenth of the board: the one vine is at its cap, so every 8 s it only restarts its spread clock.
        var host = new ArcadeTestHost(
            ArcadeTestHost.ShortWorld("""[{ "modifier": "vine", "chance": 1, "maximum": 1 }]""", vineMaximumShare: 0.0625),
            bank: [new("hint", 2)]);
        host.EconomyStore.State = host.EconomyStore.State! with { Loadout = ["hint", null, null] };
        using ArcadeGameViewModel game = await host.GameAsync();
        ArcadeTileViewModel[] run = ArcadeTestHost.FreshRun(game);
        host.Words.LoadWords([string.Concat(run.Select(tile => tile.Face))]);
        game.Slots[0].UseCommand.Execute(null);
        string[] hinted = [.. game.Tiles.Where(tile => tile.IsHinted).Select(tile => tile.Face)];
        hinted.Should().NotBeEmpty();

        await host.PlayForAsync(game, TimeSpan.FromSeconds(9));
        bool lit = game.Session!.LitHint is not null;
        string[] stillHinted = [.. game.Tiles.Where(tile => tile.IsHinted).Select(tile => tile.Face)];
        game.Slots[0].UseCommand.Execute(null);

        game.Session.Board.Count(VineModifier.ModifierId).Should().Be(1, "the vine is at its cap");
        lit.Should().BeTrue("restarting the spread clock changes no letter and blocks no tile");
        stillHinted.Should().Equal(hinted, "the hinted tiles stay lit");
        (game.FeedbackText, host.Economy.Bank.CountOf("hint")).Should().Be(("Trace the lit tiles first", 1), "the second Hint waits for the lit one");
    }

    [Fact]
    public async Task ALevel_TakesThePacksItsTilesDrawFrom_AndGivesThemBackWhenItEnds()
    {
        string folder = Path.Combine(Path.GetTempPath(), "baffleword-app-tests", Guid.NewGuid().ToString("N"));
        WritePackedSheet(folder, "ice_shatter", "glacier");
        using SpriteLibrary sprites = SpriteLibrary.LoadFolder(folder, out _);
        try
        {
            var host = new ArcadeTestHost(ArcadeTestHost.ShortWorld("""[{ "modifier": "frozen", "chance": 1, "maximum": 1 }]""")) { Sprites = sprites };
            ArcadeGameViewModel game = await host.GameAsync();
            bool loadedInPlay = sprites.TryGet("ice_shatter", out _);

            game.Dispose();

            loadedInPlay.Should().BeTrue("a level with ice takes the pack its ice draws from");
            sprites.TryGet("ice_shatter", out _).Should().BeFalse("the pack is given back with the level");
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    internal static void WritePackedSheet(string root, string name, string pack)
    {
        string folder = Directory.CreateDirectory(Path.Combine(root, name)).FullName;
        using var bitmap = new SKBitmap(new SKImageInfo(8, 8, SKColorType.Rgba8888, SKAlphaType.Premul));
        bitmap.Erase(SKColors.Red);
        using SKImage image = SKImage.FromBitmap(bitmap);
        using SKData data = image.Encode(SKEncodedImageFormat.Png, 100);
        File.WriteAllBytes(Path.Combine(folder, name + "_sheet.png"), data.ToArray());
        File.WriteAllText(
            Path.Combine(folder, name + ".json"),
            $$"""{ "name": "{{name}}", "image": "{{name}}_sheet.png", "frame_width": 8, "frame_height": 8, "frame_count": 1, "columns": 1, "fps": 1, "pack": "{{pack}}" }""");
    }

    private static async Task WaitForAsync(Func<bool> condition)
    {
        for (int i = 0; i < 100 && !condition(); i++)
        {
            await Task.Delay(20);
        }
    }

    private sealed class Geometry : IArcadeOverlayGeometry
    {
        public FxPoint? CoinCounter => new FxPoint(500f, 20f);

        public FxRect? TileRect(TilePosition square) => new FxRect(square.Column * 100f, square.Row * 100f, 90f, 90f);
    }
}
