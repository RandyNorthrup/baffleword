// <copyright file="FxHitStopSpec.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

/// <summary>
/// A hit-stop an effect triggers on big moments.
/// </summary>
/// <param name="HoldSeconds">How long the world stays slowed, in real seconds.</param>
/// <param name="Scale">The time scale while held.</param>
/// <param name="RecoverSeconds">How long the ease back to real time takes.</param>
/// <param name="MinIntensity">The intensity below which no hit-stop happens.</param>
public sealed record FxHitStopSpec(float HoldSeconds, float Scale, float RecoverSeconds, float MinIntensity);
