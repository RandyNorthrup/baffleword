// <copyright file="IntroCardJsonContext.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade.Json;

using System.Text.Json;
using System.Text.Json.Serialization;

/// <summary>
/// Source-generated JSON reading for the intro cards: camelCase, comments skipped, unknown fields refused.
/// </summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    ReadCommentHandling = JsonCommentHandling.Skip,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow)]
[JsonSerializable(typeof(IntroCardDocument))]
internal sealed partial class IntroCardJsonContext : JsonSerializerContext
{
}
