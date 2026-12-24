// <copyright file="NoticeBlockKind.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Credits;

/// <summary>
/// What one block of the third-party notices is, which decides how the About screen shows it.
/// </summary>
public enum NoticeBlockKind
{
    /// <summary>The document's title (a <c>#</c> heading).</summary>
    Title,

    /// <summary>A section heading (<c>##</c>).</summary>
    Section,

    /// <summary>A subsection heading (<c>###</c> or deeper).</summary>
    Subsection,

    /// <summary>A paragraph of running text.</summary>
    Paragraph,

    /// <summary>One item of a bulleted list.</summary>
    Bullet,

    /// <summary>A quoted passage.</summary>
    Quote,

    /// <summary>Part of a license text, shown as written (monospace, line breaks kept).</summary>
    Code,

    /// <summary>A table's heading row.</summary>
    TableHeader,

    /// <summary>A table row.</summary>
    TableRow,
}
