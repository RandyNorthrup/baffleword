// <copyright file="NoticeBlock.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Credits;

/// <summary>
/// One block of the third-party notices, ready to show: its kind, its text (inline markup removed, links written out)
/// and, for a table row, its cells.
/// </summary>
/// <param name="Kind">What the block is.</param>
/// <param name="Text">The block's text; for a table row, its cells joined by tabs.</param>
/// <param name="Cells">A table row's cells; empty for every other block.</param>
public sealed record NoticeBlock(NoticeBlockKind Kind, string Text, IReadOnlyList<string> Cells)
{
    /// <summary>Gets a value indicating whether the block is a heading.</summary>
    public bool IsHeading => Kind is NoticeBlockKind.Title or NoticeBlockKind.Section or NoticeBlockKind.Subsection;

    /// <summary>Gets a value indicating whether the block is a table row (heading row included).</summary>
    public bool IsTableRow => Kind is NoticeBlockKind.TableHeader or NoticeBlockKind.TableRow;
}
