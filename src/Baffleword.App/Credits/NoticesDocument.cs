// <copyright file="NoticesDocument.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Credits;

using System.Text;
using System.Text.RegularExpressions;

/// <summary>
/// Reads the shipped third-party notices (<c>THIRD-PARTY-NOTICES.md</c>) into blocks the About screen can show: the
/// small part of Markdown the file uses (headings, paragraphs, bullets, quotes, pipe tables and fenced license texts),
/// with inline markup removed and links written out. License texts keep their lines; each is cut into parts of at most
/// <see cref="CodeLinesPerBlock"/> lines, so the screen only lays out what scrolls into view.
/// </summary>
public static partial class NoticesDocument
{
    /// <summary>The most lines of a license text one block holds.</summary>
    public const int CodeLinesPerBlock = 40;

    private const string Fence = "```";
    private const int TabWidth = 4;

    /// <summary>
    /// Reads the notices into blocks.
    /// </summary>
    /// <param name="markdown">The notices file's text.</param>
    /// <returns>The blocks, in order.</returns>
    public static IReadOnlyList<NoticeBlock> Parse(string markdown)
    {
        ArgumentNullException.ThrowIfNull(markdown);
        string[] lines = markdown.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n');
        List<NoticeBlock> blocks = [];
        var paragraph = new StringBuilder();
        int i = 0;
        while (i < lines.Length)
        {
            string line = lines[i];
            string trimmed = line.Trim();
            if (trimmed.Length == 0)
            {
                Flush(paragraph, blocks);
                i++;
            }
            else if (trimmed.StartsWith(Fence, StringComparison.Ordinal))
            {
                Flush(paragraph, blocks);
                i = ReadCode(lines, i + 1, blocks);
            }
            else if (Heading(trimmed) is { } heading)
            {
                Flush(paragraph, blocks);
                blocks.Add(heading);
                i++;
            }
            else if (trimmed.StartsWith('|'))
            {
                Flush(paragraph, blocks);
                i = ReadTable(lines, i, blocks);
            }
            else if (trimmed.StartsWith("- ", StringComparison.Ordinal) || trimmed.StartsWith("* ", StringComparison.Ordinal))
            {
                Flush(paragraph, blocks);
                i = ReadBullet(lines, i, blocks);
            }
            else if (trimmed.StartsWith('>'))
            {
                Flush(paragraph, blocks);
                i = ReadQuote(lines, i, blocks);
            }
            else
            {
                paragraph.Append(paragraph.Length == 0 ? string.Empty : " ").Append(trimmed);
                i++;
            }
        }

        Flush(paragraph, blocks);
        return blocks;
    }

    /// <summary>
    /// Removes inline markup: <c>`code`</c> and emphasis lose their marks, <c>[text](url)</c> becomes "text (url)" and
    /// <c>&lt;url&gt;</c> becomes the url.
    /// </summary>
    /// <param name="text">The Markdown text.</param>
    /// <returns>The plain text.</returns>
    public static string Inline(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        string plain = Link().Replace(text, match =>
            string.Equals(match.Groups[1].Value, match.Groups[2].Value, StringComparison.Ordinal)
                ? match.Groups[2].Value
                : $"{match.Groups[1].Value} ({match.Groups[2].Value})");
        plain = AutoLink().Replace(plain, "$1");
        plain = plain.Replace("`", string.Empty, StringComparison.Ordinal).Replace("**", string.Empty, StringComparison.Ordinal);
        return Emphasis().Replace(plain, "$1");
    }

    [GeneratedRegex(@"\[([^\]]+)\]\(([^)\s]+)\)", RegexOptions.CultureInvariant)]
    private static partial Regex Link();

    [GeneratedRegex(@"<((?:https?|mailto):[^>\s]+)>", RegexOptions.CultureInvariant)]
    private static partial Regex AutoLink();

    [GeneratedRegex(@"(?<![\w*])\*(\S(?:[^*]*\S)?)\*(?![\w*])", RegexOptions.CultureInvariant)]
    private static partial Regex Emphasis();

    private static NoticeBlock? Heading(string trimmed)
    {
        int level = 0;
        while (level < trimmed.Length && trimmed[level] == '#')
        {
            level++;
        }

        if (level == 0 || level >= trimmed.Length || trimmed[level] != ' ')
        {
            return null;
        }

        NoticeBlockKind kind = level switch
        {
            1 => NoticeBlockKind.Title,
            2 => NoticeBlockKind.Section,
            _ => NoticeBlockKind.Subsection,
        };
        return Block(kind, Inline(trimmed[(level + 1)..].Trim()));
    }

    // A fenced license text, kept line for line (tabs as spaces, form feeds as blank lines), in parts.
    private static int ReadCode(string[] lines, int start, List<NoticeBlock> blocks)
    {
        List<string> code = [];
        int i = start;
        while (i < lines.Length && !lines[i].Trim().StartsWith(Fence, StringComparison.Ordinal))
        {
            code.Add(lines[i].Replace("\f", string.Empty, StringComparison.Ordinal).Replace("\t", new string(' ', TabWidth), StringComparison.Ordinal).TrimEnd());
            i++;
        }

        for (int first = 0; first < code.Count; first += CodeLinesPerBlock)
        {
            blocks.Add(Block(NoticeBlockKind.Code, string.Join('\n', code.Skip(first).Take(CodeLinesPerBlock))));
        }

        // Past the closing fence (a file that ends inside a fence simply ends).
        return i + 1;
    }

    private static int ReadTable(string[] lines, int start, List<NoticeBlock> blocks)
    {
        int i = start;
        bool header = true;
        while (i < lines.Length && lines[i].Trim().StartsWith('|'))
        {
            string row = lines[i].Trim();
            i++;
            if (Separator().IsMatch(row))
            {
                continue;
            }

            List<string> cells = [.. row.Trim('|').Split('|').Select(cell => Inline(cell.Trim()))];
            blocks.Add(new NoticeBlock(header ? NoticeBlockKind.TableHeader : NoticeBlockKind.TableRow, string.Join('\t', cells), cells));
            header = false;
        }

        return i;
    }

    [GeneratedRegex(@"^\|?\s*:?-{2,}:?\s*(\|\s*:?-{2,}:?\s*)*\|?$", RegexOptions.CultureInvariant)]
    private static partial Regex Separator();

    // A bullet and its indented continuation lines.
    private static int ReadBullet(string[] lines, int start, List<NoticeBlock> blocks)
    {
        var text = new StringBuilder(lines[start].Trim()[2..].Trim());
        int i = start + 1;
        while (i < lines.Length && lines[i].Length > 0 && char.IsWhiteSpace(lines[i][0]) && lines[i].Trim().Length > 0
            && !lines[i].Trim().StartsWith("- ", StringComparison.Ordinal) && !lines[i].Trim().StartsWith("* ", StringComparison.Ordinal))
        {
            text.Append(' ').Append(lines[i].Trim());
            i++;
        }

        blocks.Add(Block(NoticeBlockKind.Bullet, Inline(text.ToString())));
        return i;
    }

    // Consecutive quoted lines; an empty quoted line starts a new quoted paragraph.
    private static int ReadQuote(string[] lines, int start, List<NoticeBlock> blocks)
    {
        var text = new StringBuilder();
        int i = start;
        while (i < lines.Length && lines[i].Trim().StartsWith('>'))
        {
            string content = lines[i].Trim()[1..].Trim();
            if (content.Length == 0)
            {
                Flush(text, blocks, NoticeBlockKind.Quote);
            }
            else
            {
                text.Append(text.Length == 0 ? string.Empty : " ").Append(content);
            }

            i++;
        }

        Flush(text, blocks, NoticeBlockKind.Quote);
        return i;
    }

    private static void Flush(StringBuilder text, List<NoticeBlock> blocks, NoticeBlockKind kind = NoticeBlockKind.Paragraph)
    {
        if (text.Length > 0)
        {
            blocks.Add(Block(kind, Inline(text.ToString())));
            text.Clear();
        }
    }

    private static NoticeBlock Block(NoticeBlockKind kind, string text) => new(kind, text, []);
}
