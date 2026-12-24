// <copyright file="CreditsFile.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Credits;

using System.IO;

/// <summary>
/// A credits data file that can be opened for reading.
/// </summary>
/// <param name="Name">The file name or URI, used in log messages.</param>
/// <param name="OpenRead">Opens the file; the caller disposes the stream. May throw if the file is missing.</param>
public sealed record CreditsFile(string Name, Func<Stream> OpenRead);
