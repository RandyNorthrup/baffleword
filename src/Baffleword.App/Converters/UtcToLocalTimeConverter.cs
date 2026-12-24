// <copyright file="UtcToLocalTimeConverter.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Converters;

using System.Globalization;
using Avalonia.Data.Converters;

/// <summary>
/// Converts a persisted <see cref="DateTime"/> to the user's local time zone for display.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item><description><see cref="DateTimeKind.Utc"/> values are converted to local time.</description></item>
/// <item><description><see cref="DateTimeKind.Unspecified"/> values are treated as UTC (the app persists timestamps in UTC) and converted to local time.</description></item>
/// <item><description><see cref="DateTimeKind.Local"/> values are returned unchanged.</description></item>
/// <item><description><see langword="null"/> is returned as <see langword="null"/>.</description></item>
/// <item><description>Any other value is passed through unchanged rather than returning
/// <c>BindingOperations.DoNothing</c>, so the target still shows the bound value (and any binding
/// <c>StringFormat</c> still applies) instead of keeping a stale previous value.</description></item>
/// </list>
/// This converter is one-way; <see cref="ConvertBack"/> is not supported.
/// </remarks>
public sealed class UtcToLocalTimeConverter : IValueConverter
{
    /// <inheritdoc/>
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not DateTime dateTime)
        {
            return value;
        }

        return dateTime.Kind switch
        {
            DateTimeKind.Local => dateTime,
            DateTimeKind.Utc => dateTime.ToLocalTime(),
            _ => DateTime.SpecifyKind(dateTime, DateTimeKind.Utc).ToLocalTime(),
        };
    }

    /// <inheritdoc/>
    /// <exception cref="NotSupportedException">Always thrown; this converter is one-way.</exception>
    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException($"{nameof(UtcToLocalTimeConverter)} only supports one-way conversion.");
    }
}
