// <copyright file="VariantRules.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Setup;

/// <summary>
/// The rules for the display variants, <see cref="GameVariants.Numbers"/> and <see cref="GameVariants.Cipher"/>. They
/// change what the player sees on the tiles and nothing else: the board, the timer, the word rules and the scoring stay
/// those of the play style.
/// </summary>
/// <remarks>
/// A round shows its letters one way, so Numbers and Cipher are never combined. Tournament rounds (fresh boards and
/// board codes) and Custom rounds offer them; Casual, Daily and Practice rounds are always played with letters.
/// </remarks>
public static class VariantRules
{
    /// <summary>
    /// The display variants: the flags that change how the letters are shown.
    /// </summary>
    public const GameVariants DisplayVariants = GameVariants.Numbers | GameVariants.Cipher;

    /// <summary>
    /// The reason a setup with both display variants is refused.
    /// </summary>
    public const string CombinedVariantsProblem =
        "Numbers and Cipher can't be combined: letters show as numbers or as symbols. Pick one.";

    /// <summary>
    /// Gets the display variant within a set of variants: <see cref="GameVariants.Numbers"/>,
    /// <see cref="GameVariants.Cipher"/>, or <see cref="GameVariants.None"/> for plain letters. A combination that
    /// <see cref="Check"/> refuses returns both flags.
    /// </summary>
    /// <param name="variants">The variants.</param>
    /// <returns>The display variant flags.</returns>
    public static GameVariants DisplayVariantOf(GameVariants variants) => variants & DisplayVariants;

    /// <summary>
    /// Gets a value indicating whether a play style offers the display variants: Tournament and Custom do.
    /// </summary>
    /// <param name="style">The play style.</param>
    /// <returns><see langword="true"/> for Tournament and Custom.</returns>
    public static bool AllowsDisplayVariants(PlayStyle style) => style is PlayStyle.Tournament or PlayStyle.Custom;

    /// <summary>
    /// Checks the variants of a setup against the display-variant rules.
    /// </summary>
    /// <param name="style">The play style.</param>
    /// <param name="variants">The variants.</param>
    /// <returns><see langword="null"/> when the variants are allowed; otherwise the reason they are not.</returns>
    public static string? Check(PlayStyle style, GameVariants variants)
    {
        GameVariants display = DisplayVariantOf(variants);
        if (display == DisplayVariants)
        {
            return CombinedVariantsProblem;
        }

        if (display == GameVariants.None || AllowsDisplayVariants(style))
        {
            return null;
        }

        string name = display == GameVariants.Numbers ? "Numbers" : "Cipher";
        return style switch
        {
            PlayStyle.Casual => $"A Casual round is played with letters, so it can't use {name}. Choose Custom with no timer for an untimed {name} round.",
            PlayStyle.Daily => $"A Daily is played with letters, the same for everyone, so it can't use {name}.",
            PlayStyle.Practice => $"A Practice replays a Daily, which is played with letters, so it can't use {name}.",
            _ => $"{style} rounds can't use {name}: Numbers and Cipher are for Tournament and Custom rounds.",
        };
    }

    /// <summary>
    /// Gets the display name of a display variant: "Numbers", "Cipher", or an empty string for plain letters.
    /// </summary>
    /// <param name="variants">The variants; only the display variant is read.</param>
    /// <returns>The name.</returns>
    public static string NameOf(GameVariants variants) => DisplayVariantOf(variants) switch
    {
        GameVariants.Numbers => "Numbers",
        GameVariants.Cipher => "Cipher",
        _ => string.Empty,
    };
}
