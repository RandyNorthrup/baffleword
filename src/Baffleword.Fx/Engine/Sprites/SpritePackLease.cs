// <copyright file="SpritePackLease.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

/// <summary>
/// A hold on sprite packs (<see cref="SpriteLibrary.Acquire"/>): while it is held their sheets stay decoded; disposing it
/// gives them back, and a pack nothing else holds frees its images.
/// </summary>
public sealed class SpritePackLease : IDisposable
{
    private readonly SpriteLibrary _library;
    private int _disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="SpritePackLease"/> class.
    /// </summary>
    /// <param name="library">The library the packs are in.</param>
    /// <param name="packs">The packs held.</param>
    internal SpritePackLease(SpriteLibrary library, IReadOnlyList<string> packs)
    {
        _library = library;
        Packs = packs;
    }

    /// <summary>Gets the packs the lease holds: those asked for that loaded.</summary>
    public IReadOnlyList<string> Packs { get; }

    /// <summary>Gives the packs back, once however often it is called and from whichever thread.</summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            _library.Release(Packs);
        }
    }
}
