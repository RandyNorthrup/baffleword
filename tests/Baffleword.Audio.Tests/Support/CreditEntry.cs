// <copyright file="CreditEntry.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Audio.Tests.Support;

/// <summary>
/// One entry of Assets/Credits/audio.json (the credits data contract plus the files it covers).
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1812:Avoid uninstantiated internal classes", Justification = "Instantiated by System.Text.Json.")]
internal sealed record CreditEntry(
    string Category,
    string Title,
    string Author,
    string Source,
    string License,
    string LicenseUrl,
    string Attribution,
    bool AiGenerated,
    string Notes,
    IReadOnlyList<string> Files);
