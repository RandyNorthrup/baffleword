// <copyright file="ArcadeIntroCardRepositoryTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Data.Tests;

using AwesomeAssertions;
using Baffleword.Data.Repositories;
using Baffleword.Data.Tests.Support;
using Microsoft.Data.Sqlite;
using Xunit;

/// <summary>
/// Persistence, on real SQLite: the intro cards seen survive a restart; seeing a card again keeps its first
/// time; and "Show intro cards again" forgets them all.
/// </summary>
public sealed class ArcadeIntroCardRepositoryTests : IDisposable
{
    private static readonly DateTime _at = new(2026, 11, 14, 9, 30, 0, DateTimeKind.Utc);

    private readonly TempDatabase _file = new();
    private readonly List<BafflewordDatabase> _databases = [];

    public void Dispose()
    {
        foreach (BafflewordDatabase database in _databases)
        {
            database.Dispose();
        }

        _file.Dispose();
    }

    [Fact]
    public async Task ANewPlayer_HasSeenNoCard()
    {
        ArcadeIntroCardRepository sut = await RepositoryAsync();

        (await sut.LoadSeenAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task TheCardsSeen_SurviveARestart_EachKeepingItsFirstTime()
    {
        ArcadeIntroCardRepository first = await RepositoryAsync();
        await first.MarkSeenAsync("frozen", _at);
        await first.MarkSeenAsync("vine", _at.AddMinutes(1));
        await first.MarkSeenAsync("frozen", _at.AddHours(1));

        ArcadeIntroCardRepository restarted = await RepositoryAsync();

        (await restarted.LoadSeenAsync()).Should().BeEquivalentTo("frozen", "vine");
        using SqliteConnection connection = _file.Open();
        Sql.Rows(connection, "SELECT CardId, SeenAt FROM ArcadeIntroCards ORDER BY CardId").Should().Equal(
            "CardId=frozen|SeenAt=2026-11-14T09:30:00.0000000Z",
            "CardId=vine|SeenAt=2026-11-14T09:31:00.0000000Z");
    }

    [Fact]
    public async Task Reset_ForgetsEveryCard()
    {
        ArcadeIntroCardRepository sut = await RepositoryAsync();
        await sut.MarkSeenAsync("gold", _at);
        await sut.MarkSeenAsync("clock", _at);

        await sut.ResetAsync();

        (await (await RepositoryAsync()).LoadSeenAsync()).Should().BeEmpty();
    }

    private async Task<ArcadeIntroCardRepository> RepositoryAsync()
    {
        BafflewordDatabase database = _file.CreateDatabase();
        _databases.Add(database);
        await database.InitializeAsync();
        return new ArcadeIntroCardRepository(database);
    }
}
