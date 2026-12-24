// <copyright file="Achievement.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Models;

using Baffleword.Core.Achievements;

/// <summary>
/// Represents an achievement definition and its unlock state.
/// </summary>
/// <remarks>
/// Achievements created by the achievement service carry their catalog <see cref="Definition"/>.
/// Achievements read straight from storage carry only the stored columns.
/// </remarks>
public sealed class Achievement
{
    private string? _key;

    /// <summary>
    /// Gets or sets the unique achievement identifier.
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// Gets or sets the stable string key, for example "core.first-words". Defaults to the
    /// definition's key, or an empty string when there is no definition.
    /// </summary>
    public string Key
    {
        get => _key ?? Definition?.Key ?? string.Empty;
        set => _key = value;
    }

    /// <summary>
    /// Gets or sets the achievement name.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the achievement description.
    /// </summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets a value indicating whether this achievement has been unlocked.
    /// </summary>
    public bool IsUnlocked { get; set; }

    /// <summary>
    /// Gets or sets the date/time when this achievement was unlocked.
    /// </summary>
    public DateTime? UnlockedAt { get; set; }

    /// <summary>
    /// Gets the catalog definition (category, tier, target, secrecy, badge art), or
    /// <see langword="null"/> for an achievement read straight from storage.
    /// </summary>
    public AchievementDefinition? Definition { get; init; }

    /// <summary>
    /// Gets a value indicating whether this is a secret achievement.
    /// </summary>
    public bool IsSecret => Definition?.IsSecret ?? false;
}
