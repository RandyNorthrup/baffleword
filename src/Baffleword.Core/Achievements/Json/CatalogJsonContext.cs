// <copyright file="CatalogJsonContext.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Achievements.Json;

using System.Text.Json;
using System.Text.Json.Serialization;

/// <summary>
/// Source-generated (reflection-free, trim-safe) JSON metadata for the achievement catalog. Unknown
/// properties are rejected so that a misspelled field fails loudly.
/// </summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    ReadCommentHandling = JsonCommentHandling.Skip,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow)]
[JsonSerializable(typeof(CatalogDocument))]
internal sealed partial class CatalogJsonContext : JsonSerializerContext
{
}
