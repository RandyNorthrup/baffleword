// <copyright file="WeatherKinds.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// The weather's names as catalogs and intro cards write them.
/// </summary>
public static class WeatherKinds
{
    private const string SourcePrefix = "weather:";

    private static readonly Dictionary<string, WeatherKind> _byId = new(StringComparer.Ordinal)
    {
        ["golden-hour"] = WeatherKind.GoldenHour,
        ["blizzard"] = WeatherKind.Blizzard,
        ["eruption"] = WeatherKind.Eruption,
        ["thunderstorm"] = WeatherKind.Thunderstorm,
        ["wind-gust"] = WeatherKind.WindGust,
        ["flood"] = WeatherKind.Flood,
        ["sandstorm"] = WeatherKind.Sandstorm,
        ["overclock"] = WeatherKind.Overclock,
        ["eclipse"] = WeatherKind.Eclipse,
        ["meteor-shower"] = WeatherKind.MeteorShower,
        ["power-surge"] = WeatherKind.PowerSurge,
        ["monsoon"] = WeatherKind.Monsoon,
        ["riptide"] = WeatherKind.Riptide,
        ["fireworks"] = WeatherKind.Fireworks,
        ["earthquake"] = WeatherKind.Earthquake,
        ["tornado"] = WeatherKind.Tornado,
        ["heatwave"] = WeatherKind.Heatwave,
        ["aurora"] = WeatherKind.Aurora,
        ["rainbow"] = WeatherKind.Rainbow,
        ["board-turn"] = WeatherKind.BoardTurn,
    };

    /// <summary>Gets every weather's id, in the order <see cref="WeatherKind"/> lists them.</summary>
    public static IReadOnlyList<string> Ids { get; } = ["golden-hour", "blizzard", "eruption", "thunderstorm", "wind-gust", "flood", "board-turn", "sandstorm", "overclock", "eclipse", "meteor-shower", "power-surge", "monsoon", "riptide", "fireworks", "earthquake", "tornado", "heatwave", "aurora", "rainbow"];

    /// <summary>
    /// Gets a weather's id, as catalogs write it (and its intro card is named).
    /// </summary>
    /// <param name="kind">The weather.</param>
    /// <returns>Its id, such as <c>golden-hour</c>.</returns>
    public static string IdOf(WeatherKind kind) => Ids[(int)kind];

    /// <summary>
    /// Finds a weather by its id.
    /// </summary>
    /// <param name="id">The id.</param>
    /// <param name="kind">The weather, when found.</param>
    /// <returns>Whether the id names a weather.</returns>
    public static bool TryParse(string? id, out WeatherKind kind) => _byId.TryGetValue(id ?? string.Empty, out kind);

    /// <summary>
    /// Gets the source id the session gives the board changes an event makes, in place of a modifier's id:
    /// <c>weather:</c> and the event's id.
    /// </summary>
    /// <param name="kind">The event.</param>
    /// <returns>The source id, such as <c>weather:eruption</c>.</returns>
    public static string SourceOf(WeatherKind kind) => SourcePrefix + IdOf(kind);

    /// <summary>
    /// Finds the event a board change's source id names (<see cref="SourceOf"/>).
    /// </summary>
    /// <param name="source">The source id, such as <c>weather:eruption</c>.</param>
    /// <param name="kind">The event, when found.</param>
    /// <returns>Whether the source is an event's.</returns>
    public static bool TryParseSource(string? source, out WeatherKind kind)
    {
        kind = default;
        return source is not null && source.StartsWith(SourcePrefix, StringComparison.Ordinal) && TryParse(source[SourcePrefix.Length..], out kind);
    }
}
