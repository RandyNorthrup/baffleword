// <copyright file="CampaignBoardRenderTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.VisualTree;
using AwesomeAssertions;
using Baffleword.App.Controls;
using Baffleword.App.Looks;
using Baffleword.App.Services;
using Baffleword.App.ViewModels;
using Baffleword.App.Views;
using Baffleword.Core.Arcade;
using Baffleword.Core.Random;
using SkiaSharp;
using Xunit;

/// <summary>Checks the regional tile illustrations against the ink of the real letter layer.</summary>
[Collection(HeadlessRenderGroup.Name)]
public sealed class CampaignBoardRenderTests
{
    [Theory(Timeout = 90_000)]
    [InlineData("sands")]
    [InlineData("foundry")]
    [InlineData("library")]
    [InlineData("void")]
    [InlineData("neon")]
    [InlineData("jungle")]
    [InlineData("atlantis")]
    [InlineData("amusement")]
    public async Task RegionalMarksLeaveTheLettersClearAtCompactAndDeckSizes(string worldId)
    {
        await RenderHost.Session.Dispatch(
            () =>
            {
                ArcadeWorld world = ArcadeCatalog.Default.GetWorld(worldId);
                HeadlessTestApp.Looks.ShowLook(world.LookId);
                foreach ((ThemeVariant theme, int width, int height) in new[] { (ThemeVariant.Light, 800, 600), (ThemeVariant.Dark, 1280, 800) })
                {
                    var stage = new ArcadeStage(ArcadeLaunchRequest.LevelRun(worldId, new BoardSeed(42)), catalog: ArcadeCatalog.Default);
                    ArcadeGameView view = stage.Game();
                    using var game = (ArcadeGameViewModel)view.DataContext!;
                    view.ReducedMotion = true;
                    Window window = RenderHost.Show(view, theme, width, height);
                    try
                    {
                        RenderHost.Pump(3);
                        RenderHost.SaveCapture(window, $"campaign/{worldId}-{width}.png");
                        var mechanics = world.Levels.SelectMany(level => level.Spawns).Select(spawn => spawn.ModifierId).ToHashSet(StringComparer.Ordinal);
                        string? bossTile = worldId switch { "library" => "curse", "atlantis" => "tentacle", "amusement" => "pie", _ => null };
                        if (bossTile is not null)
                        {
                            mechanics.Add(bossTile);
                        }

                        CampaignTile[] regional = [.. CampaignTile.All.Where(modifier => mechanics.Contains(modifier.Id))];
                        for (int i = 0; i < regional.Length; i++)
                        {
                            ArcadeTileViewModel tile = game.Tiles[i];
                            ArcadeTile original = game.Session!.Board.TileAt(tile.Position);
                            tile.Update(original with { Modifier = regional[i], ModifierState = regional[i].InitialState }, tile.Position);
                        }

                        RenderHost.Pump(2);
                        var marks = view.GetVisualDescendants().OfType<Image>().Where(image => image.Classes.Contains("campaign-mark") && image.IsEffectivelyVisible).ToList();
                        marks.Should().NotBeEmpty(world.Name);
                        marks.Should().OnlyContain(image => image.Source != null, "each regional mechanic needs a loaded illustration");
                        marks.Select(mark => ((ArcadeTileViewModel)mark.DataContext!).ModifierId).Should().Contain(regional.Where(modifier => modifier.Id != "retro-tv").Select(modifier => modifier.Id));
                        if (regional.Any(modifier => modifier.Id == "retro-tv"))
                        {
                            game.Tiles.Should().Contain(tile => tile.IsTelevision && tile.HazardSkin != null);
                        }

                        // Draw the laid-out letter layer by itself. Weather, particles and the moving backdrop
                        // must not register as letter ink when two frames of a live window differ.
                        ItemsControl layer = RenderHost.Find<ItemsControl>(view, control => control.Name == "LetterGrid");
                        foreach (TileGlyph glyph in layer.GetVisualDescendants().OfType<TileGlyph>())
                        {
                            foreach (Control sibling in ((Panel)glyph.Parent!).Children.Where(child => child != glyph))
                            {
                                sibling.Opacity = 0;
                            }
                        }

                        double scale = layer.TransformToVisual(window)!.Value.M11;
                        using var target = new RenderTargetBitmap(PixelSize.FromSize(layer.Bounds.Size, scale), new Vector(96 * scale, 96 * scale));
                        target.Render(layer);
                        using SKBitmap ink = GameFxScene.Decode(target);
                        foreach (Image mark in marks)
                        {
                            Rect area = new Rect(mark.Bounds.Size).TransformToAABB(mark.TransformToVisual(layer)!.Value);
                            TileGlyph glyph = ((Panel)mark.Parent!).Children.OfType<TileGlyph>().Single();
                            Rect glyphArea = new Rect(glyph.Bounds.Size).TransformToAABB(glyph.TransformToVisual(layer)!.Value);
                            var tile = (ArcadeTileViewModel)mark.DataContext!;
                            InkPixels(ink, glyphArea, scale).Should().BeGreaterThan(15, $"{world.Name}'s {tile.Letter} must be present in the sampled layer");
                            InkPixels(ink, area.Deflate(1), scale).Should().BeLessThanOrEqualTo(3, $"{world.Name} at {width} × {height} must leave the {tile.ModifierId} marker clear of {tile.Letter}");
                        }
                    }
                    finally
                    {
                        window.Close();
                    }
                }

                HeadlessTestApp.Looks.Show(LookContext.Menus);
            },
            TestContext.Current.CancellationToken);
    }

    private static int InkPixels(SKBitmap bitmap, Rect area, double scale)
    {
        int count = 0;
        for (int y = Math.Max(0, (int)Math.Ceiling(area.Top * scale)); y < Math.Min(bitmap.Height, area.Bottom * scale); y++)
        {
            for (int x = Math.Max(0, (int)Math.Ceiling(area.Left * scale)); x < Math.Min(bitmap.Width, area.Right * scale); x++)
            {
                if (bitmap.GetPixel(x, y).Alpha > 40)
                {
                    count++;
                }
            }
        }

        return count;
    }
}
