// <copyright file="HoleModifier.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// A hole the Mole King left where he stole a letter: it can't be traced, and the tile keeps its face for when the letter
/// comes back. A valid word using a tile next to it bonks him, which returns the letter (the session clears the hole).
/// </summary>
public sealed class HoleModifier : TileModifier
{
    /// <summary>The modifier's id.</summary>
    public const string ModifierId = "hole";

    /// <summary>
    /// Initializes a new instance of the <see cref="HoleModifier"/> class.
    /// </summary>
    public HoleModifier()
        : base(ModifierId, ModifierKind.Hazard)
    {
    }

    /// <inheritdoc/>
    public override bool BlocksSelection(ModifierState state) => true;
}
