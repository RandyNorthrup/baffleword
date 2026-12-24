// <copyright file="ArcadeGameViewModelConsumableTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.ViewModels;

using AwesomeAssertions;
using Baffleword.App.ViewModels;
using Baffleword.Core.Arcade;
using Baffleword.Fx;
using Xunit;

/// <summary>
/// The consumables in play. A level's three slots start from the last loadout and the bank; using a slot
/// applies its effect (Slow-mo, Clock Freeze, +15 s, Shake, Hint) and takes one from the bank, which is saved; a slot
/// with none left can't be used, and nothing can be used once the time is up. A Slow-mo used while another
/// waits out a freeze is refused as waiting (one running unfrozen is already on), and the clock shows it beside
/// "Frozen".
/// </summary>
public sealed class ArcadeGameViewModelConsumableTests
{
    [Fact]
    public async Task TheSlots_StartFromTheLastLoadout_FilledFromTheBank()
    {
        var host = new ArcadeTestHost(bank: [new("hint", 2), new("slow-mo", 1), new("shake", 3)]);
        host.EconomyStore.State = host.EconomyStore.State! with { Loadout = ["hint", null, "plus-15"] };

        using ArcadeGameViewModel game = await host.GameAsync();

        game.Slots.Select(slot => (slot.Name, slot.Count, slot.KeyText)).Should().Equal(
            ("Hint", 2, "1"),
            ("Slow-mo", 1, "2"),
            ("Shake", 3, "3"));
        game.Slots.Should().AllSatisfy(slot => slot.CanUse.Should().BeTrue());
        host.Economy.Loadout.Should().Equal("hint", "slow-mo", "shake");
    }

    [Fact]
    public async Task SlowMo_SlowsTheClock_AndIsTakenFromTheBank()
    {
        var host = new ArcadeTestHost(bank: [new("slow-mo", 1)]);
        using ArcadeGameViewModel game = await host.GameAsync();
        ArcadeSlotViewModel slot = game.Slots[0];

        slot.UseCommand.Execute(null);
        await host.PlayForAsync(game, TimeSpan.FromSeconds(10));

        game.IsSlowed.Should().BeTrue();
        game.ClockStateText.Should().Be("Slowed");
        game.FeedbackText.Should().StartWith("Slow-mo");
        game.TimeText.Should().Be("1:35", "ten seconds at half speed drain five");
        host.Economy.Bank.CountOf("slow-mo").Should().Be(0);
        host.EconomyStore.State!.Bank.Should().NotContainKey("slow-mo", "the use is saved");
        (slot.Count, slot.CanUse).Should().Be((0, false));
    }

    [Fact]
    public async Task ClockFreeze_AndPlusFifteen_ChangeTheClock()
    {
        var host = new ArcadeTestHost(bank: [new("clock-freeze", 1), new("plus-15", 1)]);
        using ArcadeGameViewModel game = await host.GameAsync();

        game.Slots.Single(slot => slot.Name == "+15 s").UseCommand.Execute(null);
        game.TimeText.Should().Be("1:55");
        game.Slots.Single(slot => slot.Name == "Clock Freeze").UseCommand.Execute(null);
        await host.PlayForAsync(game, TimeSpan.FromSeconds(5));

        (game.IsFrozen, game.ClockStateText, game.TimeText).Should().Be((true, "Frozen", "1:55"));
    }

    [Fact]
    public async Task Hint_LightsThePathOfTheBestWordLeft()
    {
        var host = new ArcadeTestHost(bank: [new("hint", 1)]);
        using ArcadeGameViewModel game = await host.GameAsync();
        ArcadeTileViewModel[] run = ArcadeTestHost.FreshRun(game);
        host.Words.LoadWords([string.Concat(run.Select(tile => tile.Face))]);

        game.Slots[0].UseCommand.Execute(null);

        game.Tiles.Where(tile => tile.IsHinted).Should().BeEquivalentTo(run, "the only word on the board is lit");
        host.Effects.Commands.Should().Contain(command => command.Kind == FxCommandKind.HintTrail);
        game.FeedbackText.Should().StartWith("Hint");
        host.Economy.Bank.CountOf("hint").Should().Be(0);
    }

    [Fact]
    public async Task SlowMoWhileSlowed_AndClockFreezeWhileFrozen_AreRefused_AndKeptInTheBank()
    {
        var host = new ArcadeTestHost(bank: [new("slow-mo", 2), new("clock-freeze", 2)]);
        using ArcadeGameViewModel game = await host.GameAsync();
        ArcadeSlotViewModel slow = game.Slots.Single(slot => slot.Name == "Slow-mo");
        ArcadeSlotViewModel freeze = game.Slots.Single(slot => slot.Name == "Clock Freeze");

        slow.UseCommand.Execute(null);
        slow.UseCommand.Execute(null);

        (game.FeedbackText, game.IsFeedbackBad).Should().Be(("Slow-mo is already on", true));
        host.Economy.Bank.CountOf("slow-mo").Should().Be(1, "the second one did nothing");
        freeze.UseCommand.Execute(null);
        freeze.UseCommand.Execute(null);
        (game.FeedbackText, game.IsFeedbackBad).Should().Be(("The clock is already frozen", true));
        host.Economy.Bank.CountOf("clock-freeze").Should().Be(1);
        (slow.Count, freeze.Count).Should().Be((1, 1));
    }

    [Fact]
    public async Task ASlowMoWaitingOutAFreeze_RefusesAnotherAsWaiting_AndTheClockShowsItBesideFrozen()
    {
        var host = new ArcadeTestHost(bank: [new("slow-mo", 2), new("clock-freeze", 1)]);
        using ArcadeGameViewModel game = await host.GameAsync();
        ArcadeSlotViewModel slow = game.Slots.Single(slot => slot.Name == "Slow-mo");
        game.Slots.Single(slot => slot.Name == "Clock Freeze").UseCommand.Execute(null);
        slow.UseCommand.Execute(null);
        await host.PlayForAsync(game, TimeSpan.FromSeconds(2));

        slow.UseCommand.Execute(null);

        (game.FeedbackText, game.IsFeedbackBad).Should().Be(("Slow-mo is waiting out the freeze", true), "the first Slow-mo waits for the clock to move again");
        (game.IsFrozen, game.IsSlowWaiting, game.ClockStateText).Should().Be((true, true, "Frozen · Slow-mo waiting"));
        host.Economy.Bank.CountOf("slow-mo").Should().Be(1, "the refused one stays in the bank");
    }

    [Fact]
    public async Task OnceTheFreezeEnds_TheWaitingSlowMoRuns_AndAnotherIsAlreadyOn()
    {
        var host = new ArcadeTestHost(bank: [new("slow-mo", 2), new("clock-freeze", 1)]);
        using ArcadeGameViewModel game = await host.GameAsync();
        ArcadeSlotViewModel slow = game.Slots.Single(slot => slot.Name == "Slow-mo");
        game.Slots.Single(slot => slot.Name == "Clock Freeze").UseCommand.Execute(null);
        slow.UseCommand.Execute(null);
        await host.PlayForAsync(game, TimeSpan.FromSeconds(12));

        slow.UseCommand.Execute(null);

        (game.IsFrozen, game.IsSlowWaiting, game.IsSlowed, game.ClockStateText).Should().Be((false, false, true, "Slowed"));
        game.FeedbackText.Should().Be("Slow-mo is already on");
    }

    [Fact]
    public async Task AHintWhileTheLastIsLit_IsRefused_AndKeptInTheBank()
    {
        var host = new ArcadeTestHost(bank: [new("hint", 2)]);
        using ArcadeGameViewModel game = await host.GameAsync();
        ArcadeTileViewModel[] run = ArcadeTestHost.FreshRun(game);
        host.Words.LoadWords([string.Concat(run.Select(tile => tile.Face))]);

        game.Slots[0].UseCommand.Execute(null);
        game.Slots[0].UseCommand.Execute(null);

        (game.FeedbackText, game.IsFeedbackBad).Should().Be(("Trace the lit tiles first", true));
        game.Tiles.Where(tile => tile.IsHinted).Should().BeEquivalentTo(run, "the first hint stays lit");
        host.Economy.Bank.CountOf("hint").Should().Be(1);
    }

    [Fact]
    public async Task AHintWithNoWordLeft_IsRefused_AndKeptInTheBank()
    {
        var host = new ArcadeTestHost(bank: [new("hint", 1)]);
        using ArcadeGameViewModel game = await host.GameAsync();

        game.Slots[0].UseCommand.Execute(null);

        game.FeedbackText.Should().Be("No word is left to hint");
        game.IsFeedbackBad.Should().BeTrue();
        host.Economy.Bank.CountOf("hint").Should().Be(1);
    }

    [Fact]
    public async Task Shake_RollsThePlainTiles_AndTheScreenAnimatesIt()
    {
        var host = new ArcadeTestHost(bank: [new("shake", 1)]);
        using ArcadeGameViewModel game = await host.GameAsync();
        string before = string.Concat(game.Tiles.OrderBy(tile => tile.Row).ThenBy(tile => tile.Column).Select(tile => tile.Face));
        ArcadeCascadeEventArgs? change = null;
        game.CascadePlayed += (_, e) => change = e;

        game.Slots[0].UseCommand.Execute(null);

        change.Should().NotBeNull();
        change!.Shaken.Should().NotBeEmpty();
        change.Cascade.Should().Be(CascadeResult.None);
        string after = string.Concat(game.Tiles.OrderBy(tile => tile.Row).ThenBy(tile => tile.Column).Select(tile => tile.Face));
        after.Should().NotBe(before);
        after.Should().Be(string.Concat(game.Session!.Board.Tiles.Select(tile => tile.Face)), "the tiles show the shaken board");
    }

    [Fact]
    public async Task OnceTheTimeIsUp_NoSlotCanBeUsed()
    {
        var host = new ArcadeTestHost(bank: [new("slow-mo", 2)]);
        using ArcadeGameViewModel game = await host.GameAsync();

        await host.PlayForAsync(game, TimeSpan.FromSeconds(101));

        game.IsPlaying.Should().BeFalse();
        game.Slots[0].CanUse.Should().BeFalse();
        game.Slots[0].UseCommand.CanExecute(null).Should().BeFalse();
        host.Economy.Bank.CountOf("slow-mo").Should().Be(2);
    }
}
