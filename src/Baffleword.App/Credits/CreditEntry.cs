// <copyright file="CreditEntry.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Credits;

/// <summary>
/// One credited third-party asset, as read from a credits data file.
/// </summary>
/// <param name="Category">The kind of asset.</param>
/// <param name="Title">The asset or library name.</param>
/// <param name="Author">The author or rights holder.</param>
/// <param name="Source">Where the asset was obtained (usually a URL).</param>
/// <param name="License">The license name, for example "MIT" or "CC BY 4.0".</param>
/// <param name="LicenseUrl">A link to the license text, or <see langword="null"/> when none is recorded.</param>
/// <param name="Attribution">The exact attribution text the license requires, shown verbatim.</param>
/// <param name="AiGenerated">Whether the asset was produced with generative AI.</param>
/// <param name="Notes">Additional notes.</param>
public sealed record CreditEntry(
    CreditCategory Category,
    string Title,
    string Author,
    string Source,
    string License,
    Uri? LicenseUrl,
    string Attribution,
    bool AiGenerated,
    string Notes);
