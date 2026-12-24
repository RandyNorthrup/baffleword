// <copyright file="ArcadeHubRenderTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using System.Globalization;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.VisualTree;
using AwesomeAssertions;
using Baffleword.App.Looks;
using Baffleword.App.ViewModels;
using Xunit;

/// <summary>
/// The Arcade hub shows picture cards (the world's thumbnail with its name over the art, stars and levels as
/// chips), locked worlds muted with a lock and the stars they still need; it works by keyboard and fits 800 x 600.
/// </summary>
[Collection(HeadlessRenderGroup.Name)]
public sealed class ArcadeHubRenderTests
{
    [Theory(Timeout = 120_000)]
    [InlineData(800, 600)]
    [InlineData(1280, 800)]
    [InlineData(1920, 1080)]
    public async Task TheHub_ShowsAPictureCardPerWorld_TheLockedOnesMuted(int width, int height)
    {
        List<string> problems = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> found = [];
                foreach (ThemeVariant theme in RenderHost.Themes)
                {
                    Control view = Screens.All.Single(s => s.Id == "17-arcade-hub").Create(theme);
                    Window window = RenderHost.Show(view, theme, width, height);
                    try
                    {
                        RenderHost.Pump();
                        string name = string.Create(CultureInfo.InvariantCulture, $"hub {width}x{height} {RenderHost.Name(theme)}");
                        var hub = (ArcadeHubViewModel)view.DataContext!;
                        Expect(found, name, hub.Worlds.All(card => card.HasThumbnail), "every world card has its picture");
                        foreach (ArcadeWorldCardViewModel card in hub.Worlds)
                        {
                            HeadlessTestApp.Looks.Catalog!.TryGet(card.Standing.World.LookId, out LookDefinition? look);
                            using var original = (Bitmap)HeadlessTestApp.Looks.LoadThumbnail(look!)!;
                            (double brightness, double saturation) = Tone((Bitmap)card.Thumbnail!);
                            (double fullBrightness, double fullSaturation) = Tone(original);
                            bool muted = saturation < fullSaturation * 0.6;
                            Expect(found, name, muted == card.IsLocked, $"{card.Name}'s picture is {(muted ? "muted" : "in full color")} while {(card.IsLocked ? "locked" : "reached")}");
                            Expect(found, name, brightness >= Math.Min(fullBrightness, 0.3) - 0.02, $"{card.Name}'s picture is bright enough to make out ({brightness:F2}, from {fullBrightness:F2})");
                        }

                        List<Image> pictures = [.. view.GetVisualDescendants().OfType<Image>().Where(image => image.Source is Bitmap && image.IsEffectivelyVisible && image.DataContext is ArcadeWorldCardViewModel)];
                        Expect(found, name, pictures.Count > 0, "the cards draw their pictures");
                        ItemsControl worlds = view.GetVisualDescendants().OfType<ItemsControl>().First(c => c.Name == "WorldList");
                        Rect list = worlds.TransformToVisual(window) is { } m ? new Rect(worlds.Bounds.Size).TransformToAABB(m) : default;
                        Expect(found, name, list.Left >= 0 && list.Right <= width + 0.5, $"the world list {list} fits the window's width");
                        int columns = worlds.GetRealizedContainers().Select(card => Math.Round(card.TranslatePoint(default, window)!.Value.X)).Distinct().Count();
                        Expect(found, name, columns == (width == 800 ? 2 : 3), $"the worlds stand in {columns} columns");
                        Button play = view.GetVisualDescendants().OfType<Button>().First(b => b.DataContext is ArcadeWorldCardViewModel { CanPlay: true } && b.IsEffectivelyVisible);
                        Expect(found, name, play.Focusable && play.IsEnabled, "a reached world's Play takes the keyboard");
                        RenderHost.SaveCapture(window, string.Create(CultureInfo.InvariantCulture, $"arcade-hub/{width}x{height}/{RenderHost.Name(theme)}-17-arcade-hub.png"));
                        ScrollViewer scroller = RenderHost.Find<ScrollViewer>(view, control => control.Name == "HubScroller");
                        Rect viewport = new Rect(scroller.Bounds.Size).TransformToAABB(scroller.TransformToVisual(window)!.Value);
                        Rect OnScreen(Control control) => new Rect(control.Bounds.Size).TransformToAABB(control.TransformToVisual(window)!.Value);
                        Expect(found, name, viewport.Contains(OnScreen(play).Center), "the campaign starts in the first viewport");
                        Button shortcut = RenderHost.Find<Button>(view, button => Equals(button.Content, "Other Modes"));
                        shortcut.Focus(NavigationMethod.Tab);
                        window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
                        window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
                        RenderHost.Pump();
                        Button endless = RenderHost.Find<Button>(view, button => button.Name == "PlayEndlessButton");
                        Expect(found, name, endless.IsFocused && viewport.Contains(OnScreen(endless).Center), "Other modes moves keyboard focus and the viewport to Endless");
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

    // A picture's average brightness, and its average saturation (how far each pixel's channels lie apart, for its brightest).
    private static (double Brightness, double Saturation) Tone(Bitmap bitmap)
    {
        PixelSize size = bitmap.PixelSize;
        int stride = size.Width * 4;
        byte[] pixels = new byte[stride * size.Height];
        IntPtr buffer = Marshal.AllocHGlobal(pixels.Length);
        try
        {
            bitmap.CopyPixels(new PixelRect(size), buffer, pixels.Length, stride);
            Marshal.Copy(buffer, pixels, 0, pixels.Length);
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }

        double brightness = 0;
        double saturation = 0;
        for (int i = 0; i < pixels.Length; i += 4)
        {
            int most = Math.Max(pixels[i], Math.Max(pixels[i + 1], pixels[i + 2]));
            int least = Math.Min(pixels[i], Math.Min(pixels[i + 1], pixels[i + 2]));
            brightness += (pixels[i] + pixels[i + 1] + pixels[i + 2]) / 3d / byte.MaxValue;
            saturation += most == 0 ? 0 : (most - least) / (double)most;
        }

        int count = pixels.Length / 4;
        return (brightness / count, saturation / count);
    }

    private static void Expect(List<string> problems, string name, bool condition, string what)
    {
        if (!condition)
        {
            problems.Add($"{name}: {what}");
        }
    }
}
