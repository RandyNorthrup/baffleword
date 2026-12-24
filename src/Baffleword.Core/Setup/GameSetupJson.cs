// <copyright file="GameSetupJson.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Setup;

using System.Buffers;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Baffleword.Core.Models;
using Baffleword.Core.Random;

/// <summary>
/// Writes and reads a <see cref="GameSetup"/> as a small, versioned JSON object, for example the last setup a player
/// chose. No reflection is involved, so the format is fixed by this class alone.
/// </summary>
/// <remarks>
/// <para>
/// Format version 3:
/// <c>{"version":3,"board":"BigBoard","style":"Tournament","variants":"","seed":null,"timerSeconds":180,"minimumWordLength":4,"hints":false,"date":null}</c>.
/// <c>board</c> is the <see cref="GameMode"/> member name, <c>style</c> and <c>variants</c> are
/// <see cref="GameSetup.PlayStyleKey"/> and <see cref="GameSetup.VariantsKey"/>, <c>seed</c> is a board seed code or
/// <see langword="null"/>, <c>timerSeconds</c> is <see langword="null"/> for an untimed round, <c>hints</c> is
/// <see cref="GameSetup.HintsEnabled"/> and <c>date</c> is a Daily's ISO date (<see cref="GameSetup.DailyDate"/>) or
/// <see langword="null"/>.
/// </para>
/// <para>
/// Version 2 (written before Daily existed) is the same object without <c>date</c>, and version 1 (before hints) also
/// lacks <c>hints</c>. Both still read: with no date, and in version 1 with hints on for a Casual setup and off
/// otherwise.
/// </para>
/// </remarks>
public static class GameSetupJson
{
    /// <summary>
    /// The format version this class writes. It also reads every earlier version back to
    /// <see cref="FirstFormatVersion"/>.
    /// </summary>
    public const int FormatVersion = 3;

    /// <summary>
    /// The oldest format version this class reads: version 1, which has no <c>hints</c> property.
    /// </summary>
    public const int FirstFormatVersion = 1;

    private const string VersionProperty = "version";
    private const string BoardProperty = "board";
    private const string StyleProperty = "style";
    private const string VariantsProperty = "variants";
    private const string SeedProperty = "seed";
    private const string TimerProperty = "timerSeconds";
    private const string MinimumWordLengthProperty = "minimumWordLength";
    private const string HintsProperty = "hints";
    private const string DateProperty = "date";
    private const int HintsFormatVersion = 2;
    private const int DateFormatVersion = 3;
    private const string IsoDateFormat = "yyyy-MM-dd";

    /// <summary>
    /// Writes a setup as JSON.
    /// </summary>
    /// <param name="setup">The setup.</param>
    /// <returns>The setup in format version <see cref="FormatVersion"/>.</returns>
    public static string ToJson(GameSetup setup)
    {
        ArgumentNullException.ThrowIfNull(setup);

        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            writer.WriteNumber(VersionProperty, FormatVersion);
            writer.WriteString(BoardProperty, setup.Board.ToString());
            writer.WriteString(StyleProperty, setup.PlayStyleKey);
            writer.WriteString(VariantsProperty, setup.VariantsKey);
            if (setup.BoardSeed is { } seed)
            {
                writer.WriteString(SeedProperty, seed.Code);
            }
            else
            {
                writer.WriteNull(SeedProperty);
            }

            if (setup.TimerDuration is { } timer)
            {
                writer.WriteNumber(TimerProperty, timer.TotalSeconds);
            }
            else
            {
                writer.WriteNull(TimerProperty);
            }

            writer.WriteNumber(MinimumWordLengthProperty, setup.MinimumWordLength);
            writer.WriteBoolean(HintsProperty, setup.HintsEnabled);
            if (setup.DailyDate is { } date)
            {
                writer.WriteString(DateProperty, date.ToString(IsoDateFormat, CultureInfo.InvariantCulture));
            }
            else
            {
                writer.WriteNull(DateProperty);
            }

            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    /// <summary>
    /// Reads a setup written by <see cref="ToJson"/> (format version 1, 2 or 3). Anything else, including another format
    /// version, a value this build does not know or a setup that fails validation, is rejected rather than guessed at.
    /// </summary>
    /// <param name="json">The JSON text.</param>
    /// <param name="setup">The setup, or <see langword="null"/> when reading fails.</param>
    /// <returns><see langword="true"/> if <paramref name="json"/> is a valid setup.</returns>
    public static bool TryParse([NotNullWhen(true)] string? json, [NotNullWhen(true)] out GameSetup? setup)
    {
        setup = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            using JsonDocument document = JsonDocument.Parse(json);
            setup = Read(document.RootElement);
            return setup is not null;
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException or ArgumentException or OverflowException)
        {
            // Broken JSON, a string with half a character in it, a setup that GameSetup's own checks refuse, or a timer
            // too long to hold.
            return false;
        }
    }

    private static GameSetup? Read(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object
            || !TryGetInt32(root, VersionProperty, out int version) || version is < FirstFormatVersion or > FormatVersion
            || !TryGetString(root, BoardProperty, out string? boardName) || !TryParseBoard(boardName, out GameMode board)
            || !TryGetString(root, StyleProperty, out string? styleKey) || !GameSetup.TryParsePlayStyleKey(styleKey, out PlayStyle style)
            || !TryGetString(root, VariantsProperty, out string? variantsKey) || !GameSetup.TryParseVariantsKey(variantsKey, out GameVariants variants)
            || !TryGetSeed(root, out BoardSeed? seed)
            || !TryGetTimer(root, out TimeSpan? timer)
            || !TryGetInt32(root, MinimumWordLengthProperty, out int minimumWordLength)
            || !TryGetHints(root, version, style, out bool hints)
            || !TryGetDate(root, version, out DateOnly? date))
        {
            return null;
        }

        return new GameSetup(board, style, variants, seed, timer, minimumWordLength, hints, date);
    }

    private static bool TryGetDate(JsonElement root, int version, out DateOnly? date)
    {
        date = null;
        if (version < DateFormatVersion)
        {
            // Versions 1 and 2 predate Daily: no setup had a date.
            return true;
        }

        if (!root.TryGetProperty(DateProperty, out JsonElement element))
        {
            return false;
        }

        if (element.ValueKind == JsonValueKind.Null)
        {
            return true;
        }

        if (element.ValueKind == JsonValueKind.String
            && DateOnly.TryParseExact(element.GetString(), IsoDateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly parsed))
        {
            date = parsed;
            return true;
        }

        return false;
    }

    private static bool TryGetHints(JsonElement root, int version, PlayStyle style, out bool hints)
    {
        if (version < HintsFormatVersion)
        {
            // Version 1 predates hints: Casual always offered them, nothing else did.
            hints = style == PlayStyle.Casual;
            return true;
        }

        hints = false;
        if (!root.TryGetProperty(HintsProperty, out JsonElement element))
        {
            return false;
        }

        switch (element.ValueKind)
        {
            case JsonValueKind.True:
                hints = true;
                return true;
            case JsonValueKind.False:
                return true;
            default:
                return false;
        }
    }

    private static bool TryParseBoard(string name, out GameMode board) =>
        Enum.TryParse(name, ignoreCase: false, out board) && Enum.IsDefined(board)
        && string.Equals(board.ToString(), name, StringComparison.Ordinal);

    private static bool TryGetString(JsonElement root, string property, [NotNullWhen(true)] out string? value)
    {
        value = root.TryGetProperty(property, out JsonElement element) && element.ValueKind == JsonValueKind.String
            ? element.GetString()
            : null;
        return value is not null;
    }

    private static bool TryGetInt32(JsonElement root, string property, out int value)
    {
        value = 0;
        return root.TryGetProperty(property, out JsonElement element)
            && element.ValueKind == JsonValueKind.Number
            && element.TryGetInt32(out value);
    }

    private static bool TryGetSeed(JsonElement root, out BoardSeed? seed)
    {
        seed = null;
        if (!root.TryGetProperty(SeedProperty, out JsonElement element))
        {
            return false;
        }

        if (element.ValueKind == JsonValueKind.Null)
        {
            return true;
        }

        if (element.ValueKind == JsonValueKind.String && BoardSeed.TryParse(element.GetString(), out BoardSeed parsed))
        {
            seed = parsed;
            return true;
        }

        return false;
    }

    private static bool TryGetTimer(JsonElement root, out TimeSpan? timer)
    {
        timer = null;
        if (!root.TryGetProperty(TimerProperty, out JsonElement element))
        {
            return false;
        }

        if (element.ValueKind == JsonValueKind.Null)
        {
            return true;
        }

        if (element.ValueKind == JsonValueKind.Number && element.TryGetDouble(out double seconds) && double.IsFinite(seconds))
        {
            timer = TimeSpan.FromSeconds(seconds);
            return true;
        }

        return false;
    }
}
