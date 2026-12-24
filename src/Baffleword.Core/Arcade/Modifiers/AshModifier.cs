// <copyright file="AshModifier.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// Ash: what a burnt tile leaves. It can't be traced; when a valid word uses a neighbor it
/// crumbles and is replaced in the word's cascade.
/// </summary>
public sealed class AshModifier : TileModifier
{
    /// <summary>Ash's id.</summary>
    public const string ModifierId = "ash";

    /// <summary>
    /// Initializes a new instance of the <see cref="AshModifier"/> class.
    /// </summary>
    public AshModifier()
        : base(ModifierId, ModifierKind.Hazard)
    {
    }

    /// <inheritdoc/>
    public override bool BlocksSelection(ModifierState state) => true;

    /// <inheritdoc/>
    public override IReadOnlyList<ModifierEffect> OnNeighborUsed(ModifierContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return [new BurstEffect(context.Position)];
    }
}
