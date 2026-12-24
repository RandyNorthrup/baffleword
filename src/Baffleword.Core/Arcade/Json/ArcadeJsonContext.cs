// <copyright file="ArcadeJsonContext.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade.Json;

using System.Text.Json;
using System.Text.Json.Serialization;

/// <summary>
/// Source-generated (reflection-free, trim-safe) JSON metadata for the arcade catalog. Unknown properties are rejected,
/// so a misspelled field fails loudly.
/// </summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    ReadCommentHandling = JsonCommentHandling.Skip,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow)]
[JsonSerializable(typeof(ArcadeCatalogDocument))]
internal sealed partial class ArcadeJsonContext : JsonSerializerContext
{
}
