// <copyright file="CipherGlyphShapes.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Controls;

using Baffleword.Core.Variants;

/// <summary>
/// The 26 cipher symbols, drawn as vector shapes in the app (no font is involved), indexed by symbol number like
/// <see cref="CipherSymbols"/>.
/// </summary>
/// <remarks>
/// Each symbol sits on a 24 x 24 grid with about 2.5 units of margin. Twelve are solid shapes and fourteen are line
/// marks stroked <see cref="StrokeWidth"/> wide (the framed dot has a solid dot inside its frame, so it never looks
/// like the empty box a missing character shows), so the set reads at a glance at tile size and still tells apart at a
/// corner mark. None is a rotation of another, and none looks like a Latin letter or a digit (the crescent is tilted so
/// it never reads as a C), so a symbol is never mistaken for a revealed letter.
/// </remarks>
public static class CipherGlyphShapes
{
    /// <summary>The size of the design grid every symbol is drawn on.</summary>
    public const double DesignSize = 24;

    /// <summary>The width of a stroked line, in design units.</summary>
    public const double StrokeWidth = 2.6;

    /// <summary>
    /// Gets every symbol's drawing, by symbol number.
    /// </summary>
    public static IReadOnlyList<CipherGlyphShape> All { get; } =
    [
        new("disc", "M4.5,12 A7.5,7.5 0 1 1 19.5,12 A7.5,7.5 0 1 1 4.5,12 Z", null),
        new("triangle", "M12,3.5 L20.5,19 L3.5,19 Z", null),
        new("framed dot", "M10,12 A2,2 0 1 1 14,12 A2,2 0 1 1 10,12 Z", "M5.5,5.5 H18.5 V18.5 H5.5 Z"),
        new("diamond", "M12,2 L19,12 L12,22 L5,12 Z", null),
        new("star", "M12,3.1 L14.29,9.45 L21.04,9.66 L15.71,13.81 L17.58,20.29 L12,16.5 L6.42,20.29 L8.29,13.81 L2.96,9.66 L9.71,9.45 Z", null),
        new("hourglass", "M5,3.5 H19 L12,12 Z M12,12 L19,20.5 H5 Z", null),
        new("bolt", "M14.5,2.5 L5.5,13.5 H11 L9.5,21.5 L18.5,10 H13 Z", null),
        new("dome", "M3.5,16 A8.5,8.5 0 0 1 20.5,16 Z", null),
        new("heart", "M12,20.5 C10.5,19.4 3,14.4 3,8.9 C3,6.1 5.1,4 7.8,4 C9.6,4 11.1,5 12,6.6 C12.9,5 14.4,4 16.2,4 C18.9,4 21,6.1 21,8.9 C21,14.4 13.5,19.4 12,20.5 Z", null),
        new("crown", "M3.5,19 V7 L8,12 L12,4.5 L16,12 L20.5,7 V19 Z", null),
        new("crescent", "M10.57,3.62 A8.5,8.5 0 1 0 20.38,13.44 A7,7 0 1 1 10.57,3.62 Z", null),
        new("leaf", "M4,20 C4,10.5 10.5,4 20,4 C20,13.5 13.5,20 4,20 Z", null),
        new("plus", null, "M12,4 V20 M4,12 H20"),
        new("asterisk", null, "M12,3.5 V20.5 M4.64,7.75 L19.36,16.25 M4.64,16.25 L19.36,7.75"),
        new("bars", null, "M4,8.5 H20 M4,15.5 H20"),
        new("wave", null, "M3.75,12 Q6.5,6 9.25,12 T14.75,12 T20.25,12"),
        new("trident", null, "M12,4 V20.5 M6,4.5 V9 C6,12.6 8.6,14.5 12,14.5 C15.4,14.5 18,12.6 18,9 V4.5"),
        new("arrow", null, "M12,20.5 V4 M5.5,10.5 L12,4 L18.5,10.5"),
        new("infinity", null, "M12,12 C14,9 15.8,7.5 17.8,7.5 C20.2,7.5 21.5,9.6 21.5,12 C21.5,14.4 20.2,16.5 17.8,16.5 C15.8,16.5 14,15 12,12 C10,9 8.2,7.5 6.2,7.5 C3.8,7.5 2.5,9.6 2.5,12 C2.5,14.4 3.8,16.5 6.2,16.5 C8.2,16.5 10,15 12,12 Z"),
        new("hash", null, "M9.5,3.5 L8,20.5 M16,3.5 L14.5,20.5 M4.5,9 H20 M4,15 H19.5"),
        new("ringed cross", null, "M4,12 A8,8 0 1 1 20,12 A8,8 0 1 1 4,12 Z M12,4 V20 M4,12 H20"),
        new("three dots", "M9.4,6.5 A2.6,2.6 0 1 1 14.6,6.5 A2.6,2.6 0 1 1 9.4,6.5 Z M3.9,16.5 A2.6,2.6 0 1 1 9.1,16.5 A2.6,2.6 0 1 1 3.9,16.5 Z M14.9,16.5 A2.6,2.6 0 1 1 20.1,16.5 A2.6,2.6 0 1 1 14.9,16.5 Z", null),
        new("open triangle", null, "M4,5.5 H20 L12,19.5 Z"),
        new("spiral", null, "M9.5,13.25 A2.5,2.5 0 0 1 14.5,13.25 A5,5 0 0 1 4.5,13.25 A7.5,7.5 0 0 1 19.5,13.25"),
        new("ankh", null, "M12,11 C9.6,11 8.2,9 8.2,7 C8.2,5 9.8,3.5 12,3.5 C14.2,3.5 15.8,5 15.8,7 C15.8,9 14.4,11 12,11 Z M12,11 V21 M6.5,13 H17.5"),
        new("house", null, "M5,20 V10.5 L12,4.5 L19,10.5 V20 Z"),
    ];
}
