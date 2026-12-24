// <copyright file="SpinnerModifier.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// The Spinner tile: every <see cref="TileTuning.SpinnerInterval"/>
/// its letter turns to the next face of its die, with a flip. It can be traced as any tile, and a word uses the faces
/// shown when it is submitted. Its turns draw nothing at random: the faces come in their die's order.
/// </summary>
public sealed class SpinnerModifier : TileModifier
{
    /// <summary>The Spinner's id.</summary>
    public const string ModifierId = "spinner";

    /// <summary>
    /// Initializes a new instance of the <see cref="SpinnerModifier"/> class.
    /// </summary>
    public SpinnerModifier()
        : base(ModifierId, ModifierKind.Hazard)
    {
    }

    /// <summary>
    /// Gets the face a spinner turns to next: the next face of its die, in the die's order, that differs from the face
    /// shown, or <see langword="null"/> when its die shows one face only.
    /// </summary>
    /// <param name="board">The board, for its dice.</param>
    /// <param name="tile">The spinner.</param>
    /// <returns>The next face.</returns>
    public static string? NextFace(ArcadeBoard board, ArcadeTile tile)
    {
        ArgumentNullException.ThrowIfNull(board);
        ArgumentNullException.ThrowIfNull(tile);
        IReadOnlyList<string> faces = board.Dice[tile.Die].Faces;
        int shown = Math.Max(0, faces.ToList().IndexOf(tile.Face));
        for (int step = 1; step < faces.Count; step++)
        {
            string face = faces[(shown + step) % faces.Count];
            if (face.Length > 0 && !string.Equals(face, tile.Face, StringComparison.Ordinal))
            {
                return face;
            }
        }

        return null;
    }

    /// <inheritdoc/>
    public override IReadOnlyList<ModifierEffect> OnTick(ModifierContext context, TimeSpan elapsed)
    {
        ArgumentNullException.ThrowIfNull(context);
        TileTuning tiles = context.Tuning.Tiles;
        ModifierState state = context.Tile.ModifierState;
        if (state.Elapsed < tiles.SpinnerInterval)
        {
            return [];
        }

        // The turn's clock restarts either way, so a die of one face tries again an interval later.
        var restart = new SetModifierStateEffect(context.Position, state with { Elapsed = state.Elapsed - tiles.SpinnerInterval });
        return NextFace(context.Board, context.Tile) is { } face ? [new ChangeFaceEffect(context.Position, face), restart] : [restart];
    }
}
