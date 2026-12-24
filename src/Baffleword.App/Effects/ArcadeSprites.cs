// <copyright file="ArcadeSprites.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Effects;

using Baffleword.App.Services;
using Baffleword.Fx.Engine;
using Microsoft.Extensions.Logging;

/// <summary>
/// The arcade's shipped sprite sheets, read once from <c>Assets/Sprites</c> next to the game: one folder per sheet, as
/// the art pipeline writes them. A sheet that can't be read is left out with a warning, so a damaged file costs one
/// effect, never the game.
/// </summary>
public static class ArcadeSprites
{
    /// <summary>The folder, under the game's own, that holds the sheets.</summary>
    public const string FolderName = "Sprites";

    /// <summary>
    /// Gets the folder the shipped sheets are read from.
    /// </summary>
    /// <returns>The full path.</returns>
    public static string ShippedFolder() => ShippedFiles.PathTo("Assets", FolderName);

    /// <summary>
    /// Loads the shipped sheets.
    /// </summary>
    /// <param name="logger">Where problems are logged.</param>
    /// <param name="folder">The folder to read; the shipped one when <see langword="null"/>.</param>
    /// <returns>The library; the caller owns it and disposes it when the game closes.</returns>
    public static SpriteLibrary Load(ILogger logger, string? folder = null)
    {
        ArgumentNullException.ThrowIfNull(logger);
        SpriteLibrary library = SpriteLibrary.LoadFolder(folder ?? ShippedFolder(), out IReadOnlyList<string> problems);
        if (problems.Count > 0 && logger.IsEnabled(LogLevel.Warning))
        {
            logger.LogWarning("Some arcade sprite sheets were left out: {Problems}", string.Join(" ", problems));
        }

        return library;
    }
}
