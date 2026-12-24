// <copyright file="LookColorTokens.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Looks;

using System.Collections.Frozen;
using Avalonia.Media;

/// <summary>
/// The color tokens a look sets. Each token becomes the theme brush <c>&lt;Token&gt;Brush</c> while the look is
/// showing, so every screen's text and accents follow the look. The required tokens are the text and accent colors
/// every surface of the kit needs; the optional ones re-tint the plain surfaces (chips, tracks, word chips). A look
/// that sets its own <c>Surface</c> has the plain surfaces it leaves out mixed from the ones it sets
/// (<see cref="Complete"/>); a look without one keeps the app palette.
/// </summary>
public static class LookColorTokens
{
    /// <summary>The suffix that turns a token into its resource key.</summary>
    public const string BrushSuffix = "Brush";

    /// <summary>
    /// Gets the tokens every look must set in every variant it has.
    /// </summary>
    public static IReadOnlyList<string> Required { get; } =
    [
        "TextStrong",           // headings and key text on cards
        "TextBody",             // body text on cards
        "TextMuted",            // captions on cards
        "Primary",              // accent text on cards (scores, the current word)
        "OnPrimary",            // text on the primary button and on selected tabs and chips
        "OnSecondary",          // text on secondary buttons and unselected tabs and chips
        "OnDanger",             // text on the danger button
        "OnPanel",              // text on felt panels
        "OnPanelMuted",         // captions on felt panels
        "Success",              // points and good news on cards
        "Error",                // errors on cards
        "GoldText",             // gold-toned text on cards
        "TileText",             // tile letters
        "TileTextHalo",         // the outline that keeps a tile letter clear of the trail
        "SelectedTileText",     // letters on the traced path
        "SelectedTileTextHalo", // their outline
        "HeadingFillTop",       // the heading gradient's top
        "HeadingFillBottom",    // the heading gradient's bottom
        "HeadingOutline",       // the heading outline
        "HeadingShadow",        // the heading's drop shadow
        "FocusRing",            // the outer ring of the keyboard focus
        "FocusRingInner",       // its inner ring
    ];

    /// <summary>
    /// Gets the tokens a look may set to re-tint plain surfaces, without which the app palette applies, and to color
    /// the word trail (<see cref="Trail"/>), without which the trail keeps its own colors.
    /// </summary>
    public static IReadOnlyList<string> Optional { get; } =
    [
        "Surface", "SurfaceHover", "SurfacePressed", "SurfaceMuted", "LockedCard", "CardBorder", "Outline", "AccentSubtle",
        "AccentFaint", "PrimaryHover", "PrimaryShade", "Gold", "OnGold", "ErrorSurface", "Tile", "Scrim",
        "TrailOutline", "TrailGlow", "TrailBody", "TrailCore",
    ];

    /// <summary>
    /// Gets the tokens that color the word trail, in the order of <see cref="Fx.Engine.FxTrailColors"/>: its dark
    /// under-stroke, its glow, its body and its core. A look sets all four or none.
    /// </summary>
    public static IReadOnlyList<string> Trail { get; } = ["TrailOutline", "TrailGlow", "TrailBody", "TrailCore"];

    /// <summary>
    /// Gets every token a look may set.
    /// </summary>
    public static FrozenSet<string> Known { get; } = Required.Concat(Optional).ToFrozenSet(StringComparer.Ordinal);

    /// <summary>
    /// Gets a look's colors with every plain surface: fields, tooltips, open lists, hover and pressed fills, locked cards
    /// and error fills. The app palette's are parchment, on which a dark look's light ink can't be read, so those that a
    /// look with its own surface leaves out are mixed from its own colors.
    /// </summary>
    /// <param name="colors">The colors the look sets for a variant.</param>
    /// <returns>Those colors, and the surfaces they leave out.</returns>
    public static IReadOnlyDictionary<string, Color> Complete(IReadOnlyDictionary<string, Color> colors)
    {
        ArgumentNullException.ThrowIfNull(colors);
        if (!colors.TryGetValue("Surface", out Color surface))
        {
            return colors;
        }

        Color muted = colors.GetValueOrDefault("SurfaceMuted", surface);
        Color faint = colors.GetValueOrDefault("AccentFaint", muted);
        Color outline = colors.GetValueOrDefault("Outline", muted);
        bool isDark = Lightness(colors["TextStrong"]) > Lightness(surface);
        var all = new Dictionary<string, Color>(colors, StringComparer.Ordinal);
        all.TryAdd("SurfaceHover", isDark ? Mix(surface, muted, 0.4) : Mix(surface, Colors.White, 0.5));
        all.TryAdd("SurfacePressed", Mix(surface, muted, 0.7));
        all.TryAdd("LockedCard", Mix(surface, muted, 0.5));
        all.TryAdd("CardBorder", outline);
        all.TryAdd("AccentSubtle", Mix(faint, outline, 0.2));
        all.TryAdd("ErrorSurface", Mix(surface, colors["Error"], 0.12));
        return all;
    }

    /// <summary>
    /// Gets the resource key of a token.
    /// </summary>
    /// <param name="token">The token, for example <c>TextStrong</c>.</param>
    /// <returns>The brush key, for example <c>TextStrongBrush</c>.</returns>
    public static string ResourceKey(string token)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(token);
        return token + BrushSuffix;
    }

    private static int Lightness(Color color) => color.R + color.G + color.B;

    private static Color Mix(Color from, Color to, double share) =>
        Color.FromRgb(Mix(from.R, to.R, share), Mix(from.G, to.G, share), Mix(from.B, to.B, share));

    private static byte Mix(byte from, byte to, double share) => (byte)Math.Round(from + ((to - from) * share));
}
