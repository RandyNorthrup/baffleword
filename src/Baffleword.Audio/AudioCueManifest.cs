// <copyright file="AudioCueManifest.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Audio;

using System.Collections.Frozen;
using System.Globalization;
using System.Text.Json;

/// <summary>
/// Reads the audio cue manifest: an <c>effects</c> list (each sound effect's <c>id</c>, its <c>files</c> and optional
/// <c>gainDb</c>, <c>priority</c>, <c>maxVoices</c>, <c>cooldownMs</c>, <c>pitchVarianceSemitones</c> and
/// <c>ducksMusic</c>) and a <c>music</c> list (each track's <c>id</c>, its <c>file</c> and optional
/// <c>loopStartFrame</c>, <c>loopEndFrame</c>, <c>stinger</c> and <c>gainDb</c>). A cue's <c>id</c> is the name of its
/// <see cref="SoundEffect"/> or <see cref="MusicTrack"/>, and a <c>comment</c> may go on the manifest and on any cue.
/// </summary>
internal static class AudioCueManifest
{
    // The gains a cue may ask for: enough to level any shipped sound, never enough to overflow the mix.
    private const float MinGainDb = -24f;
    private const float MaxGainDb = 12f;

    private static readonly FrozenSet<string> _effectProperties = FrozenSet.ToFrozenSet(
        ["id", "files", "gainDb", "priority", "maxVoices", "cooldownMs", "pitchVarianceSemitones", "ducksMusic", "comment"],
        StringComparer.Ordinal);

    private static readonly FrozenSet<string> _musicProperties = FrozenSet.ToFrozenSet(
        ["id", "file", "loopStartFrame", "loopEndFrame", "stinger", "gainDb", "syncGroup", "comment"],
        StringComparer.Ordinal);

    private static readonly FrozenSet<string> _rootProperties = FrozenSet.ToFrozenSet(["effects", "music", "comment"], StringComparer.Ordinal);

    /// <summary>
    /// Reads a manifest.
    /// </summary>
    /// <param name="manifest">The manifest, as JSON.</param>
    /// <returns>Each sound effect's and each music track's definition.</returns>
    /// <exception cref="InvalidDataException">The manifest isn't JSON, has a property it doesn't know, names an unknown
    /// cue or names one twice, gives a cue no file, or gives one a gain outside -24 to +12 dB.</exception>
    public static (IReadOnlyDictionary<SoundEffect, SoundEffectDefinition> Effects, IReadOnlyDictionary<MusicTrack, MusicTrackDefinition> Music) Parse(Stream manifest)
    {
        ArgumentNullException.ThrowIfNull(manifest);

        try
        {
            using JsonDocument document = JsonDocument.Parse(manifest, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip });
            JsonElement root = document.RootElement;
            CheckProperties(root, _rootProperties, "the manifest");
            var effects = new Dictionary<SoundEffect, SoundEffectDefinition>();
            foreach (JsonElement cue in Array(root, "effects"))
            {
                CheckProperties(cue, _effectProperties, "a sound effect");
                SoundEffect id = Id<SoundEffect>(cue);
                string[] files = [.. Array(cue, "files").Select(f => File(f, id))];
                if (files.Length == 0)
                {
                    throw new InvalidDataException($"The sound effect {id} names no file.");
                }

                var definition = new SoundEffectDefinition(
                    files,
                    GainDb: Gain(cue, id),
                    Priority: Optional(cue, "priority") is { } priority ? Enum.Parse<SoundPriority>(priority.GetString()!, ignoreCase: false) : SoundPriority.Normal,
                    MaxVoices: Int32(cue, "maxVoices", 1),
                    CooldownMs: Int32(cue, "cooldownMs", 0),
                    PitchVarianceSemitones: Single(cue, "pitchVarianceSemitones", 0f),
                    DucksMusic: Optional(cue, "ducksMusic")?.GetBoolean() ?? false);
                if (!effects.TryAdd(id, definition))
                {
                    throw new InvalidDataException($"The sound effect {id} is in the manifest twice.");
                }
            }

            var music = new Dictionary<MusicTrack, MusicTrackDefinition>();
            foreach (JsonElement cue in Array(root, "music"))
            {
                CheckProperties(cue, _musicProperties, "a music track");
                MusicTrack id = Id<MusicTrack>(cue);
                JsonElement file = Optional(cue, "file") ?? throw new InvalidDataException($"The music track {id} names no file.");
                var definition = new MusicTrackDefinition(
                    File(file, id),
                    LoopStartFrame: Optional(cue, "loopStartFrame")?.GetInt64() ?? 0,
                    LoopEndFrame: Optional(cue, "loopEndFrame")?.GetInt64() ?? 0,
                    IsStinger: Optional(cue, "stinger")?.GetBoolean() ?? false,
                    GainDb: Gain(cue, id),
                    SyncGroup: Optional(cue, "syncGroup")?.GetString());
                if (!music.TryAdd(id, definition))
                {
                    throw new InvalidDataException($"The music track {id} is in the manifest twice.");
                }
            }

            return (effects.ToFrozenDictionary(), music.ToFrozenDictionary());
        }
        catch (Exception ex) when (ex is JsonException or FormatException or InvalidOperationException or ArgumentException)
        {
            throw new InvalidDataException("The audio cue manifest can't be read: " + ex.Message, ex);
        }
    }

    private static void CheckProperties(JsonElement element, FrozenSet<string> known, string what)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException($"In the audio cue manifest, {what} must be a JSON object.");
        }

        string? unknown = element.EnumerateObject().Select(property => property.Name).FirstOrDefault(name => !known.Contains(name));
        if (unknown is not null)
        {
            throw new InvalidDataException($"In the audio cue manifest, {what} has an unknown property '{unknown}'.");
        }
    }

    private static JsonElement[] Array(JsonElement element, string name) =>
        Optional(element, name) is { ValueKind: JsonValueKind.Array } array ? [.. array.EnumerateArray()] : [];

    private static JsonElement? Optional(JsonElement element, string name) =>
        element.TryGetProperty(name, out JsonElement value) && value.ValueKind != JsonValueKind.Null ? value : null;

    private static TCue Id<TCue>(JsonElement cue)
        where TCue : struct, Enum
    {
        string? id = Optional(cue, "id")?.GetString();
        if (string.IsNullOrWhiteSpace(id) || !Enum.TryParse(id, ignoreCase: false, out TCue value) || !Enum.IsDefined(value)
            || int.TryParse(id, NumberStyles.Integer, CultureInfo.InvariantCulture, out _))
        {
            throw new InvalidDataException($"The audio cue manifest names an unknown {typeof(TCue).Name} '{id}'.");
        }

        return value;
    }

    private static string File(JsonElement file, object cue)
    {
        string? name = file.GetString();
        if (string.IsNullOrWhiteSpace(name) || name.Contains('\\', StringComparison.Ordinal) || name.StartsWith('/')
            || name.Split('/').Any(part => part is "" or "." or ".."))
        {
            throw new InvalidDataException($"The cue {cue} names the file '{name}', which isn't a relative path such as Sounds/name.ogg.");
        }

        return name;
    }

    private static float Gain(JsonElement cue, object id)
    {
        float gain = Single(cue, "gainDb", 0f);
        if (!float.IsFinite(gain) || gain < MinGainDb || gain > MaxGainDb)
        {
            throw new InvalidDataException(string.Create(
                CultureInfo.InvariantCulture,
                $"The cue {id} asks for a gain of {gain} dB; a cue's gain is {MinGainDb} to +{MaxGainDb} dB."));
        }

        return gain;
    }

    private static float Single(JsonElement cue, string name, float fallback) => Optional(cue, name)?.GetSingle() ?? fallback;

    private static int Int32(JsonElement cue, string name, int fallback) => Optional(cue, name)?.GetInt32() ?? fallback;
}
