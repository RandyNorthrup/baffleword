// <copyright file="LookTitleDefinition.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Looks;

using System.Collections.Frozen;
using Avalonia;

/// <summary>
/// The title screen a menu look dresses, as its look.json's <c>title</c> describes it: the logo plaque, one spot per
/// Arcade world (its easter-egg prop and the stand-in that holds the spot until the world is reached), the creatures
/// resting on the table and the contact shadow, laid out on the title scene in its own pixels.
/// </summary>
public sealed class LookTitleDefinition
{
    /// <summary>
    /// Initializes a new instance of the <see cref="LookTitleDefinition"/> class.
    /// </summary>
    /// <param name="size">The layout's reference size: the title scene's own pixel size.</param>
    /// <param name="logo">The logo plaque.</param>
    /// <param name="logoPin">The frame edges the logo follows when the screen crops them.</param>
    /// <param name="spots">The world spots.</param>
    /// <param name="creatures">The creatures.</param>
    /// <param name="shadows">The contact shadow of each variant.</param>
    public LookTitleDefinition(
        PixelSize size,
        LookTitleItem logo,
        TitleEdges logoPin,
        IEnumerable<LookTitleSpot> spots,
        IEnumerable<LookTitleCreature> creatures,
        IReadOnlyDictionary<LookVariant, LookTitleShadow> shadows)
    {
        ArgumentNullException.ThrowIfNull(logo);
        ArgumentNullException.ThrowIfNull(spots);
        ArgumentNullException.ThrowIfNull(creatures);
        ArgumentNullException.ThrowIfNull(shadows);
        if (size.Width <= 0 || size.Height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(size), size, "The title layout needs a positive size.");
        }

        Size = size;
        Logo = logo;
        LogoPin = logoPin;
        Spots = [.. spots];
        Creatures = [.. creatures];
        Shadows = shadows.ToFrozenDictionary();
    }

    /// <summary>Gets the layout's reference size: every box is in these pixels.</summary>
    public PixelSize Size { get; }

    /// <summary>Gets the logo plaque.</summary>
    public LookTitleItem Logo { get; }

    /// <summary>Gets the frame edges the logo follows.</summary>
    public TitleEdges LogoPin { get; }

    /// <summary>Gets the world spots, in look.json order.</summary>
    public IReadOnlyList<LookTitleSpot> Spots { get; }

    /// <summary>Gets the creatures, in look.json order.</summary>
    public IReadOnlyList<LookTitleCreature> Creatures { get; }

    /// <summary>Gets the contact shadow of each variant.</summary>
    public FrozenDictionary<LookVariant, LookTitleShadow> Shadows { get; }

    /// <summary>
    /// Gets every image the title uses, for loading and checks.
    /// </summary>
    public IEnumerable<LookImageSet> Images =>
        new[] { Logo.Image }
            .Concat(Spots.SelectMany(spot => new[] { spot.Prop.Image, spot.StandIn.Image }))
            .Concat(Creatures.Select(creature => creature.Item.Image));
}
