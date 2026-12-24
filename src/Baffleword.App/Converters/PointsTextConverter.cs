// <copyright file="PointsTextConverter.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Converters;

using System.Globalization;
using Avalonia.Data.Converters;
using Baffleword.App.Services.Online;

/// <summary>
/// Shows a score with its unit, "1 point" or "1,250 points". Anything that is not a whole number converts to an empty
/// string. One-way.
/// </summary>
public sealed class PointsTextConverter : IValueConverter
{
    /// <summary>
    /// Gets the shared instance.
    /// </summary>
    public static PointsTextConverter Instance { get; } = new();

    /// <inheritdoc/>
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is int score ? OnlineProtocol.Points(score) : string.Empty;

    /// <inheritdoc/>
    /// <exception cref="NotSupportedException">Always thrown; this converter is one-way.</exception>
    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException($"{nameof(PointsTextConverter)} only supports one-way conversion.");
    }
}
