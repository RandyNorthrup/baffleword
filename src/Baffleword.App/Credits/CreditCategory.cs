// <copyright file="CreditCategory.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Credits;

/// <summary>
/// The kind of third-party asset a credit covers. The declaration order is the display order on the
/// About screen. Software libraries are not credited on screen (About doesn't name what the game is built with):
/// their full license notices ship in THIRD-PARTY-NOTICES.md, which About shows under Third-party licenses.
/// </summary>
public enum CreditCategory
{
    /// <summary>
    /// Music tracks.
    /// </summary>
    Music,

    /// <summary>
    /// Sound effects.
    /// </summary>
    Sound,

    /// <summary>
    /// Images and other artwork.
    /// </summary>
    Art,

    /// <summary>
    /// Fonts.
    /// </summary>
    Font,

    /// <summary>
    /// Data files such as word lists.
    /// </summary>
    Data,
}
