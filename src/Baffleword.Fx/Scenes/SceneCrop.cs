// <copyright file="SceneCrop.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Scenes;

/// <summary>
/// The part of a master image a screen shows when the scene covers it (see <see cref="SceneFraming.Cover"/>).
/// </summary>
/// <param name="Source">The rectangle of the master shown, in image pixels.</param>
/// <param name="Scale">Screen pixels per image pixel.</param>
/// <param name="SafeAreaVisible">Whether the whole safe area is inside <paramref name="Source"/>.</param>
/// <param name="Axis">Which edges were cut away.</param>
public readonly record struct SceneCrop(FxRect Source, float Scale, bool SafeAreaVisible, SceneCropAxis Axis);
