// <copyright file="TitleScene.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Title;

using Baffleword.App.Looks;
using Baffleword.App.Services;

/// <summary>
/// Decides what the title table shows for the player's progress: each spot's prop once its world is reached and its
/// stand-in before (never both), and the creatures, in draw order.
/// </summary>
public static class TitleScene
{
    /// <summary>
    /// Gets the sprites the title shows, in draw order (lowest <see cref="LookTitleItem.Z"/> first; the logo is not
    /// among them, as it is always drawn last).
    /// </summary>
    /// <param name="title">The title.</param>
    /// <param name="progress">The worlds the player has reached.</param>
    /// <returns>The sprites to show.</returns>
    public static IReadOnlyList<TitlePiece> Pieces(LookTitleDefinition title, IWorldProgress progress)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(progress);
        List<TitlePiece> pieces = [];
        foreach (LookTitleSpot spot in title.Spots)
        {
            bool reached = progress.HasReached(spot.WorldId);
            pieces.Add(new TitlePiece(reached ? spot.Prop : spot.StandIn, spot.Pin, spot.Prop.Box, spot, IsProp: reached, Letter: null));
        }

        foreach (LookTitleCreature creature in title.Creatures)
        {
            pieces.Add(new TitlePiece(creature.Item, creature.Pin, creature.Item.Box, Spot: null, IsProp: false, creature.Letter));
        }

        // A stable sort: equal draw orders keep their look.json order.
        return [.. pieces.OrderBy(piece => piece.Item.Z)];
    }
}
