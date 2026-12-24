// <copyright file="FireOpalModifier.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// The Fire Opal: a word through it scores <see cref="Multiplier"/> times its points; with a Gold
/// tile too, the two multiply (×6).
/// </summary>
public sealed class FireOpalModifier : TileModifier
{
    /// <summary>The Fire Opal's id.</summary>
    public const string ModifierId = "opal";

    /// <summary>What a word through a Fire Opal multiplies its points by.</summary>
    public const int Multiplier = 3;

    /// <summary>
    /// Initializes a new instance of the <see cref="FireOpalModifier"/> class.
    /// </summary>
    public FireOpalModifier()
        : base(ModifierId, ModifierKind.Bonus)
    {
    }

    /// <inheritdoc/>
    public override int WordMultiplier => Multiplier;
}
