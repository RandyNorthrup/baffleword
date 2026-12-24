// <copyright file="SchemaMigrations.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Data.Migrations;

using Microsoft.Extensions.Logging;

/// <summary>
/// The Baffleword schema history: every migration this build knows, in order.
/// </summary>
/// <remarks>
/// To change the schema, add a new <see cref="IMigration"/> with the next version number to the end
/// of <see cref="Create"/> and raise <see cref="LatestVersion"/> to match. Never edit a migration
/// that has shipped.
/// </remarks>
public static class SchemaMigrations
{
    /// <summary>
    /// The newest schema version this build creates and can open.
    /// </summary>
    public const int LatestVersion = 13;

    /// <summary>
    /// Creates the full, ordered migration list.
    /// </summary>
    /// <param name="logger">The logger the migrations write their legacy repairs to.</param>
    /// <returns>Migrations 1 to <see cref="LatestVersion"/>, in ascending order.</returns>
    public static IReadOnlyList<IMigration> Create(ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(logger);

        return
        [
            new Migration001InitialSchema(logger),
            new Migration002SetupGroundwork(),
            new Migration003StatisticsBySetup(),
            new Migration004DailyRecords(),
            new Migration005ArcadeProgress(),
            new Migration006ArcadeEconomy(),
            new Migration007ArcadeIntroCards(),
            new Migration008ArcadeAchievements(),
            new Migration009MathRounds(),
            new Migration010ArcadeJournal(),
            new Migration011ArcadeChallenges(),
            new Migration012ArcadeRelics(),
            new Migration013PlayerJournal(),
        ];
    }
}
