// <copyright file="ArcadeHubViewModelTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.ViewModels;

using Avalonia;
using Avalonia.Media;
using AwesomeAssertions;
using Baffleword.App.Looks;
using Baffleword.App.Services;
using Baffleword.App.ViewModels;
using Baffleword.Core.Arcade;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

/// <summary>
/// The Arcade hub. It lists the ten worlds in order, each reached or locked with the stars it needs and its
/// stars out of the most it gives; Verdant Meadow is playable; Endless shows its bests; the coins and the bank show;
/// and the Play buttons hand the game screen a Level Run or an Endless run on a new seed. Endless wears the
/// furthest world the player has reached, so it can't start until the progress has loaded. Ember Caldera and
/// Storm Coast play their ten levels from their world cards, and the next world waits for its levels.
/// </summary>
public sealed class ArcadeHubViewModelTests
{
    private static readonly Lazy<LookCatalog> _shippedLooks = new(() => new LookCatalogLoader().Load(LookCatalogLoader.ShippedFolder));

    [Fact]
    public async Task ANewPlayer_SeesTheTwelveWorlds_WithOnlyVerdantMeadowReachedAndPlayable()
    {
        var host = new ArcadeTestHost();

        using ArcadeHubViewModel hub = await host.HubAsync();

        hub.Worlds.Select(world => world.Name).Should().Equal(ArcadeCatalog.Default.Worlds.Select(world => world.Name));
        hub.Worlds.Should().HaveCount(12);
        ArcadeWorldCardViewModel meadow = hub.Worlds[0];
        (meadow.IsReached, meadow.CanPlay, meadow.StarsText, meadow.StateText).Should().Be((true, true, "0 of 33 stars", "0 of 11 levels cleared"));
        meadow.PlayCommand.CanExecute(null).Should().BeTrue();
        hub.Worlds.Skip(1).Should().AllSatisfy(world => (world.IsLocked, world.CanPlay).Should().Be((true, false)));
        hub.Worlds[1].StateText.Should().Be($"Locked · {ArcadeCatalog.Default.Worlds[1].StarsToUnlock} more stars to unlock");
        (hub.TotalStarsText, hub.CoinsText, hub.IsBankEmpty).Should().Be(("0 stars", "100", true));
        (hub.EndlessBestText, hub.IsLoading).Should().Be(("No run yet", false));
    }

    // The picture card's chips: stars and levels for a world with levels, the stars still needed for a
    // locked one, and a note for a reached world whose levels come later.
    [Fact]
    public async Task EachWorldCard_ShowsItsStandingAsChips()
    {
        var host = new ArcadeTestHost();

        using ArcadeHubViewModel hub = await host.HubAsync();

        ArcadeWorldCardViewModel meadow = hub.Worlds[0];
        (meadow.StarsText, meadow.LevelsText, meadow.IsLocked, meadow.IsComingLater).Should().Be(("0 of 33 stars", "0 of 11 levels", false, false));
        ArcadeWorldCardViewModel glacier = hub.Worlds[1];
        glacier.IsLocked.Should().BeTrue();
        glacier.UnlockText.Should().Be($"{ArcadeCatalog.Default.Worlds[1].StarsToUnlock} more stars");
        glacier.HasThumbnail.Should().BeFalse("without the looks a card has no picture, and shows its world's color");
    }

    [Fact]
    public async Task StarsReachTheNextPlayableWorld()
    {
        var host = new ArcadeTestHost();
        int needed = ArcadeCatalog.Default.Worlds[4].StarsToUnlock;
        foreach (string world in new[] { "meadow", "glacier", "caldera", "storm" })
        {
            for (int level = 1; level <= 10; level++)
            {
                host.ProgressStore.Seed(new ArcadeLevelRecord(world, level, 3, 9000, 1, 1, DateTime.UtcNow));
            }
        }

        using ArcadeHubViewModel hub = await host.HubAsync();

        hub.TotalStars.Should().BeGreaterThanOrEqualTo(needed);
        hub.Worlds[4].Id.Should().Be("sands");
        (hub.Worlds[4].IsReached, hub.Worlds[4].CanPlay).Should().Be((true, true));
        hub.Worlds[4].StateText.Should().Be("0 of 11 levels cleared");
    }

    [Theory]
    [InlineData(2, "caldera", 36)]
    [InlineData(3, "storm", 54)]
    public async Task EmberCalderaAndStormCoast_ReachedByTheirStars_PlayTheirTenLevels_FromTheirWorldCards(int index, string id, int stars)
    {
        var host = new ArcadeTestHost();
        string[] before = ["meadow", "glacier", "caldera"];
        for (int seeded = 0; seeded < stars / 3; seeded++)
        {
            host.ProgressStore.Seed(new ArcadeLevelRecord(before[seeded / 10], (seeded % 10) + 1, 3, 9000, 1, 1, DateTime.UtcNow));
        }

        using ArcadeHubViewModel hub = await host.HubAsync();

        hub.Worlds[index].PlayCommand.Execute(null);

        hub.Worlds[index].Id.Should().Be(id);
        (hub.Worlds[index].IsReached, hub.Worlds[index].CanPlay).Should().Be((true, true), $"{stars} stars reach it and its levels ship");
        (host.Launch.Current.Mode, host.Launch.Current.WorldId).Should().Be((ArcadeMode.LevelRun, id));
        ArcadeCatalog.Default.Worlds[index].Levels.Should().HaveCount(11, "ten levels and the boss level");
    }

    [Fact]
    public async Task GlacierPeaks_ReachedByItsStars_PlaysItsTenLevels_FromItsWorldCard()
    {
        var host = new ArcadeTestHost();
        for (int level = 1; level <= 6; level++)
        {
            host.ProgressStore.Seed(new ArcadeLevelRecord("meadow", level, 3, 5000, 1, 1, DateTime.UtcNow));
        }

        using ArcadeHubViewModel hub = await host.HubAsync();

        hub.Worlds[1].PlayCommand.Execute(null);

        hub.Worlds[1].Id.Should().Be("glacier");
        (hub.Worlds[1].IsReached, hub.Worlds[1].CanPlay).Should().Be((true, true), "18 stars reach it and its levels ship");
        (host.Launch.Current.Mode, host.Launch.Current.WorldId).Should().Be((ArcadeMode.LevelRun, "glacier"));
        ArcadeCatalog.Default.Worlds[1].Levels.Should().HaveCount(11, "ten levels and the boss level");
    }

    [Fact]
    public async Task TheBankAndTheBests_Show()
    {
        var host = new ArcadeTestHost(bank: [new("hint", 2), new("slow-mo", 1)]);
        host.ProgressStore.Runs.Add(new ArcadeRunRecord
        {
            Mode = ArcadeMode.Endless,
            Seed = ArcadeTestHost.Seed,
            Outcome = ArcadeRunOutcome.TimeUp,
            Score = 4200,
            PlayTime = TimeSpan.FromSeconds(185),
            StartedAtUtc = DateTime.UtcNow,
            FinishedAtUtc = DateTime.UtcNow,
        });

        using ArcadeHubViewModel hub = await host.HubAsync();

        hub.Bank.Select(item => (item.Name, item.CountText)).Should().Equal(("Slow-mo", "×1"), ("Hint", "×2"));
        hub.IsBankEmpty.Should().BeFalse();
        hub.EndlessBestText.Should().Be("Best score 4,200");
        hub.EndlessLongestText.Should().Be("Longest run 3:05 · 1 run");
    }

    [Fact]
    public async Task PlayingAWorld_OrEndless_HandsTheGameScreenANewRun()
    {
        var host = new ArcadeTestHost();
        using ArcadeHubViewModel hub = await host.HubAsync();

        hub.Worlds[0].PlayCommand.Execute(null);
        (host.Launch.Current.Mode, host.Launch.Current.WorldId).Should().Be((ArcadeMode.LevelRun, "meadow"));
        hub.PlayEndlessCommand.Execute(null);
        (host.Launch.Current.Mode, host.Launch.Current.WorldId).Should().Be((ArcadeMode.Endless, (string?)null));
        host.Navigation.Verify(navigation => navigation.NavigateTo<ArcadeGameViewModel>(), Times.Exactly(2));

        hub.BackCommand.Execute(null);
        host.Navigation.Verify(navigation => navigation.NavigateTo<PlayViewModel>(), Times.Once);
    }

    [Fact]
    public async Task Endless_WearsTheFurthestWorldReached()
    {
        var newPlayer = new ArcadeTestHost();
        var further = new ArcadeTestHost();
        int needed = ArcadeCatalog.Default.Worlds[1].StarsToUnlock;
        for (int level = 1; level * 3 <= needed + 2; level++)
        {
            further.ProgressStore.Seed(new ArcadeLevelRecord("meadow", level, 3, 5000, 1, 1, DateTime.UtcNow));
        }

        using (ArcadeHubViewModel first = await newPlayer.HubAsync())
        {
            first.PlayEndlessCommand.Execute(null);
        }

        using (ArcadeHubViewModel second = await further.HubAsync())
        {
            second.PlayEndlessCommand.Execute(null);
        }

        newPlayer.Launch.Current.SceneryWorldId.Should().Be("meadow");
        further.Launch.Current.SceneryWorldId.Should().Be("glacier", "the second world is the furthest reached");
        further.Launch.Current.LookIn(ArcadeCatalog.Default).Should().Be(Baffleword.App.Looks.LookContext.ArcadeWorld("glacier-peaks"));
    }

    [Fact]
    public async Task PlayEndless_WaitsForTheProgress_SoARunNeverStartsInTheWrongWorld()
    {
        var host = new ArcadeTestHost();
        int needed = ArcadeCatalog.Default.Worlds[1].StarsToUnlock;
        for (int level = 1; level * 3 <= needed + 2; level++)
        {
            host.ProgressStore.Seed(new ArcadeLevelRecord("meadow", level, 3, 5000, 1, 1, DateTime.UtcNow));
        }

        var read = new TaskCompletionSource<WorldProgress>(TaskCreationOptions.RunContinuationsAsynchronously);
        var progress = new Mock<IArcadeProgressService>();
        progress.Setup(service => service.GetWorldProgressAsync()).Returns(read.Task);
        progress.Setup(service => service.GetBestsAsync()).Returns(host.Progress.GetBestsAsync);
        ArcadeLaunchRequest before = host.Launch.Current;
        using var hub = new ArcadeHubViewModel(progress.Object, host.Economy, host.Launch, host.Navigation.Object, NullLogger<ArcadeHubViewModel>.Instance);
        int raised = 0;
        hub.PlayEndlessCommand.CanExecuteChanged += (_, _) => raised++;

        hub.PlayEndlessCommand.CanExecute(null).Should().BeFalse("the furthest world isn't known while the progress loads");
        hub.PlayEndlessCommand.Execute(null);
        host.Launch.Current.Should().BeSameAs(before, "no run starts while the progress loads");
        host.Navigation.Verify(navigation => navigation.NavigateTo<ArcadeGameViewModel>(), Times.Never);

        read.SetResult(await host.Progress.GetWorldProgressAsync());
        await hub.Initialization;

        raised.Should().BeGreaterThan(0, "the button comes alive once the progress is in");
        hub.PlayEndlessCommand.CanExecute(null).Should().BeTrue();
        hub.PlayEndlessCommand.Execute(null);
        host.Launch.Current.SceneryWorldId.Should().Be("glacier", "the run wears the furthest world reached");
    }

    // Leaving the hub while its progress loads (Back and Escape stay enabled) disposes it before
    // the read completes; the hub then builds no cards, and no thumbnail it loads outlives it.
    [Fact]
    public async Task LeavingTheHubWhileItLoads_BuildsNoCards_AndKeepsNoThumbnail()
    {
        var host = new ArcadeTestHost();
        var read = new TaskCompletionSource<WorldProgress>(TaskCreationOptions.RunContinuationsAsynchronously);
        var progress = new Mock<IArcadeProgressService>();
        progress.Setup(service => service.GetWorldProgressAsync()).Returns(read.Task);
        progress.Setup(service => service.GetBestsAsync()).Returns(host.Progress.GetBestsAsync);
        var thumbnails = new List<CountedThumbnail>();
        var looks = new Mock<ILookService>();
        looks.SetupGet(service => service.Catalog).Returns(_shippedLooks.Value);
        looks.Setup(service => service.LoadThumbnail(It.IsAny<LookDefinition>())).Returns(() =>
        {
            var thumbnail = new CountedThumbnail();
            thumbnails.Add(thumbnail);
            return thumbnail;
        });
        var hub = new ArcadeHubViewModel(progress.Object, host.Economy, host.Launch, host.Navigation.Object, NullLogger<ArcadeHubViewModel>.Instance, looks.Object);

        hub.Dispose();
        read.SetResult(await host.Progress.GetWorldProgressAsync());
        await hub.Initialization;

        hub.Worlds.Should().BeEmpty("a disposed hub builds no cards");
        thumbnails.Should().AllSatisfy(thumbnail => thumbnail.IsDisposed.Should().BeTrue("no thumbnail outlives the hub"));
    }

    [Fact]
    public async Task AHubLoaded_ThenLeft_DisposesEveryWorldsThumbnail()
    {
        var host = new ArcadeTestHost();
        var thumbnails = new List<CountedThumbnail>();
        var looks = new Mock<ILookService>();
        looks.SetupGet(service => service.Catalog).Returns(_shippedLooks.Value);
        looks.Setup(service => service.LoadThumbnail(It.IsAny<LookDefinition>())).Returns(() =>
        {
            var thumbnail = new CountedThumbnail();
            thumbnails.Add(thumbnail);
            return thumbnail;
        });
        var hub = new ArcadeHubViewModel(host.Progress, host.Economy, host.Launch, host.Navigation.Object, NullLogger<ArcadeHubViewModel>.Instance, looks.Object);
        await hub.Initialization;
        hub.Worlds.Should().OnlyContain(card => card.HasThumbnail, "control: every world shows its picture");

        hub.Dispose();

        thumbnails.Should().HaveCount(ArcadeCatalog.Default.Worlds.Count).And.AllSatisfy(thumbnail => thumbnail.IsDisposed.Should().BeTrue());
    }

    [Fact]
    public async Task AFailedProgressRead_StillPlaysEndless_InTheFirstWorld()
    {
        var host = new ArcadeTestHost();
        var progress = new Mock<IArcadeProgressService>();
        progress.Setup(service => service.GetWorldProgressAsync()).ThrowsAsync(new IOException("The progress file can't be read."));
        using var hub = new ArcadeHubViewModel(progress.Object, host.Economy, host.Launch, host.Navigation.Object, NullLogger<ArcadeHubViewModel>.Instance);

        await hub.Initialization;

        (hub.IsLoading, hub.PlayEndlessCommand.CanExecute(null)).Should().Be((false, true));
        hub.PlayEndlessCommand.Execute(null);
        (host.Launch.Current.Mode, host.Launch.Current.SceneryWorldId).Should().Be((ArcadeMode.Endless, (string?)null));
        host.Launch.Current.LookIn(ArcadeCatalog.Default).Should().Be(Baffleword.App.Looks.LookContext.ArcadeWorld("verdant-meadow"), "the first world is always reached");
    }

    // A thumbnail that counts its own disposal.
    private sealed class CountedThumbnail : IImage, IDisposable
    {
        public bool IsDisposed { get; private set; }

        public Size Size => new(384, 256);

        public void Draw(DrawingContext context, Rect sourceRect, Rect destRect)
        {
        }

        public void Dispose() => IsDisposed = true;
    }
}
