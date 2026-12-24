// <copyright file="AppStylesRenderTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using AwesomeAssertions;
using Xunit;

/// <summary>
/// Renders the real app styles through Skia in a headless window so XAML style and animation errors
/// that unit tests of view models cannot see fail the build.
/// </summary>
[Collection(HeadlessRenderGroup.Name)]
public sealed class AppStylesRenderTests
{
    // A render that never completes must fail fast rather than hang the CI job.
    [Fact(Timeout = 60_000)]
    public async Task AppStyles_ToastAndPlainBorders_RenderWithoutStyleOrAnimationErrors()
    {
        (bool rendered, bool toastAnimated) = await RenderHost.Session.Dispatch(
            () =>
            {
                var toast = new Border { Child = new TextBlock { Text = "Achievement unlocked" } };
                toast.Classes.Add("toast");
                var window = new Window
                {
                    Width = 400,
                    Height = 300,
                    Content = new StackPanel { Children = { toast, new Border { Child = new TextBlock { Text = "plain" } } } },
                };

                window.Show();
                Dispatcher.UIThread.RunJobs();
                using Bitmap? frame = window.CaptureRenderedFrame();

                // The slide-in animation assigns the toast its own transform; no transform means it never ran.
                bool animated = toast.RenderTransform is not null;
                window.Close();
                return (frame is not null, animated);
            },
            TestContext.Current.CancellationToken);

        rendered.Should().BeTrue();
        toastAnimated.Should().BeTrue("the toast slide-in animation should drive the toast's transform");
    }
}
