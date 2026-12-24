// <copyright file="NoticesDocumentTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.Credits;

using AwesomeAssertions;
using Baffleword.App.Credits;
using Xunit;

/// <summary>
/// The shipped notices are shown in the game. The reader understands the part of Markdown the notices file
/// uses, keeps license texts line for line in parts small enough to scroll smoothly, and drops inline markup.
/// </summary>
public sealed class NoticesDocumentTests
{
    [Fact]
    public void HeadingsParagraphsBulletsAndQuotes_BecomeBlocks_InOrder()
    {
        const string Markdown = """
            # Third-party notices

            This file lists the
            parts by others.

            ## Libraries

            ### Some Library 1.2.3

            - Copyright (c) 2020 Someone,
              continued on a second line
            * A second item
            > Quoted text
            > that goes on.
            >
            > A new quoted paragraph.
            """;

        IReadOnlyList<NoticeBlock> blocks = NoticesDocument.Parse(Markdown);

        blocks.Select(block => (block.Kind, block.Text)).Should().Equal(
            (NoticeBlockKind.Title, "Third-party notices"),
            (NoticeBlockKind.Paragraph, "This file lists the parts by others."),
            (NoticeBlockKind.Section, "Libraries"),
            (NoticeBlockKind.Subsection, "Some Library 1.2.3"),
            (NoticeBlockKind.Bullet, "Copyright (c) 2020 Someone, continued on a second line"),
            (NoticeBlockKind.Bullet, "A second item"),
            (NoticeBlockKind.Quote, "Quoted text that goes on."),
            (NoticeBlockKind.Quote, "A new quoted paragraph."));
        blocks.Where(block => block.IsHeading).Should().HaveCount(3);
    }

    [Fact]
    public void ALicenseText_KeepsItsLines_InPartsOfFortyLines()
    {
        List<string> license = [.. Enumerable.Range(1, 95).Select(line => $"line {line}")];
        license[2] = "\tindented\t";
        license[3] = "\f";
        string markdown = $"Before.\r\n\r\n```text\r\n{string.Join("\r\n", license)}\r\n```\r\nAfter.";

        IReadOnlyList<NoticeBlock> blocks = NoticesDocument.Parse(markdown);

        blocks.Select(block => block.Kind).Should().Equal(
            NoticeBlockKind.Paragraph, NoticeBlockKind.Code, NoticeBlockKind.Code, NoticeBlockKind.Code, NoticeBlockKind.Paragraph);
        List<string[]> parts = [.. blocks.Where(block => block.Kind == NoticeBlockKind.Code).Select(block => block.Text.Split('\n'))];
        parts.Select(part => part.Length).Should().Equal(40, 40, 15);
        parts[0][2].Should().Be("    indented", "tabs become four spaces and trailing space goes");
        parts[0][3].Should().BeEmpty("a form feed is a page break, shown as a blank line");
        parts[2][^1].Should().Be("line 95");
        blocks[^1].Text.Should().Be("After.");
    }

    [Fact]
    public void ATable_GivesAHeaderRow_AndARowPerLine_WithoutTheSeparator()
    {
        const string Markdown = """
            | Package | License |
            |---------|:-------:|
            | `Avalonia` 12.0.3 | MIT |
            | **SkiaSharp** | [MIT](https://opensource.org/license/mit) |
            """;

        IReadOnlyList<NoticeBlock> blocks = NoticesDocument.Parse(Markdown);

        blocks.Select(block => block.Kind).Should().Equal(NoticeBlockKind.TableHeader, NoticeBlockKind.TableRow, NoticeBlockKind.TableRow);
        blocks.Should().OnlyContain(block => block.IsTableRow);
        blocks[0].Cells.Should().Equal("Package", "License");
        blocks[1].Cells.Should().Equal("Avalonia 12.0.3", "MIT");
        blocks[2].Cells.Should().Equal("SkiaSharp", "MIT (https://opensource.org/license/mit)");
        blocks[2].Text.Should().Be("SkiaSharp\tMIT (https://opensource.org/license/mit)");
    }

    [Theory]
    [InlineData("Uses `code` and **bold** and *emphasis*.", "Uses code and bold and emphasis.")]
    [InlineData("See [the site](https://example.com/a) for more.", "See the site (https://example.com/a) for more.")]
    [InlineData("Go to [https://example.com](https://example.com).", "Go to https://example.com.")]
    [InlineData("Mail <mailto:someone@example.com> or <https://example.com>.", "Mail mailto:someone@example.com or https://example.com.")]
    [InlineData("A * B * C and 2*3*4 stay as written.", "A * B * C and 2*3*4 stay as written.")]
    public void InlineMarkup_IsRemoved_AndLinksAreWrittenOut(string markdown, string plain) =>
        NoticesDocument.Inline(markdown).Should().Be(plain);

    [Fact]
    public void AFileThatEndsInsideALicenseText_StillShowsIt()
    {
        IReadOnlyList<NoticeBlock> blocks = NoticesDocument.Parse("```\nMIT License\n\nPermission is hereby granted");

        blocks.Should().ContainSingle().Which.Text.Should().Be("MIT License\n\nPermission is hereby granted");
    }

    [Fact]
    public void TheShippedNotices_ReadIntoHeadingsAndLicenseTexts()
    {
        string path = Path.Combine(AppContext.BaseDirectory, ShippedNoticesSource.FileName);

        IReadOnlyList<NoticeBlock> blocks = NoticesDocument.Parse(File.ReadAllText(path));

        blocks[0].Kind.Should().Be(NoticeBlockKind.Title);
        blocks.Where(block => block.Kind == NoticeBlockKind.Section).Select(block => block.Text).Should().Contain(["Libraries", "Fonts"]);
        blocks.Count(block => block.Kind == NoticeBlockKind.Code).Should().BeGreaterThan(20, "every license text is shown in full");
        blocks.Where(block => block.Kind == NoticeBlockKind.Code).Should().OnlyContain(block => block.Text.Split('\n').Length <= NoticesDocument.CodeLinesPerBlock);
        blocks.Should().NotContain(block => block.Text.Contains("```", StringComparison.Ordinal) || block.Text.Contains('\f'));
    }
}
