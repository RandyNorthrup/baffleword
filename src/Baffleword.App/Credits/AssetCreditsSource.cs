// <copyright file="AssetCreditsSource.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Credits;

using Avalonia.Platform;

/// <summary>
/// Reads every <c>*.json</c> file under <c>avares://Baffleword/Assets/Credits/</c>, so each
/// workstream can ship its own credits file.
/// </summary>
public sealed class AssetCreditsSource : ICreditsSource
{
    /// <summary>
    /// The asset folder that holds the credits files.
    /// </summary>
    public static readonly Uri CreditsFolder = new("avares://Baffleword/Assets/Credits/");

    /// <inheritdoc/>
    public IReadOnlyList<CreditsFile> GetFiles()
    {
        return AssetLoader.GetAssets(CreditsFolder, baseUri: null)
            .Where(uri => uri.AbsolutePath.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            .OrderBy(uri => uri.AbsolutePath, StringComparer.Ordinal)
            .Select(uri => new CreditsFile(uri.ToString(), () => AssetLoader.Open(uri)))
            .ToList();
    }
}
