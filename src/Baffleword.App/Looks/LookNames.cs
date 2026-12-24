// <copyright file="LookNames.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Looks;

using System.Collections.Frozen;

/// <summary>
/// The names look.json uses: camel case for frames, rooms, the states of a frame and seasons (<c>buttonPrimary</c>,
/// <c>highScores</c>, <c>pressed</c>, <c>marigoldNight</c>), lower case for kinds, variants, fills, particle motions
/// and colourways, and the play style's own name for scape families (<c>Tournament</c>).
/// </summary>
public static class LookNames
{
    private static readonly FrozenDictionary<string, LookFrameSlot> _slots = Map<LookFrameSlot>(CamelCase);
    private static readonly FrozenDictionary<string, LookRoom> _rooms = Map<LookRoom>(CamelCase);
    private static readonly FrozenDictionary<string, FrameStateImage> _states = Map<FrameStateImage>(CamelCase);
    private static readonly FrozenDictionary<string, LookVariant> _variants = Map<LookVariant>(LowerCase);
    private static readonly FrozenDictionary<string, LookKind> _kinds = Map<LookKind>(LowerCase);
    private static readonly FrozenDictionary<string, FrameFill> _fills = Map<FrameFill>(LowerCase);
    private static readonly FrozenDictionary<string, ScapeFamily> _families = Map<ScapeFamily>(name => name);
    private static readonly FrozenDictionary<string, TitleMotion> _motions = Map<TitleMotion>(LowerCase);
    private static readonly FrozenDictionary<string, Fx.Engine.FxParticleMotion> _particleMotions = Map<Fx.Engine.FxParticleMotion>(LowerCase);
    private static readonly FrozenDictionary<string, CelebrationColourway> _colourways = Map<CelebrationColourway>(LowerCase);
    private static readonly FrozenDictionary<string, LookSeason> _seasons = Map<LookSeason>(CamelCase);

    /// <summary>
    /// Gets the look.json name of a frame slot.
    /// </summary>
    /// <param name="slot">The slot.</param>
    /// <returns>The name, for example <c>buttonPrimary</c>.</returns>
    public static string Of(LookFrameSlot slot) => CamelCase(slot.ToString());

    /// <summary>
    /// Gets the look.json name of a room.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <returns>The name, for example <c>highScores</c>.</returns>
    public static string Of(LookRoom room) => CamelCase(room.ToString());

    /// <summary>
    /// Gets the look.json name of a state's art.
    /// </summary>
    /// <param name="state">The state.</param>
    /// <returns>The name, for example <c>pressed</c>.</returns>
    public static string Of(FrameStateImage state) => CamelCase(state.ToString());

    /// <summary>
    /// Gets the look.json name of a theme variant.
    /// </summary>
    /// <param name="variant">The variant.</param>
    /// <returns>The name, for example <c>dark</c>.</returns>
    public static string Of(LookVariant variant) => LowerCase(variant.ToString());

    /// <summary>
    /// Gets the look.json name of a look kind.
    /// </summary>
    /// <param name="kind">The kind.</param>
    /// <returns>The name, for example <c>scape</c>.</returns>
    public static string Of(LookKind kind) => LowerCase(kind.ToString());

    /// <summary>
    /// Gets the look.json name of a fill.
    /// </summary>
    /// <param name="fill">The fill.</param>
    /// <returns>The name, for example <c>tile</c>.</returns>
    public static string Of(FrameFill fill) => LowerCase(fill.ToString());

    /// <summary>
    /// Gets the look.json name of a scape family: the play style's name.
    /// </summary>
    /// <param name="family">The family.</param>
    /// <returns>The name, for example <c>Daily</c>.</returns>
    public static string Of(ScapeFamily family) => family.ToString();

    /// <summary>
    /// Gets the look.json name of a season.
    /// </summary>
    /// <param name="season">The season.</param>
    /// <returns>The name, for example <c>marigoldNight</c>.</returns>
    public static string Of(LookSeason season) => CamelCase(season.ToString());

    /// <summary>Reads a frame slot's name.</summary>
    /// <param name="name">The name.</param>
    /// <param name="slot">The slot.</param>
    /// <returns><see langword="true"/> when the name is a frame slot.</returns>
    public static bool TryParse(string name, out LookFrameSlot slot) => _slots.TryGetValue(name, out slot);

    /// <summary>Reads a room's name.</summary>
    /// <param name="name">The name.</param>
    /// <param name="room">The room.</param>
    /// <returns><see langword="true"/> when the name is a room.</returns>
    public static bool TryParse(string name, out LookRoom room) => _rooms.TryGetValue(name, out room);

    /// <summary>Reads a state's name.</summary>
    /// <param name="name">The name.</param>
    /// <param name="state">The state.</param>
    /// <returns><see langword="true"/> when the name is a state with art.</returns>
    public static bool TryParse(string name, out FrameStateImage state) => _states.TryGetValue(name, out state);

    /// <summary>Reads a variant's name.</summary>
    /// <param name="name">The name.</param>
    /// <param name="variant">The variant.</param>
    /// <returns><see langword="true"/> when the name is a theme variant.</returns>
    public static bool TryParse(string name, out LookVariant variant) => _variants.TryGetValue(name, out variant);

    /// <summary>Reads a kind's name.</summary>
    /// <param name="name">The name.</param>
    /// <param name="kind">The kind.</param>
    /// <returns><see langword="true"/> when the name is a look kind.</returns>
    public static bool TryParse(string name, out LookKind kind) => _kinds.TryGetValue(name, out kind);

    /// <summary>Reads a fill's name.</summary>
    /// <param name="name">The name.</param>
    /// <param name="fill">The fill.</param>
    /// <returns><see langword="true"/> when the name is a fill.</returns>
    public static bool TryParse(string name, out FrameFill fill) => _fills.TryGetValue(name, out fill);

    /// <summary>Reads a scape family's name.</summary>
    /// <param name="name">The name.</param>
    /// <param name="family">The family.</param>
    /// <returns><see langword="true"/> when the name is a play style with a scape choice.</returns>
    public static bool TryParse(string name, out ScapeFamily family) => _families.TryGetValue(name, out family);

    /// <summary>Reads a title prop motion's name.</summary>
    /// <param name="name">The name, for example <c>sway</c>.</param>
    /// <param name="motion">The motion.</param>
    /// <returns><see langword="true"/> when the name is a motion.</returns>
    public static bool TryParse(string name, out TitleMotion motion) => _motions.TryGetValue(name, out motion);

    /// <summary>Reads a particle motion's name.</summary>
    /// <param name="name">The name, for example <c>fall</c>.</param>
    /// <param name="motion">The motion.</param>
    /// <returns><see langword="true"/> when the name is a particle motion.</returns>
    public static bool TryParse(string name, out Fx.Engine.FxParticleMotion motion) => _particleMotions.TryGetValue(name, out motion);

    /// <summary>Reads a celebration colourway's name.</summary>
    /// <param name="name">The name, for example <c>crimson</c>.</param>
    /// <param name="colourway">The colourway.</param>
    /// <returns><see langword="true"/> when the name is a colourway.</returns>
    public static bool TryParse(string name, out CelebrationColourway colourway) => _colourways.TryGetValue(name, out colourway);

    /// <summary>Reads a season's name.</summary>
    /// <param name="name">The name, for example <c>carnival</c>.</param>
    /// <param name="season">The season.</param>
    /// <returns><see langword="true"/> when the name is a season.</returns>
    public static bool TryParse(string name, out LookSeason season) => _seasons.TryGetValue(name, out season);

    /// <summary>
    /// Lists the names of an enumeration as look.json writes them, for messages.
    /// </summary>
    /// <typeparam name="T">The enumeration.</typeparam>
    /// <returns>The names, comma separated.</returns>
    public static string List<T>()
        where T : struct, Enum => string.Join(", ", Enum.GetValues<T>().Select(value => value switch
        {
            LookFrameSlot slot => Of(slot),
            LookRoom room => Of(room),
            FrameStateImage state => Of(state),
            LookVariant variant => Of(variant),
            ScapeFamily family => Of(family),
            LookSeason season => Of(season),
            _ => LowerCase(value.ToString()),
        }));

    private static string CamelCase(string name) => char.ToLowerInvariant(name[0]) + name[1..];

    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Globalization",
        "CA1308:Normalize strings to uppercase",
        Justification = "look.json spells kinds, variants and fills in lower case; the names are ASCII enum names, never user text.")]
    private static string LowerCase(string name) => name.ToLowerInvariant();

    private static FrozenDictionary<string, T> Map<T>(Func<string, string> naming)
        where T : struct, Enum =>
        Enum.GetValues<T>().ToFrozenDictionary(value => naming(value.ToString()), StringComparer.Ordinal);
}
