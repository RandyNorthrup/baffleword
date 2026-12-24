// <copyright file="FeatureAvailability.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Achievements;

/// <summary>
/// A fixed set of available features.
/// </summary>
/// <remarks>
/// When a milestone ships a feature, add it to <see cref="ShippedFeatures"/>: its achievements then
/// appear on the Achievements screen and can unlock.
/// </remarks>
public sealed class FeatureAvailability : IFeatureAvailability
{
    private readonly HashSet<AchievementFeature> _available;

    /// <summary>
    /// Initializes a new instance of the <see cref="FeatureAvailability"/> class.
    /// </summary>
    /// <param name="available">The features that are available.</param>
    public FeatureAvailability(IEnumerable<AchievementFeature> available)
    {
        ArgumentNullException.ThrowIfNull(available);
        _available = [.. available];
    }

    /// <summary>
    /// Gets the features this build ships: classic Tournament play, Casual and Custom play, board rotation,
    /// the Daily and shareable seeded boards, Numbers and Cipher, and the playable Arcade and Endless content.
    /// </summary>
    public static IReadOnlyList<AchievementFeature> ShippedFeatures { get; } =
    [
        AchievementFeature.Tournament,
        AchievementFeature.Casual,
        AchievementFeature.Custom,
        AchievementFeature.Rotate,
        AchievementFeature.Daily,
        AchievementFeature.Seeded,
        AchievementFeature.Numbers,
        AchievementFeature.Cipher,
        AchievementFeature.Arcade,
        AchievementFeature.Endless,
        AchievementFeature.Math,
        AchievementFeature.ExtendedLevelRun,
        AchievementFeature.ShiftingSands,
        AchievementFeature.ClockworkFoundry,
        AchievementFeature.ArcaneLibrary,
        AchievementFeature.StarfallVoid,
        AchievementFeature.NeonArcade,
        AchievementFeature.EmeraldJungle,
        AchievementFeature.Atlantis,
        AchievementFeature.AmusementPark,
        AchievementFeature.GlitchTiles,
        AchievementFeature.RetroTv,
        AchievementFeature.Tileopedia,
        AchievementFeature.Spells,
        AchievementFeature.GoldenWords,
        AchievementFeature.LightTheBoard,
        AchievementFeature.Cosmetics,
        AchievementFeature.Creatures,
        AchievementFeature.FullWeatherCatalog,
        AchievementFeature.BossRush,
        AchievementFeature.WeeklyGauntlet,
    ];

    /// <summary>
    /// Gets the availability of this build (<see cref="ShippedFeatures"/>).
    /// </summary>
    public static FeatureAvailability Shipped { get; } = new(ShippedFeatures);

    /// <summary>
    /// Gets an availability where every feature counts as shipped, for previews and tests.
    /// </summary>
    public static FeatureAvailability All { get; } = new(Enum.GetValues<AchievementFeature>());

    /// <inheritdoc/>
    public bool IsAvailable(AchievementFeature feature) => _available.Contains(feature);
}
