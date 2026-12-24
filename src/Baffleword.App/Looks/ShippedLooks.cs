// <copyright file="ShippedLooks.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Looks;

/// <summary>
/// The shipped look catalog, read on a worker thread from the moment this is made: reading and checking every look's files
/// takes seconds on a cold disk, which start-up spends behind the splash with the window still responsive.
/// </summary>
public sealed class ShippedLooks
{
    private readonly Task<LookCatalog> _reading = Task.Run(() => new LookCatalogLoader().Load(LookCatalogLoader.ShippedFolder));

    /// <summary>
    /// Gets the catalog, waiting for the read when it hasn't finished.
    /// </summary>
    /// <returns>The catalog.</returns>
    /// <exception cref="LookCatalogException">A shipped look is broken; the message lists every problem.</exception>
    public LookCatalog Read() => _reading.GetAwaiter().GetResult();

    /// <summary>
    /// Waits for the read without blocking. A broken catalog is not reported here but by <see cref="Read"/>.
    /// </summary>
    /// <returns>A task that completes once the catalog is read, or has failed to be.</returns>
    public Task WaitAsync() => Task.WhenAny(_reading);
}
