// <copyright file="ScorePoppedCommand.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx;

/// <summary>
/// A floating score label pops at a point, overshoots, rises and fades.
/// </summary>
/// <param name="Position">The label's starting center.</param>
/// <param name="Text">The label text, for example "+120".</param>
/// <param name="UnitSize">The tile edge length that scales the label.</param>
/// <param name="Ceiling">The height the label's top stays below as it rises: the board's top edge.</param>
public sealed record ScorePoppedCommand(FxPoint Position, string Text, float UnitSize, float Ceiling = float.NegativeInfinity) : FxCommand
{
    /// <inheritdoc/>
    public override FxCommandKind Kind => FxCommandKind.ScorePopped;
}
