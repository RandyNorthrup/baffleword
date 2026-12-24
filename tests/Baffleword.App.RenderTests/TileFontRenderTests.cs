// <copyright file="TileFontRenderTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using AwesomeAssertions;
using Baffleword.App.Controls;
using Xunit;

/// <summary>
/// Board tiles draw their letters and numbers in the game's bundled Inter, never a system font, so a tile looks and
/// measures the same on Windows, macOS and Linux (the Steam Deck). A font name that silently falls back to a system
/// face would make a Numbers tile such as 17·21 fit differently on each platform.
/// </summary>
[Collection(HeadlessRenderGroup.Name)]
public sealed class TileFontRenderTests
{
    [Fact(Timeout = 60_000)]
    public async Task TileLetters_ResolveToTheBundledInterTypeface_InBothThemes()
    {
        List<string> families = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> resolved = [];
                foreach (ThemeVariant theme in RenderHost.Themes)
                {
                    var glyph = new TileGlyph { Text = "17·21" };
                    glyph.Classes.Add("tile-letter");
                    glyph.Classes.Add("numbers");
                    Window window = RenderHost.Show(new Border { Width = 120, Height = 120, Child = glyph }, theme, 300, 300);
                    try
                    {
                        RenderHost.Pump();
                        var typeface = new Typeface(glyph.FontFamily, FontStyle.Normal, glyph.FontWeight);
                        resolved.Add(FontManager.Current.TryGetGlyphTypeface(typeface, out GlyphTypeface? face) ? face.FamilyName : "(none)");
                    }
                    finally
                    {
                        window.Close();
                        RenderHost.Pump(1);
                    }
                }

                return resolved;
            },
            TestContext.Current.CancellationToken);

        families.Should().HaveCount(2).And.OnlyContain(name => name == "Inter", "tiles use the bundled font on every platform");
    }
}
