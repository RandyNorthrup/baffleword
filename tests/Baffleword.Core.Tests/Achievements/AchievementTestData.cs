// <copyright file="AchievementTestData.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Achievements;

using Baffleword.Core.Achievements;
using Baffleword.Core.Models;
using Baffleword.Core.Services;
using Baffleword.Core.Setup;
using Microsoft.Extensions.Logging.Abstractions;

/// <summary>
/// Rounds, services and repository paths shared by the achievement tests.
/// </summary>
internal static class AchievementTestData
{
    /// <summary>Gets the instant the test clock starts at.</summary>
    public static DateTimeOffset Start { get; } = new(2026, 10, 20, 9, 30, 0, TimeSpan.Zero);

    /// <summary>Gets the repository root (the folder that contains Baffleword.sln).</summary>
    public static string RepositoryRoot
    {
        get
        {
            DirectoryInfo? directory = new(AppContext.BaseDirectory);
            while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Baffleword.sln")))
            {
                directory = directory.Parent;
            }

            return directory?.FullName ?? throw new InvalidOperationException("Baffleword.sln not found");
        }
    }

    public static AchievementService Service(
        IAchievementStore? store = null,
        IFeatureAvailability? features = null,
        IStatisticsService? statistics = null,
        TimeProvider? clock = null) =>
        new(NullLogger<AchievementService>.Instance, store, features, statistics, timeProvider: clock ?? new ManualTimeProvider(Start));

    public static GameBoard Board(int size = 4)
    {
        BoardCell[][] cells = new BoardCell[size][];
        for (int row = 0; row < size; row++)
        {
            cells[row] = new BoardCell[size];
            for (int col = 0; col < size; col++)
            {
                cells[row][col] = new BoardCell(((char)('A' + (((row * size) + col) % 26))).ToString(), row, col);
            }
        }

        return new GameBoard(cells);
    }

    public static GameRound Round(params string[] validWords) => Round(GameMode.Standard, validWords);

    public static GameRound Round(GameMode mode, params string[] validWords) => Round(GameSetup.Tournament(mode), validWords);

    public static GameRound Round(GameSetup setup, params string[] validWords)
    {
        ArgumentNullException.ThrowIfNull(setup);
        int size = setup.Board switch
        {
            GameMode.BigBoard => 5,
            GameMode.SuperBoard => 6,
            _ => 4,
        };
        GameRound round = new(Board(size), setup);
        foreach (string word in validWords)
        {
            round.AddWordResult(new WordResult(word, WordStatus.Valid, 1));
        }

        return round;
    }
}
