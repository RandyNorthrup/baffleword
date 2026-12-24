// <copyright file="BoardCodeCheck.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Random;

/// <summary>
/// The result of checking typed text as a board code (<see cref="BoardCode.Check"/>), for validation as the player
/// types.
/// </summary>
/// <param name="Status">Whether the text is empty, unfinished, wrong or a playable code.</param>
/// <param name="Message">
/// What to tell the player: how many characters are in so far, or what is wrong. Empty for an empty or valid code.
/// </param>
/// <param name="SymbolCount">The code characters read so far, not counting dashes or spaces.</param>
/// <param name="Code">The board code when <paramref name="Status"/> is <see cref="BoardCodeStatus.Valid"/>.</param>
public sealed record BoardCodeCheck(BoardCodeStatus Status, string Message, int SymbolCount, BoardCode? Code)
{
    /// <summary>
    /// Gets a value indicating whether the text is a playable board code.
    /// </summary>
    public bool IsValid => Status == BoardCodeStatus.Valid;

    /// <summary>
    /// Gets a value indicating whether the text can't become a board code by typing more: the player must fix it.
    /// </summary>
    public bool IsError => Status == BoardCodeStatus.Invalid;
}
