// <copyright file="ArcadeIconConverter.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Converters;

using System.Collections.Concurrent;
using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Serilog;

/// <summary>
/// Turns an Arcade icon's asset name (a consumable's <c>icon</c>, such as <c>slow_mo</c>, or <c>coin</c>) into its
/// image from <c>Assets/Arcade/Icons</c>, decoded once. A missing or broken icon shows nothing and is logged.
/// </summary>
public sealed class ArcadeIconConverter : IValueConverter
{
    /// <summary>The folder the icons ship in, as an Avalonia resource URI.</summary>
    public const string Folder = "avares://Baffleword/Assets/Arcade/Icons/";

    private static readonly ConcurrentDictionary<string, Bitmap?> _cache = new(StringComparer.Ordinal);

    /// <summary>Gets the coin icon the Arcade's coin counters show.</summary>
    public static Bitmap? Coin => Load("coin");

    /// <summary>Gets the Lightning Rod's icon, which marks the tiles a rod picked for the next storm.</summary>
    public static Bitmap? LightningRod => Load("lightning_rod");

    /// <summary>
    /// Loads an icon.
    /// </summary>
    /// <param name="name">The icon's asset name.</param>
    /// <returns>The image, or <see langword="null"/> when it is missing or can't be decoded.</returns>
    public static Bitmap? Load(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return _cache.GetOrAdd(name, Decode);
    }

    /// <inheritdoc/>
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is string { Length: > 0 } name ? Load(name) : null;

    /// <inheritdoc/>
    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException($"{nameof(ArcadeIconConverter)} only supports one-way conversion.");

    private static Bitmap? Decode(string name)
    {
        var uri = new Uri(Folder + name + ".png");
        if (!AssetLoader.Exists(uri))
        {
            Log.Warning("Arcade icon {IconUri} does not exist", uri);
            return null;
        }

        try
        {
            using Stream stream = AssetLoader.Open(uri);
            return new Bitmap(stream);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Log.Warning(ex, "Arcade icon {IconUri} could not be decoded", uri);
            return null;
        }
    }
}
