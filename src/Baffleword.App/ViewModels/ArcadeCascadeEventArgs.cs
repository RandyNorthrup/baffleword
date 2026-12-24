// <copyright file="ArcadeCascadeEventArgs.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using Baffleword.Core.Arcade;

/// <summary>
/// A change of the Arcade board for the screen to animate: a cascade (the used tiles burst, the tiles above fall, the
/// new tiles drop in) or a Shake (the plain tiles roll in place).
/// </summary>
public sealed class ArcadeCascadeEventArgs : EventArgs
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ArcadeCascadeEventArgs"/> class.
    /// </summary>
    /// <param name="cascade">What moved; <see cref="CascadeResult.None"/> for a Shake.</param>
    /// <param name="revealedWildcards">The ids of burst wildcard tiles that show their word's letter before they pop.</param>
    /// <param name="shaken">The ids of the tiles a Shake rolled in place; empty for a cascade.</param>
    public ArcadeCascadeEventArgs(CascadeResult cascade, IReadOnlyList<int> revealedWildcards, IReadOnlyList<int> shaken)
    {
        Cascade = cascade ?? throw new ArgumentNullException(nameof(cascade));
        RevealedWildcards = revealedWildcards ?? throw new ArgumentNullException(nameof(revealedWildcards));
        Shaken = shaken ?? throw new ArgumentNullException(nameof(shaken));
    }

    /// <summary>Gets what the cascade moved.</summary>
    public CascadeResult Cascade { get; }

    /// <summary>Gets the ids of burst wildcard tiles that reveal their letter before they pop.</summary>
    public IReadOnlyList<int> RevealedWildcards { get; }

    /// <summary>Gets the ids of the tiles a Shake rolled in place.</summary>
    public IReadOnlyList<int> Shaken { get; }
}
