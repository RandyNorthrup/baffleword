// <copyright file="ArcadeBankTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Arcade;

using AwesomeAssertions;
using Baffleword.Core.Arcade;
using Xunit;

/// <summary>
/// The consumable bank. Each consumable stacks up to the catalog's cap of 5, a full stack takes no more, and
/// taking from an empty one takes nothing; a level's three slots start from the last loadout, keeping what the bank
/// still holds, and fill the rest from the bank in catalog order.
/// </summary>
public sealed class ArcadeBankTests
{
    private static readonly ArcadeEconomy _economy = ArcadeEconomy.Shipped;

    [Fact]
    public void AStack_HoldsUpToTheCap_AndTakesNoMore()
    {
        var bank = new ConsumableBank(_economy.StackCap);

        for (int i = 0; i < 5; i++)
        {
            bank.TryAdd("hint").Should().BeTrue();
        }

        bank.TryAdd("hint").Should().BeFalse("the bank keeps 5 of a consumable at most");
        bank.CountOf("hint").Should().Be(5);
        bank.IsFull("hint").Should().BeTrue();
        bank.Total.Should().Be(5);
    }

    [Fact]
    public void Taking_TakesOne_AndAnEmptyStackGivesNothing()
    {
        var bank = new ConsumableBank(5, [new("shake", 1)]);

        bank.TryTake("shake").Should().BeTrue();
        bank.TryTake("shake").Should().BeFalse();
        bank.CountOf("shake").Should().Be(0);
        bank.Counts.Should().BeEmpty("a used-up stack is gone");
    }

    [Fact]
    public void SavedCounts_AboveTheCap_AreHeldAtTheCap()
    {
        var bank = new ConsumableBank(5, [new("slow-mo", 9), new("hint", 0)]);

        bank.CountOf("slow-mo").Should().Be(5);
        bank.Counts.Keys.Should().Equal("slow-mo");
        FluentActions.Invoking(() => new ConsumableBank(0)).Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => new ConsumableBank(5, [new("hint", -1)])).Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void ALevelsSlots_KeepTheLastLoadout_WhatTheBankStillHolds_AndFillTheRest()
    {
        var bank = new ConsumableBank(5, [new("hint", 2), new("shake", 1), new("slow-mo", 1), new("plus-15", 3)]);

        IReadOnlyList<string?> slots = ConsumableLoadout.Fill(["shake", "clock-freeze", "hint"], bank, _economy);

        slots.Should().Equal("shake", "slow-mo", "hint");
    }

    [Fact]
    public void WithNoLoadout_TheSlotsFillInCatalogOrder_AndStayEmptyWhenTheBankRunsOut()
    {
        var bank = new ConsumableBank(5, [new("hint", 1), new("clock-freeze", 1)]);

        ConsumableLoadout.Fill([], bank, _economy).Should().Equal("clock-freeze", "hint", null);

        // A consumable takes one slot, and an id the catalog doesn't know takes none.
        ConsumableLoadout.Fill(["hint", "hint", "nonsense"], bank, _economy).Should().Equal("hint", "clock-freeze", null);
        ConsumableLoadout.Fill([], new ConsumableBank(5), _economy).Should().Equal(null, null, null);
    }
}
