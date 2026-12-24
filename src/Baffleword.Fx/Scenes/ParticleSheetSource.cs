// <copyright file="ParticleSheetSource.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Scenes;

/// <summary>
/// A scene's particle sheet before it is decoded: the encoded picture and its grid of frames.
/// </summary>
/// <param name="Encoded">The sheet's encoded bytes (a PNG).</param>
/// <param name="Columns">The frames across.</param>
/// <param name="Rows">The frames down.</param>
public sealed record ParticleSheetSource(byte[] Encoded, int Columns, int Rows);
