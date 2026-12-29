// <copyright file="Repository.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Tests.Shared;

/// <summary>
/// Finds the repository root (the folder that contains Baffleword.sln) by walking up
/// from a starting folder, so tests can read shipped files from the working tree.
/// </summary>
internal static class Repository
{
    /// <summary>
    /// Gets the repository root above the test output directory.
    /// </summary>
    /// <exception cref="InvalidOperationException">No repository root was found.</exception>
    public static string Root =>
        Find(new DirectoryInfo(AppContext.BaseDirectory))?.FullName
        ?? throw new InvalidOperationException("Baffleword.sln not found above " + AppContext.BaseDirectory);

    /// <summary>
    /// Finds the repository root at or above <paramref name="from"/>, if there is one.
    /// </summary>
    /// <param name="from">The folder to start walking up from.</param>
    /// <returns>The repository root folder, or <see langword="null"/> when none is found.</returns>
    public static DirectoryInfo? Find(DirectoryInfo from)
    {
        DirectoryInfo? directory = from;
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Baffleword.sln")))
        {
            directory = directory.Parent;
        }

        return directory;
    }
}
