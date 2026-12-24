// <copyright file="NoticeBlockTemplate.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Views;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using Baffleword.App.Credits;

/// <summary>
/// Shows one block of the third-party notices on the About screen: headings, paragraphs, bullets and quotes as text,
/// license texts in the monospace face with their lines kept, and table rows as columns. The look comes from the
/// About screen's <c>notice-*</c> styles.
/// </summary>
public sealed class NoticeBlockTemplate : IDataTemplate
{
    private static readonly Thickness _cellPadding = new(0, 0, 12, 0);

    /// <inheritdoc/>
    public Control? Build(object? param)
    {
        if (param is not NoticeBlock block)
        {
            return null;
        }

        return block.Kind switch
        {
            NoticeBlockKind.Title => Text(block.Text, "notice-title"),
            NoticeBlockKind.Section => Text(block.Text, "notice-section"),
            NoticeBlockKind.Subsection => Text(block.Text, "notice-subsection"),
            NoticeBlockKind.Bullet => Bullet(block.Text),
            NoticeBlockKind.Quote => new Border { Classes = { "notice-quote" }, Child = Text(block.Text, "notice-text") },
            NoticeBlockKind.Code => Text(block.Text, "notice-code"),
            NoticeBlockKind.TableHeader or NoticeBlockKind.TableRow => Row(block),
            _ => Text(block.Text, "notice-text"),
        };
    }

    /// <inheritdoc/>
    public bool Match(object? data) => data is NoticeBlock;

    private static TextBlock Text(string text, string style) => new() { Text = text, Classes = { style }, TextWrapping = TextWrapping.Wrap };

    private static Grid Bullet(string text)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("18,*"), Classes = { "notice-bullet" } };
        grid.Children.Add(Text("•", "notice-text"));
        TextBlock body = Text(text, "notice-text");
        Grid.SetColumn(body, 1);
        grid.Children.Add(body);
        return grid;
    }

    private static Grid Row(NoticeBlock block)
    {
        var grid = new Grid { Classes = { block.Kind == NoticeBlockKind.TableHeader ? "notice-table-header" : "notice-table-row" } };
        for (int i = 0; i < block.Cells.Count; i++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            TextBlock cell = Text(block.Cells[i], block.Kind == NoticeBlockKind.TableHeader ? "notice-cell-header" : "notice-cell");
            cell.Margin = _cellPadding;
            cell.VerticalAlignment = VerticalAlignment.Top;
            Grid.SetColumn(cell, i);
            grid.Children.Add(cell);
        }

        return grid;
    }
}
