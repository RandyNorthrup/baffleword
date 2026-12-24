// <copyright file="ILookService.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Looks;

using Avalonia.Media;

/// <summary>
/// Decides and applies the look: the menus show the menu look, a round shows the scape chosen for its play style, an
/// Arcade level its world. Applying a look swaps one merged resource dictionary, so every screen bound to the look's
/// resources re-skins at once; the previous look's pictures are freed. The player's scape choice for each play style is
/// kept in the settings; which scapes a style is offered depends on the player's local date (the seasons) and, for
/// Casual, on the Arcade worlds reached.
/// </summary>
public interface ILookService
{
    /// <summary>
    /// Occurs after a different look has been applied.
    /// </summary>
    event EventHandler? LookChanged;

    /// <summary>
    /// Occurs on the UI thread when the scapes a family is offered may have changed: an Arcade world was reached (or
    /// the progress reset).
    /// </summary>
    event EventHandler? ScapesChanged;

    /// <summary>
    /// Gets the catalog, or <see langword="null"/> before <see cref="LoadAsync"/> or when the shipped looks are broken
    /// (the screens then keep the plain palette).
    /// </summary>
    LookCatalog? Catalog { get; }

    /// <summary>Gets the look showing now, or <see langword="null"/> before the first.</summary>
    LookDefinition? Current { get; }

    /// <summary>Gets where the player is, as far as the look is concerned.</summary>
    LookContext Context { get; }

    /// <summary>
    /// Reads the catalog and the stored scape choices, then applies the look of the current context (the menus at
    /// start-up). A broken catalog or unreadable settings are logged, never thrown. A stored choice the family can pick
    /// only at times (a seasonal scape, a world not reached yet) is kept for when it can.
    /// </summary>
    /// <returns>A task that completes once the look is applied.</returns>
    Task LoadAsync();

    /// <summary>
    /// Shows the look of a context. A round's scape is settled when the player starts a style's rounds: showing the same
    /// round context again (its results, Play Again) keeps it, so a season that ends mid-round doesn't re-skin it.
    /// </summary>
    /// <param name="context">The context.</param>
    void Show(LookContext context);

    /// <summary>
    /// Loads the look a context would show, ahead of it, so showing it then loads nothing: a Play card pre-loads its
    /// round's look as it is pressed. A look already loaded is left alone, and a pre-load another replaces, or that is
    /// never shown, is freed.
    /// </summary>
    /// <param name="context">The context about to show.</param>
    void Preload(LookContext context);

    /// <summary>
    /// Gets the scapes a play style's family is offered today: its year-round scapes by name, then (Casual) the seasonal
    /// scapes offered today, then (Casual) the look of every Arcade world reached, in world order.
    /// </summary>
    /// <param name="family">The scape family.</param>
    /// <returns>The scapes; empty without a catalog.</returns>
    IReadOnlyList<LookDefinition> ScapesFor(ScapeFamily family);

    /// <summary>
    /// Gets the scape a family's rounds show today: the player's choice while it is offered, otherwise the seasonal
    /// scape in season (Casual), otherwise the family's default.
    /// </summary>
    /// <param name="family">The scape family.</param>
    /// <returns>The scape, or <see langword="null"/> without a catalog.</returns>
    LookDefinition? ScapeFor(ScapeFamily family);

    /// <summary>
    /// Chooses a family's scape: applies it at once when a round of that family is showing, then saves it.
    /// </summary>
    /// <param name="family">The scape family.</param>
    /// <param name="lookId">The scape's id.</param>
    /// <returns>A task that completes once the choice is saved.</returns>
    /// <exception cref="ArgumentException">The look is not a scape the family is offered today.</exception>
    Task ChooseScapeAsync(ScapeFamily family, string lookId);

    /// <summary>
    /// Decodes a scape's thumbnail for the scape picker.
    /// </summary>
    /// <param name="look">A scape or world look.</param>
    /// <returns>The thumbnail, which the caller owns; <see langword="null"/> (logged) when it cannot be read.</returns>
    IImage? LoadThumbnail(LookDefinition look);
}
