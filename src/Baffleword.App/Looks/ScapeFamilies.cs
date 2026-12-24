// <copyright file="ScapeFamilies.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Looks;

using Baffleword.Core.Setup;

/// <summary>
/// Maps play styles to the scape family whose choice dresses their rounds, and says which families take the seasonal
/// scapes and the Arcade's worlds: Casual (with Custom) only, so Tournament stays focused and the Daily keeps its own
/// scene.
/// </summary>
public static class ScapeFamilies
{
    /// <summary>
    /// Gets every scape family, in the order the Play hub shows their pickers.
    /// </summary>
    public static IReadOnlyList<ScapeFamily> All { get; } = [ScapeFamily.Tournament, ScapeFamily.Casual, ScapeFamily.Daily];

    /// <summary>
    /// Gets the scape family of a play style.
    /// </summary>
    /// <param name="style">The play style.</param>
    /// <returns>The family whose scape the style's rounds use.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The style is <see cref="PlayStyle.Arcade"/>, whose rounds show their world's look, or is not a defined style.
    /// </exception>
    public static ScapeFamily Of(PlayStyle style) => style switch
    {
        PlayStyle.Tournament => ScapeFamily.Tournament,
        PlayStyle.Casual or PlayStyle.Custom => ScapeFamily.Casual,
        PlayStyle.Daily or PlayStyle.Practice => ScapeFamily.Daily,
        _ => throw new ArgumentOutOfRangeException(nameof(style), style, "An Arcade round shows its world's look, not a scape."),
    };

    /// <summary>
    /// Gets whether a family is offered the seasonal scapes (see <see cref="SeasonalCalendar"/>): Casual and Custom
    /// only.
    /// </summary>
    /// <param name="family">The family.</param>
    /// <returns><see langword="true"/> for Casual.</returns>
    public static bool TakesSeasons(ScapeFamily family) => family == ScapeFamily.Casual;

    /// <summary>
    /// Gets whether a family is offered the scene of every Arcade world the player has reached: Casual and Custom only.
    /// </summary>
    /// <param name="family">The family.</param>
    /// <returns><see langword="true"/> for Casual.</returns>
    public static bool TakesWorlds(ScapeFamily family) => family == ScapeFamily.Casual;
}
