// <copyright file="FadingModifier.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// The Fading tile: <see cref="TileTuning.FadeTime"/> after
/// it lands its letter fades to "?" on screen, and it still counts as its letter: a word through it reads the face it
/// had all along. The fade is the screen's; the board keeps the face.
/// </summary>
public sealed class FadingModifier : TileModifier
{
    /// <summary>The Fading tile's id.</summary>
    public const string ModifierId = "fading";

    /// <summary>
    /// Initializes a new instance of the <see cref="FadingModifier"/> class.
    /// </summary>
    public FadingModifier()
        : base(ModifierId, ModifierKind.Hazard)
    {
    }

    /// <summary>
    /// Gets a value indicating whether a fading tile's letter has faded to "?".
    /// </summary>
    /// <param name="state">The tile's state.</param>
    /// <param name="tiles">The tiles' tuning.</param>
    /// <returns><see langword="true"/> once <see cref="TileTuning.FadeTime"/> has passed.</returns>
    public static bool HasFaded(ModifierState state, TileTuning tiles)
    {
        ArgumentNullException.ThrowIfNull(tiles);
        return state.Elapsed >= tiles.FadeTime;
    }

    /// <inheritdoc/>
    public override IReadOnlyList<ModifierEffect> OnTick(ModifierContext context, TimeSpan elapsed)
    {
        ArgumentNullException.ThrowIfNull(context);
        TileTuning tiles = context.Tuning.Tiles;
        ModifierState state = context.Tile.ModifierState;

        // The letter fades once, in the tick that crosses the fade time.
        return HasFaded(state, tiles) && state.Elapsed - elapsed < tiles.FadeTime ? [new TileFadedEffect(context.Position)] : [];
    }
}
