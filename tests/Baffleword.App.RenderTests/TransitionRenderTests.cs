// <copyright file="TransitionRenderTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Styling;
using AwesomeAssertions;
using Baffleword.App.Effects;
using Baffleword.App.Navigation;
using Baffleword.App.Services;
using Baffleword.App.ViewModels;
using Baffleword.Audio;
using Baffleword.Fx;
using Moq;
using Xunit;

/// <summary>
/// The window cross-fades from one screen to the next in 150 to 200 ms, and under reduced motion the
/// next screen replaces the last at once; the first screen replaces the splash at once.
/// </summary>
[Collection(HeadlessRenderGroup.Name)]
public sealed class TransitionRenderTests
{
    [Fact]
    public void TheCrossFade_TakesBetween150And200Ms_AndReducedMotionHasNone()
    {
        CrossFade fade = MainWindow.TransitionFor(reducedMotion: false).Should().BeOfType<CrossFade>().Subject;

        fade.Duration.Should().BeGreaterThanOrEqualTo(TimeSpan.FromMilliseconds(150)).And.BeLessThanOrEqualTo(TimeSpan.FromMilliseconds(200));
        fade.Duration.Should().Be(MainWindow.CrossFadeDuration);
        MainWindow.TransitionFor(reducedMotion: true).Should().BeNull("under reduced motion a screen replaces the last at once");
    }

    [Theory(Timeout = 60_000)]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NavigatingInTheWindow_CrossFadesUnlessMotionIsReduced(bool reducedMotion)
    {
        (bool FirstInstant, IPageTransition? Second, object? Shown) result = await RenderHost.Session.Dispatch(
            () =>
            {
                var navigation = new Mock<INavigationService>();
                var fx = new FxService();
                fx.SetReducedMotion(reducedMotion);
                var broadcaster = new FxBroadcaster(fx);
                var toasts = new ToastService(new Mock<IAudioManager> { DefaultValue = DefaultValue.Mock }.Object);
                var window = new MainWindow(navigation.Object, toasts, NullFxService.Instance, broadcaster) { Width = 1280, Height = 800 };
                RenderHost.Show(window, ThemeVariant.Light);
                try
                {
                    var area = window.FindControl<TransitioningContentControl>("ContentArea")!;
                    bool noneBeforeNavigating = area.PageTransition is null;
                    var menu = new HowToPlayViewModel(Screens.Navigation());
                    var next = Screens.HowToPlayAt("Arcade");

                    navigation.SetupGet(n => n.CurrentViewModel).Returns(menu);
                    navigation.Raise(n => n.NavigationChanged += null, EventArgs.Empty);
                    bool firstInstant = noneBeforeNavigating && area.PageTransition is null;
                    navigation.SetupGet(n => n.CurrentViewModel).Returns(next);
                    navigation.Raise(n => n.NavigationChanged += null, EventArgs.Empty);
                    RenderHost.Pump(2);
                    return (firstInstant, area.PageTransition, area.Content);
                }
                finally
                {
                    window.Close();
                }
            },
            TestContext.Current.CancellationToken);

        result.FirstInstant.Should().BeTrue("the window has no transition of its own (a screen set directly swaps at once), and the first screen replaces the splash at once");
        if (reducedMotion)
        {
            result.Second.Should().BeNull("under reduced motion the next screen replaces the last at once");
        }
        else
        {
            result.Second.Should().BeOfType<CrossFade>().Which.Duration.Should().Be(MainWindow.CrossFadeDuration);
        }

        result.Shown.Should().BeOfType<HowToPlayViewModel>();
    }
}
