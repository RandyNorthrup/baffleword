// <copyright file="LightningModifier.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// A lightning tile: it stays charged for <see cref="TileTuning.LightningCharge"/>. Used in a valid
/// word while charged, it chains to every other tile with its letter, which burst with the word for
/// <see cref="TileTuning.LightningChainPoints"/> points each. Left unused, it discharges: it becomes a plain tile and its
/// plain neighbors are stunned (<see cref="StunnedModifier"/>).
/// </summary>
public sealed class LightningModifier : TileModifier
{
    /// <summary>The lightning tile's id.</summary>
    public const string ModifierId = "lightning";

    /// <summary>
    /// Initializes a new instance of the <see cref="LightningModifier"/> class.
    /// </summary>
    public LightningModifier()
        : base(ModifierId, ModifierKind.Hazard)
    {
    }

    /// <inheritdoc/>
    public override IReadOnlyList<ModifierEffect> OnUsed(ModifierContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        TileTuning tiles = context.Tuning.Tiles;
        if (context.Tile.ModifierState.Elapsed >= tiles.LightningCharge)
        {
            return [];
        }

        ArcadeBoard board = context.Board;
        var onPath = new HashSet<TilePosition>(context.Path);
        TilePosition[] chained = [
            .. board.Positions.Where(square => !onPath.Contains(square)
                && !board.TileAt(square).IsWildcard
                && string.Equals(board.TileAt(square).Face, context.Tile.Face, StringComparison.Ordinal))
        ];
        List<ModifierEffect> effects = [new LightningChainEffect(context.Position, chained.Length + 1)];
        foreach (TilePosition square in chained)
        {
            effects.Add(new BurstEffect(square));
            effects.Add(new ScoreBonusEffect(tiles.LightningChainPoints));
        }

        return effects;
    }

    /// <inheritdoc/>
    public override IReadOnlyList<ModifierEffect> OnTick(ModifierContext context, TimeSpan elapsed)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Tile.ModifierState.Elapsed < context.Tuning.Tiles.LightningCharge)
        {
            return [];
        }

        ArcadeBoard board = context.Board;
        List<ModifierEffect> effects = [new LightningDischargedEffect(context.Position), new ClearModifierEffect(context.Position)];
        effects.AddRange(board.NeighborsOf(context.Position)
            .Where(square => TileFaces.IsPlain(board.TileAt(square)))
            .Select(square => new PlaceModifierEffect(square, StunnedModifier.ModifierId)));
        return effects;
    }
}
