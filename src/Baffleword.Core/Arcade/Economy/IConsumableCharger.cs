// <copyright file="IConsumableCharger.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// Charges a random consumable into the bank as a Gem tile asks (<see cref="ChargeConsumableEffect"/>), at once, so the
/// session can report what it became.
/// </summary>
public interface IConsumableCharger
{
    /// <summary>
    /// Adds one of a consumable the bank can still take, picked by <paramref name="draw"/> (<see cref="GemCharge.Pick"/>).
    /// </summary>
    /// <param name="draw">The draw, from 0 (inclusive) to 1 (exclusive).</param>
    /// <returns>The consumable charged, or <see langword="null"/> when every stack is full.</returns>
    string? TryCharge(double draw);
}
