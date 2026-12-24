// <copyright file="LookCatalog.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Looks;

using System.Collections.Frozen;

/// <summary>
/// Every look the game ships, validated (see <see cref="LookCatalogLoader"/>): the menu look, the Arcade worlds, and
/// the scapes each play style can pick, with one default scape per style.
/// </summary>
public sealed class LookCatalog
{
    /// <summary>The id of the menu look: the game-night tabletop.</summary>
    public const string MenuLookId = "tabletop";

    private readonly FrozenDictionary<string, LookDefinition> _byId;

    /// <summary>
    /// Initializes a new instance of the <see cref="LookCatalog"/> class.
    /// </summary>
    /// <param name="looks">The looks, already validated as a whole.</param>
    /// <exception cref="LookCatalogException">The menu look or a play style's default scape is missing.</exception>
    public LookCatalog(IEnumerable<LookDefinition> looks)
    {
        ArgumentNullException.ThrowIfNull(looks);
        Looks = [.. looks.OrderBy(look => look.Kind).ThenBy(look => look.Id, StringComparer.Ordinal)];
        List<string> problems = LookCatalogLoader.CheckCatalog(Looks);
        if (problems.Count > 0)
        {
            throw new LookCatalogException(problems);
        }

        _byId = Looks.ToFrozenDictionary(look => look.Id, StringComparer.Ordinal);
        MenuLook = _byId[MenuLookId];
    }

    /// <summary>Gets every look: the menu look, then the worlds, then the scapes, each by id.</summary>
    public IReadOnlyList<LookDefinition> Looks { get; }

    /// <summary>Gets the menu look.</summary>
    public LookDefinition MenuLook { get; }

    /// <summary>
    /// Gets whether a look is one of a play style's family's scapes: a scape that lists the family among its styles,
    /// seasonal or not. When a seasonal scape is offered is the look service's to decide, from the season's window
    /// (<see cref="SeasonalCalendar"/>) and the family (<see cref="ScapeFamilies.TakesSeasons"/>).
    /// </summary>
    /// <param name="family">The scape family.</param>
    /// <param name="look">The look.</param>
    /// <returns><see langword="true"/> when the look is one of the family's scapes.</returns>
    public static bool IsScapeFor(ScapeFamily family, LookDefinition look)
    {
        ArgumentNullException.ThrowIfNull(look);
        return look.Kind == LookKind.Scape && look.Styles.Contains(family);
    }

    /// <summary>
    /// Gets whether a look is one of a family's year-round scapes: one of its scapes that names no season.
    /// </summary>
    /// <param name="family">The scape family.</param>
    /// <param name="look">The look.</param>
    /// <returns><see langword="true"/> when the family may pick the look on any date.</returns>
    public static bool IsYearRoundScapeFor(ScapeFamily family, LookDefinition look) => IsScapeFor(family, look) && look.Season is null;

    /// <summary>
    /// Finds a look by id.
    /// </summary>
    /// <param name="id">The id.</param>
    /// <param name="look">The look when found.</param>
    /// <returns><see langword="true"/> when the catalog has the look.</returns>
    public bool TryGet(string id, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out LookDefinition? look) =>
        _byId.TryGetValue(id, out look);

    /// <summary>
    /// Gets a play style's family's scapes (see <see cref="IsScapeFor"/>): the year-round ones by name, then the
    /// seasonal ones by name.
    /// </summary>
    /// <param name="family">The scape family.</param>
    /// <returns>The scapes.</returns>
    public IReadOnlyList<LookDefinition> ScapesFor(ScapeFamily family) =>
        [.. Looks.Where(look => IsScapeFor(family, look)).OrderBy(look => look.Season is not null).ThenBy(look => look.Name, StringComparer.CurrentCulture)];

    /// <summary>
    /// Gets a family's default scape: the year-round scape that names the family as its default.
    /// </summary>
    /// <param name="family">The scape family.</param>
    /// <returns>The default scape.</returns>
    public LookDefinition DefaultScape(ScapeFamily family) =>
        Looks.Single(look => IsYearRoundScapeFor(family, look) && look.DefaultFor.Contains(family));
}
