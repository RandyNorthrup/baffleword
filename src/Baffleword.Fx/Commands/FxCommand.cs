// <copyright file="FxCommand.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx;

/// <summary>
/// Base type of the immutable messages that are the only channel from the UI thread to the render-thread effects
/// engine. Every derived command carries value data or immutable collections, so it can be shared across threads.
/// </summary>
public abstract record FxCommand
{
    /// <summary>Gets the command type.</summary>
    public abstract FxCommandKind Kind { get; }

    /// <summary>
    /// Gets a value indicating whether the command starts a visible effect, as opposed to changing a preference or
    /// controlling the engine.
    /// </summary>
    public bool IsEffect => Kind is FxCommandKind.TileSelected
        or FxCommandKind.PathUpdated
        or FxCommandKind.WordAccepted
        or FxCommandKind.WordRejected
        or FxCommandKind.ScorePopped
        or FxCommandKind.AchievementSparkle
        or FxCommandKind.HintPulse
        or FxCommandKind.HintTrail
        or FxCommandKind.TilesRevealed
        or FxCommandKind.PresetPlayed
        or FxCommandKind.SpritePlayed
        or FxCommandKind.CoinsFlown
        or FxCommandKind.SetAmbient;
}
