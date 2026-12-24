// <copyright file="ArcadeWorldProgressTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.Services;

using AwesomeAssertions;
using Baffleword.App.Looks;
using Baffleword.App.Services;
using Baffleword.App.Tests.ViewModels;
using Baffleword.Core.Arcade;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

/// <summary>
/// The title screen's world progress is the Arcade's. A new player has reached only Verdant Meadow, so the
/// title shows the other worlds' stand-ins; a saved level that reaches a world raises <c>Changed</c> once, on the UI
/// thread, and the title then sees the world reached; a failed read leaves the worlds reached so far; and the title's
/// ten worlds are the Arcade catalog's, by look id, in order.
/// </summary>
public sealed class ArcadeWorldProgressTests
{
    private readonly InMemoryArcadeProgressRepository _repository = new();
    private readonly List<Action> _posted = [];

    [Fact]
    public async Task ANewPlayer_HasReachedOnlyVerdantMeadow()
    {
        using ArcadeWorldProgress sut = Create(out _);

        string[] before = Reached(sut);
        bool read = await sut.TryRefreshAsync();

        before.Should().Equal(["verdant-meadow"], "Verdant Meadow is open from the start, before progress is read");
        read.Should().BeTrue();
        Reached(sut).Should().Equal("verdant-meadow");
        _posted.Should().BeEmpty("reading the same worlds changes nothing");
    }

    [Fact]
    public async Task ASaveThatReachesAWorld_RaisesChangedOnceOnTheUiThread_AndTheTitleSeesIt()
    {
        using ArcadeWorldProgress sut = Create(out ArcadeProgressService progress);
        int changed = 0;
        sut.Changed += (_, _) => changed++;

        for (int level = 1; level <= 5; level++)
        {
            await progress.RecordLevelAsync(ThreeStars(level));
        }

        _posted.Should().BeEmpty("15 stars reach no new world");
        await progress.RecordLevelAsync(ThreeStars(6));

        changed.Should().Be(0, "Changed is raised on the UI thread, not on the thread that saved");
        _posted.Should().ContainSingle();
        _posted.ForEach(action => action());
        changed.Should().Be(1);
        Reached(sut).Should().Equal(["verdant-meadow", "glacier-peaks"], "18 stars reach Glacier Peaks");
    }

    [Fact]
    public async Task AFailedRead_KeepsTheWorldsReachedSoFar_AndADisposedProgressStopsFollowing()
    {
        var failing = new Mock<Core.Arcade.IWorldProgress>();
        failing.SetupGet(p => p.Worlds).Returns(ArcadeCatalog.Default.Worlds);
        failing.Setup(p => p.GetWorldProgressAsync()).ThrowsAsync(new IOException("the database is locked"));
        bool read;
        string[] reached;
        using (var sut = new ArcadeWorldProgress(failing.Object, NullLogger<ArcadeWorldProgress>.Instance, _posted.Add))
        {
            read = await sut.TryRefreshAsync();
            reached = Reached(sut);
        }

        read.Should().BeFalse();
        reached.Should().Equal("verdant-meadow");
        _posted.Should().BeEmpty();
        failing.VerifyAdd(p => p.ProgressChanged += It.IsAny<EventHandler>(), Times.Once);
        failing.VerifyRemove(p => p.ProgressChanged -= It.IsAny<EventHandler>(), Times.Once, "a disposed progress no longer follows saves");
    }

    [Fact]
    public void TheTitlesWorlds_AreTheArcadeCatalogsWorlds_ByLookId_InOrder()
    {
        LookTitleDefinition title = new LookCatalogLoader().Load(LookCatalogLoader.ShippedFolder).MenuLook.Title!;

        title.Spots.Select(spot => spot.WorldId).Should().Equal(ArcadeCatalog.Default.Worlds.Select(world => world.LookId));
    }

    private static ArcadeLevelResult ThreeStars(int level) => new() { WorldId = "meadow", Level = level, Score = 9000, Stars = 3 };

    private static string[] Reached(ArcadeWorldProgress progress) =>
        [.. ArcadeCatalog.Default.Worlds.Select(world => world.LookId).Where(progress.HasReached)];

    private ArcadeWorldProgress Create(out ArcadeProgressService progress)
    {
        progress = new ArcadeProgressService(ArcadeCatalog.Default, _repository);
        return new ArcadeWorldProgress(progress, NullLogger<ArcadeWorldProgress>.Instance, _posted.Add);
    }
}
