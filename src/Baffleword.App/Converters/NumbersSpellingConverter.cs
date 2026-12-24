// <copyright file="NumbersSpellingConverter.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Converters;

using System.Globalization;
using Avalonia.Data.Converters;
using Baffleword.Core.Variants;

/// <summary>
/// Spells a found word in numbers for a Numbers round's word lists (<see cref="NumbersVariant.Spell"/>): <c>THEN</c>
/// shows <c>20 8 5 14</c>. Anything that is not a word of letters converts to an empty string. One-way.
/// </summary>
public sealed class NumbersSpellingConverter : IValueConverter
{
    /// <summary>
    /// Gets the shared instance.
    /// </summary>
    public static NumbersSpellingConverter Instance { get; } = new();

    /// <inheritdoc/>
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value is string word && word.Length > 0 && word.All(char.IsAsciiLetter)
            ? NumbersVariant.Spell(word)
            : string.Empty;
    }

    /// <inheritdoc/>
    /// <exception cref="NotSupportedException">Always thrown; this converter is one-way.</exception>
    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException($"{nameof(NumbersSpellingConverter)} only supports one-way conversion.");
    }
}
