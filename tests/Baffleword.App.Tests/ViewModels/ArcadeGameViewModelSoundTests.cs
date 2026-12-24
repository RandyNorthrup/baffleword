// <copyright file="ArcadeGameViewModelSoundTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.ViewModels;

using AwesomeAssertions;
using Baffleword.App.Services;
using Baffleword.App.ViewModels;
using Baffleword.Audio;
using Moq;
using Xunit;

/// <summary>
/// The Arcade's moments play their own sounds instead of one tone for every ending, the hint chime for
/// every consumable and the button click for a purchase: a cleared level its fanfare, a failed level the kind "not
/// quite", an Endless run without a new best the round-end tone; each consumable its own cue; a purchase the coin
/// ka-ching; and the tiles falling after a word their quiet tumble. (World cleared and a new Endless best are the music
/// director's stingers, in <c>MusicDirectorTests</c>.)
/// </summary>
public sealed class ArcadeGameViewModelSoundTests
{
    [Fact]
    public async Task AClearedLevel_PlaysTheFanfare_NotTheRoundEndTone()
    {
        var host = new ArcadeTestHost(ArcadeTestHost.ShortWorld());
        using ArcadeGameViewModel game = await host.GameAsync();
        host.TraceFreshWord(game);

        await host.PlayForAsync(game, TimeSpan.FromSeconds(61));

        game.Phase.Should().Be(ArcadePhase.LevelComplete);
        host.Sounds.Verify(s => s.Play(SoundEffect.BoardCleared), Times.Once);
        host.Sounds.Verify(s => s.Play(SoundEffect.RoundEnd), Times.Never);
    }

    [Fact]
    public async Task AFailedLevel_PlaysTheKindNotQuite_NotTheRoundEndTone()
    {
        var host = new ArcadeTestHost();
        using ArcadeGameViewModel game = await host.GameAsync();

        await host.PlayForAsync(game, TimeSpan.FromSeconds(101));

        game.Phase.Should().Be(ArcadePhase.LevelFailed);
        host.Sounds.Verify(s => s.Play(SoundEffect.LevelFailed), Times.Once);
        host.Sounds.Verify(s => s.Play(SoundEffect.RoundEnd), Times.Never);
    }

    // At the mixer's voice cap a louder moment takes a loop's voice; the danger it warns of is still on the board.
    [Fact]
    public async Task AFusesLoop_PlaysOnce_AndStartsAgain_WhenTheMixerTookItsVoice()
    {
        var host = new ArcadeTestHost(ArcadeTestHost.ShortWorld("""[{ "modifier": "bomb", "chance": 1, "maximum": 1 }]"""));
        var voice = new Mock<ISoundHandle>();
        voice.Setup(handle => handle.IsPlaying).Returns(true);
        host.Sounds.Setup(s => s.PlayLoop(It.IsAny<SoundEffect>())).Returns(voice.Object);
        using ArcadeGameViewModel game = await host.GameAsync();

        await host.PlayForAsync(game, TimeSpan.FromSeconds(2));
        host.Sounds.Verify(s => s.PlayLoop(SoundEffect.BombFuseLoop), Times.Once);

        voice.Setup(handle => handle.IsPlaying).Returns(false);
        await host.PlayForAsync(game, TimeSpan.FromSeconds(0.2));
        host.Sounds.Verify(s => s.PlayLoop(SoundEffect.BombFuseLoop), Times.AtLeast(2));
    }

    [Fact]
    public async Task AnEndlessRunBelowTheBest_EndsOnTheRoundEndTone()
    {
        var host = new ArcadeTestHost(launch: ArcadeLaunchRequest.Endless(ArcadeTestHost.Seed));
        using (ArcadeGameViewModel best = await host.GameAsync())
        {
            host.TraceFreshWord(best);
            await host.PlayForAsync(best, TimeSpan.FromSeconds(120));
        }

        host.Sounds.Invocations.Clear();
        using ArcadeGameViewModel game = await host.GameAsync();
        await host.PlayForAsync(game, TimeSpan.FromSeconds(120));

        game.Phase.Should().Be(ArcadePhase.EndlessOver);
        game.IsTrophyStage.Should().BeFalse();
        host.Sounds.Verify(s => s.Play(SoundEffect.RoundEnd), Times.Once);
    }

    [Theory]
    [InlineData("slow-mo", SoundEffect.SlowMoUsed)]
    [InlineData("clock-freeze", SoundEffect.ClockFreezeUsed)]
    [InlineData("plus-15", SoundEffect.AddTimeUsed)]
    [InlineData("shake", SoundEffect.ShakeUsed)]
    [InlineData("torch", SoundEffect.TorchUsed)]
    [InlineData("shears", SoundEffect.ShearsUsed)]
    [InlineData("defuse", SoundEffect.DefuseUsed)]
    [InlineData("pump", SoundEffect.PumpUsed)]
    [InlineData("anchor", SoundEffect.AnchorUsed)]
    [InlineData("wild", SoundEffect.WildUsed)]
    [InlineData("swap", SoundEffect.SwapUsed)]
    [InlineData("hammer", SoundEffect.HammerUsed)]
    [InlineData("lightning-rod", SoundEffect.LightningRodUsed)]
    public async Task EachConsumable_PlaysItsOwnCue(string consumable, SoundEffect cue)
    {
        // What each needs to be used: ice to melt or smash, vines to cut, bombs to disarm, water to drain, time gone from
        // the clock; the targeted ones take their picks (a Lightning Rod's are confirmed).
        string spawns = consumable switch
        {
            "torch" or "hammer" => """[{ "modifier": "frozen", "chance": 1, "maximum": 1 }]""",
            "shears" => """[{ "modifier": "vine", "chance": 1, "maximum": 1 }]""",
            "defuse" => """[{ "modifier": "bomb", "chance": 1, "maximum": 1 }]""",
            _ => "[]",
        };
        string weather = consumable == "pump" ? """[{ "event": "flood", "at": 2 }]""" : "[]";
        var host = new ArcadeTestHost(ArcadeTestHost.ShortWorld(spawns, weather: weather), bank: [new(consumable, 1)]);
        host.EconomyStore.State = host.EconomyStore.State! with { Loadout = [consumable, null, null] };
        using ArcadeGameViewModel game = await host.GameAsync();
        if (consumable is "plus-15" or "pump")
        {
            await host.PlayForAsync(game, TimeSpan.FromSeconds(consumable == "pump" ? 2.5 : 20));
        }

        host.Sounds.Invocations.Clear();
        game.Slots[0].UseCommand.Execute(null);
        ArcadeTileViewModel[] lit = [.. game.Tiles.Where(tile => tile.IsTargetable)];
        ArcadeTileViewModel[] picks = consumable switch
        {
            "wild" or "hammer" => [lit[0]],
            "swap" or "lightning-rod" => [lit[0], lit[5]],
            _ => [],
        };
        foreach (ArcadeTileViewModel tile in picks)
        {
            game.BeginDragSelection(tile);
        }

        if (consumable == "lightning-rod")
        {
            game.Targeting.ConfirmCommand.Execute(null);
        }

        await Task.Yield();

        game.Targeting.IsActive.Should().BeFalse("control: the consumable was used, not left aiming");
        host.Sounds.Verify(s => s.Play(cue), Times.Once, $"{consumable} plays its own cue");
        host.Sounds.Verify(s => s.Play(SoundEffect.HintChime), Times.Never, "the hint chime is the Hint's alone");
    }

    [Fact]
    public async Task APurchase_PlaysTheCoinKaChing()
    {
        var host = new ArcadeTestHost(ArcadeTestHost.ShortWorld());
        using ArcadeGameViewModel game = await host.GameAsync();
        host.TraceFreshWord(game);
        await host.PlayForAsync(game, TimeSpan.FromSeconds(61));
        game.ContinueCommand.Execute(null);
        ArcadeShopOfferViewModel cheapest = game.ShopOffers.MinBy(offer => offer.Offer.Price)!;
        host.Sounds.Invocations.Clear();

        cheapest.BuyCommand.Execute(null);

        host.Sounds.Verify(s => s.Play(SoundEffect.Purchase), Times.Once);
        host.Sounds.Verify(s => s.Play(SoundEffect.ButtonClick), Times.Never);
    }

    [Fact]
    public async Task TheTilesFallingAfterAWord_PlayTheQuietTumble()
    {
        var host = new ArcadeTestHost();
        using ArcadeGameViewModel game = await host.GameAsync();
        host.Sounds.Invocations.Clear();

        host.TraceFreshWord(game);

        host.Sounds.Verify(s => s.Play(SoundEffect.Cascade), Times.Once);
    }
}
