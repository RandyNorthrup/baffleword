// <copyright file="BossFightTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Arcade;

using AwesomeAssertions;
using Baffleword.Core.Arcade;
using Xunit;

/// <summary>
/// Every valid word damages the boss by its arcade score; the boss attacks when its visible countdown ends,
/// after a telegraph of at least 1.5 s; below half its HP it enters phase 2, with a shorter countdown and stronger attacks;
/// at zero HP the level is cleared with stars by the time left, and when the clock runs out first it fails; the same seed
/// and moves give the same fight.
/// </summary>
public sealed class BossFightTests
{
    internal static BossDefinition MoleKing => ArcadeCatalog.Default.GetWorld("meadow").Levels[^1].Boss!;

    [Fact]
    public void EveryValidWord_DamagesTheBossByItsArcadeScore_TheComboIncluded()
    {
        BossArena arena = BossArena.Start(MoleKing);
        ArcadeWordResult first = arena.SubmitAWord(3);
        ArcadeWordResult second = arena.SubmitAWord(3);

        first.Boss!.Damage.Should().Be(first.Score!.Total);
        second.Score!.ComboHundredths.Should().BeGreaterThan(100, "control: the second word scores with the combo");
        second.Boss!.Damage.Should().Be(second.Score.Total, "the arcade score, combo included");
        arena.Fight.Hp.Should().Be(MoleKing.Hp - first.Score.Total - second.Score.Total);
        second.Boss.HpLeft.Should().Be(arena.Fight.Hp);
    }

    [Fact]
    public void TheBoss_AttacksWhenItsVisibleCountdownEnds_AfterATelegraphOfAtLeast1_5s()
    {
        BossArena arena = BossArena.Start(MoleKing);

        ArcadeTick before = arena.Session.Advance(TimeSpan.FromSeconds(11.9));
        TimeSpan shown = arena.Fight.CountdownLeft;
        ArcadeTick telegraph = arena.Session.Advance(TimeSpan.FromSeconds(0.2));
        BossStance holding = arena.Fight.Stance;
        ArcadeTick held = arena.Session.Advance(TimeSpan.FromSeconds(1.35));
        ArcadeTick attack = arena.Session.Advance(TimeSpan.FromSeconds(0.2));

        (before.Boss.Count, shown).Should().Be((0, TimeSpan.FromSeconds(0.1)), "the countdown shows the time to the telegraph");
        BossNotice warned = telegraph.Boss.Should().ContainSingle().Which;
        (warned.Kind, warned.At, holding).Should().Be((BossNoticeKind.Telegraph, TimeSpan.FromSeconds(12), BossStance.Telegraph));
        held.Boss.Should().BeEmpty("the telegraph lasts its 1.5 s");
        BossNotice struck = attack.Boss.Should().ContainSingle().Which;
        struck.Kind.Should().Be(BossNoticeKind.Attack);
        (struck.At - warned.At).Should().BeGreaterThanOrEqualTo(BossDefinition.ShortestTelegraph);
        struck.Squares.Should().ContainSingle("phase 1 steals one letter");
        (arena.Fight.Stance, arena.Fight.CountdownLeft).Should().Be((BossStance.Countdown, TimeSpan.FromSeconds(12) - (TimeSpan.FromSeconds(13.65) - struck.At)));
    }

    [Fact]
    public void BelowHalfItsHp_TheBossEntersPhase2_WithItsShorterCountdown_AndStrongerAttacks()
    {
        // The same seed and move score the same: measure the first word, then give the boss HP it takes below half.
        int score = BossArena.Start(MoleKing).SubmitAWord(3).Score!.Total;
        BossArena arena = BossArena.Start(MoleKing with { Hp = score + (score / 2) });

        ArcadeWordResult word = arena.SubmitAWord(3);
        TimeSpan countdown = arena.Fight.CountdownLeft;
        ArcadeTick attack = arena.Session.Advance(countdown + MoleKing.Telegraph + TimeSpan.FromMilliseconds(1));

        (word.Boss!.EnteredPhaseTwo, word.Boss.Defeated, arena.Fight.Phase).Should().Be((true, false, 2));
        countdown.Should().BeLessThanOrEqualTo(TimeSpan.FromSeconds(8), "phase 2's countdown is shorter");
        attack.Boss.Single(notice => notice.Kind == BossNoticeKind.Attack).Squares.Should().HaveCount(2, "phase 2 steals two letters");
    }

    [Fact]
    public void AtZeroHp_TheBossIsBeaten_AndPlayEnds()
    {
        BossArena arena = BossArena.Start(MoleKing with { Hp = 1 });

        ArcadeWordResult word = arena.SubmitAWord(3);
        ArcadeTick after = arena.Session.Advance(TimeSpan.FromSeconds(30));

        (word.Boss!.Defeated, word.Boss.HpLeft, arena.Fight.IsDefeated, arena.Session.IsOver).Should().Be((true, 0, true, true));
        after.Boss.Should().BeEmpty("a beaten boss attacks no more");
    }

    [Fact]
    public void TheSameSeedAndMoves_GiveTheSameFight()
    {
        static (int Hp, string Holes) Play()
        {
            BossArena arena = BossArena.Start(MoleKing);
            arena.SubmitAWord(3);
            arena.Session.Advance(TimeSpan.FromSeconds(14));
            arena.SubmitAWord(4);
            arena.Session.Advance(TimeSpan.FromSeconds(14));
            return (arena.Fight.Hp, string.Join(";", arena.Session.Board.Positions.Where(square => arena.Session.Board.TileAt(square).Modifier?.Id == HoleModifier.ModifierId)));
        }

        (int Hp, string Holes) one = Play();
        (int Hp, string Holes) two = Play();

        two.Should().Be(one);
        one.Holes.Should().NotBeEmpty("control: the boss attacked");
    }
}
