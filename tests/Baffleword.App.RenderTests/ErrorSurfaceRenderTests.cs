// <copyright file="ErrorSurfaceRenderTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.VisualTree;
using AwesomeAssertions;
using Baffleword.App.Controls;
using Baffleword.App.Services;
using Baffleword.App.Views;
using Xunit;

/// <summary>
/// The error banner shows its sentence at the top of the window without blocking the screen under it, and
/// a start-up error never shows the raw exception, which only Copy Details copies.
/// </summary>
[Collection(HeadlessRenderGroup.Name)]
public sealed class ErrorSurfaceRenderTests
{
    [Fact(Timeout = 60_000)]
    public async Task TheBanner_SaysItsSentenceAtTheTop_AndTheScreenUnderItStillTakesClicks()
    {
        List<string> problems = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> found = [];
                Control screen = Screens.WithErrorBanner(new PlayView { DataContext = Screens.Play() }, ErrorMessages.RoundStartFailed);
                Window window = RenderHost.Show(screen, ThemeVariant.Light, 1280, 800);
                try
                {
                    RenderHost.Pump();
                    NineSliceFrame card = screen.GetVisualDescendants().OfType<NineSliceFrame>().Single(f => f.Name == "Card");
                    TextBlock message = screen.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Name == "Message");
                    Rect banner = new Rect(card.Bounds.Size).TransformToAABB(card.TransformToVisual(window)!.Value);
                    if (!card.IsEffectivelyVisible || message.Text != "Couldn't start the round. Try again.")
                    {
                        found.Add($"the banner shows its sentence (visible {card.IsEffectivelyVisible}, '{message.Text}')");
                    }

                    Rect area = new Rect(screen.Bounds.Size).TransformToAABB(screen.TransformToVisual(window)!.Value);
                    if (banner.Top - area.Top > 40 || Math.Abs(banner.Center.X - area.Center.X) > 2)
                    {
                        found.Add($"the banner sits at the top, centered ({banner} in {area})");
                    }

                    // A point of the hub away from the banner hits the hub's own controls, not the banner's layer.
                    var below = new Point(window.ClientSize.Width / 2, banner.Bottom + 120);
                    IInputElement? hit = window.InputHitTest(below);
                    if (hit is Visual visual && visual.GetSelfAndVisualAncestors().OfType<ErrorBannerView>().Any())
                    {
                        found.Add($"the screen under the banner takes the pointer at {below}");
                    }
                }
                finally
                {
                    window.Close();
                }

                return found;
            },
            TestContext.Current.CancellationToken);

        problems.Should().BeEmpty();
    }

    [Fact(Timeout = 60_000)]
    public async Task AStartUpError_NeverShowsTheRawException()
    {
        (List<string> Shown, string Report) result = await RenderHost.Session.Dispatch(
            () =>
            {
                var viewModel = Screens.StartupError(new InvalidOperationException("The word list is empty."));
                var view = new StartupErrorView { DataContext = viewModel };
                Window window = RenderHost.Show(view, ThemeVariant.Dark, 1280, 800);
                try
                {
                    RenderHost.Pump();
                    List<string> shown = [.. view.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text ?? string.Empty)];
                    return (shown, viewModel.Report);
                }
                finally
                {
                    window.Close();
                }
            },
            TestContext.Current.CancellationToken);

        result.Shown.Should().NotContain(text => text.Contains("word list is empty", StringComparison.Ordinal) || text.Contains("Exception", StringComparison.Ordinal));
        result.Shown.Should().Contain(text => text.Contains("baffleword.com/support", StringComparison.Ordinal));
        result.Report.Should().Contain("InvalidOperationException: The word list is empty.", "Copy Details still carries it");
    }
}
