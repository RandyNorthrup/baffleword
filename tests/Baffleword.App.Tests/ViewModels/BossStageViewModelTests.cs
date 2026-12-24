// <copyright file="BossStageViewModelTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.ViewModels;

using AwesomeAssertions;
using Baffleword.App.Effects;
using Baffleword.App.Services;
using Baffleword.App.ViewModels;
using Xunit;

/// <summary>
/// The boss stage plays the boss's acts in order: a hurt on every word, restarting on its frame 2 when words
/// come faster; from phase 2 the enraged transition and loop, with the enraged aura behind every sheet but the enraged
/// one; an attack's impact reaching the game only from the attack playing; the HP and countdown shown.
/// </summary>
public sealed class BossStageViewModelTests
{
    [Fact]
    public async Task AWord_PlaysTheHurt_AndAWordWhileItPlays_RestartsItOnFrame2()
    {
        var host = new ArcadeTestHost(ArcadeGameViewModelBossTests.BossCatalog(hp: 6000), ArcadeLaunchRequest.LevelRun("meadow", ArcadeTestHost.Seed));
        using ArcadeGameViewModel game = await host.GameAsync();
        var stage = (BossStageViewModel)game.BossStage!;

        host.TraceFreshWord(game);
        BossAct first = stage.Act;
        host.TraceFreshWord(game);
        BossAct second = stage.Act;
        stage.Finished(first);
        BossAct stale = stage.Act;
        stage.Finished(second);

        (first.Kind, first.Sheet, first.StartFrame).Should().Be((BossActKind.Hurt, stage.Art.Hurt, 0));
        (second.Kind, second.StartFrame).Should().Be((BossActKind.Hurt, BossArt.HurtRestartFrame - 1), "restarted on its frame 2");
        second.Number.Should().BeGreaterThan(first.Number);
        stale.Should().Be(second, "an act that ended after another took its place changes nothing");
        stage.Act.Kind.Should().Be(BossActKind.Idle);
        stage.Act.Sheet.Should().Be(stage.Art.Idle);
    }

    [Fact]
    public async Task InPhase2_TheEnragedTransitionPlays_AndTheAuraGlowsBehindEverySheetButTheEnragedOne()
    {
        var measure = new ArcadeTestHost(ArcadeGameViewModelBossTests.BossCatalog(hp: 6000), ArcadeLaunchRequest.LevelRun("meadow", ArcadeTestHost.Seed));
        using ArcadeGameViewModel measured = await measure.GameAsync();
        measure.TraceFreshWord(measured);
        int score = measured.Session!.Score;
        var host = new ArcadeTestHost(ArcadeGameViewModelBossTests.BossCatalog(hp: score + (score / 2)), ArcadeLaunchRequest.LevelRun("meadow", ArcadeTestHost.Seed));
        using ArcadeGameViewModel game = await host.GameAsync();
        var stage = (BossStageViewModel)game.BossStage!;
        bool glowedInPhase1 = stage.ShowsAura;

        host.TraceFreshWord(game);
        (BossActKind Kind, string Sheet, bool Aura, bool Enraged) enraged = (stage.Act.Kind, stage.Act.Sheet, stage.ShowsAura, stage.IsEnraged);
        await host.PlayForAsync(game, TimeSpan.FromSeconds(8.5));

        glowedInPhase1.Should().BeFalse();
        enraged.Should().Be((BossActKind.Enrage, stage.Art.Enraged, false, true), "the enraged sheet has its glow baked in");
        stage.Act.Kind.Should().Be(BossActKind.Telegraph, "phase 2's countdown is 8 s");
        stage.ShowsAura.Should().BeTrue("the aura glows behind the telegraph in phase 2");
    }

    [Fact]
    public async Task AnAttacksImpact_ReachesTheGame_OnlyFromTheAttackPlaying_AndTheHudShowsTheFight()
    {
        var host = new ArcadeTestHost(ArcadeGameViewModelBossTests.BossCatalog(hp: 6000), ArcadeLaunchRequest.LevelRun("meadow", ArcadeTestHost.Seed));
        using ArcadeGameViewModel game = await host.GameAsync();
        var stage = (BossStageViewModel)game.BossStage!;
        int impacts = 0;
        stage.Impact += (_, _) => impacts++;
        (string Countdown, string Hp) opening = (stage.CountdownText, stage.HpText);

        BossAct idle = stage.Act;
        stage.Struck(idle);
        await host.PlayForAsync(game, TimeSpan.FromSeconds(12.5));
        string telegraphing = stage.CountdownText;
        await host.PlayForAsync(game, TimeSpan.FromSeconds(1.5));
        BossAct attack = stage.Act;
        stage.Struck(attack);
        stage.Struck(idle);

        opening.Should().Be(("12", "6,000 / 6,000"));
        telegraphing.Should().Be("Attack!");
        (attack.Kind, impacts).Should().Be((BossActKind.Attack, 1));
    }
}
