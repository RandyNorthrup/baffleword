// <copyright file="FxPresetBindings.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

/// <summary>
/// Which preset plays for each semantic event. A mode (for example the arcade) swaps looks by rebinding.
/// </summary>
/// <param name="TileSelected">The preset for a selected tile.</param>
/// <param name="PathUpdated">The trail preset for the selection path.</param>
/// <param name="WordAccepted">The preset for an accepted word.</param>
/// <param name="WordRejected">The preset for a rejected word.</param>
/// <param name="ScorePopped">The preset for a score label.</param>
/// <param name="AchievementSparkle">The preset for an achievement sparkle.</param>
/// <param name="HintPulse">The preset for a hinted tile's glow pulse (played with <paramref name="TileSelected"/>).</param>
/// <param name="HintTrail">The trail preset for a hint's ghost trail.</param>
/// <param name="TilesRevealed">The preset for the tiles a found word revealed in a Cipher round.</param>
/// <param name="CoinSparkle">The preset for the sparkle where coins leave a tile and land; a library without it plays none.</param>
public sealed record FxPresetBindings(
    string TileSelected,
    string PathUpdated,
    string WordAccepted,
    string WordRejected,
    string ScorePopped,
    string AchievementSparkle,
    string HintPulse = FxPresetIds.HintPulse,
    string HintTrail = FxPresetIds.HintTrail,
    string TilesRevealed = FxPresetIds.CipherReveal,
    string CoinSparkle = FxPresetIds.CoinSparkle)
{
    /// <summary>Gets the classic game's bindings.</summary>
    public static FxPresetBindings Classic { get; } = new(
        FxPresetIds.TileSelect,
        FxPresetIds.PathTrail,
        FxPresetIds.WordBurst,
        FxPresetIds.InvalidShake,
        FxPresetIds.ScoreFloat,
        FxPresetIds.AchievementSparkle,
        FxPresetIds.HintPulse,
        FxPresetIds.HintTrail,
        FxPresetIds.CipherReveal);
}
