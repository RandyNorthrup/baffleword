// <copyright file="BossAttackTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Arcade;

using AwesomeAssertions;
using Baffleword.Core.Arcade;
using Baffleword.Core.Models;
using Xunit;

/// <summary>
/// The Mole King steals letters into holes that a word next to them bonks back; the Ice Dragon freezes a column
/// (two layers, three in phase 2); the Fire Dragon inhales for 3 s and burns a row (a row and a column in phase 2) whose
/// tiles flame for 5 s with a flame bonus, then turn to Ash, unless a 7+ letter word interrupts the inhale; the Thunderbird
/// strikes, floods and gusts in turn, two attacks a countdown in phase 2, and Lightning Rod and Anchor counter it.
/// </summary>
public sealed class BossAttackTests
{
    private static readonly TimeSpan _toFirstAttack = TimeSpan.FromSeconds(13.6);

    private static BossDefinition IceDragon => ArcadeCatalog.Default.GetWorld("glacier").Levels[^1].Boss!;

    private static BossDefinition FireDragon => ArcadeCatalog.Default.GetWorld("caldera").Levels[^1].Boss!;

    private static BossDefinition Thunderbird => ArcadeCatalog.Default.GetWorld("storm").Levels[^1].Boss!;

    [Fact]
    public void TheMoleKing_StealsALetterIntoAHole_ThatCantBeTraced_AndAWordNextToItBonksHimAndReturnsTheLetter()
    {
        BossArena arena = BossArena.Start(BossFightTests.MoleKing);
        ArcadeBoard board = arena.Session.Board;

        TilePosition hole = arena.Session.Advance(_toFirstAttack).Boss.Single(notice => notice.Kind == BossNoticeKind.Attack).Squares.Single();
        ArcadeTile stolen = board.TileAt(hole);
        ArcadeWordResult bonk = arena.SubmitAWord(3, square => board.NeighborsOf(square).Contains(hole));

        (stolen.Modifier?.Id, stolen.IsSelectable).Should().Be((HoleModifier.ModifierId, false));
        (bonk.Boss!.Bonks, bonk.Boss.Damage).Should().Be((1, bonk.Score!.Total + BossFightTests.MoleKing.BonkDamage), "the bonk adds 400 to the word's score");
        board.TryFind(stolen.Id, out TilePosition back).Should().BeTrue();
        (board.TileAt(back).Modifier, board.TileAt(back).Face).Should().Be((null, stolen.Face), "the letter comes back");
    }

    [Fact]
    public void TheIceDragon_FreezesAColumn_TwoLayersDeep_AndThreeInPhase2()
    {
        int score = BossArena.Start(IceDragon).SubmitAWord(3).Score!.Total;
        BossArena first = BossArena.Start(IceDragon);
        BossArena enraged = BossArena.Start(IceDragon with { Hp = score + (score / 2) });

        IReadOnlyList<TilePosition> frozen = first.Session.Advance(_toFirstAttack).Boss.Single(notice => notice.Kind == BossNoticeKind.Attack).Squares;
        enraged.SubmitAWord(3);
        IReadOnlyList<TilePosition> deeper = enraged.Session.Advance(enraged.Fight.CountdownLeft + IceDragon.Telegraph + TimeSpan.FromMilliseconds(1))
            .Boss.Single(notice => notice.Kind == BossNoticeKind.Attack).Squares;

        frozen.Should().NotBeEmpty().And.AllSatisfy(square => square.Column.Should().Be(frozen[0].Column, "one column"));
        frozen.Should().AllSatisfy(square => first.Session.Board.TileAt(square).ModifierState.Charges.Should().Be(2));
        first.Session.Board.TileAt(frozen[0]).Modifier!.Id.Should().Be(FrozenModifier.ModifierId);
        deeper.Should().NotBeEmpty().And.AllSatisfy(square => enraged.Session.Board.TileAt(square).ModifierState.Charges.Should().Be(3, "phase 2 freezes three layers"));
    }

    [Fact]
    public void TheFireDragon_InhalesFor3s_ThenBurnsARow_WhoseTilesFlameWithABonus_ThenTurnToAsh()
    {
        BossArena arena = BossArena.Start(FireDragon, GameMode.BigBoard);
        ArcadeBoard board = arena.Session.Board;

        ArcadeTick inhale = arena.Session.Advance(TimeSpan.FromSeconds(12.1));
        ArcadeTick early = arena.Session.Advance(TimeSpan.FromSeconds(2.8));
        IReadOnlyList<TilePosition> burned = arena.Session.Advance(TimeSpan.FromSeconds(0.2)).Boss.Single(notice => notice.Kind == BossNoticeKind.Attack).Squares;
        ArcadeWordResult through = arena.SubmitAWord(4, square => board.TileAt(square).Modifier?.Id == FlamingModifier.ModifierId);
        int flaming = burned.Count(square => board.TileAt(square).Modifier?.Id == FlamingModifier.ModifierId);
        arena.Session.Advance(TimeSpan.FromSeconds(5.1));

        inhale.Boss.Should().ContainSingle(notice => notice.Kind == BossNoticeKind.Telegraph);
        early.Boss.Should().BeEmpty("the inhale lasts 3 s");
        burned.Should().NotBeEmpty().And.AllSatisfy(square => square.Row.Should().Be(burned[0].Row, "one row"));
        through.Effects.Should().ContainSingle(effect => effect.Trigger == ModifierTrigger.Boss && effect.Effect == new ScoreBonusEffect(FireDragon.FlameBonus));
        through.Boss!.Damage.Should().Be(through.Score!.Total + FireDragon.FlameBonus, "the flame bonus scores, and the boss takes it");
        flaming.Should().BeGreaterThan(0, "control: some burned tiles were left to burn out");
        board.Count(AshModifier.ModifierId).Should().Be(flaming, "after 5 s the flames left turn to Ash");
        board.Count(FlamingModifier.ModifierId).Should().Be(0);
    }

    [Fact]
    public void ASevenLetterWord_DuringTheFireDragonsInhale_InterruptsTheBreath()
    {
        BossArena arena = BossArena.Start(FireDragon, GameMode.BigBoard);

        arena.Session.Advance(TimeSpan.FromSeconds(12.5));
        ArcadeWordResult word = arena.SubmitAWord(7);
        ArcadeTick after = arena.Session.Advance(TimeSpan.FromSeconds(3));

        (word.Boss!.Interrupted, word.Boss.Damage).Should().Be((true, word.Score!.Total + FireDragon.InterruptDamage));
        after.Boss.Should().NotContain(notice => notice.Kind == BossNoticeKind.Attack, "the breath was interrupted");
        arena.Session.Board.Count(FlamingModifier.ModifierId).Should().Be(0);
        arena.Fight.Stance.Should().Be(BossStance.Countdown, "the countdown starts again");
    }

    [Fact]
    public void InPhase2_TheFireDragon_BurnsARowAndAColumn()
    {
        int score = BossArena.Start(FireDragon, GameMode.BigBoard).SubmitAWord(4).Score!.Total;
        BossArena arena = BossArena.Start(FireDragon with { Hp = score + (score / 2) }, GameMode.BigBoard);

        arena.SubmitAWord(4);
        IReadOnlyList<TilePosition> burned = arena.Session.Advance(arena.Fight.CountdownLeft + FireDragon.Telegraph + TimeSpan.FromMilliseconds(1))
            .Boss.Single(notice => notice.Kind == BossNoticeKind.Attack).Squares;

        arena.Fight.Phase.Should().Be(2);
        burned.Select(square => square.Row).Distinct().Count().Should().BeGreaterThan(1, "a column crosses the rows");
        burned.Select(square => square.Column).Distinct().Count().Should().BeGreaterThan(1, "a row crosses the columns");
    }

    [Fact]
    public void TheThunderbird_StrikesFloodsAndGustsInTurn()
    {
        BossArena arena = BossArena.Start(Thunderbird, GameMode.BigBoard);
        ArcadeBoard board = arena.Session.Board;
        TimeSpan countdown = TimeSpan.FromSeconds(12) + Thunderbird.Telegraph;

        BossNotice strike = arena.Session.Advance(countdown).Boss.Single(notice => notice.Kind == BossNoticeKind.Attack);
        int lightning = board.Count(LightningModifier.ModifierId);
        BossNotice flood = arena.Session.Advance(countdown).Boss.Single(notice => notice.Kind == BossNoticeKind.Attack);
        int water = board.WaterRows;
        ArcadeTick gusty = arena.Session.Advance(countdown);
        BossNotice gust = gusty.Boss.Single(notice => notice.Kind == BossNoticeKind.Attack);

        strike.Attacks.Single().Kind.Should().Be(BossAttackKind.Strike);
        (strike.Squares.Count, lightning).Should().Be((2, 2), "two tiles struck and charged");
        (flood.Attacks.Single().Kind, water).Should().Be((BossAttackKind.Flood, 1));
        gust.Attacks.Single().Kind.Should().Be(BossAttackKind.Gust);
        gust.Squares.Should().NotBeEmpty();
        gusty.Effects.Where(effect => effect.Trigger == ModifierTrigger.Boss && effect.Applied).Select(effect => effect.Effect).Should().AllBeOfType<ChangeFaceEffect>();
    }

    [Fact]
    public void InPhase2_TheThunderbird_MakesTwoAttacksACountdown()
    {
        int score = BossArena.Start(Thunderbird, GameMode.BigBoard).SubmitAWord(4).Score!.Total;
        BossArena arena = BossArena.Start(Thunderbird with { Hp = score + (score / 2) }, GameMode.BigBoard);

        arena.SubmitAWord(4);
        BossNotice attack = arena.Session.Advance(arena.Fight.CountdownLeft + Thunderbird.Telegraph + TimeSpan.FromMilliseconds(1))
            .Boss.Single(notice => notice.Kind == BossNoticeKind.Attack);

        attack.Attacks.Select(made => made.Kind).Should().Equal(BossAttackKind.Strike, BossAttackKind.Flood);
        arena.Session.Board.WaterRows.Should().Be(1);
    }

    [Fact]
    public void ALightningRod_TakesTheThunderbirdsStrike_AndAnchorHoldsItsGust()
    {
        BossArena arena = BossArena.Start(Thunderbird, GameMode.BigBoard);
        ArcadeBoard board = arena.Session.Board;
        TimeSpan countdown = TimeSpan.FromSeconds(12) + Thunderbird.Telegraph;
        TilePosition[] picked = [new TilePosition(0, 0), new TilePosition(4, 4)];
        int[] ids = [.. picked.Select(square => board.TileAt(square).Id)];
        TileFaces.IsPlain(board.TileAt(picked[0])).Should().BeTrue("control: the rod picks plain tiles");

        arena.Session.SetLightningRod(picked);
        BossNotice strike = arena.Session.Advance(countdown).Boss.Single(notice => notice.Kind == BossNoticeKind.Attack);
        arena.Session.Advance(countdown);
        arena.Session.Anchor(TimeSpan.FromSeconds(20)).Should().BeTrue();
        ArcadeTick held = arena.Session.Advance(countdown);

        strike.Squares.Select(square => board.TileAt(square).Id).Should().BeEquivalentTo(ids, "the strike lands on the tiles the rod picked");
        arena.Session.LightningRod.Should().BeNull("the strike used the rod up");
        held.Boss.Single(notice => notice.Kind == BossNoticeKind.Attack).Squares.Should().BeEmpty("Anchor holds the gust's line still");
        held.Effects.Should().NotContain(effect => effect.Trigger == ModifierTrigger.Boss && effect.Effect is ChangeFaceEffect);
    }
}
