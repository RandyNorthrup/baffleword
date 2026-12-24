// <copyright file="LookCatalogLoader.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Looks;

using System.Collections.Frozen;
using System.IO;
using Baffleword.Fx.Engine;

/// <summary>
/// Reads and validates the look catalog: one folder per look under <c>Assets/Looks</c>, each with a
/// <see cref="FileName"/> and its images. Every problem is collected, and a broken catalog fails with all of them
/// (<see cref="LookCatalogException"/>): a missing frame, color token, variant or scene; a missing, unreadable or
/// misshapen image; 9-slice insets that do not fit their image; a missing menu look or default scape.
/// </summary>
public sealed class LookCatalogLoader
{
    /// <summary>The file that describes a look, in its folder.</summary>
    public const string FileName = "look.json";

    /// <summary>The look.json format this game reads.</summary>
    public const int SchemaVersion = 1;

    private readonly FrozenSet<string> _ambientPresets;
    private readonly FrozenSet<string> _titleEffects;

    /// <summary>
    /// Initializes a new instance of the <see cref="LookCatalogLoader"/> class that knows the shipped ambient presets and
    /// title prop effects.
    /// </summary>
    public LookCatalogLoader()
        : this(AmbientPresets.Ids, TitlePresets.Ids)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="LookCatalogLoader"/> class.
    /// </summary>
    /// <param name="ambientPresetIds">The ambient presets a look may name.</param>
    /// <param name="titleEffectIds">The effects presets a title prop may name.</param>
    public LookCatalogLoader(IEnumerable<string> ambientPresetIds, IEnumerable<string> titleEffectIds)
    {
        ArgumentNullException.ThrowIfNull(ambientPresetIds);
        ArgumentNullException.ThrowIfNull(titleEffectIds);
        _ambientPresets = ambientPresetIds.ToFrozenSet(StringComparer.Ordinal);
        _titleEffects = titleEffectIds.ToFrozenSet(StringComparer.Ordinal);
    }

    /// <summary>
    /// Gets the shipped looks folder: <c>Assets/Looks</c> next to the game.
    /// </summary>
    public static string ShippedFolder => Path.Combine(AppContext.BaseDirectory, "Assets", "Looks");

    /// <summary>
    /// Reads and validates every look under a folder.
    /// </summary>
    /// <param name="root">The looks folder.</param>
    /// <returns>The catalog.</returns>
    /// <exception cref="LookCatalogException">The folder or a look is broken; the message lists every problem.</exception>
    public LookCatalog Load(string root)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        if (!Directory.Exists(root))
        {
            throw new LookCatalogException($"The looks folder '{root}' does not exist.");
        }

        List<string> problems = [];
        List<LookDefinition> looks = [];
        foreach (string folder in Directory.EnumerateDirectories(root).Order(StringComparer.Ordinal))
        {
            LookDefinition? look = new LookReader(folder, _ambientPresets, _titleEffects, problems).Read();
            if (look is not null)
            {
                looks.Add(look);
            }
        }

        problems.AddRange(CheckCatalog(looks));
        if (problems.Count > 0)
        {
            throw new LookCatalogException(problems);
        }

        return new LookCatalog(looks);
    }

    /// <summary>
    /// Reads and validates one look.
    /// </summary>
    /// <param name="folder">The look's folder.</param>
    /// <returns>The look.</returns>
    /// <exception cref="LookCatalogException">The look is broken; the message lists every problem.</exception>
    public LookDefinition ReadLook(string folder)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);
        List<string> problems = [];
        LookDefinition? look = new LookReader(folder, _ambientPresets, _titleEffects, problems).Read();
        return look is not null && problems.Count == 0 ? look : throw new LookCatalogException(problems);
    }

    /// <summary>
    /// Checks the catalog as a whole: unique ids, the menu look, and for every scape family at least one year-round
    /// scape and exactly one default among them (a seasonal scape is no family's fixed default: its season makes it
    /// the default in its window).
    /// </summary>
    /// <param name="looks">The looks.</param>
    /// <returns>Every problem found.</returns>
    internal static List<string> CheckCatalog(IReadOnlyList<LookDefinition> looks)
    {
        List<string> problems = [];
        foreach (IGrouping<string, LookDefinition> twins in looks.GroupBy(look => look.Id, StringComparer.OrdinalIgnoreCase).Where(group => group.Count() > 1))
        {
            problems.Add($"Looks {string.Join(" and ", twins.Select(look => $"'{look.Id}'"))} share an id.");
        }

        LookDefinition? menu = looks.FirstOrDefault(look => string.Equals(look.Id, LookCatalog.MenuLookId, StringComparison.Ordinal));
        if (menu is null)
        {
            problems.Add($"The catalog has no menu look: the menus need the '{LookCatalog.MenuLookId}' look.");
        }
        else if (menu.Kind != LookKind.Menu)
        {
            problems.Add($"Look '{LookCatalog.MenuLookId}' must be a menu look, not a {LookNames.Of(menu.Kind)} look.");
        }

        foreach (ScapeFamily family in ScapeFamilies.All)
        {
            List<LookDefinition> scapes = [.. looks.Where(look => LookCatalog.IsYearRoundScapeFor(family, look))];
            List<LookDefinition> defaults = [.. scapes.Where(look => look.DefaultFor.Contains(family))];
            if (scapes.Count == 0)
            {
                problems.Add($"No scape can be picked for {LookNames.Of(family)} rounds.");
            }
            else if (defaults.Count == 0)
            {
                problems.Add($"No scape is the default for {LookNames.Of(family)} rounds.");
            }
            else if (defaults.Count > 1)
            {
                problems.Add($"{LookNames.Of(family)} rounds have {defaults.Count} default scapes ({string.Join(", ", defaults.Select(look => $"'{look.Id}'"))}); there must be exactly one.");
            }
        }

        return problems;
    }
}
