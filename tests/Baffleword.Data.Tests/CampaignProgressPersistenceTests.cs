// <copyright file="CampaignProgressPersistenceTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Data.Tests;

using AwesomeAssertions;
using Baffleword.Core.Arcade;
using Baffleword.Data.Repositories;
using Baffleword.Data.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

public sealed class CampaignProgressPersistenceTests
{
    [Fact]
    public async Task AllStagesUnlockInOrderAndTheCampaignCompletionSurvivesRestart()
    {
        using var file = new TempDatabase();
        using (BafflewordDatabase database = file.CreateDatabase())
        {
            await database.InitializeAsync();
            var progress = Progress(database);
            foreach (ArcadeWorld world in ArcadeCatalog.Default.Worlds)
            {
                (await progress.GetWorldProgressAsync()).Find(world.Id)!.IsPlayable.Should().BeTrue(world.Name);
                foreach (ArcadeLevelDefinition stage in world.Levels)
                {
                    var result = new ArcadeLevelResult
                    {
                        WorldId = world.Id,
                        Level = stage.Number,
                        Score = stage.Target + 250,
                        Stars = 2,
                        BossDefeated = stage.Boss is not null,
                    };
                    ArcadeLevelSaved saved = await progress.RecordLevelAsync(result);
                    saved.Record.Clears.Should().Be(1);
                    saved.Progress.CampaignComplete.Should().Be(world.Id == "amusement" && stage.Number == 11);
                }
            }
        }

        using BafflewordDatabase reopened = file.CreateDatabase();
        await reopened.InitializeAsync();
        WorldProgress restored = await Progress(reopened).GetWorldProgressAsync();
        restored.CampaignComplete.Should().BeTrue();
        restored.LevelsCleared.Should().Be(132);
        restored.TotalStars.Should().Be(264);
    }

    private static ArcadeProgressService Progress(BafflewordDatabase database) =>
        new(ArcadeCatalog.Default, new ArcadeProgressRepository(database, NullLogger<ArcadeProgressRepository>.Instance));
}
