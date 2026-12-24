// <copyright file="LockedModifier.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// The Locked tile: chains it can be traced through.
/// The first valid word through it breaks its chains and leaves it on the board, its letter as it was; the second bursts
/// it with its word. Its <see cref="ModifierState.Charges"/> are the chains left: one, unless a spawn table gives more.
/// </summary>
public sealed class LockedModifier : TileModifier
{
    /// <summary>The Locked tile's id.</summary>
    public const string ModifierId = "locked";

    /// <summary>
    /// Initializes a new instance of the <see cref="LockedModifier"/> class.
    /// </summary>
    public LockedModifier()
        : base(ModifierId, ModifierKind.Hazard)
    {
    }

    /// <summary>Gets one chain, unless a spawn table gives more.</summary>
    public override ModifierState InitialState => new(1, TimeSpan.Zero);

    /// <summary>
    /// Gets a value indicating whether a locked tile still wears its chains.
    /// </summary>
    /// <param name="state">The tile's state.</param>
    /// <returns><see langword="true"/> while a chain is left.</returns>
    public static bool IsChained(ModifierState state) => state.Charges > 0;

    /// <inheritdoc/>
    public override bool StaysWhenUsed(ModifierState state) => IsChained(state);

    /// <inheritdoc/>
    public override IReadOnlyList<ModifierEffect> OnUsed(ModifierContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        ModifierState state = context.Tile.ModifierState;
        return IsChained(state)
            ? [new SetModifierStateEffect(context.Position, state with { Charges = state.Charges - 1 }), new ChainBrokenEffect(context.Position)]
            : [];
    }
}
