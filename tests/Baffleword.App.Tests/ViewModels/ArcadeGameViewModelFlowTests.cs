// <copyright file="ArcadeGameViewModelFlowTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.ViewModels;

using AwesomeAssertions;
using Baffleword.App.Services;
using Baffleword.App.Tests.Navigation;
using Baffleword.App.ViewModels;
using Baffleword.Core.Arcade;
using Baffleword.Fx.Engine;
using Moq;
using Xunit;

/// <summary>
/// The run's flow. A level that runs out below its target fails the run; a cleared level pays its coins and
/// shows its result, then the shop (whose purchases are paid and saved), then the next level; clearing the last level
/// clears the world; an Endless run ends with its score, survival and bests; quitting from pause records the run, and so
/// does Back from a cleared level's result or the shop. Every level and run is saved as it ends, and its achievement
/// events reach the achievement service. Clearing the world and beating the best Endless score open the
/// trophy stage, with the moment's heading and the run's score; every other result stays on its card.
/// </summary>
public sealed class ArcadeGameViewModelFlowTests
{
    [Fact]
    public async Task ALevelThatRunsOutBelowItsTarget_FailsTheRun_AndSavesIt()
    {
        var host = new ArcadeTestHost();
        using ArcadeGameViewModel game = await host.GameAsync();

        await host.PlayForAsync(game, TimeSpan.FromSeconds(101));

        game.Phase.Should().Be(ArcadePhase.LevelFailed);
        game.ResultTitle.Should().Be("Level 1 Failed");
        game.ResultStars.Should().Be(0);
        game.ResultDetailText.Should().StartWith("The target was");
        (game.ResultCoinsText, game.HasResultCoins).Should().Be((string.Empty, false), "a level that pays nothing shows no coin row (n4)");
        host.ProgressStore.LevelResults.Should().ContainSingle().Which.Should().Match<ArcadeLevelResult>(result => result.Level == 1 && !result.Cleared);
        host.ProgressStore.Runs.Should().ContainSingle().Which.Outcome.Should().Be(ArcadeRunOutcome.Failed);
        host.Achievements.Invocations.Should().NotBeEmpty("the level's and the run's events go to the achievement service");
        game.RetryCommand.CanExecute(null).Should().BeTrue();
    }

    [Fact]
    public async Task AClearedLevel_PaysItsCoins_ThenTheShop_ThenTheNextLevel()
    {
        var host = new ArcadeTestHost(ArcadeTestHost.ShortWorld());
        using ArcadeGameViewModel game = await host.GameAsync();
        host.TraceFreshWord(game);
        int score = game.Score;

        await host.PlayForAsync(game, TimeSpan.FromSeconds(61));

        game.Phase.Should().Be(ArcadePhase.LevelComplete);
        game.ResultTitle.Should().Be("Level 1 Cleared!");
        game.ResultStars.Should().Be(score >= 400 ? 2 : 1);
        (game.ResultCoinsText, game.HasResultCoins).Should().Be(($"+{game.ResultStars * 10} coins", true));
        game.ShopMessage.Should().NotContain("You have", "the shop doesn't repeat the coin counter");
        game.Coins.Should().Be(100 + (game.ResultStars * 10));
        host.EconomyStore.State!.Coins.Should().Be(game.Coins, "the coins are saved");
        host.ProgressStore.Runs.Should().BeEmpty("the run goes on");

        game.ContinueCommand.Execute(null);
        game.Phase.Should().Be(ArcadePhase.Shop);
        game.ShopOffers.Should().HaveCount(3).And.ContainSingle(offer => offer.IsDeal);
        ArcadeShopOfferViewModel cheapest = game.ShopOffers.MinBy(offer => offer.Offer.Price)!;

        cheapest.BuyCommand.Execute(null);
        game.ShopMessage.Should().Be($"Bought {cheapest.Name} for {cheapest.Offer.Price} coins.");
        game.Coins.Should().Be(100 + (game.ResultStars * 10) - cheapest.Offer.Price);
        host.EconomyStore.State.Bank.Should().ContainKey(cheapest.Offer.Consumable.Id);

        game.NextLevelCommand.Execute(null);
        await Task.Yield();
        game.Phase.Should().Be(ArcadePhase.Playing);
        game.LevelText.Should().Be("Level 2 of 2");
        game.Slots.Should().Contain(slot => slot.Consumable == cheapest.Offer.Consumable, "what was bought is in the slots");
        host.Achievements.Verify(service => service.RecordEvent(ArcadeEvents.CoinsEarned, game.ResultStars * 10), Times.Once(), "the level's coins count as earned");
        host.Achievements.Verify(service => service.RecordEvent(ArcadeEvents.CoinsSpent, cheapest.Offer.Price), Times.Once(), "the purchase counts as spent");
        host.Achievements.Verify(service => service.RecordEvent(ArcadeEvents.BankFilled, It.IsAny<long>()), Times.Never(), "one purchase fills no bank");
    }

    [Fact]
    public async Task APurchaseTheWalletCantPay_IsRefused_WithTheReason()
    {
        var host = new ArcadeTestHost(ArcadeTestHost.ShortWorld());
        host.EconomyStore.State = new ArcadeEconomyState { Coins = 0 };
        using ArcadeGameViewModel game = await host.GameAsync();
        host.TraceFreshWord(game);
        await host.PlayForAsync(game, TimeSpan.FromSeconds(61));
        game.ContinueCommand.Execute(null);
        ArcadeShopOfferViewModel dearest = game.ShopOffers.MaxBy(offer => offer.Offer.Price)!;

        dearest.BuyCommand.Execute(null);

        game.ShopMessage.Should().Be($"{dearest.Name} costs {dearest.Offer.Price} coins; you have {game.Coins}.");
        dearest.CanBuy.Should().BeFalse();
        host.EconomyStore.State!.Bank.Should().BeEmpty();
    }

    [Fact]
    public async Task ClearingTheLastLevel_ClearsTheWorld_AndRecordsTheRun()
    {
        var host = new ArcadeTestHost(ArcadeTestHost.ShortWorld());
        using ArcadeGameViewModel game = await host.GameAsync();
        host.TraceFreshWord(game);
        await host.PlayForAsync(game, TimeSpan.FromSeconds(61));
        game.ContinueCommand.Execute(null);
        game.NextLevelCommand.Execute(null);
        await Task.Yield();

        host.TraceFreshWord(game);
        await host.PlayForAsync(game, TimeSpan.FromSeconds(61));

        game.Phase.Should().Be(ArcadePhase.WorldCleared);
        game.ResultTitle.Should().Be("Verdant Meadow Cleared!");
        game.ResultScoreText.Should().Be($"Run Score {game.TrophyScoreText}", "the card's first line is the run score the medallion shows");
        host.ProgressStore.Runs.Should().ContainSingle().Which.Should().Match<ArcadeRunRecord>(run => run.Outcome == ArcadeRunOutcome.WorldCleared && run.LevelsCleared == 2);
        host.ProgressStore.LevelResults.Should().HaveCount(2);
        (game.IsTrophyStage, game.IsResultCardOpen, game.TrophyHeading).Should().Be((true, false, "Verdant Meadow Cleared!"), "a world cleared is a big moment");
        game.TrophyScoreText.Should().Be(host.ProgressStore.Runs[0].Score.ToString("N0", System.Globalization.CultureInfo.InvariantCulture), "the medallion shows the run's score");
    }

    [Fact]
    public async Task ALevelClearedOrFailed_StaysOnItsResultCard()
    {
        var host = new ArcadeTestHost(ArcadeTestHost.ShortWorld());
        using ArcadeGameViewModel game = await host.GameAsync();
        host.TraceFreshWord(game);

        await host.PlayForAsync(game, TimeSpan.FromSeconds(61));

        game.Phase.Should().Be(ArcadePhase.LevelComplete);
        (game.IsTrophyStage, game.IsResultCardOpen).Should().Be((false, true));
    }

    [Fact]
    public async Task ANewBestEndlessScore_OpensTheTrophyStage_AndATieWithTheBestDoesNot()
    {
        var host = new ArcadeTestHost(launch: ArcadeLaunchRequest.Endless(ArcadeTestHost.Seed));
        using ArcadeGameViewModel first = await host.GameAsync();
        host.TraceFreshWord(first);
        await host.PlayForAsync(first, TimeSpan.FromSeconds(120));

        (first.Phase, first.IsTrophyStage, first.TrophyHeading).Should().Be((ArcadePhase.EndlessOver, true, "New Endless Best!"));
        first.TrophyScoreText.Should().Be(first.Score.ToString("N0", System.Globalization.CultureInfo.InvariantCulture));

        using ArcadeGameViewModel second = await host.GameAsync();
        await host.PlayForAsync(second, TimeSpan.FromSeconds(120));

        (second.Phase, second.IsTrophyStage, second.IsResultCardOpen).Should().Be((ArcadePhase.EndlessOver, false, true), "a run below the best stays on its card");
    }

    [Fact]
    public async Task AnEndlessRun_EndsWithItsScore_ItsSurvival_AndTheBests()
    {
        var host = new ArcadeTestHost(launch: ArcadeLaunchRequest.Endless(ArcadeTestHost.Seed));
        using ArcadeGameViewModel game = await host.GameAsync();

        await host.PlayForAsync(game, TimeSpan.FromSeconds(61));

        game.Phase.Should().Be(ArcadePhase.EndlessOver);
        game.ResultTitle.Should().Be("Time's Up!");
        game.ResultDetailText.Should().StartWith("Survived 1:00");
        game.ResultBestText.Should().StartWith("Best: 0");
        host.ProgressStore.Runs.Should().ContainSingle().Which.Should().Match<ArcadeRunRecord>(run => run.Mode == ArcadeMode.Endless && run.Outcome == ArcadeRunOutcome.TimeUp);
    }

    [Fact]
    public async Task QuittingFromPause_RecordsTheRun_AndGoesBackToTheHub()
    {
        var host = new ArcadeTestHost();
        using ArcadeGameViewModel game = await host.GameAsync();

        game.PauseCommand.Execute(null);
        game.QuitCommand.Execute(null);
        await Task.Yield();

        host.ProgressStore.Runs.Should().ContainSingle().Which.Outcome.Should().Be(ArcadeRunOutcome.Quit);
        host.Navigation.Verify(navigation => navigation.NavigateTo<ArcadeHubViewModel>(), Times.Once);
    }

    /// <summary>
    /// Replaying the tutorial from Settings opened over a paused level leaves the run, and leaving it
    /// quits it, as the pause menu's Quit does: the run is recorded once, and the level gives its packs back.
    /// </summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task ReplayingTheTutorial_FromSettingsOverAPausedLevel_QuitsTheRun()
    {
        string folder = Path.Combine(Path.GetTempPath(), "baffleword-app-tests", Guid.NewGuid().ToString("N"));
        ArcadeGameViewModelTileTests.WritePackedSheet(folder, "ice_shatter", "glacier");
        using SpriteLibrary sprites = SpriteLibrary.LoadFolder(folder, out _);
        using var screens = new SettingsOverAGame();
        try
        {
            var host = new ArcadeTestHost(ArcadeTestHost.ShortWorld("""[{ "modifier": "frozen", "chance": 1, "maximum": 1 }]"""))
            {
                Sprites = sprites,
                ScreenNavigation = screens.Navigation,
            };
            using ArcadeGameViewModel game = await host.GameAsync();
            screens.Show(game);
            game.PauseCommand.Execute(null);
            game.SettingsCommand.Execute(null);
            bool settingsOverTheLevel = screens.Navigation.CurrentViewModel is SettingsViewModel;

            screens.ReplayTutorial();
            await WaitForAsync(() => host.ProgressStore.Runs.Count > 0);

            settingsOverTheLevel.Should().BeTrue("control: Settings opened over the paused level");
            screens.Navigation.CurrentViewModel.Should().BeOfType<TutorialViewModel>();
            host.ProgressStore.Runs.Should().ContainSingle().Which.Outcome.Should().Be(ArcadeRunOutcome.Quit);
            sprites.TryGet("ice_shatter", out _).Should().BeFalse("the level is closed, its packs given back");
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task ClosingTheGameInTheMiddleOfARun_RecordsItAsQuit_Once()
    {
        var host = new ArcadeTestHost();
        ArcadeGameViewModel game = await host.GameAsync();
        host.TraceFreshWord(game);

        game.Dispose();
        await WaitForAsync(() => host.ProgressStore.Runs.Count > 0);
        game.Dispose();

        host.ProgressStore.Runs.Should().ContainSingle().Which.Outcome.Should().Be(ArcadeRunOutcome.Quit);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task BackFromAClearedLevelOrTheShop_RecordsTheOpenRunAsQuit_AndGoesBackToTheHub(bool fromTheShop)
    {
        var host = new ArcadeTestHost(ArcadeTestHost.ShortWorld());
        using ArcadeGameViewModel game = await host.GameAsync();
        host.TraceFreshWord(game);
        await host.PlayForAsync(game, TimeSpan.FromSeconds(61));
        if (fromTheShop)
        {
            game.ContinueCommand.Execute(null);
        }

        game.Phase.Should().Be(fromTheShop ? ArcadePhase.Shop : ArcadePhase.LevelComplete);
        host.ProgressStore.Runs.Should().BeEmpty();

        game.BackToArcadeCommand.Execute(null);
        await Task.Yield();

        host.ProgressStore.Runs.Should().ContainSingle().Which.Should().Match<ArcadeRunRecord>(run => run.Outcome == ArcadeRunOutcome.Quit && run.LevelsCleared == 1);
        host.Navigation.Verify(navigation => navigation.NavigateTo<ArcadeHubViewModel>(), Times.Once);
    }

    [Fact]
    public async Task BackFromAFailedRun_GoesBackToTheHub_WithoutRecordingItAgain()
    {
        var host = new ArcadeTestHost();
        using ArcadeGameViewModel game = await host.GameAsync();
        await host.PlayForAsync(game, TimeSpan.FromSeconds(101));

        game.BackToArcadeCommand.Execute(null);
        await Task.Yield();

        host.ProgressStore.Runs.Should().ContainSingle().Which.Outcome.Should().Be(ArcadeRunOutcome.Failed);
        host.Navigation.Verify(navigation => navigation.NavigateTo<ArcadeHubViewModel>(), Times.Once);
    }

    [Fact]
    public async Task PlayingAgain_StartsANewRunOnANewSeed()
    {
        var host = new ArcadeTestHost();
        using ArcadeGameViewModel game = await host.GameAsync();
        await host.PlayForAsync(game, TimeSpan.FromSeconds(101));

        game.RetryCommand.Execute(null);
        await Task.Yield();

        game.Phase.Should().Be(ArcadePhase.Playing);
        game.LevelText.Should().Be("Level 1 of 11");
        game.Seed.Should().NotBe(ArcadeTestHost.Seed);
    }

    private static async Task WaitForAsync(Func<bool> condition)
    {
        for (int i = 0; i < 100 && !condition(); i++)
        {
            await Task.Delay(20, TestContext.Current.CancellationToken);
        }
    }
}
