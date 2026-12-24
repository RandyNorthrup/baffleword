// <copyright file="ArcadeCopyRenderTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using Avalonia.Controls;
using Avalonia.Styling;
using Avalonia.VisualTree;
using AwesomeAssertions;
using Xunit;

/// <summary>
/// The shop's deal is a gold chip with the old price struck through; the Arcade's pause says that
/// quitting ends the run.
/// </summary>
[Collection(HeadlessRenderGroup.Name)]
public sealed class ArcadeCopyRenderTests
{
    [Fact(Timeout = 60_000)]
    public async Task TheShopsDeal_IsAGoldChip_WithTheOldPriceStruckThrough()
    {
        (bool Chip, bool Struck) shop = await RenderHost.Session.Dispatch(
            () =>
            {
                Control view = ArcadeScreenBuilds.Shop();
                Window window = RenderHost.Show(view, ThemeVariant.Light, 1280, 800);
                try
                {
                    RenderHost.Pump(10);
                    bool chip = view.GetVisualDescendants().OfType<Border>().Any(b => b.Name == "DealChip" && b.IsEffectivelyVisible);
                    bool struck = view.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Name == "FullPriceText" && t.IsEffectivelyVisible && t.TextDecorations is { Count: > 0 });
                    RenderHost.SaveCapture(window, "arcade-copy/light-18d-arcade-shop.png");
                    return (chip, struck);
                }
                finally
                {
                    window.Close();
                }
            },
            TestContext.Current.CancellationToken);

        shop.Should().Be((true, true));
    }

    [Fact(Timeout = 60_000)]
    public async Task TheArcadesPause_SaysQuittingEndsTheRun()
    {
        string? note = await RenderHost.Session.Dispatch(
            () =>
            {
                Control view = ArcadeScreenBuilds.Paused();
                Window window = RenderHost.Show(view, ThemeVariant.Dark, 1280, 800);
                try
                {
                    RenderHost.Pump(10);
                    TextBlock? shown = view.GetVisualDescendants().OfType<TextBlock>().FirstOrDefault(t => t.Name == "QuitNote" && t.IsEffectivelyVisible);
                    RenderHost.SaveCapture(window, "arcade-copy/dark-18e-arcade-paused.png");
                    return shown?.Text;
                }
                finally
                {
                    window.Close();
                }
            },
            TestContext.Current.CancellationToken);

        note.Should().Be("Finish this stage to bank its coins. Quitting ends the run and keeps your earlier stars.");
    }
}
