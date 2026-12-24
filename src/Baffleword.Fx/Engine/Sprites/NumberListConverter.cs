// <copyright file="NumberListConverter.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization;

/// <summary>
/// Reads a manifest's list of numbers (<c>tile_rect</c>, <c>frame_durations_ms</c>, <c>release_offset_px</c>) as an
/// immutable array, and a JSON <c>null</c> (which the wave sheets write for a sheet without a tile) as absent. Anything
/// else in the list, or a number too large for a <see cref="float"/>, is a <see cref="JsonException"/>, so a bad
/// manifest is refused like any other.
/// </summary>
internal sealed class NumberListConverter : JsonConverter<ImmutableArray<float>>
{
    /// <inheritdoc/>
    public override bool HandleNull => true;

    /// <inheritdoc/>
    public override ImmutableArray<float> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null)
        {
            return ImmutableArray<float>.Empty;
        }

        if (reader.TokenType != JsonTokenType.StartArray)
        {
            throw new JsonException("Expected a list of numbers.");
        }

        ImmutableArray<float>.Builder numbers = ImmutableArray.CreateBuilder<float>();
        while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
        {
            if (reader.TokenType != JsonTokenType.Number || !reader.TryGetSingle(out float number) || !float.IsFinite(number))
            {
                throw new JsonException("Expected a list of numbers.");
            }

            numbers.Add(number);
        }

        return numbers.ToImmutable();
    }

    /// <inheritdoc/>
    public override void Write(Utf8JsonWriter writer, ImmutableArray<float> value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        if (value.IsDefault)
        {
            writer.WriteNullValue();
            return;
        }

        writer.WriteStartArray();
        foreach (float number in value)
        {
            writer.WriteNumberValue(number);
        }

        writer.WriteEndArray();
    }
}
