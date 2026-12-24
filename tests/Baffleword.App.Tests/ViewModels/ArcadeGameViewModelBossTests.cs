// <copyright file="ArcadeGameViewModelBossTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.ViewModels;

using AwesomeAssertions;
using Baffleword.App.Services;
using Baffleword.App.ViewModels;
using Baffleword.Core.Arcade;
using Baffleword.Core.Results;
using Baffleword.Fx;
using Moq;
using Xunit;

/// <summary>
/// On the game screen: a boss level fills the reserved stage with the boss, which telegraphs,
/// attacks, is hurt and enraged as the fight goes; beating it opens the trophy stage with "&lt;boss&gt; Defeated!" as the
/// world's one moment, the first defeat paying its loot; a failed level offers the Continue once a run while the bank
/// holds an Extra Life, and taking it resumes the same board with 30 s, the score kept; turning it down records the
/// failure as before.
/// </summary>
public sealed class ArcadeGameViewModelBossTests
{
    [Fact]
    public async Task ABossLevel_FillsTheStage_AndTheBossTelegraphsAttacksAndIsHurt()
    {
        var host = new ArcadeTestHost(BossCatalog(hp: 6000), ArcadeLaunchRequest.LevelRun("meadow", ArcadeTestHost.Seed));
        using ArcadeGameViewModel game = await host.GameAsync();
        var stage = (BossStageViewModel)game.BossStage!;

        bool collapsedWithoutABoss = !game.HasBossStage;
        string opening = game.FeedbackText;
        await host.PlayForAsync(game, TimeSpan.FromSeconds(12.5));
        BossActKind telegraph = stage.Act.Kind;
        await host.PlayForAsync(game, TimeSpan.FromSeconds(1.5));
        BossActKind attack = stage.Act.Kind;
        int holes = game.Tiles.Count(tile => tile.ModifierId == HoleModifier.ModifierId);
        string stolen = game.Tiles.Single(tile => tile.ModifierId == HoleModifier.ModifierId).Letter;
        stage.Finished(stage.Act);
        BossActKind after = stage.Act.Kind;
        host.TraceFreshWord(game);

        (game.HasBossStage, collapsedWithoutABoss, stage.Name).Should().Be((true, false, "Mole King"));
        opening.Should().Be("Beat the Mole King before time runs out");
        (telegraph, attack, holes).Should().Be((BossActKind.Telegraph, BossActKind.Attack, 1), "the countdown ended in the telegraph, then the attack stole a letter");
        after.Should().Be(BossActKind.Idle, "the attack, played to its end, gives way to the idle");
        stolen.Should().BeEmpty("the stolen letter's tile shows its hole");
        stage.HpShare.Should().BeLessThan(1, "the word hurt the boss");
        stage.Act.Kind.Should().Be(BossActKind.Hurt);
        stage.HpText.Should().EndWith(" / 6,000");
    }

    [Fact]
    public async Task BeatingTheBoss_OpensTheTrophyStage_WithBossDefeated_AndTheFirstDefeatPaysItsLoot_Once()
    {
        var host = new ArcadeTestHost(BossCatalog(hp: 1), ArcadeLaunchRequest.LevelRun("meadow", ArcadeTestHost.Seed));
        using ArcadeGameViewModel game = await host.GameAsync();
        int coins = host.Economy.Wallet.Coins;

        host.TraceFreshWord(game);
        await host.PlayForAsync(game, TimeSpan.FromSeconds(0.5));
        int afterFirst = host.Economy.Wallet.Coins;
        int lives = host.Economy.Bank.CountOf("extra-life");
        game.RetryCommand.Execute(null);
        await WaitForAsync(() => game.Phase == ArcadePhase.Playing);
        host.TraceFreshWord(game);
        await host.PlayForAsync(game, TimeSpan.FromSeconds(0.5));

        game.Phase.Should().Be(ArcadePhase.WorldCleared, "the boss level is the world's last");
        game.Trophy.Should().Be(new TrophyMoment(TrophyMomentKind.BossDefeated, "Mole King Defeated!"));
        (afterFirst - coins).Should().BeGreaterThanOrEqualTo(100 + 30, "the first defeat's 100 coins, with three stars' worth");
        lives.Should().Be(1, "and an Extra Life");
        host.Economy.Bank.CountOf("extra-life").Should().Be(1, "a second defeat pays no loot");
        ((BossStageViewModel)game.BossStage!).Act.Kind.Should().Be(BossActKind.Defeat);
    }

    [Fact]
    public async Task AFailedLevel_OffersTheContinue_WithAnExtraLife_AndTakingIt_ResumesTheSameBoardWith30s_OnceARun()
    {
        var host = new ArcadeTestHost(BossCatalog(hp: 6000), ArcadeLaunchRequest.LevelRun("meadow", ArcadeTestHost.Seed), [new("extra-life", 1)]);
        using ArcadeGameViewModel game = await host.GameAsync();
        game.Geometry = new Geometry();
        host.TraceFreshWord(game);
        int score = game.Session!.Score;
        int hp = game.Session.Boss!.Hp;

        await host.PlayForAsync(game, TimeSpan.FromSeconds(151));
        (ArcadePhase Phase, bool Offered, int Recorded) failed = (game.Phase, game.IsContinueOffered, host.ProgressStore.LevelResults.Count);
        int[] board = [.. game.Tiles.Select(tile => tile.Id)];
        game.UseExtraLifeCommand.Execute(null);
        await WaitForAsync(() => game.Phase == ArcadePhase.Playing);

        failed.Should().Be((ArcadePhase.LevelFailed, true, 0), "the failure waits on the answer");
        game.Session.Timer.Remaining.Should().Be(TimeSpan.FromSeconds(30));
        (game.Session.Score, game.Session.Boss.Hp).Should().Be((score, hp), "the score and the boss's HP are kept");
        game.Tiles.Select(tile => tile.Id).Should().Equal(board, "the same board");
        host.Economy.Bank.CountOf("extra-life").Should().Be(0, "the Extra Life is spent");
        host.Effects.CommandsOf<SpritePlayedCommand>().Should().Contain(command => command.Sheet == ArcadeGameViewModel.ReviveSheet, "the revive plays over the clock");

        host.Economy.Bank.TryAdd("extra-life").Should().BeTrue();
        await host.PlayForAsync(game, TimeSpan.FromSeconds(31));

        (game.Phase, game.IsContinueOffered).Should().Be((ArcadePhase.LevelFailed, false), "one Continue a run");
        host.ProgressStore.LevelResults.Should().ContainSingle().Which.Continued.Should().BeTrue();
    }

    [Fact]
    public async Task WhileAnExtraLifeIsBeingSaved_ResultActionsCannotReplaceTheRun()
    {
        var host = new ArcadeTestHost(BossCatalog(hp: 6000), ArcadeLaunchRequest.LevelRun("meadow", ArcadeTestHost.Seed), [new("extra-life", 1)]);
        using ArcadeGameViewModel game = await host.GameAsync();
        await host.PlayForAsync(game, TimeSpan.FromSeconds(151));
        ArcadeSession session = game.Session!;
        host.EconomyStore.HoldNextWrite();

        game.UseExtraLifeCommand.Execute(null);
        try
        {
            game.RetryCommand.CanExecute(null).Should().BeFalse("the Extra Life is still being saved");
            game.BackToArcadeCommand.CanExecute(null).Should().BeFalse("the Extra Life is still being saved");
            game.UseExtraLifeCommand.CanExecute(null).Should().BeFalse("one Continue is already in progress");
            game.RetryCommand.Execute(null);
            game.BackToArcadeCommand.Execute(null);
        }
        finally
        {
            host.EconomyStore.Release();
        }

        await WaitForAsync(() => game.Phase == ArcadePhase.Playing);
        game.Session.Should().BeSameAs(session);
        game.Session!.Timer.Remaining.Should().Be(TimeSpan.FromSeconds(30));
        host.ProgressStore.Runs.Should().BeEmpty();
        host.Navigation.Verify(navigation => navigation.NavigateTo<ArcadeHubViewModel>(), Times.Never());
    }

    [Fact]
    public async Task LosingFocusWhileTheExtraLifeIsSaving_LeavesTheRevivedLevelPausedUntilResume()
    {
        var host = new ArcadeTestHost(BossCatalog(hp: 6000), ArcadeLaunchRequest.LevelRun("meadow", ArcadeTestHost.Seed), [new("extra-life", 1)]);
        using ArcadeGameViewModel game = await host.GameAsync();
        await host.PlayForAsync(game, TimeSpan.FromSeconds(151));
        host.EconomyStore.HoldNextWrite();
        game.UseExtraLifeCommand.Execute(null);
        game.PauseWhenInactive();
        host.EconomyStore.Release();
        await WaitForAsync(() => game.Phase == ArcadePhase.Playing && game.BackToArcadeCommand.CanExecute(null));
        ((IPausesWhenInactive)game).WindowActivated();

        game.IsPaused.Should().BeTrue("Continue completed while the window was inactive");
        await host.PlayForAsync(game, TimeSpan.FromSeconds(5));
        game.Session!.Timer.Remaining.Should().Be(TimeSpan.FromSeconds(30));
        game.ResumeCommand.Execute(null);
        await host.PlayForAsync(game, TimeSpan.FromSeconds(5));
        game.Session.Timer.Remaining.Should().Be(TimeSpan.FromSeconds(25));
    }

    [Fact]
    public async Task IfTheExtraLifeSaveFails_TheInMemorySpendStillResumesTheRun()
    {
        var host = new ArcadeTestHost(BossCatalog(hp: 6000), ArcadeLaunchRequest.LevelRun("meadow", ArcadeTestHost.Seed), [new("extra-life", 1)]);
        using ArcadeGameViewModel game = await host.GameAsync();
        await host.PlayForAsync(game, TimeSpan.FromSeconds(151));
        host.EconomyStore.FailingWrites = 2;

        game.UseExtraLifeCommand.Execute(null);
        await WaitForAsync(() => game.Phase == ArcadePhase.Playing);

        game.Session!.Timer.Remaining.Should().Be(TimeSpan.FromSeconds(30));
        game.IsContinueOffered.Should().BeFalse();
        host.Economy.Bank.CountOf("extra-life").Should().Be(0);
        await host.Economy.SaveAsync();
        host.EconomyStore.State!.Bank.Should().NotContainKey("extra-life");
    }

    [Fact]
    public async Task TurningTheContinueDown_RecordsTheFailure_AndWithoutAnExtraLifeNoneIsOffered()
    {
        var offered = new ArcadeTestHost(BossCatalog(hp: 6000), ArcadeLaunchRequest.LevelRun("meadow", ArcadeTestHost.Seed), [new("extra-life", 1)]);
        using ArcadeGameViewModel game = await offered.GameAsync();
        var none = new ArcadeTestHost(BossCatalog(hp: 6000), ArcadeLaunchRequest.LevelRun("meadow", ArcadeTestHost.Seed));
        using ArcadeGameViewModel without = await none.GameAsync();

        await offered.PlayForAsync(game, TimeSpan.FromSeconds(151));
        bool wasOffered = game.IsContinueOffered;
        game.RetryCommand.Execute(null);
        await WaitForAsync(() => game.Phase == ArcadePhase.Playing);
        await none.PlayForAsync(without, TimeSpan.FromSeconds(151));

        wasOffered.Should().BeTrue();
        offered.ProgressStore.LevelResults.Should().ContainSingle().Which.Cleared.Should().BeFalse("turned down, the failure is recorded");
        offered.ProgressStore.Runs.Should().ContainSingle().Which.Outcome.Should().Be(ArcadeRunOutcome.Failed);
        offered.Economy.Bank.CountOf("extra-life").Should().Be(1, "the Extra Life is kept");
        (without.Phase, without.IsContinueOffered).Should().Be((ArcadePhase.LevelFailed, false));
        none.ProgressStore.LevelResults.Should().ContainSingle();
    }

    // The short world, its one level the Mole King's boss level, and an economy with the Extra Life and the boss's loot.
    internal static ArcadeCatalog BossCatalog(int hp) => ArcadeCatalog.Parse(
        ArcadeTestHost.ShortWorldCatalog
            .Replace("""{ "number": 1, "board": "Standard", "seconds": 60, "stars": [100, 400, 9000] },""", string.Empty, StringComparison.Ordinal)
            .Replace(
                """{ "number": 2, "board": "Standard", "seconds": 60, "stars": [100, 400, 9000] }""",
                """{ "number": 1, "board": "Standard", "seconds": 150, "boss": "mole-king", "starTimes": [0, 37.5, 75] }""",
                StringComparison.Ordinal)
            .Replace(
                "\"economy\": {",
                "\"bosses\": [{ \"id\": \"mole-king\", \"name\": \"Mole King\", \"world\": \"meadow\", \"hp\": " + hp + ", \"telegraph\": 1.5, \"bonkDamage\": 400, \"phases\": [{ \"countdown\": 12, \"attacks\": [{ \"kind\": \"steal-letters\", \"count\": 1 }] }, { \"countdown\": 8, \"attacks\": [{ \"kind\": \"steal-letters\", \"count\": 2 }] }] }],\n  \"economy\": {",
                StringComparison.Ordinal)
            .Replace(
                "\"consumables\": [",
                "\"extraLife\": { \"id\": \"extra-life\", \"name\": \"Extra Life\", \"effect\": \"extraLife\", \"seconds\": 30, \"price\": 150, \"icon\": \"extra_life\", \"description\": \"Continue.\" }, \"bossLoot\": { \"coins\": 100, \"extraLives\": 1 }, \"consumables\": [",
                StringComparison.Ordinal),
        ModifierCatalog.Default);

    private static async Task WaitForAsync(Func<bool> condition)
    {
        for (int i = 0; i < 200 && !condition(); i++)
        {
            await Task.Delay(10);
        }
    }

    private sealed class Geometry : IArcadeOverlayGeometry
    {
        public FxPoint? CoinCounter => new FxPoint(500f, 20f);

        public FxRect? ClockRect => new FxRect(300f, 0f, 200f, 40f);

        public FxRect? TileRect(TilePosition square) => new FxRect(square.Column * 100f, square.Row * 100f, 90f, 90f);
    }
}
