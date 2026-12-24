// <copyright file="ConsumableTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Arcade;

using AwesomeAssertions;
using Baffleword.Core.Arcade;
using Baffleword.Core.Dictionary;
using Xunit;
using static Baffleword.Core.Tests.Arcade.ArcadeSessionTests;

/// <summary>
/// The consumables in play. Slow-mo drains the clock at half speed for 15 s, Clock Freeze stops it for 10 s,
/// +15 s adds time (refused on an Endless clock at its maximum), Shake rolls every tile without a modifier again on the
/// session's re-roll stream, and Hint lights the path of the best word not found yet (most points, then alphabetical).
/// Slow-mo while a slow is on, Clock Freeze while frozen and a Hint while the last one is lit are refused and kept;
/// nothing applies once the session is over.
/// </summary>
public sealed class ConsumableTests
{
    private static readonly ArcadeEconomy _economy = ArcadeEconomy.Shipped;

    [Fact]
    public void SlowMo_DrainsTheClockAtHalfSpeed_ForFifteenSeconds()
    {
        (ArcadeSession session, _) = Session(Level(timer: 90));

        ConsumableUse use = ConsumableEffects.Apply(session, _economy.Get("slow-mo"));
        session.Advance(TimeSpan.FromSeconds(10));

        use.IsUsed.Should().BeTrue();
        session.Timer.IsSlowed.Should().BeTrue();
        session.Timer.Remaining.Should().Be(TimeSpan.FromSeconds(85));
        session.Advance(TimeSpan.FromSeconds(10));
        session.Timer.Remaining.Should().Be(TimeSpan.FromSeconds(85 - 2.5 - 5), "the last 5 s of the slow, then 5 s at full speed");
    }

    [Fact]
    public void ClockFreeze_StopsTheClock_ForTenSeconds()
    {
        (ArcadeSession session, _) = Session(Level(timer: 90));

        ConsumableEffects.Apply(session, _economy.Get("clock-freeze")).IsUsed.Should().BeTrue();
        session.Advance(TimeSpan.FromSeconds(10));
        session.Timer.Remaining.Should().Be(TimeSpan.FromSeconds(90));
        session.Advance(TimeSpan.FromSeconds(2));
        session.Timer.Remaining.Should().Be(TimeSpan.FromSeconds(88));
    }

    [Fact]
    public void SlowMoWhileASlowIsOn_AndClockFreezeWhileFrozen_AreRefused_AndChangeNothing()
    {
        (ArcadeSession session, _) = Session(Level(timer: 90));
        ConsumableEffects.Apply(session, _economy.Get("slow-mo")).IsUsed.Should().BeTrue();
        session.Advance(TimeSpan.FromSeconds(5));

        ConsumableUse slowAgain = ConsumableEffects.Apply(session, _economy.Get("slow-mo"));

        slowAgain.Status.Should().Be(ConsumableUseStatus.AlreadyRunning, "a second slow would add nothing, so the player keeps it");
        slowAgain.IsUsed.Should().BeFalse();
        session.Timer.SlowRemaining.Should().Be(TimeSpan.FromSeconds(10));

        ConsumableEffects.Apply(session, _economy.Get("clock-freeze")).IsUsed.Should().BeTrue("a freeze isn't a slow");
        session.Advance(TimeSpan.FromSeconds(4));
        ConsumableUse freezeAgain = ConsumableEffects.Apply(session, _economy.Get("clock-freeze"));
        freezeAgain.Status.Should().Be(ConsumableUseStatus.AlreadyRunning);
        session.Timer.FreezeRemaining.Should().Be(TimeSpan.FromSeconds(6));
        ConsumableEffects.Apply(session, _economy.Get("slow-mo")).Status.Should().Be(ConsumableUseStatus.AlreadyRunning, "the slow waiting out the freeze is still on");
    }

    [Fact]
    public void SlowMoDuringAFreeze_WaitsItOut_ThenRunsItsFullFifteenSeconds()
    {
        (ArcadeSession session, _) = Session(Level(timer: 90));
        ConsumableEffects.Apply(session, _economy.Get("clock-freeze")).IsUsed.Should().BeTrue();

        ConsumableEffects.Apply(session, _economy.Get("slow-mo")).IsUsed.Should().BeTrue("a slow isn't a freeze");
        session.Advance(TimeSpan.FromSeconds(10));

        session.Timer.Remaining.Should().Be(TimeSpan.FromSeconds(90));
        session.Timer.SlowRemaining.Should().Be(TimeSpan.FromSeconds(15), "none of the slow ran while the clock was frozen");
        session.Advance(TimeSpan.FromSeconds(20));
        session.Timer.Remaining.Should().Be(TimeSpan.FromSeconds(90 - 7.5 - 5), "15 s at half speed, then 5 s at full speed");
    }

    [Fact]
    public void PlusFifteen_AddsTime_UpToEndlesssMaximum_AndIsRefusedOnAFullClock()
    {
        (ArcadeSession level, _) = Session(Level(timer: 90));
        (ArcadeSession endless, _) = Session(ArcadeSessionRules.ForEndless(ArcadeCatalog.Default.Endless));
        ConsumableDefinition plus15 = _economy.Get("plus-15");

        ConsumableEffects.Apply(level, plus15).TimeAdded.Should().Be(TimeSpan.FromSeconds(15));
        level.Timer.Remaining.Should().Be(TimeSpan.FromSeconds(105));
        ConsumableEffects.Apply(endless, plus15).TimeAdded.Should().Be(TimeSpan.FromSeconds(15), "60 s to 75 s");
        ConsumableEffects.Apply(endless, plus15).TimeAdded.Should().Be(TimeSpan.FromSeconds(15), "75 s to the 90 s maximum");
        ConsumableUse full = ConsumableEffects.Apply(endless, plus15);
        full.Status.Should().Be(ConsumableUseStatus.ClockFull, "nothing would be added, so the player keeps it");
        full.IsUsed.Should().BeFalse();
    }

    [Fact]
    public void Shake_RollsEveryPlainTileAgain_KeepingTheModifiedTilesAndEveryTilesIdAndSquare()
    {
        (ArcadeSession session, _) = Session(Level(spawns: [new(GoldModifier.ModifierId, 1.0, 2)]));
        ArcadeTile[] before = [.. session.Board.Tiles];

        ConsumableUse use = ConsumableEffects.Apply(session, _economy.Get("shake"));

        use.IsUsed.Should().BeTrue();
        use.Shake!.Rolled.Should().HaveCount(14).And.NotContain([new TilePosition(0, 0), new TilePosition(0, 1)]);
        session.Board.Tiles.Select(tile => tile.Id).Should().Equal(before.Select(tile => tile.Id), "tiles keep their ids and squares");
        session.Board.Tiles.Take(2).Should().Equal(before.Take(2), "the Gold tiles stay as they were");
        session.Board.Tiles.Select(tile => tile.Face).Should().NotEqual(before.Select(tile => tile.Face));
        session.Board.Tiles.Select(tile => tile.Die).Order().Should().Equal(before.Select(tile => tile.Die).Order(), "every die stays on the board once");

        (ArcadeSession twin, _) = Session(Level(spawns: [new(GoldModifier.ModifierId, 1.0, 2)]));
        ConsumableEffects.Apply(twin, _economy.Get("shake"));
        twin.Board.Tiles.Should().Equal(session.Board.Tiles, "the same seed shakes the same way");
    }

    [Fact]
    public void Hint_FindsTheBestWordNotFoundYet_MostPointsThenAlphabetical()
    {
        (ArcadeSession session, _) = Session(Level(), "PAN", "TAP");

        ConsumableUse first = ConsumableEffects.Apply(session, _economy.Get("hint"));

        first.IsUsed.Should().BeTrue();
        first.Hint!.Word.Should().Be("PAN", "PAN's P (40) outscores TAP's T (0)");
        first.Hint.Points.Should().Be(160);
        first.Hint.Path.Should().Equal(Path((0, 1), (1, 1), (1, 2)));
        session.Submit(Path((0, 1), (1, 1), (1, 2)));
        ConsumableEffects.Apply(session, _economy.Get("hint")).Hint?.Word.Should().NotBe("PAN", "a word found already is never hinted");
    }

    [Fact]
    public void Hint_BreaksATieInPoints_Alphabetically()
    {
        (ArcadeSession session, _) = Session(Level(), "TAP", "PAT");

        ArcadeHint? hint = ConsumableEffects.Apply(session, _economy.Get("hint")).Hint;

        hint!.Word.Should().Be("PAT", "PAT and TAP score the same, and PAT comes first");
    }

    [Fact]
    public void HintWhileTheLastHintIsLit_IsRefused_UntilAWordIsFoundOrTheBoardIsShaken()
    {
        (ArcadeSession session, _) = Session(Level(), "PAN", "TAP");
        ArcadeHint lit = ConsumableEffects.Apply(session, _economy.Get("hint")).Hint!;
        session.LitHint.Should().Be(lit);

        ConsumableUse again = ConsumableEffects.Apply(session, _economy.Get("hint"));

        again.Status.Should().Be(ConsumableUseStatus.HintStillLit, "it would light the same tiles, so the player keeps it");
        again.IsUsed.Should().BeFalse();
        session.Submit(Path((0, 0), (0, 1))).Status.Should().NotBe(ArcadeWordStatus.Valid);
        ConsumableEffects.Apply(session, _economy.Get("hint")).Status.Should().Be(ConsumableUseStatus.HintStillLit, "a miss leaves the board as it was");

        session.Submit(lit.Path).Status.Should().Be(ArcadeWordStatus.Valid);
        session.LitHint.Should().BeNull("a word found cascades the board");
        ConsumableEffects.Apply(session, _economy.Get("hint")).Status.Should().NotBe(ConsumableUseStatus.HintStillLit);

        (ArcadeSession shaken, _) = Session(Level(), "PAN", "TAP");
        ConsumableEffects.Apply(shaken, _economy.Get("hint")).IsUsed.Should().BeTrue();
        ConsumableEffects.Apply(shaken, _economy.Get("shake")).IsUsed.Should().BeTrue();
        shaken.LitHint.Should().BeNull("a Shake rolls the board again");
        ConsumableEffects.Apply(shaken, _economy.Get("hint")).Status.Should().NotBe(ConsumableUseStatus.HintStillLit);
    }

    [Fact]
    public void Hint_WithNoWordLeft_AppliesNothing()
    {
        (ArcadeSession session, _) = Session(Level());

        ConsumableUse use = ConsumableEffects.Apply(session, _economy.Get("hint"));

        use.Status.Should().Be(ConsumableUseStatus.NothingToHint);
        use.IsUsed.Should().BeFalse();
    }

    [Fact]
    public void OnceTheSessionIsOver_NoConsumableApplies()
    {
        (ArcadeSession session, TrieDictionaryProvider _) = Session(Level(timer: 90), "PAN");
        session.End();
        TimeSpan remaining = session.Timer.Remaining;
        ArcadeTile[] tiles = [.. session.Board.Tiles];

        _economy.Consumables.Select(consumable => ConsumableEffects.Apply(session, consumable).Status).Should().AllBeEquivalentTo(ConsumableUseStatus.SessionOver);
        session.Timer.Remaining.Should().Be(remaining);
        (session.Timer.IsSlowed, session.Timer.IsFrozen).Should().Be((false, false));
        session.Board.Tiles.Should().Equal(tiles);
    }
}
