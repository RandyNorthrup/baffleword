// <copyright file="SetAmbientCommand.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx;

using System.Collections.Immutable;
using Baffleword.Fx.Engine;

/// <summary>
/// Sets (or clears) a scene's ambient particles: the preset to emit, or a look's own layers, and the scene area they
/// cover. Setting the same ambience again only resizes it.
/// </summary>
/// <param name="PresetId">The ambient preset, or <see langword="null"/> to stop emitting (unless layers are given).</param>
/// <param name="Area">The scene area in device-independent pixels.</param>
public sealed record SetAmbientCommand(string? PresetId, FxRect Area) : FxCommand
{
    /// <summary>
    /// Gets a look's own ambient layers (its sheet particles), emitted instead of the preset; empty uses
    /// <see cref="PresetId"/>.
    /// </summary>
    public ImmutableArray<FxAmbientSpec> Layers { get; init; } = [];

    /// <inheritdoc/>
    public override FxCommandKind Kind => FxCommandKind.SetAmbient;
}
