// <copyright file="ShippedFiles.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Services;

using System.IO;

/// <summary>
/// Finds the files that ship with the game: its looks, sprites, celebration art and notices. They are next to the
/// program, except in a Mac app, where everything beside the program must be signed code and the rest belongs in
/// <c>Contents/Resources</c> (<c>build/package.py</c> puts it there).
/// </summary>
public static class ShippedFiles
{
    /// <summary>Gets the folder that holds the shipped files.</summary>
    public static string Folder { get; } = FolderFor(AppContext.BaseDirectory);

    /// <summary>Gets a shipped file's or folder's full path.</summary>
    /// <param name="parts">Its path under the shipped files' folder.</param>
    /// <returns>The full path.</returns>
    public static string PathTo(params ReadOnlySpan<string> parts) => Path.Combine([Folder, .. parts]);

    /// <summary>Finds the shipped files' folder for a program in a given folder.</summary>
    /// <param name="programFolder">The folder the program is in.</param>
    /// <returns>The Mac app's resources, or the program's own folder anywhere else.</returns>
    internal static string FolderFor(string programFolder)
    {
        string folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(programFolder));
        string resources = Path.Combine(Path.GetDirectoryName(folder) ?? folder, "Resources");
        return Path.GetFileName(folder) == "MacOS" && Directory.Exists(resources) ? resources : folder;
    }
}
