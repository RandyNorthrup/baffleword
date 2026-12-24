// <copyright file="ThemeRenderTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using AwesomeAssertions;
using Baffleword.App.Controls;
using Baffleword.App.Looks;
using Baffleword.App.Services;
using Baffleword.App.Views;
using Baffleword.Fx.Avalonia;
using Xunit;

/// <summary>
/// Every screen renders in both theme variants without style or resource errors, and key
/// text meets WCAG AA contrast (4.5:1) against its background in both variants.
/// </summary>
[Collection(HeadlessRenderGroup.Name)]
public sealed partial class ThemeRenderTests
{
    private const int EveryScreenTimeout = 300_000;

    /// <summary>
    /// Text/background role pairs that carry the app's text: the colors a look's text tokens are drawn in, against the
    /// plain surfaces a frame falls back to without look art and the solid fills that stay plain (chips, toasts,
    /// tiles). Each brush is checked at every gradient stop. What is really drawn behind the text, the look art and the
    /// scenes included, is checked on the pixels by <see cref="TextContrast"/>.
    /// </summary>
    private static readonly (string Text, string Background, string Usage)[] _keyTextPairs =
    [
        ("TextStrongBrush", "SurfaceBrush", "headings on parchment cards"),
        ("TextBodyBrush", "SurfaceBrush", "body text on parchment cards"),
        ("TextMutedBrush", "SurfaceBrush", "captions on parchment cards"),
        ("PrimaryBrush", "SurfaceBrush", "scores, timer and the current word on cards"),
        ("SuccessBrush", "SurfaceBrush", "points and unlocked label"),
        ("ErrorBrush", "SurfaceBrush", "timer warning"),
        ("OnPanelBrush", "PanelSurfaceBrush", "text on felt panels"),
        ("OnPanelMutedBrush", "PanelSurfaceBrush", "captions on felt panels"),
        ("OnSecondaryBrush", "SecondarySurfaceBrush", "secondary button label"),
        ("OnDangerBrush", "DangerSurfaceBrush", "danger button label"),
        ("GoldTextBrush", "ToastBackgroundBrush", "toast overline"),
        ("TextStrongBrush", "ToastBackgroundBrush", "toast title"),
        ("TextBodyBrush", "ToastBackgroundBrush", "toast description"),
        ("TextBodyBrush", "SurfaceHoverBrush", "hovered cards and rows"),
        ("TextMutedBrush", "SurfaceMutedBrush", "missed-word chips"),
        ("TextMutedBrush", "LockedCardBrush", "locked achievement text"),
        ("OnPrimaryBrush", "PrimaryButtonGradient", "primary button and selected tab label"),
        ("OnPrimaryBrush", "PrimaryButtonHoverGradient", "primary button label, hovered"),
        ("PrimaryBrush", "AccentFaintBrush", "AI disclosure chip"),
        ("OnGoldBrush", "GoldBrush", "new high score banner"),
        ("TileTextBrush", "TileBrush", "tile letters"),
        ("TileTextBrush", "TileTextHaloBrush", "tile letters over the path trail"),
        ("SelectedTileTextBrush", "SelectedTileTextHaloBrush", "selected tile letters over the path trail"),
        ("HeadingFillBrush", "HeadingOutlineBrush", "display headings inside their outline"),
    ];

    // A render that never completes must fail fast rather than hang the CI job. The tests that visit every screen get
    // five minutes: there are 35 screens, the Arcade's seven among them, in two themes, on slower CI machines too.
    [Fact(Timeout = EveryScreenTimeout)]
    public async Task EveryScreen_RendersInBothThemes_WithoutStyleOrResourceErrors()
    {
        List<string> failures = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> problems = [];
                RenderLogSink.Instance.Drain();
                foreach (ThemeVariant theme in RenderHost.Themes)
                {
                    foreach (ScreenSpec screen in Screens.All)
                    {
                        RenderScreen(screen, theme, window =>
                        {
                            using Bitmap? frame = window.CaptureRenderedFrame();
                            if (frame is null)
                            {
                                problems.Add($"{screen.Id} ({RenderHost.Name(theme)}): no frame rendered");
                            }

                            if (window.ActualThemeVariant != theme)
                            {
                                problems.Add($"{screen.Id}: rendered as {window.ActualThemeVariant}, expected {theme}");
                            }
                        });

                        problems.AddRange(RenderLogSink.Instance.Drain().Select(entry => $"{screen.Id} ({RenderHost.Name(theme)}): {entry}"));
                    }
                }

                return problems;
            },
            TestContext.Current.CancellationToken);

        failures.Should().BeEmpty();
    }

    [Fact(Timeout = 60_000)]
    public async Task ApplicationThemeSwitch_ReskinsAnOpenScreenImmediately()
    {
        List<string> failures = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> problems = [];
                var target = new ApplicationThemeVariantTarget(Application.Current!);
                var view = new SettingsView { DataContext = Screens.Settings(ThemePreference.Dark) };

                // No window-level variant: the window follows the application, as in production.
                var window = new Window { Width = 900, Height = 700, Content = view };
                List<Color> cardPixels = [];
                try
                {
                    foreach (ThemeVariant theme in new[] { ThemeVariant.Light, ThemeVariant.Dark, ThemeVariant.Light })
                    {
                        target.RequestedThemeVariant = theme;
                        if (!window.IsVisible)
                        {
                            window.Show();
                        }

                        RenderHost.Pump();
                        string name = RenderHost.Name(theme);
                        NineSliceFrame card = RenderHost.Find<NineSliceFrame>(window, f => f.Name == "SettingsCard");
                        Expect("heading", RenderHost.Find<HeadingText>(window, t => t.Classes.Contains("h1")).Fill, "HeadingFillBrush");
                        Expect("selected theme button", RenderHost.Find<Button>(window, b => b.Classes.Contains("mode-selected")).Foreground, "OnPrimaryBrush");
                        ExpectSame("card frame", card.Skin, LookResourceKeys.Frame(LookFrameSlot.Card));
                        ExpectSame("scene", RenderHost.Find<LivingScene>(window).Scene, LookResourceKeys.RoomScene(LookRoom.Settings));

                        // The frame art itself is redrawn: a plain spot near the card's lower edge shows the new parchment.
                        Point spot = card.TranslatePoint(new Point(card.Bounds.Width / 2, card.Bounds.Height - 8), window) ?? default;
                        cardPixels.Add(RawFrame.Capture(window).Pixel((int)spot.X, (int)spot.Y));

                        void Expect(string what, IBrush? actual, string key)
                        {
                            IReadOnlyList<Color> expected = RenderHost.Colors(RenderHost.Resource<IBrush>(key, theme));
                            if (actual is null || !RenderHost.Colors(actual).SequenceEqual(expected))
                            {
                                problems.Add($"after switching to {name}, the {what} does not use the {name} {key}");
                            }
                        }

                        void ExpectSame(string what, object? actual, string key)
                        {
                            if (!ReferenceEquals(actual, RenderHost.Resource<object>(key, theme)))
                            {
                                problems.Add($"after switching to {name}, the {what} does not show the look's {name} {key}");
                            }
                        }
                    }
                }
                finally
                {
                    window.Close();
                    target.RequestedThemeVariant = ThemeVariant.Default;
                    RenderHost.Pump(1);
                }

                if (cardPixels[0] == cardPixels[1] || cardPixels[0] != cardPixels[2])
                {
                    problems.Add($"the card's pixels did not follow the theme: light {Wcag.Hex(cardPixels[0])}, dark {Wcag.Hex(cardPixels[1])}, light again {Wcag.Hex(cardPixels[2])}");
                }

                return problems;
            },
            TestContext.Current.CancellationToken);

        failures.Should().BeEmpty();
    }

    [Fact(Timeout = 60_000)]
    public async Task EveryThemeResource_IsDefinedInBothVariants_AndReferencedDynamically()
    {
        (List<string> lightKeys, List<string> darkKeys) = await RenderHost.Session.Dispatch(
            () =>
            {
                ResourceDictionary palette = AppPalette();
                return (Keys(palette, ThemeVariant.Light), Keys(palette, ThemeVariant.Dark));
            },
            TestContext.Current.CancellationToken);

        lightKeys.Should().NotBeEmpty().And.BeEquivalentTo(darkKeys, "every theme resource needs a light and a dark value");

        // The showing look provides the Look.* keys (frames and scenes) in both variants too.
        (List<string> lookLight, List<string> lookDark) = await RenderHost.Session.Dispatch(
            () =>
            {
                ResourceDictionary look = HeadlessTestApp.Looks.Active!.Resources;
                return (Keys(look, ThemeVariant.Light), Keys(look, ThemeVariant.Dark));
            },
            TestContext.Current.CancellationToken);
        lookLight.Should().Contain(LookResourceKeys.All).And.BeEquivalentTo(lookDark, "a look provides every key in both variants");

        // Every resource a view or style references must exist in both variants, and theme resources
        // must be referenced with DynamicResource so they follow a live theme switch.
        string appRoot = Path.Combine(RenderHost.RepositoryRoot, "src", "Baffleword.App");
        List<string> problems = [];
        foreach (string file in Directory.EnumerateFiles(appRoot, "*.axaml", SearchOption.AllDirectories)
                     .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                         && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal)))
        {
            string text = await File.ReadAllTextAsync(file, TestContext.Current.CancellationToken);
            string name = Path.GetRelativePath(appRoot, file);
            foreach (Match match in DynamicResourceReference().Matches(text))
            {
                string key = match.Groups[1].Value;
                if (!lightKeys.Contains(key, StringComparer.Ordinal) && !LookResourceKeys.All.Contains(key))
                {
                    problems.Add($"{name}: DynamicResource {key} is not a theme or look resource");
                }
            }

            foreach (Match match in StaticResourceReference().Matches(text))
            {
                string key = match.Groups[1].Value;
                if (lightKeys.Contains(key, StringComparer.Ordinal) || key.StartsWith(LookResourceKeys.Prefix, StringComparison.Ordinal))
                {
                    problems.Add($"{name}: theme or look resource {key} is referenced with StaticResource");
                }
            }
        }

        problems.Should().BeEmpty();
    }

    [Fact(Timeout = 60_000)]
    public async Task KeyTextBrushPairs_MeetWcagAa_InBothThemes()
    {
        List<(string Theme, string Text, string Background, string Usage, double Ratio, string Colors)> rows = await RenderHost.Session.Dispatch(
            () =>
            {
                var result = new List<(string, string, string, string, double, string)>();
                foreach (ThemeVariant theme in RenderHost.Themes)
                {
                    foreach ((string text, string background, string usage) in _keyTextPairs)
                    {
                        IReadOnlyList<Color> foregrounds = RenderHost.Colors(RenderHost.Resource<IBrush>(text, theme));
                        IReadOnlyList<Color> backgrounds = RenderHost.Colors(RenderHost.Resource<IBrush>(background, theme));
                        (double ratio, Color foreground, Color worst) = foregrounds
                            .SelectMany(fg => backgrounds.Select(bg => (Ratio: Wcag.ContrastRatio(fg, bg), Foreground: fg, Background: bg)))
                            .MinBy(pair => pair.Ratio);
                        result.Add((RenderHost.Name(theme), text, background, usage, ratio, $"{Wcag.Hex(foreground)} on {Wcag.Hex(worst)}"));
                    }
                }

                return result;
            },
            TestContext.Current.CancellationToken);

        var report = new StringBuilder();
        report.AppendLine("theme | text brush | background brush | usage | colors (worst stop) | contrast");
        foreach (var row in rows)
        {
            report.AppendLine(CultureInfo.InvariantCulture, $"{row.Theme} | {row.Text} | {row.Background} | {row.Usage} | {row.Colors} | {row.Ratio:F2}:1");
        }

        Directory.CreateDirectory(RenderHost.CaptureDirectory);
        await File.WriteAllTextAsync(Path.Combine(RenderHost.CaptureDirectory, "contrast.txt"), report.ToString().ReplaceLineEndings("\n"), TestContext.Current.CancellationToken);
        TestContext.Current.SendDiagnosticMessage(report.ToString());

        rows.Where(r => r.Ratio < Wcag.MinimumTextContrast)
            .Select(r => $"{r.Theme}: {r.Text} on {r.Background} ({r.Usage}) is {r.Ratio:F2}:1 [{r.Colors}]")
            .Should().BeEmpty("key text must meet WCAG AA (4.5:1) in both themes");
    }

    [Fact(Timeout = EveryScreenTimeout)]
    public async Task VisibleText_OnEveryScreen_MeetsWcagAa_InBothThemes()
    {
        List<string> failures = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> problems = [];
                foreach (ThemeVariant theme in RenderHost.Themes)
                {
                    foreach (ScreenSpec screen in Screens.All)
                    {
                        RenderScreen(screen, theme, window => problems.AddRange(
                            LowContrastText(window).Select(p => $"{screen.Id} ({RenderHost.Name(theme)}): {p}")));
                    }
                }

                RenderLogSink.Instance.Drain();
                return problems;
            },
            TestContext.Current.CancellationToken);

        failures.Should().BeEmpty();
    }

    [Fact(Timeout = 60_000)]
    public async Task RoleColoredTextInsideItemTemplates_UsesItsThemeBrush_InBothThemes()
    {
        // Text inside DataTemplates must take its role color from the theme, not fall back to the
        // body color of its .body class (a DynamicResource attribute there would lose to the style).
        (string ScreenId, string Text, string Brush)[] expectations =
        [
            ("04-round-results", "+11", "SuccessBrush"),
            ("02-game", "+2", "SuccessBrush"),
            ("06-high-scores", "QUARTZITE", "PrimaryBrush"),
            ("07-achievements", "Unlocked", "SuccessBrush"),
        ];

        List<string> failures = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> problems = [];
                foreach (ThemeVariant theme in RenderHost.Themes)
                {
                    foreach ((string screenId, string text, string brush) in expectations)
                    {
                        Color expected = RenderHost.Resource<ISolidColorBrush>(brush, theme).Color;
                        RenderScreen(Screens.All.Single(s => s.Id == screenId), theme, window =>
                        {
                            List<TextBlock> matches = RenderHost.FindAll<TextBlock>(window, t => t.Text == text);
                            if (matches.Count == 0)
                            {
                                problems.Add($"{screenId} ({RenderHost.Name(theme)}): no '{text}' text");
                            }

                            foreach (TextBlock match in matches)
                            {
                                Color shown = RenderHost.Colors(match.Foreground!).Single();
                                if (shown != expected)
                                {
                                    problems.Add($"{screenId} ({RenderHost.Name(theme)}): '{text}' is {Wcag.Hex(shown)}, expected {brush} {Wcag.Hex(expected)}");
                                }
                            }
                        });
                    }
                }

                RenderLogSink.Instance.Drain();
                return problems;
            },
            TestContext.Current.CancellationToken);

        failures.Should().BeEmpty();
    }

    [Fact(Timeout = EveryScreenTimeout)]
    public async Task EveryScreen_IsCapturedInBothThemes_ForVisualReview()
    {
        List<string> files = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> saved = [];
                foreach (ThemeVariant theme in RenderHost.Themes)
                {
                    foreach (ScreenSpec screen in Screens.All)
                    {
                        RenderScreen(screen, theme, window => saved.Add(RenderHost.SaveCapture(window, $"{RenderHost.Name(theme)}-{screen.Id}.png")));
                    }

                    saved.Add(ToastCapture.Save(theme, $"{RenderHost.Name(theme)}-12-achievement-toast.png"));
                }

                RenderLogSink.Instance.Drain();
                return saved;
            },
            TestContext.Current.CancellationToken);

        files.Should().HaveCount((Screens.All.Count + 1) * RenderHost.Themes.Count);
        files.Should().OnlyContain(f => File.Exists(f) && new FileInfo(f).Length > 0);
    }

    /// <summary>
    /// Builds, shows and closes one screen, running <paramref name="inspect"/> while it is shown.
    /// </summary>
    /// <param name="screen">The screen.</param>
    /// <param name="theme">The theme variant.</param>
    /// <param name="inspect">The inspection to run while the window is shown.</param>
    internal static void RenderScreen(ScreenSpec screen, ThemeVariant theme, Action<Window> inspect)
    {
        Control view = screen.Create(theme);
        Window window = RenderHost.Show(view, theme, screen.Width, screen.Height);
        try
        {
            screen.AfterShow?.Invoke(window);
            RenderHost.Pump();
            inspect(window);
        }
        finally
        {
            window.Close();
            (view.DataContext as IDisposable)?.Dispose();
            RenderHost.Pump(1);
        }
    }

    /// <summary>
    /// Finds visible text below 4.5:1 against the pixels drawn behind it (see <see cref="TextContrast"/>). Text inside
    /// a deliberately faded subtree (opacity below 1, for example a paused board or a disabled button) is skipped.
    /// </summary>
    /// <param name="root">The shown window.</param>
    /// <returns>A description of each failure.</returns>
    internal static List<string> LowContrastText(Window root) => TextContrast.LowContrast(root);

    private static ResourceDictionary AppPalette()
    {
        StyleInclude include = Application.Current!.Styles.OfType<StyleInclude>()
            .Single(s => s.Source!.ToString().EndsWith("AppStyles.axaml", StringComparison.Ordinal));
        return (ResourceDictionary)((Styles)include.Loaded).Resources;
    }

    private static List<string> Keys(ResourceDictionary palette, ThemeVariant theme) =>
        ((ResourceDictionary)palette.ThemeDictionaries[theme]).Keys.Select(k => k.ToString()!).OrderBy(k => k, StringComparer.Ordinal).ToList();

    [GeneratedRegex(@"\{DynamicResource\s+([A-Za-z0-9_.]+)\s*\}")]
    private static partial Regex DynamicResourceReference();

    [GeneratedRegex(@"\{StaticResource\s+([A-Za-z0-9_.]+)\s*\}")]
    private static partial Regex StaticResourceReference();
}
