// <copyright file="ArcadeCatalog.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

using System.Text.Json;
using Baffleword.Core.Arcade.Json;

/// <summary>
/// The Arcade's content as data: the worlds in order (each with its unlock threshold and its Level Run levels), the
/// Endless rules, the tuning numbers and the economy (coins, the bank, the shop and the consumables), read from the
/// embedded <c>arcade.json</c> and validated when it loads. Tuning a level, the combo or Fever, a price, or adding a
/// world's levels, is a data change.
/// </summary>
public sealed class ArcadeCatalog
{
    /// <summary>The manifest resource name of the shipped catalog.</summary>
    public const string ResourceName = "Baffleword.Core.Arcade.arcade.json";

    /// <summary>The catalog format this build reads.</summary>
    public const int SchemaVersion = 1;

    private static readonly Lazy<ArcadeCatalog> _default = new(() => LoadEmbedded(ModifierCatalog.Default));

    private readonly Dictionary<string, ArcadeWorld> _byId;

    /// <summary>
    /// Initializes a new instance of the <see cref="ArcadeCatalog"/> class.
    /// </summary>
    /// <param name="worlds">The worlds; they are kept in world order.</param>
    /// <param name="endless">The Endless rules.</param>
    /// <param name="tuning">The tuning numbers.</param>
    /// <param name="economy">The economy.</param>
    /// <exception cref="ArgumentException">Two worlds share an id.</exception>
    public ArcadeCatalog(IEnumerable<ArcadeWorld> worlds, EndlessDefinition endless, ArcadeTuning tuning, ArcadeEconomy economy)
    {
        ArgumentNullException.ThrowIfNull(worlds);
        ArgumentNullException.ThrowIfNull(endless);
        ArgumentNullException.ThrowIfNull(tuning);
        ArgumentNullException.ThrowIfNull(economy);
        Worlds = [.. worlds.OrderBy(world => world.Order)];
        Endless = endless;
        Tuning = tuning;
        Economy = economy;
        string? duplicate = Worlds.GroupBy(world => world.Id, StringComparer.Ordinal).FirstOrDefault(group => group.Count() > 1)?.Key;
        if (duplicate is not null)
        {
            throw new ArgumentException($"Two worlds share the id '{duplicate}'.", nameof(worlds));
        }

        _byId = Worlds.ToDictionary(world => world.Id, StringComparer.Ordinal);
    }

    /// <summary>Gets the shipped catalog, loaded once from the embedded resource.</summary>
    public static ArcadeCatalog Default => _default.Value;

    /// <summary>Gets the worlds in world order.</summary>
    public IReadOnlyList<ArcadeWorld> Worlds { get; }

    /// <summary>Gets the Endless rules.</summary>
    public EndlessDefinition Endless { get; }

    /// <summary>Gets the tuning numbers every arcade session plays by.</summary>
    public ArcadeTuning Tuning { get; }

    /// <summary>Gets the economy: coins, the bank, the shop and the consumables.</summary>
    public ArcadeEconomy Economy { get; }

    /// <summary>
    /// Reads and validates a catalog from JSON.
    /// </summary>
    /// <param name="json">The catalog JSON.</param>
    /// <param name="modifiers">The modifiers its spawn tables may name.</param>
    /// <returns>The catalog.</returns>
    /// <exception cref="InvalidDataException">The JSON is malformed or breaks a catalog rule; the message lists every problem.</exception>
    public static ArcadeCatalog Parse(string json, ModifierCatalog modifiers)
    {
        ArgumentNullException.ThrowIfNull(json);
        ArgumentNullException.ThrowIfNull(modifiers);
        ArcadeCatalogDocument? document;
        try
        {
            document = JsonSerializer.Deserialize(json, ArcadeJsonContext.Default.ArcadeCatalogDocument);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("The arcade catalog is not valid JSON: " + ex.Message, ex);
        }

        if (document is null)
        {
            throw new InvalidDataException("The arcade catalog is empty.");
        }

        List<string> problems = [];
        (List<ArcadeWorld> worlds, EndlessDefinition endless, ArcadeTuning tuning) = ArcadeCatalogReader.Read(document, modifiers, problems);
        ArcadeEconomy economy = ArcadeEconomyReader.Read(document.Economy, problems);
        if (problems.Count > 0)
        {
            throw new InvalidDataException("Invalid arcade catalog:" + Environment.NewLine + string.Join(Environment.NewLine, problems));
        }

        return new ArcadeCatalog(worlds, endless, tuning, economy);
    }

    /// <summary>
    /// Gets a level's number across the whole Level Run, as the Climber achievements count it: the levels of every
    /// world before its own, then its number in its world (Verdant Meadow's levels are 1 to 10).
    /// </summary>
    /// <param name="worldId">The level's world.</param>
    /// <param name="level">The level's number in its world, from 1.</param>
    /// <returns>The level's arcade number.</returns>
    /// <exception cref="KeyNotFoundException">The catalog has no world with that id.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The world has no level with that number.</exception>
    public int ArcadeLevelNumber(string worldId, int level)
    {
        ArcadeWorld world = GetWorld(worldId);
        ArgumentOutOfRangeException.ThrowIfLessThan(level, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(level, world.Levels.Count);
        return Worlds.TakeWhile(earlier => !ReferenceEquals(earlier, world)).Sum(earlier => earlier.Levels.Count) + level;
    }

    /// <summary>
    /// Finds a world by id.
    /// </summary>
    /// <param name="id">The world's id.</param>
    /// <param name="world">The world, when found.</param>
    /// <returns><see langword="true"/> when the catalog has the world.</returns>
    public bool TryGetWorld(string? id, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out ArcadeWorld? world)
    {
        if (id is not null && _byId.TryGetValue(id, out ArcadeWorld? found))
        {
            world = found;
            return true;
        }

        world = null;
        return false;
    }

    /// <summary>
    /// Gets a world by id.
    /// </summary>
    /// <param name="id">The world's id.</param>
    /// <returns>The world.</returns>
    /// <exception cref="KeyNotFoundException">The catalog has no world with that id.</exception>
    public ArcadeWorld GetWorld(string id) =>
        TryGetWorld(id, out ArcadeWorld? world) ? world : throw new KeyNotFoundException($"No Arcade world has the id '{id}'.");

    private static ArcadeCatalog LoadEmbedded(ModifierCatalog modifiers)
    {
        using Stream stream = typeof(ArcadeCatalog).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidDataException($"The embedded arcade catalog '{ResourceName}' is missing.");
        using var reader = new StreamReader(stream);
        return Parse(reader.ReadToEnd(), modifiers);
    }
}
