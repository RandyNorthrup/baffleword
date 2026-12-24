// <copyright file="FlamingModifier.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// A tile the Fire Dragon's breath set alight: it can still be traced, and a word through it scores the boss's flame
/// bonus; left alone it turns to Ash once its flames burn out (the boss fight times them, from the boss's data).
/// </summary>
public sealed class FlamingModifier : TileModifier
{
    /// <summary>The modifier's id.</summary>
    public const string ModifierId = "flaming";

    /// <summary>
    /// Initializes a new instance of the <see cref="FlamingModifier"/> class.
    /// </summary>
    public FlamingModifier()
        : base(ModifierId, ModifierKind.Hazard)
    {
    }
}
