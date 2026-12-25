// <copyright file="StatisticsService.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Services;

using System.Globalization;
using Baffleword.Core.Models;
using Baffleword.Core.Repositories;
using Baffleword.Core.Setup;
using Microsoft.Extensions.Logging;

/// <summary>
/// Tracks and retrieves lifetime player statistics, kept per <see cref="StatisticsScope"/>: each completed round adds
/// to the statistics of its own play style, board and variants only.
/// </summary>
/// <remarks>
/// <para>
/// Reading combines scopes. Totals (rounds, score, words, play time) add up; the best completion and the longest word
/// are the best of the scopes read. <see cref="GameStatistics.HighestRoundScore"/> and
/// <see cref="GameStatistics.RankedRoundsPlayed"/> count only ranked scopes when every style is combined
/// (<see cref="GetStatisticsAsync()"/>), because an unranked round has no ceiling on its score; read for one style,
/// they describe that style.
/// </para>
/// <para>
/// Statistics stored before they were kept by setup are Tournament play on an unrecorded board
/// (<see cref="StatisticsScope.Legacy"/>): they count for Tournament and for every style combined, but not for any one
/// board.
/// </para>
/// </remarks>
public sealed class StatisticsService : IStatisticsService
{
    /// <summary>The key of the rounds played.</summary>
    public const string TotalRoundsPlayedKey = "TotalRoundsPlayed";

    /// <summary>The key of the total score.</summary>
    public const string TotalScoreKey = "TotalScore";

    /// <summary>The key of the highest round score.</summary>
    public const string HighestRoundScoreKey = "HighestRoundScore";

    /// <summary>The key of the words found.</summary>
    public const string TotalWordsFoundKey = "TotalWordsFound";

    /// <summary>The key of the longest word.</summary>
    public const string LongestWordEverKey = "LongestWordEver";

    /// <summary>The key of the best completion percentage.</summary>
    public const string BestCompletionPercentageKey = "BestCompletionPercentage";

    /// <summary>The key of the play time in seconds.</summary>
    public const string TotalPlayTimeSecondsKey = "TotalPlayTimeSeconds";

    private readonly IStatisticsRepository _repository;
    private readonly ILogger<StatisticsService> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="StatisticsService"/> class.
    /// </summary>
    /// <param name="repository">The statistics repository.</param>
    /// <param name="logger">The logger instance.</param>
    public StatisticsService(IStatisticsRepository repository, ILogger<StatisticsService> logger)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <inheritdoc/>
    public async Task UpdateStatisticsAsync(GameRound round)
    {
        ArgumentNullException.ThrowIfNull(round);

        StatisticsScope scope = StatisticsScope.For(round.Setup);
        GameStatistics stats = Read(await _repository.GetAsync(scope).ConfigureAwait(false));

        stats.TotalRoundsPlayed++;
        stats.TotalScore += round.Score;
        stats.TotalWordsFound += round.ValidWordCount;
        stats.HighestRoundScore = Math.Max(stats.HighestRoundScore, round.Score);
        stats.BestCompletionPercentage = Math.Max(stats.BestCompletionPercentage, round.CompletionPercentage);

        string longestThisRound = round.SubmittedWords
            .Where(w => w.Status == WordStatus.Valid)
            .OrderByDescending(w => w.Word.Length)
            .Select(w => w.Word)
            .FirstOrDefault() ?? string.Empty;

        if (longestThisRound.Length > stats.LongestWordEver.Length)
        {
            stats.LongestWordEver = longestThisRound;
        }

        stats.TotalPlayTime += round.ElapsedPlayTime;

        await _repository.SetAsync(scope, Write(stats)).ConfigureAwait(false);
        if (_logger.IsEnabled(LogLevel.Debug))
        {
            _logger.LogDebug("Statistics updated for {Scope}: {Rounds} rounds, {Score} total score", scope, stats.TotalRoundsPlayed, stats.TotalScore);
        }
    }

    /// <inheritdoc/>
    public Task<GameStatistics> GetStatisticsAsync() => GetStatisticsAsync(style: null, board: null);

    /// <inheritdoc/>
    public Task<GameStatistics> GetStatisticsAsync(PlayStyle? style, GameMode? board) => GetStatisticsAsync(style, board, displayVariant: null);

    /// <inheritdoc/>
    public async Task<GameStatistics> GetStatisticsAsync(PlayStyle? style, GameMode? board, GameVariants? displayVariant)
    {
        IReadOnlyList<StatisticRecord> records = await _repository.GetAllAsync().ConfigureAwait(false);
        return Combine(records, scope => Matches(scope, style, board, displayVariant), rankedBestsOnly: style is null);
    }

    // A filter that is not set matches every scope; one that is set never matches a scope whose key this build can't read.
    private static bool Matches(StatisticsScope scope, PlayStyle? style, GameMode? board, GameVariants? displayVariant)
    {
        bool styleMatches = style is null || (scope.TryGetStyle(out PlayStyle scopeStyle) && scopeStyle == style);
        bool boardMatches = board is null || (scope.TryGetBoard(out GameMode scopeBoard) && scopeBoard == board);
        bool variantMatches = displayVariant is null
            || (scope.TryGetVariants(out GameVariants scopeVariants) && VariantRules.DisplayVariantOf(scopeVariants) == displayVariant);
        return styleMatches && boardMatches && variantMatches;
    }

    private static GameStatistics Combine(IReadOnlyList<StatisticRecord> records, Func<StatisticsScope, bool> include, bool rankedBestsOnly)
    {
        var combined = new GameStatistics();
        foreach (IGrouping<StatisticsScope, StatisticRecord> scope in records.GroupBy(record => record.Scope))
        {
            if (!include(scope.Key))
            {
                continue;
            }

            GameStatistics part = Read(scope.ToDictionary(record => record.Key, record => record.Value, StringComparer.Ordinal));

            // A scope whose style this build does not know is treated as ranked, as every style but Casual and Custom is.
            bool ranked = !scope.Key.TryGetStyle(out PlayStyle style) || GameSetup.IsRankedStyle(style);
            combined.TotalRoundsPlayed += part.TotalRoundsPlayed;
            combined.TotalScore += part.TotalScore;
            combined.TotalWordsFound += part.TotalWordsFound;
            combined.TotalPlayTime += part.TotalPlayTime;
            combined.BestCompletionPercentage = Math.Max(combined.BestCompletionPercentage, part.BestCompletionPercentage);
            if (part.LongestWordEver.Length > combined.LongestWordEver.Length)
            {
                combined.LongestWordEver = part.LongestWordEver;
            }

            if (ranked || !rankedBestsOnly)
            {
                combined.RankedRoundsPlayed += ranked ? part.TotalRoundsPlayed : 0;
                combined.HighestRoundScore = Math.Max(combined.HighestRoundScore, part.HighestRoundScore);
            }
        }

        return combined;
    }

    private static GameStatistics Read(IReadOnlyDictionary<string, string> values) => new()
    {
        TotalRoundsPlayed = ReadInt(values, TotalRoundsPlayedKey),
        TotalScore = ReadLong(values, TotalScoreKey),
        HighestRoundScore = ReadInt(values, HighestRoundScoreKey),
        TotalWordsFound = ReadInt(values, TotalWordsFoundKey),
        LongestWordEver = values.GetValueOrDefault(LongestWordEverKey) ?? string.Empty,
        BestCompletionPercentage = ReadDouble(values, BestCompletionPercentageKey),
        TotalPlayTime = TimeSpan.FromSeconds(ReadDouble(values, TotalPlayTimeSecondsKey)),
    };

    private static Dictionary<string, string> Write(GameStatistics stats) => new(StringComparer.Ordinal)
    {
        [TotalRoundsPlayedKey] = stats.TotalRoundsPlayed.ToString(CultureInfo.InvariantCulture),
        [TotalScoreKey] = stats.TotalScore.ToString(CultureInfo.InvariantCulture),
        [HighestRoundScoreKey] = stats.HighestRoundScore.ToString(CultureInfo.InvariantCulture),
        [TotalWordsFoundKey] = stats.TotalWordsFound.ToString(CultureInfo.InvariantCulture),
        [LongestWordEverKey] = stats.LongestWordEver,
        [BestCompletionPercentageKey] = stats.BestCompletionPercentage.ToString(CultureInfo.InvariantCulture),
        [TotalPlayTimeSecondsKey] = stats.TotalPlayTime.TotalSeconds.ToString(CultureInfo.InvariantCulture),
    };

    private static int ReadInt(IReadOnlyDictionary<string, string> values, string key) =>
        values.TryGetValue(key, out string? value) && int.TryParse(value, CultureInfo.InvariantCulture, out int result) ? result : 0;

    private static long ReadLong(IReadOnlyDictionary<string, string> values, string key) =>
        values.TryGetValue(key, out string? value) && long.TryParse(value, CultureInfo.InvariantCulture, out long result) ? result : 0L;

    private static double ReadDouble(IReadOnlyDictionary<string, string> values, string key) =>
        values.TryGetValue(key, out string? value) && double.TryParse(value, CultureInfo.InvariantCulture, out double result) ? result : 0.0;
}
