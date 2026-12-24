// <copyright file="SceneMessage.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Avalonia;

using Baffleword.Fx.Scenes;

/// <summary>
/// Hands the render thread the scene to draw. The lease belongs to the render thread from then on, which lets go of
/// it when the next scene arrives or the control leaves the screen.
/// </summary>
/// <param name="Lease">The new scene's lease, or <see langword="null"/> for no scene.</param>
internal sealed record SceneMessage(SceneTextureLease? Lease);
