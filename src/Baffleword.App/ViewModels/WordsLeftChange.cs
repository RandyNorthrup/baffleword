// <copyright file="WordsLeftChange.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

/// <summary>
/// What a found word did to the words-left panel.
/// </summary>
public enum WordsLeftChange
{
    /// <summary>The word is not one of the board's words, or was already counted.</summary>
    None,

    /// <summary>The word was counted; its length still has words left.</summary>
    Counted,

    /// <summary>The word was the last of its length.</summary>
    GroupCompleted,

    /// <summary>The word was the last word on the board.</summary>
    BoardCleared,
}
