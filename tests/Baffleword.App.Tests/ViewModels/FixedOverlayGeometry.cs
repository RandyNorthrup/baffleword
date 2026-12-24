// <copyright file="FixedOverlayGeometry.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.ViewModels;

using Baffleword.App.ViewModels;
using Baffleword.Core.Arcade;
using Baffleword.Fx;

/// <summary>An Arcade screen laid out once: squares 100 units apart, the coin counter above them, and a clock when a test needs one.</summary>
internal sealed class FixedOverlayGeometry : IArcadeOverlayGeometry
{
    public FxPoint? CoinCounter => new FxPoint(500f, 20f);

    public FxRect? ClockRect { get; init; }

    public FxRect? TileRect(TilePosition square) => new FxRect(square.Column * 100f, square.Row * 100f, 90f, 90f);
}
