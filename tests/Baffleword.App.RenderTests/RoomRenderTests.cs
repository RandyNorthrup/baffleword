// <copyright file="RoomRenderTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using Avalonia;
using Avalonia.Styling;
using Avalonia.VisualTree;
using AwesomeAssertions;
using Baffleword.App.Controls;
using Baffleword.Fx;
using Baffleword.Fx.Avalonia;
using Xunit;

/// <summary>
/// Every sub-screen shows its own room of the tabletop behind its panels in both themes; the title shows
/// the title scene and the Play hub the tabletop itself.
/// </summary>
[Collection(HeadlessRenderGroup.Name)]
public sealed class RoomRenderTests
{
    // Each screen and the scene it shows, after "tabletop/<theme>".
    private static readonly (string Screen, string Room)[] _rooms =
    [
        ("01-main-menu", "/Title"),
        ("01c-play-hub", string.Empty),
        ("06-high-scores", "/HighScores"),
        ("07-achievements", "/Achievements"),
        ("08-statistics", "/Statistics"),
        ("09-settings", "/Settings"),
        ("10-how-to-play", "/HowToPlay"),
        ("11-about", "/About"),
        ("14-custom-setup", "/Custom"),
    ];

    [Fact(Timeout = 120_000)]
    public async Task PaintingDetailTracksTheDisplayAndReleasesTheLargeTextureOnLowQuality()
    {
        await RenderHost.Session.Dispatch(
            () =>
            {
                ScreenSpec screen = Screens.All.Single(s => s.Id == "10-how-to-play");
                var window = RenderHost.Show(screen.Create(ThemeVariant.Light), ThemeVariant.Light, 800, 600);
                try
                {
                    LivingScene scene = RenderHost.Find<LivingScene>(window);
                    RenderHost.PumpUntil(() => scene.Diagnostics.PaintingWidth == 1536, "the compact painting");
                    scene.QualityMode = FxQualityMode.High;
                    window.Width = 2560;
                    window.Height = 1440;
                    RenderHost.PumpUntil(() => scene.Diagnostics.PaintingWidth == 3072, "the large painting");
                    RenderHost.SaveCapture(window, "rooms/large-how-to-play.png");
                    scene.QualityMode = FxQualityMode.Low;
                    RenderHost.PumpUntil(() => scene.Diagnostics.PaintingWidth == 1536, "the low-quality painting");
                    scene.QualityMode = FxQualityMode.High;
                    window.Width = 800;
                    window.Height = 600;
                    RenderHost.SettleUntilStill(window, Screens.SettleTime);
                    scene.Diagnostics.PaintingWidth.Should().Be(1536);
                    scene.Diagnostics.LastError.Should().BeNull();
                }
                finally
                {
                    window.Close();
                }
            },
            TestContext.Current.CancellationToken);
    }

    [Fact(Timeout = 120_000)]
    public async Task EverySubScreen_ShowsItsOwnRoom_BehindItsPanels_InBothThemes()
    {
        List<string> failures = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> problems = [];
                foreach (ThemeVariant theme in RenderHost.Themes)
                {
                    string name = RenderHost.Name(theme);
                    foreach ((string id, string room) in _rooms)
                    {
                        ThemeRenderTests.RenderScreen(Screens.All.Single(screen => screen.Id == id), theme, window =>
                        {
                            LivingScene scene = RenderHost.Find<LivingScene>(window);
                            RenderHost.PumpUntil(() => scene.Diagnostics.HasTextures, $"the {id} scene's pictures");
                            string expected = $"tabletop/{name}{room}";
                            if (scene.Scene?.Name != expected)
                            {
                                problems.Add($"{name} {id}: shows the scene '{scene.Scene?.Name}', expected '{expected}'");
                            }

                            // Behind its panels: the scene draws before every frame on the screen.
                            List<Visual> order = [.. window.GetVisualDescendants()];
                            int first = order.FindIndex(visual => visual is NineSliceFrame);
                            if (first >= 0 && order.IndexOf(scene) > first)
                            {
                                problems.Add($"{name} {id}: the room draws behind the screen's panels");
                            }
                        });
                    }
                }

                return problems;
            },
            TestContext.Current.CancellationToken);

        failures.Should().BeEmpty();
    }
}
