// <copyright file="HighScoresRenderTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Styling;
using Avalonia.VisualTree;
using AwesomeAssertions;
using Baffleword.App.Controls;
using Baffleword.App.Services;
using Xunit;

/// <summary>
/// High Scores is centered within about 900 px with a rank column and labeled filter rows, and
/// Achievements is capped too; the lists stay on the look's unruled card face (n7, from A).
/// </summary>
[Collection(HeadlessRenderGroup.Name)]
public sealed class HighScoresRenderTests
{
    private const double Cap = 900;

    private static readonly string[] _labels = ["TableLabel", "BoardLabel", "LettersLabel"];

    [Theory(Timeout = 120_000)]
    [InlineData(1280, 800)]
    [InlineData(1920, 1080)]
    [InlineData(3840, 2160)]
    public async Task HighScores_IsCappedAndCentred_WithARankColumnAndLabelledFilters(int width, int height)
    {
        List<string> problems = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> found = [];
                foreach (ThemeVariant theme in RenderHost.Themes)
                {
                    Control view = Screens.All.Single(s => s.Id == "06-high-scores").Create(theme);
                    Window window = RenderHost.Show(view, theme, width, height);
                    try
                    {
                        RenderHost.Pump();
                        string name = string.Create(CultureInfo.InvariantCulture, $"high scores {width}x{height} {RenderHost.Name(theme)}");
                        double ui = UiScaleHost.ScaleFor(window.ClientSize, UiSize.Auto);
                        Rect panel = InWindow(Named<NineSliceFrame>(view, "ScoresPanel"), window);
                        Expect(found, name, panel.Width <= (Cap * ui) + 1, $"the table ({panel.Width:F0} px) is capped at 900 layout px");

                        // Controls are laid out on whole layout units: the two margins may differ by a couple of them.
                        Expect(found, name, Math.Abs(panel.Left - (width - panel.Right)) <= 2 * ui, $"the table {panel} is centered");
                        Expect(found, name, Named<TextBlock>(view, "RankHead").IsEffectivelyVisible, "the table has a rank column");
                        List<string> ranks = [.. view.GetVisualDescendants().OfType<TextBlock>().Where(t => t.Classes.Contains("rank")).Select(t => t.Text ?? string.Empty)];
                        Expect(found, name, ranks.Count > 0 && ranks[0] == "#1", $"the first row is ranked #1 ({string.Join(", ", ranks)})");
                        foreach (string label in _labels)
                        {
                            Expect(found, name, Named<TextBlock>(view, label).IsEffectivelyVisible, $"{label} labels its row");
                        }

                        Expect(found, name, view.GetVisualDescendants().OfType<Button>().Any(b => b.Content as string == "Classic"), "the plain letters read Classic");
                        RenderHost.SaveCapture(window, string.Create(CultureInfo.InvariantCulture, $"high-scores/{width}x{height}/{RenderHost.Name(theme)}-06-high-scores.png"));
                    }
                    finally
                    {
                        window.Close();
                        (view.DataContext as IDisposable)?.Dispose();
                    }
                }

                return found;
            },
            TestContext.Current.CancellationToken);

        problems.Should().BeEmpty();
    }

    [Fact(Timeout = 60_000)]
    public async Task Achievements_IsCappedAndCentred()
    {
        (Rect list, Rect viewport) = await RenderHost.Session.Dispatch(
            () =>
            {
                Control view = Screens.All.Single(s => s.Id == "07-achievements").Create(ThemeVariant.Light);
                Window window = RenderHost.Show(view, ThemeVariant.Light, 1920, 1080);
                try
                {
                    RenderHost.Pump();
                    ItemsControl sections = Named<ItemsControl>(view, "SectionList");
                    ScrollContentPresenter presenter = sections.FindAncestorOfType<ScrollContentPresenter>()!;
                    return (InWindow(sections, window), InWindow(presenter, window));
                }
                finally
                {
                    window.Close();
                    (view.DataContext as IDisposable)?.Dispose();
                }
            },
            TestContext.Current.CancellationToken);

        list.Width.Should().BeLessThanOrEqualTo((Cap * 1.35) + 1);
        Math.Abs((list.Left - viewport.Left) - (viewport.Right - list.Right)).Should().BeLessThanOrEqualTo(4, "the list is centered in its scroller");
    }

    private static T Named<T>(Control root, string name)
        where T : Control =>
        root.GetVisualDescendants().OfType<T>().FirstOrDefault(c => c.Name == name)
        ?? throw new InvalidOperationException($"No {typeof(T).Name} named {name}.");

    private static Rect InWindow(Control control, Window window) =>
        control.TransformToVisual(window) is { } transform ? new Rect(control.Bounds.Size).TransformToAABB(transform) : default;

    private static void Expect(List<string> problems, string name, bool condition, string what)
    {
        if (!condition)
        {
            problems.Add($"{name}: {what}");
        }
    }
}
