// <copyright file="IntroCardEntry.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade.Json;

/// <summary>
/// One intro card, as written.
/// </summary>
internal sealed record IntroCardEntry
{
    /// <summary>Gets the mechanic's id.</summary>
    public string? Id { get; init; }

    /// <summary>Gets the card's name.</summary>
    public string? Name { get; init; }

    /// <summary>Gets what the mechanic does.</summary>
    public string? Does { get; init; }

    /// <summary>Gets how to beat or use it.</summary>
    public string? Tip { get; init; }

    /// <summary>Gets the preview sheet's name.</summary>
    public string? Preview { get; init; }

    /// <summary>Gets the clue shown before a spell is discovered.</summary>
    public string? Clue { get; init; }
}
