// <copyright file="TileJuiceKind.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Effects;

/// <summary>
/// The kinds of motion the real board tiles make in response to a submitted word.
/// </summary>
public enum TileJuiceKind
{
    /// <summary>An accepted word's tile hops: a quick stretch, a squash on landing, then it settles.</summary>
    Pop,

    /// <summary>A rejected word's tile shakes its head: a fast, decaying side-to-side wiggle.</summary>
    HeadShake,

    /// <summary>
    /// A Cipher tile whose letter was just revealed turns over: it starts edge-on and opens to show its letter, with a
    /// slight overshoot. It waits edge-on until its turn in the stagger.
    /// </summary>
    Reveal,
}
