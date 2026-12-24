// <copyright file="SmallFixesRenderTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using AwesomeAssertions;
using Baffleword.App.Controls;
using Xunit;

/// <summary>
/// The small screen fixes, as players see them at 800 x 600: every dialog title in the h1 heading, the
/// Play hub's jump strip and bottom scroll cue, the board-code Paste button, Custom's toggles aligned (n2),
/// the Daily's Completed pill (n3), and the title footer clear of the menu (n6).
/// </summary>
[Collection(HeadlessRenderGroup.Name)]
public sealed class SmallFixesRenderTests
{
    [Fact(Timeout = 120_000)]
    public async Task TheSmallFixes_ShowAt800By600()
    {
        List<string> problems = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> found = [];
                foreach (ThemeVariant theme in RenderHost.Themes)
                {
                    string name = RenderHost.Name(theme);
                    Show("02c-game-casual-finish", theme, (view, _) =>
                    {
                        HeadingText title = Named<HeadingText>(view, "FinishTitle");
                        Expect(found, name, title.IsEffectivelyVisible && title.Classes.Contains("h1"), "the Finish dialog's title is the h1 heading");
                    });

                    Show("01b-main-menu-minimum-size", theme, (view, window) =>
                    {
                        Rect footer = InWindow(Named<Control>(view, "Footer"), window);
                        double lastRow = view.GetVisualDescendants().OfType<Button>().Where(b => b.IsEffectivelyVisible && b.Content is "Settings" or "About" or "Quit").Max(b => InWindow(b, window).Bottom);
                        Expect(found, name, footer.Top - lastRow >= 12, $"the footer {footer} keeps clear of the menu's last row (bottom {lastRow:F0})");
                        RenderHost.SaveCapture(window, $"small-fixes/{name}-title-800x600.png");
                    });

                    Show("15-play-hub-daily-played", theme, (view, window) =>
                    {
                        WrapPanel strip = Named<WrapPanel>(view, "JumpStrip");
                        List<string> jumps = [.. strip.Children.OfType<Button>().Select(b => b.Content as string ?? string.Empty)];
                        Expect(found, name, strip.IsEffectivelyVisible && jumps.SequenceEqual(["Daily", "Tournament", "Casual", "Custom", "Variants", "Math", "Arcade", "Online"]), $"the jump strip reads {string.Join(", ", jumps)}");
                        ScrollViewer scroller = Named<ScrollViewer>(view, "HubScroller");
                        Expect(found, name, Named<Border>(view, "ScrollCue").IsEffectivelyVisible, "the scroll cue shows while more lies below");
                        Border status = view.GetVisualDescendants().OfType<Border>().First(b => b.Classes.Contains("daily-status") && b.IsEffectivelyVisible && b.FindAncestorOfType<NineSliceFrame>() is { } card && card.Classes.Contains("completed"));
                        Expect(found, name, Same(status.Background, RenderHost.Resource<IBrush>("SuccessBrush", theme)), "a completed Daily's status is a success pill");
                        RenderHost.SaveCapture(window, $"small-fixes/{name}-play-hub-800x600.png");

                        Named<Button>(view, "JumpToArcade").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        RenderHost.Pump();
                        Rect arcade = InWindow(Named<Grid>(view, "ArcadeSection"), window);
                        Rect viewport = new Rect(scroller.Viewport).TransformToAABB(scroller.TransformToVisual(window)!.Value);
                        Expect(found, name, viewport.Intersects(arcade), $"the Arcade jump brings its section {arcade} into the hub {viewport}");
                        Button paste = Named<Button>(view, "PasteCodeButton");
                        Expect(found, name, paste.IsEnabled, "Paste sits beside the board-code field");
                        scroller.Offset = new Vector(0, scroller.Extent.Height);
                        RenderHost.Pump();
                        Expect(found, name, !Named<Border>(view, "ScrollCue").IsEffectivelyVisible, "the scroll cue hides at the hub's end");
                        RenderHost.SaveCapture(window, $"small-fixes/{name}-play-hub-end-800x600.png");
                    });

                    Show("14b-custom-setup-minimum-size", theme, (view, window) =>
                    {
                        double numbers = InWindow(Named<CheckBox>(view, "NumbersToggle"), window).Top;
                        double cipher = InWindow(Named<CheckBox>(view, "CipherToggle"), window).Top;
                        Expect(found, name, Math.Abs(numbers - cipher) <= 0.5, $"Numbers ({numbers:F1}) and Cipher ({cipher:F1}) align at the top");
                    });
                }

                return found;
            },
            TestContext.Current.CancellationToken);

        problems.Should().BeEmpty();
    }

    private static void Show(string screenId, ThemeVariant theme, Action<Control, Window> check)
    {
        ScreenSpec spec = Screens.All.Single(s => s.Id == screenId);
        Control view = spec.Create(theme);
        Window window = RenderHost.Show(view, theme, 800, 600);
        try
        {
            spec.AfterShow?.Invoke(window);
            RenderHost.Pump();
            check(view, window);
        }
        finally
        {
            window.Close();
            (view.DataContext as IDisposable)?.Dispose();
        }
    }

    private static T Named<T>(Control root, string name)
        where T : Control =>
        root.GetVisualDescendants().OfType<T>().FirstOrDefault(c => c.Name == name)
        ?? throw new InvalidOperationException($"No {typeof(T).Name} named {name}.");

    private static Rect InWindow(Control control, Window window) =>
        new Rect(control.Bounds.Size).TransformToAABB(control.TransformToVisual(window) ?? throw new InvalidOperationException("Not in the window."));

    private static bool Same(IBrush? a, IBrush? b) =>
        a is ISolidColorBrush x && b is ISolidColorBrush y && x.Color == y.Color;

    private static void Expect(List<string> problems, string name, bool condition, string what)
    {
        if (!condition)
        {
            problems.Add($"{name}: {what}");
        }
    }
}
