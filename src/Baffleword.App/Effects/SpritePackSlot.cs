// <copyright file="SpritePackSlot.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Effects;

using Baffleword.Fx.Engine;

/// <summary>
/// Holds the sprite packs one part of a screen draws from (a visitor, a field-guide page, the next level) and swaps them
/// as it changes: the old packs go back first, the new ones decode on a worker thread, and a change that comes while one
/// is still decoding stops it and wins. Loads run one after another, so packs no longer wanted never keep the wanted ones
/// out of the library's budget. Use it on the UI thread.
/// </summary>
/// <param name="sprites">The library; with none, the slot stays empty.</param>
public sealed class SpritePackSlot(SpriteLibrary? sprites) : IDisposable
{
    private SpritePackLease? _lease;
    private Task _loading = Task.CompletedTask;
    private CancellationTokenSource? _request;
    private bool _disposed;

    /// <summary>Gets the packs held now.</summary>
    public IReadOnlyList<string> Packs => _lease?.Packs ?? [];

    /// <summary>Gets a value indicating whether packs asked for are still decoding.</summary>
    public bool IsLoading => !_loading.IsCompleted;

    /// <summary>
    /// Gives back what the slot holds and takes the packs some sheets are in.
    /// </summary>
    /// <param name="sheets">The sheets' names.</param>
    /// <returns>What couldn't be loaded and why; nothing for a request another one replaced, or one that comes after the
    /// slot closed.</returns>
    public Task<IReadOnlyList<string>> TakeAsync(IEnumerable<string> sheets)
    {
        ArgumentNullException.ThrowIfNull(sheets);
        Clear();
        if (_disposed)
        {
            return Task.FromResult<IReadOnlyList<string>>([]);
        }

        _request = new CancellationTokenSource();
        Task<IReadOnlyList<string>> load = LoadAsync(_loading, sprites?.PacksFor(sheets) ?? [], _request.Token);
        _loading = load;
        return load;
    }

    /// <summary>Gives back what the slot holds, and what it asked for and hasn't got yet.</summary>
    public void Clear()
    {
        _request?.Cancel();
        _request?.Dispose();
        _request = null;
        _lease?.Dispose();
        _lease = null;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _disposed = true;
        Clear();
    }

    private async Task<IReadOnlyList<string>> LoadAsync(Task earlier, IReadOnlyList<string> packs, CancellationToken replaced)
    {
        // The earlier load's own caller answers for its failure.
        await earlier.ConfigureAwait(ConfigureAwaitOptions.ContinueOnCapturedContext | ConfigureAwaitOptions.SuppressThrowing);
        if (sprites is null || packs.Count == 0 || replaced.IsCancellationRequested)
        {
            return [];
        }

        (SpritePackLease lease, IReadOnlyList<string> problems) = await sprites.AcquireAsync(packs, replaced).ConfigureAwait(true);
        if (replaced.IsCancellationRequested)
        {
            return [];
        }

        _lease = lease;
        return problems;
    }
}
