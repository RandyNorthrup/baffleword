// <copyright file="HighScoreTableRepository.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Services;

using Baffleword.Core.Models;
using Baffleword.Core.Setup;
using Baffleword.Data.Models;
using Baffleword.Data.Repositories;

/// <summary>
/// Connects the core's per-table high-score port to the SQLite <see cref="HighScoreRepository"/>: a
/// <see cref="HighScoreTable"/> maps field for field to the data layer's <see cref="HighScoreKey"/>.
/// </summary>
public sealed class HighScoreTableRepository : IHighScoreTableRepository
{
    private readonly HighScoreRepository _repository;

    /// <summary>
    /// Initializes a new instance of the <see cref="HighScoreTableRepository"/> class.
    /// </summary>
    /// <param name="repository">The SQLite high-score repository.</param>
    public HighScoreTableRepository(HighScoreRepository repository)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
    }

    /// <summary>
    /// Gets the data layer's key for a high-score table.
    /// </summary>
    /// <param name="table">The table.</param>
    /// <returns>The key with the same board, play style and variants.</returns>
    public static HighScoreKey ToKey(HighScoreTable table) => new(table.Board, table.PlayStyleKey, table.VariantsKey);

    /// <inheritdoc/>
    public Task AddAsync(HighScoreEntry entry, string playStyle, string variants, string? seed) =>
        _repository.AddAsync(entry, playStyle, variants, seed);

    /// <inheritdoc/>
    public async Task<IReadOnlyList<HighScoreEntry>> GetTopAsync(HighScoreTable table, int count)
    {
        IReadOnlyList<HighScoreRecord> records = await _repository.GetTopAsync(ToKey(table), count).ConfigureAwait(false);
        return records.Select(record => record.Entry).ToList();
    }

    /// <inheritdoc/>
    public Task<int> GetMinimumTopScoreAsync(HighScoreTable table, int topN) =>
        _repository.GetMinimumTopScoreAsync(ToKey(table), topN);
}
