// <copyright file="ReadabilityGateRenderTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Styling;
using Avalonia.VisualTree;
using AwesomeAssertions;
using Baffleword.App.Looks;
using Baffleword.App.ViewModels;
using Baffleword.App.Views;
using Baffleword.Core.Setup;
using Xunit;

/// <summary>
/// The readability gates: on every screen, in both themes, at the smallest
/// supported window (800 x 600), 16:9 at 720p (1280 x 720), the Steam Deck's (1280 x 800) and full HD (1920 x 1080),
/// and on the round screens in each scape, every visible text is at least 14 px on screen and reaches 4.5:1 against the
/// pixels drawn behind it (see <see cref="TextContrast"/>). Each screen, size and theme is a case of its own. Every
/// render is saved under the capture folder's <c>readability</c> and <c>scapes</c> folders for review, next to the
/// lowest readings of each size and theme (see <see cref="ReadabilityGateFixture"/>). The look gates:
/// every world's and scape's gameplay screens, in both themes, at 800 x 600 and 1280 x 800, at 1920 x 1080 (the Large
/// trait) and at 3840 x 2160 (FourK), with their key parts inside the window, saved under <c>looks</c> (see
/// <see cref="LookGates"/>). The Play hub's scape pickers are screens of their own, so the gates above judge
/// them at the four sizes up to full HD, and at the 3840 x 2160 layout (FourK).
/// </summary>
/// <param name="gate">Collects the readings of every case.</param>
[Collection(HeadlessRenderGroup.Name)]
public sealed class ReadabilityGateRenderTests(ReadabilityGateFixture gate) : IClassFixture<ReadabilityGateFixture>
{
    private static readonly (int Width, int Height)[] _sizes = [(800, 600), (1280, 720), (1280, 800), (1920, 1080)];

    // The other shapes a desktop window takes: a 4:3 monitor and a 21:9 ultrawide.
    private static readonly (int Width, int Height)[] _otherShapes = [(1024, 768), (3440, 1440)];

    private static readonly string[] _themes = ["light", "dark"];

    private static readonly string[] _styles = [nameof(PlayStyle.Casual), nameof(PlayStyle.Tournament)];

    // The screens that open a round's scape: the round, its dialogs and its results.
    private static readonly string[] _roundScreens =
    [
        "02-game", "02b-game-casual", "02c-game-casual-finish", "03-game-paused", "04-round-results", "04d-round-results-trophy", "05-round-results-missed-expanded",
        "16-round-results-daily",
    ];

    // Every screen but the minimum-size variants, which the sizes here already cover.
    public static TheoryData<string, int, int, string> ScreensSizesAndThemes => EveryScreenAt(_sizes);

    // The same screens on a 4:3 monitor and a 21:9 ultrawide.
    public static TheoryData<string, int, int, string> ScreensOnOtherShapes => EveryScreenAt(_otherShapes);

    public static TheoryData<string, string, int, int, string> RoundScreensScapesSizesAndThemes
    {
        get
        {
            var data = new TheoryData<string, string, int, int, string>();
            foreach (string screen in _roundScreens)
            {
                foreach (string style in _styles)
                {
                    foreach ((int width, int height) in _sizes)
                    {
                        foreach (string theme in _themes)
                        {
                            data.Add(screen, style, width, height, theme);
                        }
                    }
                }
            }

            return data;
        }
    }

    // The scape pickers at the 3840 x 2160 layout, in both themes.
    public static TheoryData<string, string> ScapePickersAtFourK
    {
        get
        {
            var data = new TheoryData<string, string>();
            foreach (string screen in Screens.ScapePickerScreens)
            {
                foreach (string theme in _themes)
                {
                    data.Add(screen, theme);
                }
            }

            return data;
        }
    }

    // The changed screens (the title with Quit, Settings with its Display section) at the 3840 x 2160
    // layout too, in both themes; every screen above runs at the four sizes with the UI scale.
    public static TheoryData<string, string> ChangedScreensAtFourK
    {
        get
        {
            var data = new TheoryData<string, string>();
            foreach (string screen in new[] { "01-main-menu", "09-settings" })
            {
                foreach (string theme in _themes)
                {
                    data.Add(screen, theme);
                }
            }

            return data;
        }
    }

    [Theory(Timeout = 60_000)]
    [MemberData(nameof(ScreensSizesAndThemes))]
    public Task EveryScreen_KeepsItsTextLargeEnough_AndReadableOnWhatIsDrawnBehindIt(string screenId, int width, int height, string themeName) =>
        InspectScreenAsync(screenId, width, height, themeName, TestContext.Current.CancellationToken);

    [Theory(Timeout = 300_000)]
    [Trait(LookGates.Size, LookGates.Large)]
    [MemberData(nameof(ScreensOnOtherShapes))]
    public Task EveryScreen_KeepsItsTextLargeEnough_AndReadable_OnFourByThreeAndUltrawideWindows(string screenId, int width, int height, string themeName) =>
        InspectScreenAsync(screenId, width, height, themeName, TestContext.Current.CancellationToken);

    [Theory(Timeout = 300_000)]
    [Trait(LookGates.Size, LookGates.FourK)]
    [MemberData(nameof(ScapePickersAtFourK))]
    public Task ThePlayHubsScapePickers_KeepTheirTextLargeEnough_AndReadable_AtFourK(string screenId, string themeName) =>
        InspectScreenAsync(screenId, 3840, 2160, themeName, TestContext.Current.CancellationToken);

    [Theory(Timeout = 300_000)]
    [Trait(LookGates.Size, LookGates.FourK)]
    [MemberData(nameof(ChangedScreensAtFourK))]
    public Task TheChangedScreens_KeepTheirTextLargeEnough_AndReadable_AtFourK(string screenId, string themeName) =>
        InspectScreenAsync(screenId, 3840, 2160, themeName, TestContext.Current.CancellationToken);

    [Theory(Timeout = 60_000)]
    [MemberData(nameof(RoundScreensScapesSizesAndThemes))]
    public async Task TheRoundScreens_InEachScape_KeepTheirTextLargeEnough_AndReadable(string screenId, string styleName, int width, int height, string themeName)
    {
        ScreenSpec screen = Screens.All.Single(s => s.Id == screenId);
        PlayStyle style = Enum.Parse<PlayStyle>(styleName);
        (List<string> failures, List<TextContrastReading> readings, string label) = await RenderHost.Session.Dispatch(
            () =>
            {
                RenderLogSink.Instance.Drain();

                // The scape stays on from one case to the next (the fixture puts the menu look back at the end).
                HeadlessTestApp.Looks.Show(LookContext.Round(style));
                string scape = HeadlessTestApp.Looks.Current!.Id;
                string caseLabel = $"{screen.Id} in {scape} at {width} x {height} ({themeName})";
                (List<string> problems, List<TextContrastReading> measured) = Inspect(screen, Theme(themeName), width, height, caseLabel, Path.Combine("scapes", scape, $"{width}x{height}", $"{themeName}-{screen.Id}.png"));
                if (scape == LookCatalog.MenuLookId)
                {
                    problems.Add($"{styleName} rounds still show the menu look");
                }

                problems.AddRange(RenderLogSink.Instance.Drain().Select(entry => $"{caseLabel}: {entry}"));
                return (problems, measured, caseLabel);
            },
            TestContext.Current.CancellationToken);

        gate.Record(Path.Combine("scapes", $"margins-{styleName}-{themeName}.txt"), $"the round screens of {styleName} rounds at every size, {themeName}", label, readings);
        failures.Should().BeEmpty();
    }

    [Theory(Timeout = 120_000)]
    [Trait(LookGates.Size, LookGates.Small)]
    [MemberData(nameof(LookGates.RoundAndArcadeAtTheSmallSizes), MemberType = typeof(LookGates))]
    public Task EveryLooksRoundAndArcadeScreens_KeepTheirTextLargeEnough_ReadableAndFitting_AtTheSmallSizes(string lookId, string screenId, int width, int height, string themeName) =>
        InspectLookAsync(lookId, screenId, width, height, themeName, TestContext.Current.CancellationToken);

    [Theory(Timeout = 300_000)]
    [Trait(LookGates.Size, LookGates.Large)]
    [MemberData(nameof(LookGates.RoundAndArcadeAtFullHd), MemberType = typeof(LookGates))]
    public Task EveryLooksRoundAndArcadeScreens_KeepTheirTextLargeEnough_ReadableAndFitting_AtFullHd(string lookId, string screenId, int width, int height, string themeName) =>
        InspectLookAsync(lookId, screenId, width, height, themeName, TestContext.Current.CancellationToken);

    [Theory(Timeout = 600_000)]
    [Trait(LookGates.Size, LookGates.FourK)]
    [MemberData(nameof(LookGates.RoundAndArcadeAtFourK), MemberType = typeof(LookGates))]
    public Task EveryLooksRoundAndArcadeScreens_KeepTheirTextLargeEnough_ReadableAndFitting_AtFourK(string lookId, string screenId, int width, int height, string themeName) =>
        InspectLookAsync(lookId, screenId, width, height, themeName, TestContext.Current.CancellationToken);

    [Theory(Timeout = 120_000)]
    [Trait(LookGates.Size, LookGates.Small)]
    [MemberData(nameof(LookGates.GameplayAtTheSmallSizes), MemberType = typeof(LookGates))]
    public Task EveryLooksGameplay_KeepsItsTextLargeEnough_ReadableAndFitting_AtTheSmallSizes(string lookId, string screenId, int width, int height, string themeName) =>
        InspectLookAsync(lookId, screenId, width, height, themeName, TestContext.Current.CancellationToken);

    [Theory(Timeout = 300_000)]
    [Trait(LookGates.Size, LookGates.Large)]
    [MemberData(nameof(LookGates.GameplayAtFullHd), MemberType = typeof(LookGates))]
    public Task EveryLooksGameplay_KeepsItsTextLargeEnough_ReadableAndFitting_AtFullHd(string lookId, string screenId, int width, int height, string themeName) =>
        InspectLookAsync(lookId, screenId, width, height, themeName, TestContext.Current.CancellationToken);

    [Theory(Timeout = 600_000)]
    [Trait(LookGates.Size, LookGates.FourK)]
    [MemberData(nameof(LookGates.GameplayAtFourK), MemberType = typeof(LookGates))]
    public Task EveryLooksGameplay_KeepsItsTextLargeEnough_ReadableAndFitting_AtFourK(string lookId, string screenId, int width, int height, string themeName) =>
        InspectLookAsync(lookId, screenId, width, height, themeName, TestContext.Current.CancellationToken);

    [Theory(Timeout = 120_000)]
    [Trait(LookGates.Size, LookGates.Small)]
    [MemberData(nameof(LookGates.IntroCardAtTheSmallSizes), MemberType = typeof(LookGates))]
    public Task TheIntroCard_InTheWorldsThatBringItsTiles_KeepsItsTextLargeEnough_ReadableAndFitting_AtTheSmallSizes(string lookId, string screenId, int width, int height, string themeName) =>
        InspectLookAsync(lookId, screenId, width, height, themeName, TestContext.Current.CancellationToken);

    [Theory(Timeout = 300_000)]
    [Trait(LookGates.Size, LookGates.Large)]
    [MemberData(nameof(LookGates.IntroCardAtFullHd), MemberType = typeof(LookGates))]
    public Task TheIntroCard_InTheWorldsThatBringItsTiles_KeepsItsTextLargeEnough_ReadableAndFitting_AtFullHd(string lookId, string screenId, int width, int height, string themeName) =>
        InspectLookAsync(lookId, screenId, width, height, themeName, TestContext.Current.CancellationToken);

    [Theory(Timeout = 600_000)]
    [Trait(LookGates.Size, LookGates.FourK)]
    [MemberData(nameof(LookGates.IntroCardAtFourK), MemberType = typeof(LookGates))]
    public Task TheIntroCard_InTheWorldsThatBringItsTiles_KeepsItsTextLargeEnough_ReadableAndFitting_AtFourK(string lookId, string screenId, int width, int height, string themeName) =>
        InspectLookAsync(lookId, screenId, width, height, themeName, TestContext.Current.CancellationToken);

    // The window removes a toast five seconds after it arrives. Inside one case the dispatcher only runs that timer
    // while a frame is slow to render, as at the 3840 x 2160 layout, where the toast case takes longer than five
    // seconds to read: it would read a toast that had already left, its text in the default black. So the check runs
    // at that layout, for eight seconds.
    [Fact(Timeout = 120_000)]
    public async Task TheToastCase_KeepsItsToast_PastTheWindowsFiveSeconds()
    {
        bool stillShown = await RenderHost.Session.Dispatch(
            () =>
            {
                HeadlessTestApp.Looks.ShowLook("starfall-void");
                GameViewModel round = Screens.Game(paused: false);
                (MainWindow window, Border toast) = ToastCapture.ShowToastOver(new GameView { DataContext = round }, ThemeVariant.Dark, 3840, 2160);
                try
                {
                    var clock = System.Diagnostics.Stopwatch.StartNew();
                    while (clock.Elapsed < TimeSpan.FromSeconds(8))
                    {
                        RenderHost.Pump(1);
                    }

                    return toast.IsAttachedToVisualTree() && RenderHost.FindAll<TextBlock>(window, t => t.Classes.Contains("toast-overline")).Count == 1;
                }
                finally
                {
                    window.Close();
                    round.Dispose();
                    RenderHost.Pump(1);
                    HeadlessTestApp.Looks.Show(LookContext.Menus);
                }
            },
            TestContext.Current.CancellationToken);

        stillShown.Should().BeTrue("the toast case keeps its toast while the gates read it, however slow its frames");
    }

    private static TheoryData<string, int, int, string> EveryScreenAt((int Width, int Height)[] sizes)
    {
        var data = new TheoryData<string, int, int, string>();
        foreach (ScreenSpec screen in Screens.All.Where(s => !s.Id.Contains("minimum-size", StringComparison.Ordinal)))
        {
            foreach ((int width, int height) in sizes)
            {
                foreach (string theme in _themes)
                {
                    data.Add(screen.Id, width, height, theme);
                }
            }
        }

        return data;
    }

    private static ThemeVariant Theme(string name) => name == "dark" ? ThemeVariant.Dark : ThemeVariant.Light;

    private static Rect OnScreen(Visual visual, Window window) =>
        new Rect(visual.Bounds.Size).TransformToAABB(visual.TransformToVisual(window) ?? Matrix.Identity);

    // Shows a screen, waits for it to settle and judges it: every text's size, then its contrast on the frame as shown,
    // which is also the capture saved for review, and whatever else the caller checks while it shows.
    private static (List<string> Problems, List<TextContrastReading> Readings) Inspect(ScreenSpec screen, ThemeVariant theme, int width, int height, string label, string capture, Func<Window, IEnumerable<string>>? alsoCheck = null)
    {
        Control view = screen.Create(theme);
        Window window = RenderHost.Show(view, theme, width, height);
        try
        {
            screen.AfterShow?.Invoke(window);

            // The gates judge the settled screen: no entrance animation still running.
            RenderHost.SettleUntilStill(window, Screens.SettleTime);
            RawFrame shown = RawFrame.Last(window);
            shown.SavePng(capture);
            List<string> problems = [.. TextContrast.SmallText(window).Select(p => $"{label}: {p}")];
            if (alsoCheck is not null)
            {
                problems.AddRange(alsoCheck(window).Select(p => $"{label}: {p}"));
            }

            List<TextContrastReading> readings = TextContrast.Measure(window, shown, redraw: false);
            problems.AddRange(readings.Where(reading => !reading.Passes).Select(reading => $"{label}: {reading}"));
            return (problems, readings);
        }
        finally
        {
            window.Close();
            (view.DataContext as IDisposable)?.Dispose();
            RenderHost.Pump(1);
        }
    }

    // The achievement toast over a round, in the game's own window, judged as a screen is: the toast's own text, and
    // the round's wherever the toast leaves it uncovered. Text the toast covers, even in part, isn't read while it shows
    // (the gameplay gates judge the round on its own).
    private static (List<string> Problems, List<TextContrastReading> Readings) InspectToast(ThemeVariant theme, int width, int height, string label, string capture)
    {
        GameViewModel round = Screens.Game(paused: false);
        (MainWindow window, Border toast) = ToastCapture.ShowToastOver(new GameView { DataContext = round }, theme, width, height);
        try
        {
            RawFrame shown = RawFrame.Last(window);
            shown.SavePng(capture);
            List<string> problems = [.. TextContrast.SmallText(window).Select(p => $"{label}: {p}")];
            problems.AddRange(LookGates.Outside(window, LookGates.ToastScreen).Select(p => $"{label}: {p}"));

            // Where the toast and each text are on screen, through every transform (the UI scale draws both larger).
            Rect covered = OnScreen(toast, window);
            List<TextContrastReading> readings = TextContrast.Measure(
                window,
                shown,
                redraw: false,
                text => text.GetVisualAncestors().Contains(toast) || !covered.Intersects(OnScreen(text, window)));
            problems.AddRange(readings.Where(reading => !reading.Passes).Select(reading => $"{label}: {reading}"));
            return (problems, readings);
        }
        finally
        {
            window.Close();
            round.Dispose();
            RenderHost.Pump(1);
        }
    }

    private async Task InspectScreenAsync(string screenId, int width, int height, string themeName, CancellationToken cancellationToken)
    {
        ScreenSpec screen = Screens.All.Single(s => s.Id == screenId);
        string label = $"{screen.Id} at {width} x {height} ({themeName})";
        (List<string> failures, List<TextContrastReading> readings) = await RenderHost.Session.Dispatch(
            () =>
            {
                RenderLogSink.Instance.Drain();
                HeadlessTestApp.Looks.Show(LookContext.Menus);
                (List<string> problems, List<TextContrastReading> measured) = Inspect(screen, Theme(themeName), width, height, label, Path.Combine("readability", $"{width}x{height}", $"{themeName}-{screen.Id}.png"));
                problems.AddRange(RenderLogSink.Instance.Drain().Select(entry => $"{label}: {entry}"));
                return (problems, measured);
            },
            cancellationToken);

        gate.Record(Path.Combine("readability", $"margins-{width}x{height}-{themeName}.txt"), $"every screen at {width} x {height}, {themeName}", label, readings);
        failures.Should().BeEmpty();
    }

    // One look gate: the look shown, one of its screens judged at one size and theme, its key parts inside the window,
    // and its readings added to the look's margin report.
    private async Task InspectLookAsync(string lookId, string screenId, int width, int height, string themeName, CancellationToken cancellationToken)
    {
        string label = $"{screenId} in {lookId} at {width} x {height} ({themeName})";
        (List<string> failures, List<TextContrastReading> readings) = await RenderHost.Session.Dispatch(
            () =>
            {
                RenderLogSink.Instance.Drain();

                // The look stays on from one case to the next (the fixture puts the menu look back at the end).
                HeadlessTestApp.Looks.ShowLook(lookId);
                string capture = LookGates.Capture(lookId, width, height, themeName, screenId);
                (List<string> problems, List<TextContrastReading> measured) = screenId == LookGates.ToastScreen
                    ? InspectToast(Theme(themeName), width, height, label, capture)
                    : Inspect(Screens.All.Single(s => s.Id == screenId), Theme(themeName), width, height, label, capture, window => LookGates.Outside(window, screenId));
                if (HeadlessTestApp.Looks.Current?.Id != lookId)
                {
                    problems.Add($"{label}: the {lookId} look did not show");
                }

                problems.AddRange(RenderLogSink.Instance.Drain().Select(entry => $"{label}: {entry}"));
                return (problems, measured);
            },
            cancellationToken);

        gate.Record(LookGates.MarginReport(lookId, themeName), $"{lookId}'s gameplay screens at every size, {themeName}", label, readings);
        failures.Should().BeEmpty();
    }
}
