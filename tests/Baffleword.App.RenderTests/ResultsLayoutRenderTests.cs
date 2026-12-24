// <copyright file="ResultsLayoutRenderTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Styling;
using Avalonia.VisualTree;
using AwesomeAssertions;
using Baffleword.App.Controls;
using Xunit;

/// <summary>
/// The results' heading and buttons stay on screen, outside the scroller, on the award card and the trophy
/// stage at every size; a moment's phrase isn't repeated between the ribbon and the chip (n1).
/// </summary>
[Collection(HeadlessRenderGroup.Name)]
public sealed class ResultsLayoutRenderTests
{
    private static readonly string[] _screens = ["04-round-results", "04d-round-results-trophy", "05-round-results-missed-expanded", "16c-round-results-daily-streak"];
    private static readonly (int Width, int Height)[] _sizes = [(800, 600), (1280, 800), (1920, 1080)];

    /// <summary>Gets the results screens at the window sizes they are laid out at.</summary>
    public static TheoryData<string, int, int> Cases
    {
        get
        {
            var cases = new TheoryData<string, int, int>();
            foreach (string id in _screens)
            {
                foreach ((int width, int height) in _sizes)
                {
                    cases.Add(id, width, height);
                }
            }

            return cases;
        }
    }

    [Theory(Timeout = 120_000)]
    [MemberData(nameof(Cases))]
    public async Task TheHeadingAndTheButtons_StayOnScreen_OutsideTheScroller(string screenId, int width, int height)
    {
        List<string> problems = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> found = [];
                ScreenSpec spec = Screens.All.Single(s => s.Id == screenId);
                foreach (ThemeVariant theme in RenderHost.Themes)
                {
                    Control view = spec.Create(theme);
                    Window window = RenderHost.Show(view, theme, width, height);
                    try
                    {
                        spec.AfterShow?.Invoke(window);
                        RenderHost.Pump();
                        string name = string.Create(CultureInfo.InvariantCulture, $"{screenId} {width}x{height} {RenderHost.Name(theme)}");
                        var screen = new Rect(window.ClientSize);
                        ScrollViewer scroller = Named<ScrollViewer>(view, "ResultsScroller");
                        Control heading = Named<HeadingText>(view, "TitleLine");
                        Control actions = Named<WrapPanel>(view, "ResultsActions");
                        Button primary = view.GetVisualDescendants().OfType<Button>().First(b => b.Name is "NewRoundButton" or "PracticeButton" && b.IsEffectivelyVisible);
                        Expect(found, name, screen.Contains(InWindow(heading, window)), "the heading is on screen");
                        Expect(found, name, screen.Contains(InWindow(primary, window)), $"{primary.Name} is on screen");
                        Expect(found, name, screen.Contains(InWindow(actions, window)), "the button row is on screen");
                        Expect(found, name, !actions.GetVisualAncestors().Contains(scroller) && !heading.GetVisualAncestors().Contains(scroller), "the heading and the buttons are outside the scroller");
                        if (screenId.StartsWith("16c", StringComparison.Ordinal))
                        {
                            Expect(found, name, !Named<TextBlock>(view, "StreakText").IsEffectivelyVisible, "the streak chip doesn't repeat the ribbon's streak");
                        }

                        if (width == 800)
                        {
                            RenderHost.SaveCapture(window, string.Create(CultureInfo.InvariantCulture, $"results/{width}x{height}/{RenderHost.Name(theme)}-{screenId}.png"));
                        }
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
