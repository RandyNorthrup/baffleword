// <copyright file="SpriteSheetJsonContext.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

using System.Text.Json.Serialization;

/// <summary>
/// Source-generated (reflection-free, trim-safe) JSON metadata for sprite-sheet manifests.
/// </summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower, ReadCommentHandling = System.Text.Json.JsonCommentHandling.Skip, AllowTrailingCommas = true)]
[JsonSerializable(typeof(SpriteSheetManifest))]
internal sealed partial class SpriteSheetJsonContext : JsonSerializerContext
{
}
