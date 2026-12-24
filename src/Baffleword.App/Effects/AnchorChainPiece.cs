// <copyright file="AnchorChainPiece.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Effects;

using Avalonia;

/// <summary>
/// One piece of the Anchor's chain border: a part of the art's frame and where it is drawn.
/// </summary>
/// <param name="Source">The part of the frame, in frame pixels.</param>
/// <param name="Destination">Where it is drawn, in the border's own coordinates.</param>
public readonly record struct AnchorChainPiece(Rect Source, Rect Destination);
