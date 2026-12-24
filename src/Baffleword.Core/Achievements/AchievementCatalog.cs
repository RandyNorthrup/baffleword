// <copyright file="AchievementCatalog.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Achievements;

using System.Collections.Frozen;
using System.Text.Json;
using Baffleword.Core.Achievements.Json;
using Baffleword.Core.Models;
using Baffleword.Core.Setup;

/// <summary>
/// The achievement catalog: every achievement definition and progress counter, read from the embedded
/// <c>achievements.json</c> data file and validated with <see cref="AchievementCatalogValidator"/>.
/// </summary>
public sealed class AchievementCatalog
{
    /// <summary>
    /// The manifest resource name of the shipped catalog.
    /// </summary>
    public const string ResourceName = "Baffleword.Core.Achievements.achievements.json";

    private static readonly Lazy<AchievementCatalog> _default = new(LoadEmbedded);

    private readonly FrozenDictionary<string, AchievementDefinition> _byKey;
    private readonly FrozenDictionary<int, AchievementDefinition> _byId;
    private readonly FrozenDictionary<string, AchievementCounterDefinition> _counters;

    /// <summary>
    /// Initializes a new instance of the <see cref="AchievementCatalog"/> class.
    /// </summary>
    /// <param name="achievements">The achievement definitions, in display order.</param>
    /// <param name="counters">The progress counters.</param>
    /// <param name="reservedBadges">Badge slugs that ship without an achievement yet.</param>
    /// <exception cref="InvalidDataException">The definitions break a catalog rule; the message lists every problem.</exception>
    public AchievementCatalog(
        IEnumerable<AchievementDefinition> achievements,
        IEnumerable<AchievementCounterDefinition> counters,
        IEnumerable<string>? reservedBadges = null)
    {
        ArgumentNullException.ThrowIfNull(achievements);
        ArgumentNullException.ThrowIfNull(counters);

        Achievements = [.. achievements];
        Counters = [.. counters];
        ReservedBadges = [.. reservedBadges ?? []];

        IReadOnlyList<string> errors = AchievementCatalogValidator.Validate(Achievements, Counters);
        if (errors.Count > 0)
        {
            throw new InvalidDataException("Invalid achievement catalog:" + Environment.NewLine + string.Join(Environment.NewLine, errors));
        }

        _byKey = Achievements.ToFrozenDictionary(a => a.Key, StringComparer.Ordinal);
        _byId = Achievements.ToFrozenDictionary(a => a.Id);
        _counters = Counters.ToFrozenDictionary(c => c.Id, StringComparer.Ordinal);
    }

    /// <summary>
    /// Gets the shipped catalog, loaded once from the embedded resource.
    /// </summary>
    public static AchievementCatalog Default => _default.Value;

    /// <summary>
    /// Gets every achievement definition in display order, including achievements for features that have not shipped.
    /// </summary>
    public IReadOnlyList<AchievementDefinition> Achievements { get; }

    /// <summary>
    /// Gets every progress counter.
    /// </summary>
    public IReadOnlyList<AchievementCounterDefinition> Counters { get; }

    /// <summary>
    /// Gets the badge slugs that ship without an achievement yet.
    /// </summary>
    public IReadOnlyList<string> ReservedBadges { get; }

    /// <summary>
    /// Reads and validates a catalog from JSON.
    /// </summary>
    /// <param name="json">The catalog JSON.</param>
    /// <returns>The catalog.</returns>
    /// <exception cref="InvalidDataException">The JSON is malformed or breaks a catalog rule.</exception>
    public static AchievementCatalog Parse(string json)
    {
        ArgumentNullException.ThrowIfNull(json);

        CatalogDocument? document;
        try
        {
            document = JsonSerializer.Deserialize(json, CatalogJsonContext.Default.CatalogDocument);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("The achievement catalog is not valid JSON: " + ex.Message, ex);
        }

        if (document is null)
        {
            throw new InvalidDataException("The achievement catalog is empty.");
        }

        List<string> errors = [];
        List<AchievementCounterDefinition> counters = [.. (document.Counters ?? []).Select(entry => ToCounter(entry, errors))];
        List<AchievementDefinition> achievements = [.. (document.Achievements ?? []).Select(entry => ToDefinition(entry, errors))];
        if (errors.Count > 0)
        {
            throw new InvalidDataException("Invalid achievement catalog:" + Environment.NewLine + string.Join(Environment.NewLine, errors));
        }

        return new AchievementCatalog(achievements, counters, document.ReservedBadges);
    }

    /// <summary>
    /// Finds an achievement by its string key.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <returns>The definition, or <see langword="null"/> if the key is unknown.</returns>
    public AchievementDefinition? FindByKey(string? key) =>
        key is not null && _byKey.TryGetValue(key, out AchievementDefinition? definition) ? definition : null;

    /// <summary>
    /// Finds an achievement by its numeric storage ID.
    /// </summary>
    /// <param name="id">The ID.</param>
    /// <returns>The definition, or <see langword="null"/> if the ID is unknown.</returns>
    public AchievementDefinition? FindById(int id) =>
        _byId.TryGetValue(id, out AchievementDefinition? definition) ? definition : null;

    /// <summary>
    /// Finds a progress counter by ID.
    /// </summary>
    /// <param name="id">The counter ID.</param>
    /// <returns>The counter, or <see langword="null"/> if the ID is unknown.</returns>
    public AchievementCounterDefinition? FindCounter(string? id) =>
        id is not null && _counters.TryGetValue(id, out AchievementCounterDefinition? counter) ? counter : null;

    private static AchievementCatalog LoadEmbedded()
    {
        using Stream stream = typeof(AchievementCatalog).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidDataException($"The embedded achievement catalog '{ResourceName}' is missing.");
        using var reader = new StreamReader(stream);
        return Parse(reader.ReadToEnd());
    }

    private static AchievementCounterDefinition ToCounter(CounterEntry entry, List<string> errors)
    {
        string id = entry.Id ?? string.Empty;
        string where = $"counter '{id}'";
        return new AchievementCounterDefinition(
            id,
            ParseEnum(entry.Kind, CounterKind.Total, where, "kind", errors),
            ParseEnum(entry.Feature, AchievementFeature.Tournament, where, "feature", errors),
            entry.Statistic is null ? null : ParseEnum(entry.Statistic, CounterStatistic.RoundsPlayed, where, "statistic", errors),
            entry.SteamStat);
    }

    private static AchievementDefinition ToDefinition(AchievementEntry entry, List<string> errors)
    {
        string where = $"achievement '{entry.Key}'";
        RoundCondition? round = null;
        if (entry.Round is { } roundEntry)
        {
            round = new RoundCondition(
                ParseEnum(roundEntry.Check, RoundCheck.RoundCompleted, where, "round check", errors),
                roundEntry.Minimum,
                roundEntry.Seconds,
                roundEntry.Board is null ? null : ParseEnum(roundEntry.Board, GameMode.Standard, where, "board", errors),
                roundEntry.Style is null ? null : ParseEnum(roundEntry.Style, PlayStyle.Tournament, where, "play style", errors));
        }

        return new AchievementDefinition
        {
            Id = entry.Id,
            Key = entry.Key ?? string.Empty,
            SteamApiName = entry.SteamApiName ?? string.Empty,
            Name = entry.Name ?? string.Empty,
            Description = entry.Description ?? string.Empty,
            Category = ParseEnum(entry.Category, AchievementCategory.Milestones, where, "category", errors),
            Tier = entry.Tier is null ? AchievementTier.None : ParseEnum(entry.Tier, AchievementTier.None, where, "tier", errors),
            TierGroup = entry.TierGroup,
            Content = entry.Content is null ? null : ParseEnum(entry.Content, AchievementFeature.Arcade, where, "content", errors),
            RequiredFeature = ParseEnum(entry.Feature, AchievementFeature.Tournament, where, "feature", errors),
            IsSecret = entry.Secret,
            BadgeSlug = entry.Badge ?? string.Empty,
            Round = round,
            Counter = entry.Counter,
            Target = entry.Target ?? 1,
        };
    }

    private static T ParseEnum<T>(string? value, T fallback, string where, string field, List<string> errors)
        where T : struct, Enum
    {
        if (value is not null
            && !value.Any(char.IsDigit)
            && Enum.TryParse(value, ignoreCase: true, out T parsed)
            && Enum.IsDefined(parsed))
        {
            return parsed;
        }

        errors.Add($"{where}: unknown {field} '{value}'");
        return fallback;
    }
}
