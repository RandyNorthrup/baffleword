// <copyright file="ScenePolicyMessage.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Avalonia;

/// <summary>
/// Hands the render thread the player's effects preferences.
/// </summary>
/// <param name="Quality">The effects-quality preference.</param>
/// <param name="ReducedMotion">Whether reduced motion is on.</param>
internal sealed record ScenePolicyMessage(FxQualityMode Quality, bool ReducedMotion);
