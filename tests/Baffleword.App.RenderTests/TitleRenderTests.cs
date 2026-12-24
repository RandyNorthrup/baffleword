// <copyright file="TitleRenderTests.cs" company="Randy Northrup">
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
using Baffleword.App.Navigation;
using Baffleword.App.ViewModels;
using Baffleword.App.Views;
using Baffleword.Fx.Avalonia;
using Moq;
using Xunit;

/// <summary>Checks the illustrated game's title in real windows and through its normal navigation controls.</summary>
[Collection(HeadlessRenderGroup.Name)]
public sealed class TitleRenderTests
{
    [Theory(Timeout = 120_000)]
    [InlineData(800, 600)]
    [InlineData(1280, 720)]
    [InlineData(1280, 800)]
    [InlineData(1920, 1080)]
    [InlineData(2560, 1080)]
    public async Task TheLodgeFramesEveryMenuActionBesideTheBoard(int width, int height)
    {
        await RenderHost.Session.Dispatch(
            () =>
            {
                HeadlessTestApp.Looks.Show(Looks.LookContext.Menus);
                foreach (ThemeVariant theme in RenderHost.Themes)
                {
                    var view = new MainMenuView { DataContext = Screens.MainMenu() };
                    Window window = RenderHost.Show(view, theme, width, height);
                    try
                    {
                        LivingScene scene = RenderHost.Find<LivingScene>(window);
                        RenderHost.PumpUntil(() => scene.Diagnostics.HasTextures, "the lodge scene");
                        RenderHost.Pump(3);
                        Rect Area(Control control) => new Rect(control.Bounds.Size).TransformToAABB(control.TransformToVisual(window)!.Value);
                        var viewport = new Rect(window.ClientSize);
                        Image wordmark = RenderHost.Find<Image>(view, image => image.Name == "Wordmark");
                        wordmark.Source.Should().NotBeNull();
                        view.GetVisualDescendants().OfType<Image>().Count(image => image.IsEffectivelyVisible).Should().Be(1, "the illustration contains no title and a single image supplies the wordmark");
                        view.GetVisualDescendants().OfType<TextBlock>().Should().NotContain(label => label.Text == "BAFFLEWORD", "a second title must never be overlaid on the logo");
                        view.GetVisualDescendants().OfType<Baffleword.App.Controls.HeadingText>().Should().BeEmpty("the menu has no second title layer");
                        List<Button> buttons = [.. view.GetVisualDescendants().OfType<Button>().Where(b => b.IsEffectivelyVisible)];
                        buttons.Select(b => b.Content?.ToString()).Should().Equal("Play", "High Scores", "Achievements", "Statistics", "How to Play", "Settings", "About", "Quit");
                        foreach (Button button in buttons)
                        {
                            Rect bounds = Area(button);
                            viewport.Contains(bounds).Should().BeTrue();
                            bounds.Height.Should().BeGreaterThanOrEqualTo(40);
                            bounds.Right.Should().BeLessThan(width * 0.50);
                            button.Focusable.Should().BeTrue();
                            bounds.Intersects(Area(wordmark)).Should().BeFalse();
                            buttons.Where(other => other != button).Select(Area).Should().OnlyContain(other => !other.Deflate(1).Intersects(bounds));
                        }

                        Control footer = RenderHost.Find<Control>(view, control => control.Name == "Footer");
                        Area(footer).Top.Should().BeGreaterThan(buttons.Max(b => Area(b).Bottom) + 8);
                        RenderHost.SaveCapture(window, $"title/{RenderHost.Name(theme)}-title-{width}x{height}.png");
                    }
                    finally
                    {
                        window.Close();
                    }
                }
            },
            TestContext.Current.CancellationToken);
    }

    [Fact(Timeout = 60_000)]
    public async Task PlayOpensThePlayHubFromTheVisibleButton()
    {
        await RenderHost.Session.Dispatch(
            () =>
            {
                var navigation = new Mock<INavigationService>();
                var view = new MainMenuView { DataContext = new MainMenuViewModel(navigation.Object, new Services.AllWorldsReached(), Screens.AppExit()) };
                Window window = RenderHost.Show(view, ThemeVariant.Dark, 800, 600);
                try
                {
                    Button play = RenderHost.Find<Button>(view, button => button.Name == "PlayButton");
                    Point point = play.TranslatePoint(new Point(play.Bounds.Width / 2, play.Bounds.Height / 2), window)!.Value;
                    window.MouseDown(point, MouseButton.Left);
                    window.MouseUp(point, MouseButton.Left);
                    navigation.Verify(n => n.NavigateTo<PlayViewModel>(), Times.Once);
                }
                finally
                {
                    window.Close();
                }
            },
            TestContext.Current.CancellationToken);
    }
}
