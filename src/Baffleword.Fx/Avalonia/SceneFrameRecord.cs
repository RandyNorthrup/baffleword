// <copyright file="SceneFrameRecord.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Avalonia;

using Baffleword.Fx.Engine;

/// <summary>
/// What one living-scene frame drew, for <see cref="SceneDiagnostics"/>.
/// </summary>
/// <param name="HasTextures">Whether there was a scene to draw.</param>
/// <param name="Drifted">Whether the drift shader drew it.</param>
/// <param name="Drift">The drift offset.</param>
/// <param name="Particles">The ambient particles alive after the frame.</param>
/// <param name="Quality">The resolved quality tier.</param>
/// <param name="CompositesBuilt">How often the composed picture has been built.</param>
internal readonly record struct SceneFrameRecord(bool HasTextures, bool Drifted, FxPoint Drift, int Particles, FxQuality Quality, long CompositesBuilt);
