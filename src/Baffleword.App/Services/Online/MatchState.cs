// <copyright file="MatchState.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Services.Online;

/// <summary>Current server view of the player's queue or match.</summary>
/// <param name="State">Idle, waiting, countdown, playing or finished.</param>
/// <param name="Id">Match id after pairing.</param>
/// <param name="Size">Board width.</param>
/// <param name="Format">Race or Claim.</param>
/// <param name="Opponent">Other player's public handle.</param>
/// <param name="Opens">Start of play.</param>
/// <param name="Ends">End of play.</param>
/// <param name="ServerNow">Service timestamp.</param>
/// <param name="Seed">Released when the countdown completes.</param>
/// <param name="Board">Actual board faces.</param>
/// <param name="Score">Confirmed player points.</param>
/// <param name="OpponentScore">Confirmed opponent points.</param>
/// <param name="Forfeit">Id of the conceding player.</param>
/// <param name="Message">Latest quick message from the opponent.</param>
/// <param name="Mine">Words already scored by this player.</param>
/// <param name="Theirs">Words claimed by the other player.</param>
/// <param name="Unrated">Whether the match left both ratings alone: canceled, or a player never opened the board.</param>
public sealed record MatchState(string State, string? Id, int Size, string? Format, string? Opponent, long Opens, long Ends, long ServerNow, string? Seed, string[]? Board, int Score, int OpponentScore, string? Forfeit, string? Message, IReadOnlyList<string>? Mine, IReadOnlyList<string>? Theirs, bool Unrated = false);
