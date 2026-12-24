// <copyright file="HowToPlayBlock.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

/// <summary>
/// What a block of the How to Play guide is.
/// </summary>
public enum HowToPlayBlockKind
{
    /// <summary>A heading within a section.</summary>
    Heading,

    /// <summary>A paragraph.</summary>
    Paragraph,

    /// <summary>A bulleted list.</summary>
    Bullets,
}

/// <summary>
/// One block of a How to Play section: a heading, a paragraph, or a list drawn with bullets (its items carry no typed
/// dash).
/// </summary>
/// <param name="Kind">What the block is.</param>
/// <param name="Text">The heading's or the paragraph's text; empty for a list.</param>
/// <param name="Items">The list's items; empty for a heading or a paragraph.</param>
public sealed record HowToPlayBlock(HowToPlayBlockKind Kind, string Text, IReadOnlyList<string> Items)
{
    /// <summary>Gets a value indicating whether the block is a heading.</summary>
    public bool IsHeading => Kind == HowToPlayBlockKind.Heading;

    /// <summary>Gets a value indicating whether the block is a paragraph.</summary>
    public bool IsParagraph => Kind == HowToPlayBlockKind.Paragraph;

    /// <summary>Gets a value indicating whether the block is a bulleted list.</summary>
    public bool IsBullets => Kind == HowToPlayBlockKind.Bullets;

    /// <summary>
    /// Makes a heading.
    /// </summary>
    /// <param name="text">The heading.</param>
    /// <returns>The block.</returns>
    public static HowToPlayBlock Heading(string text) => new(HowToPlayBlockKind.Heading, text, []);

    /// <summary>
    /// Makes a paragraph.
    /// </summary>
    /// <param name="text">The paragraph.</param>
    /// <returns>The block.</returns>
    public static HowToPlayBlock Paragraph(string text) => new(HowToPlayBlockKind.Paragraph, text, []);

    /// <summary>
    /// Makes a bulleted list.
    /// </summary>
    /// <param name="items">The items.</param>
    /// <returns>The block.</returns>
    public static HowToPlayBlock Bullets(params string[] items) => new(HowToPlayBlockKind.Bullets, string.Empty, items);
}
