// <copyright file="SetTrailColorsCommand.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx;

using Baffleword.Fx.Engine;

/// <summary>
/// Sets the colors the word trail is drawn in: the showing look's, or the trail preset's own when
/// <see langword="null"/>. A preference: it outlasts cleared effects and is replayed to layers that join later.
/// </summary>
/// <param name="Colors">The look's trail colors, or <see langword="null"/> for the preset's.</param>
public sealed record SetTrailColorsCommand(FxTrailColors? Colors) : FxCommand
{
    /// <inheritdoc/>
    public override FxCommandKind Kind => FxCommandKind.SetTrailColors;
}
