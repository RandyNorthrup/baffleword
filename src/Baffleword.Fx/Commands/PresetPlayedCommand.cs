// <copyright file="PresetPlayedCommand.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx;

/// <summary>
/// Plays a named preset once on a rectangle, outside the game's own events: for example a title prop's world hint.
/// The rectangle's shorter side is the preset's unit. A preset the layer doesn't know plays nothing.
/// </summary>
/// <param name="PresetId">The preset to play, registered in the layer's engine.</param>
/// <param name="Target">The rectangle it plays on, in the layer's coordinates.</param>
public sealed record PresetPlayedCommand(string PresetId, FxRect Target) : FxCommand
{
    /// <inheritdoc/>
    public override FxCommandKind Kind => FxCommandKind.PresetPlayed;
}
