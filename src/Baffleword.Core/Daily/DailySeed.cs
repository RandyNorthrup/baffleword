// <copyright file="DailySeed.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Daily;

using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Baffleword.Core.Models;
using Baffleword.Core.Random;

/// <summary>
/// The seed of each Daily board: a stable function of a fixed salt, the date and the board, so everyone gets the same
/// board on the same date, on every platform.
/// </summary>
/// <remarks>
/// <para>
/// The seed is the first eight bytes, read little-endian, of the SHA-256 hash of the UTF-8 text
/// <c>baffleword-daily-v1|2026-10-20|4x4</c>: the <see cref="Salt"/>, the ISO date (<see cref="FormatDate"/>) and the
/// board size (<see cref="BoardToken"/>), joined by <c>|</c>. SHA-256, UTF-8, ISO dates and little-endian reads are the
/// same on every OS, architecture and .NET version, and the board generator turns a seed into the same board everywhere,
/// so the Daily board depends only on the date and the board.
/// </para>
/// <para>
/// Changing any part of the text changes every Daily board, past and future. A new scheme must take a new salt, and
/// golden-board tests pin this one.
/// </para>
/// </remarks>
public static class DailySeed
{
    /// <summary>
    /// The salt that starts the hashed text. Part of the published scheme: never change it.
    /// </summary>
    public const string Salt = "baffleword-daily-v1";

    private const char Separator = '|';
    private const string IsoDateFormat = "yyyy-MM-dd";

    /// <summary>
    /// Gets the seed of the Daily board for a date and a board.
    /// </summary>
    /// <param name="date">The Daily's date: the player's local calendar date.</param>
    /// <param name="board">The board.</param>
    /// <returns>The seed; the same date and board always give the same seed.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="board"/> is not a known board.</exception>
    public static BoardSeed For(DateOnly date, GameMode board)
    {
        string text = string.Concat(Salt, Separator.ToString(), FormatDate(date), Separator.ToString(), BoardToken(board));
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(text));
        return new BoardSeed(BinaryPrimitives.ReadUInt64LittleEndian(hash));
    }

    /// <summary>
    /// Formats a date the way the scheme hashes it and the share text shows it: ISO 8601, for example
    /// <c>2026-10-20</c>.
    /// </summary>
    /// <param name="date">The date.</param>
    /// <returns>The ISO date, in invariant digits.</returns>
    public static string FormatDate(DateOnly date) => date.ToString(IsoDateFormat, CultureInfo.InvariantCulture);

    /// <summary>
    /// Gets the board's size the way the scheme hashes it: <c>4x4</c>, <c>5x5</c> or <c>6x6</c>.
    /// </summary>
    /// <param name="board">The board.</param>
    /// <returns>The size token.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="board"/> is not a known board.</exception>
    public static string BoardToken(GameMode board)
    {
        if (!Enum.IsDefined(board))
        {
            throw new ArgumentOutOfRangeException(nameof(board), board, "Unknown board.");
        }

        int size = GameModeConfig.ForMode(board).GridSize;
        return string.Create(CultureInfo.InvariantCulture, $"{size}x{size}");
    }
}
