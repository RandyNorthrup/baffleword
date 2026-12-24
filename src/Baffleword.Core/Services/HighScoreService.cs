// <copyright file="HighScoreService.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Services;

using Baffleword.Core.Models;
using Baffleword.Core.Setup;
using Microsoft.Extensions.Logging;

/// <summary>
/// Manages high score records, kept per high-score table (<see cref="HighScoreTable"/>).
/// </summary>
public sealed class HighScoreService : IHighScoreService
{
    private const int MaxTopScores = 50;
    private readonly IHighScoreTableRepository _repository;
    private readonly ILogger<HighScoreService> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="HighScoreService"/> class.
    /// </summary>
    /// <param name="repository">The repository that stores scores per high-score table.</param>
    /// <param name="logger">The logger instance.</param>
    public HighScoreService(IHighScoreTableRepository repository, ILogger<HighScoreService> logger)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <inheritdoc/>
    public async Task<HighScoreEntry?> TryRecordScoreAsync(GameRound round)
    {
        ArgumentNullException.ThrowIfNull(round);

        GameSetup setup = round.Setup;
        if (!setup.IsRanked)
        {
            // Casual and Custom are unranked: they never write (or even read) a high-score table.
            if (_logger.IsEnabled(LogLevel.Debug))
            {
                _logger.LogDebug("Not recording the score of an unranked {Style} round", setup.PlayStyleKey);
            }

            return null;
        }

        if (setup.Style == PlayStyle.Daily)
        {
            // A Daily is ranked in the Daily records (one attempt per date and board), never in a high-score table.
            if (_logger.IsEnabled(LogLevel.Debug))
            {
                _logger.LogDebug("Not recording a Daily round in a high-score table: the Daily records rank it");
            }

            return null;
        }

        HighScoreTable table = HighScoreTable.For(setup);
        int minimumScore = await _repository.GetMinimumTopScoreAsync(table, MaxTopScores).ConfigureAwait(false);

        if (round.Score <= minimumScore)
        {
            if (_logger.IsEnabled(LogLevel.Debug))
            {
                _logger.LogDebug("Score {Score} did not qualify for the top {Max} of {Table}", round.Score, MaxTopScores, table);
            }

            return null;
        }

        string longestWord = round.SubmittedWords
            .Where(w => w.Status == WordStatus.Valid)
            .OrderByDescending(w => w.Word.Length)
            .Select(w => w.Word)
            .FirstOrDefault() ?? string.Empty;

        var entry = new HighScoreEntry
        {
            Score = round.Score,
            WordsFound = round.ValidWordCount,
            LongestWord = longestWord,
            CompletionPercentage = round.CompletionPercentage,
            TimerDuration = round.TimerDuration ?? TimeSpan.Zero,
            GameMode = round.Mode,
            AchievedAt = DateTime.UtcNow,
            Seed = setup.BoardSeed?.Code,
        };

        await _repository.AddAsync(entry, table.PlayStyleKey, table.VariantsKey, setup.BoardSeed?.Code).ConfigureAwait(false);
        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation("New high score recorded: {Score} points in {Table}", entry.Score, table);
        }

        return entry;
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<HighScoreEntry>> GetTopScoresAsync(HighScoreTable table, int count = 50)
    {
        return await _repository.GetTopAsync(table, count).ConfigureAwait(false);
    }
}
