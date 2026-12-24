// <copyright file="ShippedSprites.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Tests;

using Baffleword.Fx.Engine;

/// <summary>
/// The sprite sheets and icons the game ships, read from the repository (<c>src/Baffleword.App/Assets</c>), so the
/// tests exercise the real art.
/// </summary>
internal static class ShippedSprites
{
    private static readonly Lazy<string> _assets = new(FindAssets);

    /// <summary>Gets the folder of the shipped sheets.</summary>
    public static string SheetsFolder => Path.Combine(_assets.Value, "Sprites");

    /// <summary>Gets the folder of the shipped arcade icons.</summary>
    public static string IconsFolder => Path.Combine(_assets.Value, "Arcade", "Icons");

    public static string ParticlesFolder => Path.Combine(_assets.Value, "Arcade", "Particles");

    /// <summary>Gets the app's art and fonts credits file.</summary>
    public static string CreditsFile => Path.Combine(_assets.Value, "Credits", "art-and-fonts.json");

    /// <summary>
    /// Reads a shipped sheet's manifest.
    /// </summary>
    /// <param name="name">The sheet's name.</param>
    /// <returns>The manifest.</returns>
    public static SpriteSheetManifest Manifest(string name) =>
        SpriteSheetManifest.Parse(File.ReadAllText(Path.Combine(SheetsFolder, name, name + ".json")));

    /// <summary>
    /// Loads every shipped sheet.
    /// </summary>
    /// <returns>The library; dispose it.</returns>
    public static SpriteLibrary Load()
    {
        SpriteLibrary library = SpriteLibrary.LoadFolder(SheetsFolder, out IReadOnlyList<string> problems);
        if (problems.Count > 0)
        {
            library.Dispose();
            throw new InvalidDataException(string.Join(Environment.NewLine, problems));
        }

        return library;
    }

    private static string FindAssets()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Baffleword.sln")))
        {
            directory = directory.Parent;
        }

        string root = directory?.FullName ?? throw new InvalidOperationException("Baffleword.sln not found");
        return Path.Combine(root, "src", "Baffleword.App", "Assets");
    }
}
