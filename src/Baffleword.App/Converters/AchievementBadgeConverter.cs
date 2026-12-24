// <copyright file="AchievementBadgeConverter.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Converters;

using System.Collections.Concurrent;
using System.Globalization;
using System.IO;
using Avalonia.Data.Converters;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Baffleword.App.Services;
using Baffleword.Core.Models;
using Serilog;

/// <summary>
/// Converts an <see cref="Achievement"/> to its badge <see cref="Bitmap"/>: the achievement's own art
/// (tier frame included) when it is unlocked, otherwise the shared secret badge for a secret achievement
/// and the locked badge for any other (see <see cref="AchievementBadges.GetDisplayBadgeUri"/>). Badges
/// are decoded once and shared. An achievement without art falls back to the locked badge.
/// </summary>
public sealed class AchievementBadgeConverter : IValueConverter
{
    private static readonly ConcurrentDictionary<Uri, Bitmap?> _cache = new();

    /// <summary>
    /// Gets or sets a value indicating whether to show the achievement's own art even while it is
    /// locked (used by the unlock toast).
    /// </summary>
    public bool IgnoreLockState { get; set; }

    /// <summary>
    /// Loads a badge bitmap, decoding each URI at most once.
    /// </summary>
    /// <param name="uri">The badge asset URI.</param>
    /// <returns>The bitmap, or <see langword="null"/> when the asset does not exist or cannot be decoded.</returns>
    public static Bitmap? LoadBadge(Uri uri)
    {
        ArgumentNullException.ThrowIfNull(uri);
        return _cache.GetOrAdd(uri, Decode);
    }

    /// <inheritdoc/>
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not Achievement achievement)
        {
            return null;
        }

        return LoadBadge(AchievementBadges.GetDisplayBadgeUri(achievement, IgnoreLockState))
            ?? LoadBadge(AchievementBadges.LockedBadgeUri);
    }

    /// <inheritdoc/>
    /// <exception cref="NotSupportedException">Always thrown; this converter is one-way.</exception>
    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException($"{nameof(AchievementBadgeConverter)} only supports one-way conversion.");
    }

    private static Bitmap? Decode(Uri uri)
    {
        if (!AssetLoader.Exists(uri))
        {
            Log.Warning("Badge art {BadgeUri} does not exist", uri);
            return null;
        }

        try
        {
            using Stream stream = AssetLoader.Open(uri);
            return new Bitmap(stream);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Log.Warning(ex, "Badge art {BadgeUri} could not be decoded", uri);
            return null;
        }
    }
}
