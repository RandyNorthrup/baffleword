// <copyright file="RandomSourceExtensions.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Random;

/// <summary>
/// Operations built on <see cref="IRandomSource"/>.
/// </summary>
public static class RandomSourceExtensions
{
    /// <summary>
    /// Shuffles <paramref name="items"/> in place with the Fisher-Yates algorithm.
    /// </summary>
    /// <remarks>
    /// For i from the last index down to 1, item i is swapped with item <c>NextInt(i + 1)</c>, so a shuffle of n
    /// items takes n - 1 draws in that order. This is the same deal as the card shuffle in the PCG reference test
    /// suite, and seeded boards depend on the order not changing.
    /// </remarks>
    /// <typeparam name="T">The item type.</typeparam>
    /// <param name="random">The random source.</param>
    /// <param name="items">The items to shuffle.</param>
    public static void Shuffle<T>(this IRandomSource random, Span<T> items)
    {
        ArgumentNullException.ThrowIfNull(random);

        for (int i = items.Length - 1; i > 0; i--)
        {
            int j = random.NextInt(i + 1);
            (items[i], items[j]) = (items[j], items[i]);
        }
    }
}
