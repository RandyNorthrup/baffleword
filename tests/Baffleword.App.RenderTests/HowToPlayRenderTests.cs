// <copyright file="HowToPlayRenderTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Styling;
using Avalonia.VisualTree;
using AwesomeAssertions;
using Baffleword.App.ViewModels;
using Baffleword.App.Views;
using Xunit;

/// <summary>
/// How to Play shows its seven section tabs and one section at a time, opening a chosen section at its
/// top, and draws its lists with bullets beside hanging lines, never a typed dash.
/// </summary>
[Collection(HeadlessRenderGroup.Name)]
public sealed class HowToPlayRenderTests
{
    [Fact(Timeout = 60_000)]
    public async Task TheTabs_ShowOneSectionAtATime_WithDrawnBullets()
    {
        List<string> problems = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> found = [];
                var guide = new HowToPlayViewModel(Screens.Navigation());
                var view = new HowToPlayView { DataContext = guide };
                Window window = RenderHost.Show(view, ThemeVariant.Light, 1280, 800);
                try
                {
                    RenderHost.Pump();
                    List<string> tabs = [.. view.GetVisualDescendants().OfType<Button>().Where(b => b.Classes.Contains("tab")).Select(b => b.Content as string ?? string.Empty)];
                    Expect(tabs.SequenceEqual(["Basics", "Play Styles", "Daily", "Variants", "Arcade", "Math", "Scoring"]), $"the seven tabs show ({string.Join(", ", tabs)})");
                    Expect(Shown(view).Contains("The Boards") && !Shown(view).Contains("Levels and Stars"), "Basics shows alone");

                    ScrollViewer scroller = view.GetVisualDescendants().OfType<ScrollViewer>().Single(s => s.Name == "GuideScroller");
                    scroller.Offset = new Vector(0, 200);
                    guide.Sections[4].SelectCommand.Execute(null);
                    RenderHost.Pump(2);
                    Expect(Shown(view).Contains("Levels and Stars") && !Shown(view).Contains("The Boards"), "choosing Arcade shows the Arcade section");
                    Expect(scroller.Offset.Y < 0.5, "a section opens at its top");

                    List<TextBlock> bullets = [.. view.GetVisualDescendants().OfType<TextBlock>().Where(t => t.Classes.Contains("guide-bullet") && t.IsEffectivelyVisible)];
                    Expect(bullets.Count >= 10 && bullets.All(b => b.Text == "•"), $"the lists are drawn with bullets ({bullets.Count})");
                    Expect(!Shown(view).Any(text => text.StartsWith("- ", StringComparison.Ordinal)), "no line starts with a typed dash");
                    RenderHost.SaveCapture(window, "how-to-play/light-arcade-1280x800.png");
                }
                finally
                {
                    window.Close();
                }

                return found;

                void Expect(bool condition, string what)
                {
                    if (!condition)
                    {
                        found.Add("expected " + what);
                    }
                }
            },
            TestContext.Current.CancellationToken);

        problems.Should().BeEmpty();
    }

    private static List<string> Shown(Control view) =>
        [.. view.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text ?? string.Empty)];
}
