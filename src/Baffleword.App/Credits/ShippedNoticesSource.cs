// <copyright file="ShippedNoticesSource.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Credits;

using System.IO;
using Baffleword.App.Services;
using Microsoft.Extensions.Logging;

/// <summary>
/// Reads the third-party notices shipped next to the game: <c>THIRD-PARTY-NOTICES.md</c> beside the executable.
/// </summary>
public sealed class ShippedNoticesSource : INoticesSource
{
    /// <summary>The notices file's name.</summary>
    public const string FileName = "THIRD-PARTY-NOTICES.md";

    private readonly string _path;
    private readonly ILogger<ShippedNoticesSource> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="ShippedNoticesSource"/> class that reads the file shipped with the game.
    /// </summary>
    /// <param name="logger">The logger instance.</param>
    public ShippedNoticesSource(ILogger<ShippedNoticesSource> logger)
        : this(ShippedFiles.PathTo(FileName), logger)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ShippedNoticesSource"/> class that reads a given file.
    /// </summary>
    /// <param name="path">The notices file.</param>
    /// <param name="logger">The logger instance.</param>
    public ShippedNoticesSource(string path, ILogger<ShippedNoticesSource> logger)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        _path = path;
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <inheritdoc/>
    public string? Read()
    {
        try
        {
            return File.ReadAllText(_path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogError(ex, "Could not read the third-party notices at {Path}", _path);
            return null;
        }
    }
}
