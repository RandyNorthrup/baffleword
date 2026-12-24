// <copyright file="ErrorMessages.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Services;

using Baffleword.Core.Models;

/// <summary>
/// What the error banner says when a start or a load fails.
/// </summary>
public static class ErrorMessages
{
    /// <summary>A round (from the Play hub, Custom or the game screen) couldn't start.</summary>
    public const string RoundStartFailed = "Couldn't start the round. Try again.";

    /// <summary>Today's Dailies couldn't be read.</summary>
    public const string DailiesLoadFailed = "Today's Dailies couldn't be loaded.";

    /// <summary>
    /// A Daily the player already played today was started again.
    /// </summary>
    /// <param name="board">The Daily's board.</param>
    /// <returns>The message, which names the board.</returns>
    public static string DailyAlreadyPlayed(GameMode board) => board switch
    {
        GameMode.BigBoard => "You've already played today's Big Board Daily.",
        GameMode.SuperBoard => "You've already played today's Super Board Daily.",
        _ => "You've already played today's Standard Daily.",
    };
}
