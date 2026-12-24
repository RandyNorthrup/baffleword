// <copyright file="CreditsLoader.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Credits;

using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Text.Json;
using Microsoft.Extensions.Logging;

/// <summary>
/// Reads and validates the entries of every credits file. A file that is missing, unreadable or not
/// a JSON array is logged and skipped; an invalid entry is logged and skipped without discarding the
/// rest of its file.
/// </summary>
public static class CreditsLoader
{
    private static readonly JsonDocumentOptions _documentOptions = new()
    {
        AllowTrailingCommas = true,
        CommentHandling = JsonCommentHandling.Skip,
    };

    /// <summary>
    /// Loads every valid entry from every file of <paramref name="source"/>, preserving file order and
    /// entry order within each file.
    /// </summary>
    /// <param name="source">The credits files.</param>
    /// <param name="logger">Receives a message for every skipped file or entry.</param>
    /// <returns>The valid entries.</returns>
    public static IReadOnlyList<CreditEntry> Load(ICreditsSource source, ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(logger);

        IReadOnlyList<CreditsFile> files;
        try
        {
            files = source.GetFiles();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            logger.LogError(ex, "Could not list the credits files");
            return [];
        }

        if (files.Count == 0)
        {
            logger.LogWarning("No credits files were found");
        }

        List<CreditEntry> entries = [];
        foreach (CreditsFile file in files)
        {
            entries.AddRange(LoadFile(file, logger));
        }

        return entries;
    }

    private static List<CreditEntry> LoadFile(CreditsFile file, ILogger logger)
    {
        List<CreditEntry> entries = [];
        try
        {
            using Stream stream = file.OpenRead();
            using JsonDocument document = JsonDocument.Parse(stream, _documentOptions);
            if (document.RootElement.ValueKind != JsonValueKind.Array)
            {
                logger.LogError("Skipping credits file {File}: the root element is not a JSON array", file.Name);
                return entries;
            }

            int index = 0;
            foreach (JsonElement element in document.RootElement.EnumerateArray())
            {
                if (TryReadEntry(element, out CreditEntry? entry, out string problem))
                {
                    entries.Add(entry);
                }
                else
                {
                    logger.LogWarning("Skipping credits entry {Index} in {File}: {Problem}", index, file.Name, problem);
                }

                index++;
            }
        }
        catch (JsonException ex)
        {
            logger.LogError(ex, "Skipping malformed credits file {File}", file.Name);
            entries.Clear();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            logger.LogError(ex, "Skipping unreadable credits file {File}", file.Name);
            entries.Clear();
        }

        return entries;
    }

    private static bool TryReadEntry(JsonElement element, [NotNullWhen(true)] out CreditEntry? entry, out string problem)
    {
        entry = null;
        if (element.ValueKind != JsonValueKind.Object)
        {
            problem = "the entry is not a JSON object";
            return false;
        }

        if (!TryReadString(element, "category", out string category, out problem))
        {
            return false;
        }

        if (!TryParseCategory(category, out CreditCategory parsedCategory))
        {
            problem = string.IsNullOrWhiteSpace(category) ? "the category is missing" : $"unknown category '{category}'";
            return false;
        }

        if (!TryReadString(element, "title", out string title, out problem))
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(title))
        {
            problem = "the title is missing";
            return false;
        }

        if (!TryReadString(element, "author", out string author, out problem)
            || !TryReadString(element, "source", out string source, out problem)
            || !TryReadString(element, "license", out string license, out problem)
            || !TryReadString(element, "licenseUrl", out string licenseUrlText, out problem)
            || !TryReadString(element, "attribution", out string attribution, out problem)
            || !TryReadString(element, "notes", out string notes, out problem)
            || !TryReadBoolean(element, "aiGenerated", out bool aiGenerated, out problem))
        {
            return false;
        }

        Uri? licenseUrl = null;
        if (!string.IsNullOrWhiteSpace(licenseUrlText) && !TryParseWebUrl(licenseUrlText, out licenseUrl))
        {
            problem = $"'licenseUrl' is not an absolute http or https URL: '{licenseUrlText}'";
            return false;
        }

        entry = new CreditEntry(parsedCategory, title, author, source, license, licenseUrl, attribution, aiGenerated, notes);
        return true;
    }

    private static bool TryParseWebUrl(string value, [NotNullWhen(true)] out Uri? uri)
    {
        if (Uri.TryCreate(value.Trim(), UriKind.Absolute, out uri)
            && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp))
        {
            return true;
        }

        uri = null;
        return false;
    }

    private static bool TryParseCategory(string value, out CreditCategory category)
    {
        category = default;

        // Reject numeric strings such as "2", which Enum.TryParse would otherwise accept.
        return !string.IsNullOrWhiteSpace(value)
            && !char.IsAsciiDigit(value.Trim()[0])
            && Enum.TryParse(value, ignoreCase: true, out category)
            && Enum.IsDefined(category);
    }

    private static bool TryReadString(JsonElement element, string name, out string value, out string problem)
    {
        value = string.Empty;
        problem = string.Empty;
        if (!element.TryGetProperty(name, out JsonElement property) || property.ValueKind == JsonValueKind.Null)
        {
            return true;
        }

        if (property.ValueKind != JsonValueKind.String)
        {
            problem = $"'{name}' must be a string";
            return false;
        }

        value = property.GetString() ?? string.Empty;
        return true;
    }

    private static bool TryReadBoolean(JsonElement element, string name, out bool value, out string problem)
    {
        value = false;
        problem = string.Empty;
        if (!element.TryGetProperty(name, out JsonElement property) || property.ValueKind == JsonValueKind.Null)
        {
            return true;
        }

        if (property.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
        {
            problem = $"'{name}' must be true or false";
            return false;
        }

        value = property.GetBoolean();
        return true;
    }
}
