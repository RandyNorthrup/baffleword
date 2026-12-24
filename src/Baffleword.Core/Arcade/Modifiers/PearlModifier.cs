// <copyright file="PearlModifier.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// The Pearl: a word through it adds <see cref="TileTuning.PearlTime"/> to the clock.
/// </summary>
public sealed class PearlModifier : TileModifier
{
    /// <summary>The Pearl's id.</summary>
    public const string ModifierId = "pearl";

    /// <summary>
    /// Initializes a new instance of the <see cref="PearlModifier"/> class.
    /// </summary>
    public PearlModifier()
        : base(ModifierId, ModifierKind.Bonus)
    {
    }

    /// <inheritdoc/>
    public override IReadOnlyList<ModifierEffect> OnUsed(ModifierContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return [new TimeChangeEffect(context.Tuning.Tiles.PearlTime)];
    }
}
