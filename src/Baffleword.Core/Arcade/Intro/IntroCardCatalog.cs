// <copyright file="IntroCardCatalog.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

using System.Globalization;
using System.Text.Json;
using Baffleword.Core.Arcade.Json;

/// <summary>
/// The intro cards (<c>intro-cards.json</c>, embedded): one per Arcade mechanic (a tile or a weather event), each read
/// and checked at load. A card's text may name a number from the tiles' or the weather's tuning, such as
/// <c>{clockSeconds}</c>, so the copy always says what the catalog plays by.
/// </summary>
public sealed class IntroCardCatalog
{
    /// <summary>The manifest resource name of the shipped cards.</summary>
    public const string ResourceName = "Baffleword.Core.Arcade.intro-cards.json";

    /// <summary>The card format this build reads.</summary>
    public const int SchemaVersion = 1;

    private static readonly Lazy<IntroCardCatalog> _default = new(() => LoadEmbedded(ArcadeTuning.Shipped));

    private readonly Dictionary<string, IntroCard> _byId;

    /// <summary>
    /// Initializes a new instance of the <see cref="IntroCardCatalog"/> class.
    /// </summary>
    /// <param name="cards">The cards; ids must be unique.</param>
    /// <exception cref="ArgumentException">Two cards share an id.</exception>
    public IntroCardCatalog(IEnumerable<IntroCard> cards)
    {
        ArgumentNullException.ThrowIfNull(cards);
        Cards = [.. cards];
        string? duplicate = Cards.GroupBy(card => card.Id, StringComparer.Ordinal).FirstOrDefault(group => group.Count() > 1)?.Key;
        if (duplicate is not null)
        {
            throw new ArgumentException($"Two intro cards share the id '{duplicate}'.", nameof(cards));
        }

        _byId = Cards.ToDictionary(card => card.Id, StringComparer.Ordinal);
    }

    /// <summary>Gets the shipped cards, with the shipped tuning's numbers.</summary>
    public static IntroCardCatalog Default => _default.Value;

    /// <summary>Gets every card, in the file's order.</summary>
    public IReadOnlyList<IntroCard> Cards { get; }

    /// <summary>
    /// Reads and checks cards from JSON.
    /// </summary>
    /// <param name="json">The cards' JSON.</param>
    /// <param name="tuning">The tuning whose tile and weather numbers the text may name.</param>
    /// <returns>The catalog.</returns>
    /// <exception cref="InvalidDataException">The JSON is malformed or a card is incomplete; the message lists every problem.</exception>
    public static IntroCardCatalog Parse(string json, ArcadeTuning tuning)
    {
        ArgumentNullException.ThrowIfNull(json);
        ArgumentNullException.ThrowIfNull(tuning);
        IntroCardDocument? document;
        try
        {
            document = JsonSerializer.Deserialize(json, IntroCardJsonContext.Default.IntroCardDocument);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("The intro cards are not valid JSON: " + ex.Message, ex);
        }

        List<string> problems = [];
        if (document is null || document.SchemaVersion != SchemaVersion)
        {
            problems.Add(string.Create(CultureInfo.InvariantCulture, $"The intro cards have schema version {document?.SchemaVersion}; this build reads version {SchemaVersion}."));
        }

        Dictionary<string, string> numbers = Numbers(tuning.Tiles, tuning.Weather);
        List<IntroCard> cards = [];
        foreach (IntroCardEntry entry in document?.Cards ?? [])
        {
            string where = $"Intro card '{entry.Id}'";
            if (string.IsNullOrWhiteSpace(entry.Id) || string.IsNullOrWhiteSpace(entry.Name) || string.IsNullOrWhiteSpace(entry.Does)
                || string.IsNullOrWhiteSpace(entry.Tip) || string.IsNullOrWhiteSpace(entry.Preview))
            {
                problems.Add($"{where} needs an id, a name, what it does, a tip and a preview.");
                continue;
            }

            cards.Add(new IntroCard(entry.Id, entry.Name, Fill(entry.Does, numbers, where, problems), Fill(entry.Tip, numbers, where, problems), entry.Preview, entry.Clue));
        }

        foreach (IGrouping<string, IntroCard> duplicate in cards.GroupBy(card => card.Id, StringComparer.Ordinal).Where(group => group.Count() > 1))
        {
            problems.Add($"Intro card '{duplicate.Key}' is listed twice.");
        }

        if (problems.Count > 0)
        {
            throw new InvalidDataException("Invalid intro cards:" + Environment.NewLine + string.Join(Environment.NewLine, problems));
        }

        return new IntroCardCatalog(cards);
    }

    /// <summary>
    /// Finds a card.
    /// </summary>
    /// <param name="id">The mechanic's id.</param>
    /// <param name="card">The card, when there is one.</param>
    /// <returns><see langword="true"/> when the catalog has a card for the id.</returns>
    public bool TryGet(string? id, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out IntroCard? card)
    {
        if (id is not null && _byId.TryGetValue(id, out IntroCard? found))
        {
            card = found;
            return true;
        }

        card = null;
        return false;
    }

    /// <summary>
    /// Gets the cards to show for mechanics the player may meet: those not seen yet, in the order given, each once.
    /// </summary>
    /// <param name="mechanics">The ids of the mechanics a level or wave can bring.</param>
    /// <param name="seen">The ids of the cards already seen.</param>
    /// <returns>The cards to show, in order.</returns>
    public IReadOnlyList<IntroCard> Unseen(IEnumerable<string> mechanics, IReadOnlySet<string> seen)
    {
        ArgumentNullException.ThrowIfNull(mechanics);
        ArgumentNullException.ThrowIfNull(seen);
        List<IntroCard> cards = [];
        foreach (string id in mechanics.Distinct(StringComparer.Ordinal))
        {
            if (!seen.Contains(id) && TryGet(id, out IntroCard? card))
            {
                cards.Add(card);
            }
        }

        return cards;
    }

    private static IntroCardCatalog LoadEmbedded(ArcadeTuning tuning)
    {
        using Stream stream = typeof(IntroCardCatalog).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"The embedded intro cards '{ResourceName}' are missing.");
        using var reader = new StreamReader(stream);
        IntroCardCatalog tiles = Parse(reader.ReadToEnd(), tuning);
        return new IntroCardCatalog([
            .. tiles.Cards,
            .. RoamingCreature.All.Select(creature =>
                new IntroCard("visit-" + creature.Id, creature.Name, creature.Does, creature.Tip, "icon:visit_" + creature.Id.Replace('-', '_')))
        ]);
    }

    private static Dictionary<string, string> Numbers(TileTuning tiles, WeatherTuning weather) => new(StringComparer.Ordinal)
    {
        ["clockSeconds"] = Seconds(tiles.ClockTime),
        ["coinTileCoins"] = Count(tiles.CoinTileCoins),
        ["gemFullBankCoins"] = Count(tiles.GemFullBankCoins),
        ["maximumIceLayers"] = Count(tiles.MaximumIceLayers),
        ["vineSpreadSeconds"] = Seconds(tiles.VineSpreadInterval),
        ["bombFuseSeconds"] = Seconds(tiles.BombFuse),
        ["bombDefusePoints"] = Count(tiles.BombDefusePoints),
        ["bombPenaltySeconds"] = Seconds(tiles.BombPenalty),
        ["lavaBurnSeconds"] = Seconds(tiles.LavaBurnInterval),
        ["burnSeconds"] = Seconds(tiles.BurnTime),
        ["lightningChargeSeconds"] = Seconds(tiles.LightningCharge),
        ["lightningChainPoints"] = Count(tiles.LightningChainPoints),
        ["stunSeconds"] = Seconds(tiles.StunTime),
        ["pearlSeconds"] = Seconds(tiles.PearlTime),
        ["drainWordLength"] = Count(tiles.DrainWordLength),
        ["goldenHourSeconds"] = Seconds(weather.GoldenHourTime),
        ["goldenHourCoinPercent"] = Count((int)Math.Round(weather.GoldenHourCoinChance * 100)),
        ["blizzardSeconds"] = Seconds(weather.BlizzardTime),
        ["blizzardFrostSeconds"] = Seconds(weather.BlizzardFrostInterval),
        ["eruptionSeconds"] = Seconds(weather.EruptionTime),
        ["eruptionBombs"] = Count(weather.EruptionBombs),
        ["thunderstormFewestStrikes"] = Count(weather.ThunderstormFewestStrikes),
        ["thunderstormMostStrikes"] = Count(weather.ThunderstormMostStrikes),
        ["floodRiseSeconds"] = Seconds(weather.FloodRiseInterval),
        ["announceSeconds"] = Seconds(weather.AnnounceLead),
        ["spinnerSeconds"] = Seconds(tiles.SpinnerInterval),
        ["fadeSeconds"] = Seconds(tiles.FadeTime),
        ["turnAnnounceSeconds"] = Seconds(weather.BoardTurnLead),
    };

    private static string Seconds(TimeSpan time) => time.TotalSeconds.ToString("0.#", CultureInfo.InvariantCulture);

    private static string Count(int count) => count.ToString(CultureInfo.InvariantCulture);

    private static string Fill(string text, Dictionary<string, string> numbers, string where, List<string> problems)
    {
        string filled = text;
        int open = filled.IndexOf('{', StringComparison.Ordinal);
        while (open >= 0)
        {
            int close = filled.IndexOf('}', open);
            if (close < 0)
            {
                problems.Add($"{where}: a '{{' has no closing '}}'.");
                break;
            }

            string name = filled[(open + 1)..close];
            if (!numbers.TryGetValue(name, out string? value))
            {
                problems.Add($"{where}: '{{{name}}}' names no tile number.");
                break;
            }

            filled = string.Concat(filled.AsSpan(0, open), value, filled.AsSpan(close + 1));
            open = filled.IndexOf('{', open + value.Length);
        }

        return filled;
    }
}
