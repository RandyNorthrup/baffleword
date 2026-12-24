// <copyright file="ArcadeTargetingViewModelTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.ViewModels;

using AwesomeAssertions;
using Baffleword.App.ViewModels;
using Baffleword.Core.Arcade;
using Xunit;

/// <summary>
/// Picking: a targeted consumable lights the tiles it can take and takes only those; a second click lets a pick
/// go; with all it takes it is used at once, and a Lightning Rod with 2 or 3 picks is used when the player says Done;
/// canceling keeps it; the lit tiles follow the board, letting go of a pick it can no longer take; a pick follows its
/// tile when the board moves it.
/// </summary>
public sealed class ArcadeTargetingViewModelTests
{
    private static readonly TilePosition[] _squares = [new(0, 0), new(0, 1), new(1, 1), new(2, 2), new(3, 3)];

    // The tiles on those squares, ids 10 to 14.
    private static readonly ArcadeTarget[] _targets = [.. _squares.Select((square, i) => new ArcadeTarget(10 + i, square))];

    [Fact]
    public void ASwap_TakesOnlyLitTiles_LetsAPickGo_AndIsUsedWithItsSecondPick()
    {
        var targeting = new ArcadeTargetingViewModel();
        var used = new List<ArcadeTargetsPickedEventArgs>();
        targeting.Confirmed += (_, e) => used.Add(e);
        targeting.Begin(Consumable(ConsumableKind.Swap), _targets[..4]);

        bool unlit = targeting.Pick(_squares[4]);
        targeting.Pick(_squares[0]);
        string second = targeting.Prompt;
        targeting.Pick(_squares[0]);
        int afterLettingGo = targeting.PickedSquares().Length;
        targeting.Pick(_squares[1]);
        targeting.Pick(_squares[2]);

        unlit.Should().BeFalse("a tile the Swap can't take isn't picked");
        second.Should().Be("Swap: pick the tile to swap it with");
        afterLettingGo.Should().Be(0, "a second click lets the pick go");
        used.Should().ContainSingle().Which.Picks.Should().Equal(_squares[1], _squares[2]);
        targeting.IsActive.Should().BeFalse("it was used");
    }

    [Fact]
    public void ALightningRod_IsUsedWhenThePlayerSaysDone_With2Or3Picks_OrAtOnceWith4()
    {
        var targeting = new ArcadeTargetingViewModel();
        var used = new List<int>();
        targeting.Confirmed += (_, e) => used.Add(e.Picks.Count);
        targeting.Begin(Consumable(ConsumableKind.LightningRod), _targets);

        targeting.Pick(_squares[0]);
        bool doneWithOne = targeting.ConfirmCommand.CanExecute(null);
        targeting.Pick(_squares[1]);
        targeting.ConfirmCommand.Execute(null);
        targeting.Begin(Consumable(ConsumableKind.LightningRod), _targets);
        foreach (TilePosition square in _squares[..4])
        {
            targeting.Pick(square);
        }

        (targeting.IsMultiple, doneWithOne).Should().Be((false, false), "it is used now, and Done needed two");
        used.Should().Equal(2, 4);
    }

    [Fact]
    public void Cancelling_KeepsTheConsumable_AndTheLitTilesFollowTheBoard()
    {
        var targeting = new ArcadeTargetingViewModel();
        int cancelled = 0;
        targeting.Canceled += (_, _) => cancelled++;
        targeting.Begin(Consumable(ConsumableKind.LightningRod), _targets);
        targeting.Pick(_squares[0]);
        targeting.Pick(_squares[1]);

        targeting.Follow([_targets[1], _targets[2]]);
        IReadOnlyList<TilePosition> followed = targeting.PickedSquares();
        bool lit = targeting.CanTake(_squares[2]) && !targeting.CanTake(_squares[0]);
        targeting.CancelCommand.Execute(null);

        followed.Should().Equal([_squares[1]], "a pick the board no longer allows is let go");
        lit.Should().BeTrue();
        (cancelled, targeting.IsActive, targeting.Prompt).Should().Be((1, false, string.Empty));
    }

    [Theory]
    [InlineData(ConsumableKind.Wild, "Wild: pick a plain tile to make it a wildcard")]
    [InlineData(ConsumableKind.Hammer, "Hammer: pick an Ash or frozen tile to smash")]
    [InlineData(ConsumableKind.LightningRod, "Lightning Rod: pick 2 to 4 tiles for the next storm (0 picked)")]
    public void ThePrompt_SaysWhatToPick(ConsumableKind kind, string prompt)
    {
        var targeting = new ArcadeTargetingViewModel();

        targeting.Begin(Consumable(kind), _targets);

        (targeting.Prompt, targeting.Icon, targeting.IsMultiple).Should().Be((prompt, Consumable(kind).Icon, kind == ConsumableKind.LightningRod));
    }

    [Fact]
    public void APick_FollowsItsTile_WhenTheBoardMovesIt_AndIsLetGoWhenTheTileIsGone()
    {
        var targeting = new ArcadeTargetingViewModel();
        var used = new List<IReadOnlyList<TilePosition>>();
        targeting.Confirmed += (_, e) => used.Add(e.Picks);
        targeting.Begin(Consumable(ConsumableKind.LightningRod), _targets);
        targeting.Pick(_squares[0]);
        targeting.Pick(_squares[1]);

        // The board turns: tile 10 moves to (0, 3), tile 11 to (1, 3); a newcomer, tile 99, stands on (0, 0).
        targeting.Follow([new(10, new(0, 3)), new(11, new(1, 3)), new(99, new(0, 0)), _targets[2]]);
        IReadOnlyList<TilePosition> followed = targeting.PickedSquares();
        bool newcomerPicked = targeting.IsPicked(new(0, 0));
        targeting.Follow([new(11, new(1, 3)), new(99, new(0, 0)), _targets[2]]);
        IReadOnlyList<TilePosition> afterTheTileWent = targeting.PickedSquares();
        targeting.Pick(_squares[2]);
        targeting.ConfirmCommand.Execute(null);

        followed.Should().Equal([new TilePosition(0, 3), new TilePosition(1, 3)], "each pick moved with its tile");
        newcomerPicked.Should().BeFalse("the tile that moved onto a picked square isn't picked");
        afterTheTileWent.Should().Equal([new TilePosition(1, 3)], "a pick whose tile is gone is let go");
        used.Should().ContainSingle().Which.Should().Equal(new TilePosition(1, 3), _squares[2]);
    }

    private static ConsumableDefinition Consumable(ConsumableKind kind) => ArcadeCatalog.Default.Economy.Consumables.Single(item => item.Kind == kind);
}
