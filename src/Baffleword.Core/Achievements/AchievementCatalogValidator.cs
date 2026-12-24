// <copyright file="AchievementCatalogValidator.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Achievements;

using System.Globalization;
using System.Text.RegularExpressions;

/// <summary>
/// The rules every achievement catalog must follow.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item><description>Keys, numeric IDs, Steam API names and badge slugs are unique.</description></item>
/// <item><description>Keys are lower-case words joined by "." or "-"; the Steam API name is "ACH_" plus the
/// key in upper case with "." and "-" turned into "_" (at most 64 characters of A–Z, 0–9 and _).</description></item>
/// <item><description>Each achievement has exactly one condition: a supported round check, or a known counter
/// for the same feature with a target of 1 or more.</description></item>
/// <item><description>Tiered sets share one counter, category and feature; their tiers run Bronze, Silver,
/// Gold, Platinum in order and their targets strictly increase.</description></item>
/// <item><description>Secret achievements, and only they, sit in the Secret category.</description></item>
/// </list>
/// </remarks>
public static partial class AchievementCatalogValidator
{
    /// <summary>
    /// The longest Steam API name Steamworks accepts.
    /// </summary>
    public const int MaxSteamNameLength = 64;

    /// <summary>
    /// Derives the Steam achievement API name from a key: "core.first-words" becomes "ACH_CORE_FIRST_WORDS".
    /// </summary>
    /// <param name="key">The achievement key.</param>
    /// <returns>The Steam API name.</returns>
    public static string SteamApiNameFor(string key) => "ACH_" + SteamToken(key);

    /// <summary>
    /// Derives the Steam stat API name from a counter ID: "ice.layers-thawed" becomes "STAT_ICE_LAYERS_THAWED".
    /// </summary>
    /// <param name="counterId">The counter ID.</param>
    /// <returns>The Steam stat API name.</returns>
    public static string SteamStatNameFor(string counterId) => "STAT_" + SteamToken(counterId);

    /// <summary>
    /// Gets a value indicating whether a name meets the Steamworks API-name format.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns><see langword="true"/> for 1–64 characters of A–Z, 0–9 and _.</returns>
    public static bool IsValidSteamName(string? name) =>
        name is { Length: > 0 and <= MaxSteamNameLength } && SteamNamePattern().IsMatch(name);

    /// <summary>
    /// Checks a set of definitions against every catalog rule.
    /// </summary>
    /// <param name="achievements">The achievements.</param>
    /// <param name="counters">The counters.</param>
    /// <returns>One message per broken rule; empty when the catalog is valid.</returns>
    public static IReadOnlyList<string> Validate(
        IReadOnlyList<AchievementDefinition> achievements,
        IReadOnlyList<AchievementCounterDefinition> counters)
    {
        ArgumentNullException.ThrowIfNull(achievements);
        ArgumentNullException.ThrowIfNull(counters);

        List<string> errors = [];
        Dictionary<string, AchievementCounterDefinition> counterById = new(StringComparer.Ordinal);
        foreach (AchievementCounterDefinition counter in counters)
        {
            ValidateCounter(counter, achievements, counterById, errors);
        }

        Unique(achievements.Select(a => a.Key), "key", errors);
        Unique(achievements.Select(a => a.Id.ToString(CultureInfo.InvariantCulture)), "id", errors);
        Unique(achievements.Select(a => a.SteamApiName), "Steam API name", errors);
        Unique(achievements.Select(a => a.BadgeSlug), "badge", errors);
        Unique(counters.Select(c => c.SteamStatName).OfType<string>(), "Steam stat name", errors);

        foreach (AchievementDefinition achievement in achievements)
        {
            ValidateAchievement(achievement, counterById, errors);
        }

        foreach (IGrouping<string, AchievementDefinition> group in achievements
            .Where(a => a.TierGroup is not null)
            .GroupBy(a => a.TierGroup!, StringComparer.Ordinal))
        {
            ValidateTierGroup(group.Key, [.. group], errors);
        }

        return errors;
    }

    private static void ValidateCounter(
        AchievementCounterDefinition counter,
        IReadOnlyList<AchievementDefinition> achievements,
        Dictionary<string, AchievementCounterDefinition> counterById,
        List<string> errors)
    {
        string where = $"counter '{counter.Id}'";
        if (!KeyPattern().IsMatch(counter.Id))
        {
            errors.Add($"{where}: the ID must be lower-case words joined by '.' or '-'");
        }

        if (!counterById.TryAdd(counter.Id, counter))
        {
            errors.Add($"{where}: duplicate counter ID");
        }

        if ((counter.Kind == CounterKind.Statistic) != (counter.Statistic is not null))
        {
            errors.Add($"{where}: a statistic counter, and only one, names the statistic it mirrors");
        }

        if (counter.SteamStatName is { } stat && (!IsValidSteamName(stat) || stat != SteamStatNameFor(counter.Id)))
        {
            errors.Add($"{where}: Steam stat '{stat}' must be {SteamStatNameFor(counter.Id)}");
        }

        List<AchievementDefinition> users = [.. achievements.Where(a => a.Counter == counter.Id)];
        if (users.Count == 0)
        {
            errors.Add($"{where}: no achievement uses it");
        }

        if (counter.SteamStatName is null && users.Any(a => a.ShowsProgress))
        {
            errors.Add($"{where}: drives a progress bar, so it needs a Steam stat ({SteamStatNameFor(counter.Id)})");
        }
    }

    private static void ValidateAchievement(
        AchievementDefinition achievement,
        Dictionary<string, AchievementCounterDefinition> counterById,
        List<string> errors)
    {
        string where = $"achievement '{achievement.Key}'";
        if (!KeyPattern().IsMatch(achievement.Key))
        {
            errors.Add($"{where}: the key must be lower-case words joined by '.' or '-'");
        }

        if (achievement.Id < 1)
        {
            errors.Add($"{where}: the id must be 1 or more");
        }

        if (!IsValidSteamName(achievement.SteamApiName))
        {
            errors.Add($"{where}: Steam API name '{achievement.SteamApiName}' must be 1-{MaxSteamNameLength} characters of A-Z, 0-9 and _");
        }
        else if (achievement.SteamApiName != SteamApiNameFor(achievement.Key))
        {
            errors.Add($"{where}: Steam API name '{achievement.SteamApiName}' must be {SteamApiNameFor(achievement.Key)}");
        }

        if (string.IsNullOrWhiteSpace(achievement.Name) || string.IsNullOrWhiteSpace(achievement.Description))
        {
            errors.Add($"{where}: needs a name and a description");
        }

        if (!BadgePattern().IsMatch(achievement.BadgeSlug))
        {
            errors.Add($"{where}: badge '{achievement.BadgeSlug}' must be an 'ach_' slug");
        }

        if (achievement.IsSecret != (achievement.Category == AchievementCategory.Secret))
        {
            errors.Add($"{where}: secret achievements, and only they, belong to the Secret category");
        }

        if ((achievement.Tier == AchievementTier.None) != (achievement.TierGroup is null))
        {
            errors.Add($"{where}: a tier needs a tier group and a tier group needs a tier");
        }

        ValidateCondition(achievement, where, counterById, errors);
    }

    private static void ValidateCondition(
        AchievementDefinition achievement,
        string where,
        Dictionary<string, AchievementCounterDefinition> counterById,
        List<string> errors)
    {
        if ((achievement.Round is null) == (achievement.Counter is null))
        {
            errors.Add($"{where}: needs exactly one condition, a round check or a counter");
            return;
        }

        if (achievement.Round is { } round)
        {
            if (!RoundPredicates.SupportedChecks.Contains(round.Check))
            {
                errors.Add($"{where}: round check {round.Check} has no predicate");
            }

            if (round.Minimum < 0 || (round.Check == RoundCheck.ValidWordsWithin && round.Seconds <= 0))
            {
                errors.Add($"{where}: round thresholds must not be negative, and a time window needs seconds");
            }

            if (achievement.Target != 1)
            {
                errors.Add($"{where}: a round achievement has a target of 1");
            }

            return;
        }

        if (!counterById.TryGetValue(achievement.Counter!, out AchievementCounterDefinition? counter))
        {
            errors.Add($"{where}: unknown counter '{achievement.Counter}'");
            return;
        }

        if (achievement.Target < 1)
        {
            errors.Add($"{where}: the target must be 1 or more");
        }

        if (counter.Feature != achievement.RequiredFeature)
        {
            errors.Add($"{where}: needs {achievement.RequiredFeature} but its counter '{counter.Id}' is fed by {counter.Feature}");
        }
    }

    private static void ValidateTierGroup(string group, List<AchievementDefinition> tiers, List<string> errors)
    {
        string where = $"tier group '{group}'";
        if (tiers.Select(t => (t.Counter, t.Category, t.RequiredFeature, t.IsSecret)).Distinct().Count() != 1)
        {
            errors.Add($"{where}: every tier must share one counter, category, feature and secrecy");
        }

        if (tiers.Any(t => t.Counter is null))
        {
            errors.Add($"{where}: tiers unlock on a counter, not a round check");
        }

        for (int i = 0; i < tiers.Count; i++)
        {
            AchievementTier expected = AchievementTier.Bronze + i;
            if (tiers[i].Tier != expected)
            {
                errors.Add($"{where}: tier {i + 1} is {tiers[i].Tier}, expected {expected} (tiers run Bronze, Silver, Gold, Platinum in order)");
            }

            if (i > 0 && tiers[i].Target <= tiers[i - 1].Target)
            {
                errors.Add($"{where}: {tiers[i].Tier} target {tiers[i].Target} must be above {tiers[i - 1].Tier} target {tiers[i - 1].Target}");
            }
        }
    }

    private static void Unique(IEnumerable<string> values, string what, List<string> errors)
    {
        foreach (IGrouping<string, string> duplicate in values.GroupBy(v => v, StringComparer.Ordinal).Where(g => g.Count() > 1))
        {
            errors.Add($"duplicate {what} '{duplicate.Key}'");
        }
    }

    private static string SteamToken(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return value.ToUpperInvariant().Replace('.', '_').Replace('-', '_');
    }

    [GeneratedRegex("^[a-z0-9]+(?:[.-][a-z0-9]+)*$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex KeyPattern();

    [GeneratedRegex("^[A-Z0-9_]+$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex SteamNamePattern();

    [GeneratedRegex("^ach_[a-z0-9]+(?:[._-][a-z0-9]+)*$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex BadgePattern();
}
