// <copyright file="AboutRenderTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.VisualTree;
using AwesomeAssertions;
using Baffleword.App.Controls;
using Baffleword.App.Credits;
using Baffleword.App.Services;
using Baffleword.App.ViewModels;
using Baffleword.App.Views;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

/// <summary>
/// The About screen's Third-party licenses button shows the shipped notices in the game (headings, text,
/// tables and the license texts in the monospace face), starts them at their top and goes back to the credits; when the
/// notices file is missing it says so.
/// </summary>
[Collection(HeadlessRenderGroup.Name)]
public sealed class AboutRenderTests
{
    [Theory(Timeout = 60_000)]
    [InlineData(800, 600)]
    [InlineData(1920, 1080)]
    [InlineData(3440, 1440)]
    public async Task TheLicensesButton_ShowsTheShippedNotices_AndGoesBackToTheCredits(double width, double height)
    {
        List<string> failures = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> problems = [];
                var view = new AboutView { DataContext = Screens.About() };
                Window window = RenderHost.Show(view, ThemeVariant.Light, width, height);
                try
                {
                    Button toggle = RenderHost.Find<Button>(window, b => b.Name == "LicensesButton");
                    Press(window, toggle);

                    ScrollViewer scroller = RenderHost.Find<ScrollViewer>(window, s => s.Name == "NoticesScroller");
                    List<TextBlock> shown = Visible(window);
                    HeadingText heading = RenderHost.Find<HeadingText>(window);
                    Expect(heading.Text == "Third-Party Licenses", $"the heading names the licenses, not '{heading.Text}'");
                    Expect(shown.Any(t => t.Classes.Contains("notice-title") && t.Text == "Third-party notices"), "the notices' title shows");
                    Expect(shown.Any(t => t.Classes.Contains("notice-section")), "the notices' sections show");
                    Expect(shown.Any(t => t.Classes.Contains("notice-text")), "the notices' text shows");
                    Expect(!shown.Any(t => t.Text!.StartsWith("Lilita One", StringComparison.Ordinal)), "the credits make way for the notices");
                    Expect(scroller.Offset.Y < 0.5, "the notices start at their top");
                    double lowest = shown.Where(t => scroller.IsVisualAncestorOf(t)).Max(t => t.TranslatePoint(new Point(0, t.Bounds.Height), scroller)!.Value.Y);
                    Expect(lowest > scroller.Bounds.Height - 40, $"the notices fill the page to its foot, not only to {lowest:0} of {scroller.Bounds.Height:0}");

                    // On a small window the first table starts below the fold.
                    for (int page = 0; page < 3 && !Visible(window).Any(t => t.Classes.Contains("notice-cell-header")); page++)
                    {
                        scroller.Offset += new Vector(0, scroller.Viewport.Height);
                        RenderHost.Pump(4);
                    }

                    Expect(Visible(window).Any(t => t.Classes.Contains("notice-cell-header")), "the notices' first table shows within three pages");

                    scroller.Offset = new Vector(0, scroller.Extent.Height);
                    RenderHost.Pump(4);
                    List<TextBlock> code = [.. Visible(window).Where(t => t.Classes.Contains("notice-code"))];
                    List<string> faces = [.. code.Select(LookKitRenderTests.TypefaceOf).Distinct()];
                    Expect(code.Count > 0 && faces.All(face => face.StartsWith("Fira Mono", StringComparison.Ordinal)), $"license texts show as written, in the monospace face ({code.Count} shown, in {string.Join(", ", faces)})");
                    RenderHost.SaveCapture(window, "about/light-about-licenses-end.png");

                    Press(window, toggle);
                    Expect(heading.Text == "About" && Visible(window).Any(t => t.Text!.StartsWith("Lilita One", StringComparison.Ordinal)), "the button goes back to the credits");
                    Expect(!RenderHost.Find<NineSliceFrame>(window, f => f.Name == "Notices").IsVisible, "the notices hide again");

                    void Expect(bool condition, string what)
                    {
                        if (!condition)
                        {
                            problems.Add($"expected {what}");
                        }
                    }
                }
                finally
                {
                    window.Close();
                    RenderHost.Pump(1);
                }

                return problems;
            },
            TestContext.Current.CancellationToken);

        failures.Should().BeEmpty();
    }

    /// <summary>
    /// The credits, as shipped, show no provenance notes (no file names, pipeline steps or hashes),
    /// and each credit's license and source are links named by the license and the site, never addresses.
    /// </summary>
    /// <returns>A task.</returns>
    [Fact(Timeout = 60_000)]
    public async Task TheCredits_ShowNoProvenanceNotes_AndNameTheirLicenseAndSourceAsLinks()
    {
        (List<string> Texts, List<string> Links, List<string> Notes) shown = await RenderHost.Session.Dispatch(
            () =>
            {
                AboutViewModel viewModel = Screens.About();
                var view = new AboutView { DataContext = viewModel };
                Window window = RenderHost.Show(view, ThemeVariant.Light, 1280, 800);
                try
                {
                    RenderHost.Pump();
                    List<string> texts = [.. view.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text ?? string.Empty)];
                    List<string> links = [
                        .. view.GetVisualDescendants().OfType<Button>().Where(b => b.Classes.Contains("credit-link") && b.IsEffectivelyVisible)
                            .Select(b => ((TextBlock)b.Content!).Text ?? string.Empty)
                    ];
                    List<string> notes = [.. viewModel.CreditGroups.SelectMany(g => g.Entries).Select(e => e.Entry.Notes).Where(n => n.Length > 0)];
                    return (texts, links, notes);
                }
                finally
                {
                    window.Close();
                    RenderHost.Pump(1);
                }
            },
            TestContext.Current.CancellationToken);

        shown.Notes.Should().NotBeEmpty("the credit files keep their provenance notes");
        shown.Texts.Should().NotContain(text => shown.Notes.Contains(text), "no credit shows its provenance notes");
        shown.Texts.Should().NotContain(text => text.Contains("SHA-256", StringComparison.Ordinal) || text.Contains("Provenance:", StringComparison.Ordinal) || text.Contains(".ogg", StringComparison.Ordinal), "no hash, provenance or file name shows (a CC BY attribution's own list of changes does)");
        shown.Links.Should().NotBeEmpty().And.OnlyContain(link => (link.StartsWith("License", StringComparison.Ordinal) || link.StartsWith("Source: ", StringComparison.Ordinal)) && !link.Contains("://", StringComparison.Ordinal));
        shown.Links.Should().Contain("License: CC BY 4.0").And.Contain("Source: freesound.org");
    }

    [Fact(Timeout = 60_000)]
    public async Task MissingNotices_AreNamedOnTheScreen_WithoutAnEmptyNoticesCard()
    {
        (bool said, bool emptyCard) = await RenderHost.Session.Dispatch(
            () =>
            {
                var viewModel = new AboutViewModel(Screens.Navigation(), new AssetCreditsSource(), new MissingNotices(), new Mock<ILinkLauncher>().Object, NullLogger<AboutViewModel>.Instance);
                Window window = RenderHost.Show(new AboutView { DataContext = viewModel }, ThemeVariant.Dark);
                try
                {
                    // Pressed on the screen, as a player would.
                    Press(window, RenderHost.Find<Button>(window, b => b.Name == "LicensesButton"));
                    RenderHost.SaveCapture(window, "about/dark-about-licenses-missing.png");
                    NineSliceFrame notices = RenderHost.Find<NineSliceFrame>(window, f => f.Name == "Notices");
                    return (
                        Visible(window).Any(t => t.Text?.Contains("THIRD-PARTY-NOTICES.md) is missing", StringComparison.Ordinal) == true),
                        notices.IsEffectivelyVisible);
                }
                finally
                {
                    window.Close();
                    RenderHost.Pump(1);
                }
            },
            TestContext.Current.CancellationToken);

        said.Should().BeTrue("a missing notices file is named, with how to get it back");
        emptyCard.Should().BeFalse("the message shows alone, without an empty notices card under it");
    }

    private static List<TextBlock> Visible(Window window) =>
        RenderHost.FindAll<TextBlock>(window, t => t.IsEffectivelyVisible && !string.IsNullOrWhiteSpace(t.Text) && t.Bounds.Height > 0);

    private static void Press(Window window, Button button)
    {
        Point centre = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), window) ?? default;
        window.MouseDown(centre, MouseButton.Left);
        window.MouseUp(centre, MouseButton.Left);
        RenderHost.Pump(4);
    }

    // A notices file that is not there.
    private sealed class MissingNotices : INoticesSource
    {
        public string? Read() => null;
    }
}
