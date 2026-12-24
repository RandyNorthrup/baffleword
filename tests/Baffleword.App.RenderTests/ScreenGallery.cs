// <copyright file="ScreenGallery.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Baffleword.App.Looks;
using Xunit;

/// <summary>
/// A review tool: renders any screens, in any looks, at any window sizes, and writes the pictures and a report of small,
/// low-contrast, cut-off and out-of-window content to the capture folder's <c>gallery</c>. It runs only when asked for
/// (<c>-- xUnit.Explicit=only</c>), with the choices in the environment: <c>BAFFLEWORD_GALLERY_SIZES</c>
/// (<c>3440x1440,1024x768</c>), <c>BAFFLEWORD_GALLERY_SCREENS</c> (screen id prefixes), <c>BAFFLEWORD_GALLERY_LOOKS</c>
/// (look ids) and <c>BAFFLEWORD_GALLERY_THEMES</c>.
/// </summary>
[Collection(HeadlessRenderGroup.Name)]
public sealed class ScreenGallery
{
    [Fact(Explicit = true)]
    public async Task RenderTheChosenScreens()
    {
        string[] sizes = Choice("SIZES", "3440x1440");
        string[] themes = Choice("THEMES", "light,dark");
        string[] looks = Choice("LOOKS", LookCatalog.MenuLookId);
        string[] prefixes = Choice("SCREENS", string.Empty);
        List<string> report = [];
        foreach (string look in looks)
        {
            foreach (string size in sizes)
            {
                int[] edges = [.. size.Split('x').Select(edge => int.Parse(edge, CultureInfo.InvariantCulture))];
                foreach (ScreenSpec screen in Screens.All.Where(s => !s.Id.Contains("minimum-size", StringComparison.Ordinal) && (prefixes.Length == 0 || prefixes.Any(p => s.Id.StartsWith(p, StringComparison.Ordinal)))))
                {
                    foreach (string theme in themes)
                    {
                        report.AddRange(await RenderHost.Session.Dispatch(() => Render(screen, look, edges[0], edges[1], theme), TestContext.Current.CancellationToken));
                    }
                }
            }
        }

        await RenderHost.Session.Dispatch(() => HeadlessTestApp.Looks.Show(LookContext.Menus), CancellationToken.None);
        string file = Path.Combine(RenderHost.CaptureDirectory, "gallery", "report.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        await File.WriteAllLinesAsync(file, report, TestContext.Current.CancellationToken);
    }

    private static string[] Choice(string name, string fallback) =>
        (Environment.GetEnvironmentVariable("BAFFLEWORD_GALLERY_" + name) ?? fallback).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static List<string> Render(ScreenSpec screen, string look, int width, int height, string themeName)
    {
        ThemeVariant theme = themeName == "dark" ? ThemeVariant.Dark : ThemeVariant.Light;
        string label = $"{look} {width}x{height} {themeName} {screen.Id}";
        RenderLogSink.Instance.Drain();
        HeadlessTestApp.Looks.ShowLook(look);
        Control view = screen.Create(theme);
        Window window = RenderHost.Show(view, theme, width, height);
        try
        {
            screen.AfterShow?.Invoke(window);
            RenderHost.SettleUntilStill(window, Screens.SettleTime);
            RawFrame shown = RawFrame.Last(window);
            shown.SavePng(Path.Combine("gallery", look, $"{width}x{height}", $"{themeName}-{screen.Id}.png"));
            List<string> problems = [.. TextContrast.SmallText(window), .. LookGates.Outside(window, screen.Id), .. CutOff(window)];
            problems.AddRange(TextContrast.Measure(window, shown, redraw: false).Where(reading => !reading.Passes).Select(reading => reading.ToString()));
            problems.AddRange(RenderLogSink.Instance.Drain().Select(entry => entry.ToString()));
            return [.. problems.Select(problem => $"{label}: {problem}")];
        }
        finally
        {
            window.Close();
            (view.DataContext as IDisposable)?.Dispose();
            RenderHost.Pump(1);
        }
    }

    // Text that its own box trims or overflows, or that something other than a scrolling list cuts.
    private static IEnumerable<string> CutOff(Window window)
    {
        foreach (TextBlock text in RenderHost.FindAll<TextBlock>(window, t => t.IsEffectivelyVisible && !string.IsNullOrWhiteSpace(t.Text ?? t.Inlines?.Text) && t.Bounds.Width > 0))
        {
            string shown = (text.Text ?? text.Inlines?.Text)!;
            shown = shown.Length > 60 ? shown[..60] + "…" : shown;
            if (text.TextLayout.TextLines.Any(line => line.HasCollapsed))
            {
                yield return $"'{shown}' is trimmed";
            }

            if (text.TextLayout.Width > text.Bounds.Width + 1 || text.TextLayout.Height > text.Bounds.Height + 1)
            {
                yield return $"'{shown}' needs {text.TextLayout.Width:F0} x {text.TextLayout.Height:F0} and has {text.Bounds.Width:F0} x {text.Bounds.Height:F0}";
            }

            if (text.GetVisualAncestors().OfType<ScrollContentPresenter>().Any())
            {
                continue;
            }

            Rect box = new Rect(text.Bounds.Size).TransformToAABB(text.TransformToVisual(window) ?? Matrix.Identity);
            foreach (Visual clip in text.GetVisualAncestors().Where(v => v.ClipToBounds))
            {
                Rect bounds = new Rect(clip.Bounds.Size).TransformToAABB(clip.TransformToVisual(window) ?? Matrix.Identity).Inflate(1);
                if (!bounds.Contains(box))
                {
                    yield return $"'{shown}' at {box} is cut by {clip.GetType().Name} at {bounds}";
                    break;
                }
            }
        }
    }
}
