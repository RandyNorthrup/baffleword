// <copyright file="NullFxService.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx;

/// <summary>
/// An <see cref="IFxService"/> that ignores every event: the default for view models created without effects.
/// </summary>
public sealed class NullFxService : IFxService
{
    private NullFxService()
    {
    }

    /// <summary>Gets the shared instance.</summary>
    public static NullFxService Instance { get; } = new();

    /// <inheritdoc/>
    public void SetBoardLayout(FxBoardLayout layout)
    {
        // Intentionally empty: effects are disabled.
    }

    /// <inheritdoc/>
    public void TileSelected(int tileIndex)
    {
        // Intentionally empty: effects are disabled.
    }

    /// <inheritdoc/>
    public void TileSelected(FxRect tile)
    {
        // Intentionally empty: effects are disabled.
    }

    /// <inheritdoc/>
    public void PathUpdated(IReadOnlyList<int> tileIndices)
    {
        // Intentionally empty: effects are disabled.
    }

    /// <inheritdoc/>
    public void PathUpdated(IReadOnlyList<FxPoint> points)
    {
        // Intentionally empty: effects are disabled.
    }

    /// <inheritdoc/>
    public void WordAccepted(IReadOnlyList<int> tileIndices, int wordLength, int score)
    {
        // Intentionally empty: effects are disabled.
    }

    /// <inheritdoc/>
    public void WordAccepted(IReadOnlyList<FxRect> tiles, int wordLength, int score)
    {
        // Intentionally empty: effects are disabled.
    }

    /// <inheritdoc/>
    public void WordRejected(IReadOnlyList<int> tileIndices)
    {
        // Intentionally empty: effects are disabled.
    }

    /// <inheritdoc/>
    public void WordRejected(IReadOnlyList<FxRect> tiles)
    {
        // Intentionally empty: effects are disabled.
    }

    /// <inheritdoc/>
    public void ScorePopped(FxPoint position, string text)
    {
        // Intentionally empty: effects are disabled.
    }

    /// <inheritdoc/>
    public void ScorePopped(int tileIndex, string text)
    {
        // Intentionally empty: effects are disabled.
    }

    /// <inheritdoc/>
    public void AchievementSparkle(FxPoint position)
    {
        // Intentionally empty: effects are disabled.
    }

    /// <inheritdoc/>
    public void HintPulse(int tileIndex)
    {
        // Intentionally empty: effects are disabled.
    }

    /// <inheritdoc/>
    public void HintPulse(FxRect tile)
    {
        // Intentionally empty: effects are disabled.
    }

    /// <inheritdoc/>
    public void HintTrail(IReadOnlyList<int> tileIndices)
    {
        // Intentionally empty: effects are disabled.
    }

    /// <inheritdoc/>
    public void HintTrail(IReadOnlyList<FxPoint> points)
    {
        // Intentionally empty: effects are disabled.
    }

    /// <inheritdoc/>
    public void TilesRevealed(IReadOnlyList<int> tileIndices)
    {
        // Intentionally empty: effects are disabled.
    }

    /// <inheritdoc/>
    public void TilesRevealed(IReadOnlyList<FxRect> tiles)
    {
        // Intentionally empty: effects are disabled.
    }

    /// <inheritdoc/>
    public void SpritePlayed(string sheet, int tileIndex, string? segment = null)
    {
        // Intentionally empty: effects are disabled.
    }

    /// <inheritdoc/>
    public void SpritePlayed(string sheet, FxRect tile, string? segment = null)
    {
        // Intentionally empty: effects are disabled.
    }

    /// <inheritdoc/>
    public void SpriteSwept(string sheet, FxRect start, FxRect finish)
    {
        // Intentionally empty: effects are disabled.
    }

    /// <inheritdoc/>
    public void CoinsFlown(int tileIndex, FxPoint target, int coins)
    {
        // Intentionally empty: effects are disabled.
    }

    /// <inheritdoc/>
    public void CoinsFlown(FxRect from, FxPoint target, int coins)
    {
        // Intentionally empty: effects are disabled.
    }

    /// <inheritdoc/>
    public void PresetPlayed(string presetId, FxRect target)
    {
        // Intentionally empty: effects are disabled.
    }

    /// <inheritdoc/>
    public void SetAmbient(string? presetId, FxRect area)
    {
        // Intentionally empty: effects are disabled.
    }

    /// <inheritdoc/>
    public void SetQuality(FxQualityMode mode)
    {
        // Intentionally empty: effects are disabled.
    }

    /// <inheritdoc/>
    public void SetReducedMotion(bool enabled)
    {
        // Intentionally empty: effects are disabled.
    }

    /// <inheritdoc/>
    public void SetTrailColors(Engine.FxTrailColors? colors)
    {
        // Intentionally empty: effects are disabled.
    }

    /// <inheritdoc/>
    public void Warmup()
    {
        // Intentionally empty: effects are disabled.
    }

    /// <inheritdoc/>
    public void ClearEffects()
    {
        // Intentionally empty: effects are disabled.
    }
}
