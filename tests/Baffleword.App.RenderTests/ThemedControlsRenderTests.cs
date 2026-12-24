// <copyright file="ThemedControlsRenderTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using AwesomeAssertions;
using Baffleword.App.Controls;
using Baffleword.App.Looks;
using Xunit;

/// <summary>
/// The missed-words expander, the unranked notes and the scrollbars are drawn in the look's kit (the
/// chevron brass, the scrollbar shown while content overflows), and the word lists' group headers take the look's
/// primary color instead of the menu's felt green.
/// </summary>
[Collection(HeadlessRenderGroup.Name)]
public sealed class ThemedControlsRenderTests
{
    private static readonly string[] _audiences = ["Everyone", "Friends"];

    private static readonly string[] _surfaces = ["Surface", "SurfaceHover", "SurfacePressed", "SurfaceMuted", "LockedCard", "AccentSubtle", "AccentFaint"];

    // A dark look that sets only its card colors once showed white tooltips, lists and fields on the menu's parchment.
    [Fact]
    public async Task EveryLooksPlainSurfaces_CarryItsOwnInk()
    {
        List<string> problems = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> found = [];
                foreach (LookDefinition look in HeadlessTestApp.Looks.Catalog!.Looks)
                {
                    foreach ((LookVariant variant, IReadOnlyDictionary<string, Color> own) in look.Colors)
                    {
                        IReadOnlyDictionary<string, Color> colors = LookColorTokens.Complete(own);
                        ThemeVariant theme = variant == LookVariant.Dark ? ThemeVariant.Dark : ThemeVariant.Light;
                        foreach (string surface in _surfaces)
                        {
                            Judge(surface, "TextStrong");
                            Judge(surface, "TextBody");
                            Judge(surface, "TextMuted");
                        }

                        Judge("ErrorSurface", "Error");
                        Judge("Success", "Surface");

                        void Judge(string paper, string ink) => Expect(found, $"{look.Id} {variant}", Wcag.ContrastRatio(Of(ink), Of(paper)) >= Wcag.MinimumTextContrast, $"{ink} {Wcag.Hex(Of(ink))} reads on {paper} {Wcag.Hex(Of(paper))}");

                        Color Of(string token) => colors.TryGetValue(token, out Color color) ? color : PaletteColor(token, theme);
                    }
                }

                return found;
            },
            TestContext.Current.CancellationToken);

        problems.Should().BeEmpty();
    }

    [Fact]
    public async Task PickerTextStaysReadableWhenHoveredAndKeyboardFocused()
    {
        await RenderHost.Session.Dispatch(
            () =>
            {
                foreach (ThemeVariant theme in RenderHost.Themes)
                {
                    var picker = new ComboBox { ItemsSource = _audiences, SelectedIndex = 0, Width = 190, Classes = { "game-picker" } };
                    Window window = RenderHost.Show(new Border { Child = picker, Padding = new Thickness(30), VerticalAlignment = VerticalAlignment.Center }, theme, 800, 600);
                    try
                    {
                        Point centre = picker.TranslatePoint(new Point(picker.Bounds.Width / 2, picker.Bounds.Height / 2), window)!.Value;
                        window.MouseMove(centre);
                        RenderHost.Pump();
                        TextContrast.LowContrast(window).Should().BeEmpty();
                        picker.Focus(NavigationMethod.Tab);
                        RenderHost.Pump();
                        TextContrast.LowContrast(window).Should().BeEmpty();
                    }
                    finally
                    {
                        window.Close();
                    }
                }
            },
            TestContext.Current.CancellationToken);
    }

    // Popups draw in a window of their own: they must keep the kit's parchment and ink, and grow with the UI scale.
    [Theory(Timeout = 120_000)]
    [InlineData("tabletop", 1280, 800, 1.0)]
    [InlineData("tabletop", 3840, 2160, 2.7)]
    [InlineData("neon-arcade", 1280, 800, 1.0)]
    [InlineData("glacier-peaks", 1280, 800, 1.0)]
    public async Task AnOpenPickerATooltipAndACheckBox_AreReadableInTheirLook_AndScaledWithTheScreen(string look, int width, int height, double scale)
    {
        List<string> problems = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> found = [];
                RenderLogSink.Instance.Drain();
                HeadlessTestApp.Looks.ShowLook(look);
                foreach (ThemeVariant theme in RenderHost.Themes)
                {
                    var check = new CheckBox { Content = "Reduced Motion", IsChecked = true, Classes = { "themed" } };
                    var picker = new ComboBox { ItemsSource = _audiences, SelectedIndex = 0, Width = 190, Classes = { "game-picker" } };
                    var button = new Button { Content = "Shield", Classes = { "secondary" } };
                    var tip = new ToolTip { Content = "Keeps your streak alive once when a word misses." };
                    ToolTip.SetTip(button, tip);
                    ToolTip.SetPlacement(button, PlacementMode.Bottom);
                    var body = new StackPanel { Children = { picker, button, check }, Spacing = 20, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                    Window window = RenderHost.Show(new Panel { Children = { body } }, theme, width, height);
                    try
                    {
                        string name = string.Create(CultureInfo.InvariantCulture, $"{look}/{width}x{height}/{RenderHost.Name(theme)}");
                        picker.IsDropDownOpen = true;
                        RenderHost.Pump(3);
                        ComboBoxItem row = picker.GetRealizedContainers().OfType<ComboBoxItem>().Last();
                        ((IPseudoClasses)row.Classes).Set(":pointerover", true);
                        CheckPopup(found, $"picker/{name}", row, scale);
                        picker.IsDropDownOpen = false;

                        ToolTip.SetIsOpen(button, true);
                        RenderHost.Pump(3);
                        CheckPopup(found, $"tooltip/{name}", tip, scale);

                        Color mark = RenderHost.Colors(check.GetVisualDescendants().OfType<Path>().Single(p => p.Name == "CheckBoxCheck").Stroke!).Single();
                        Color box = RenderHost.Colors(check.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "CheckBoxBox").Background!).Single();
                        Expect(found, $"check/{name}", Wcag.ContrastRatio(mark, box) >= 4.5, $"its mark {Wcag.Hex(mark)} shows on {Wcag.Hex(box)}");
                    }
                    finally
                    {
                        window.Close();
                    }
                }

                found.AddRange(RenderLogSink.Instance.Drain());
                HeadlessTestApp.Looks.Show(LookContext.Menus);
                return found;
            },
            TestContext.Current.CancellationToken);

        problems.Should().BeEmpty();
    }

    [Fact(Timeout = 120_000)]
    public async Task TheResults_DrawTheExpanderNoteAndScrollbar_InTheLooksKit()
    {
        List<string> problems = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> found = [];
                foreach (ThemeVariant theme in RenderHost.Themes)
                {
                    string name = RenderHost.Name(theme);
                    Show("05-round-results-missed-expanded", theme, 800, 600, (view, window) =>
                    {
                        ToggleButton header = view.GetVisualDescendants().OfType<ToggleButton>().Single(b => b.Classes.Contains("missed-header"));
                        NineSliceFrame? frame = header.GetVisualDescendants().OfType<NineSliceFrame>().FirstOrDefault(f => f.Name == "HeaderFrame");
                        Expect(found, name, frame is { Skin: not null } && frame.Classes.Contains("panel"), "the expander's header is the look's panel frame");
                        Path chevron = header.GetVisualDescendants().OfType<Path>().Single(p => p.Name == "Chevron");
                        Expect(found, name, chevron.IsEffectivelyVisible && Same(chevron.Stroke, RenderHost.Resource<IBrush>("GoldBrush", theme)), "the chevron is brass");
                        Expect(found, name, header.IsChecked == true && chevron.RenderTransform is not null, "the chevron turns while the list is open");

                        ScrollViewer scroller = view.GetVisualDescendants().OfType<ScrollViewer>().Single(s => s.Name == "ResultsScroller");
                        Expect(found, name, scroller.Extent.Height > scroller.Viewport.Height, "the results overflow at 800 x 600");
                        ScrollBar? bar = scroller.GetVisualDescendants().OfType<ScrollBar>().FirstOrDefault(b => b.Orientation == Orientation.Vertical);
                        Thumb? thumb = bar?.GetVisualDescendants().OfType<Thumb>().FirstOrDefault();
                        Expect(found, name, bar is { IsEffectivelyVisible: true, AllowAutoHide: false } && thumb is { IsEffectivelyVisible: true, Bounds.Height: > 0 }, $"the scrollbar's thumb shows while the content overflows (bar visible {bar?.IsEffectivelyVisible}, auto-hide {bar?.AllowAutoHide}, thumb {thumb?.Bounds})");
                        Expect(found, name, bar?.GetVisualDescendants().OfType<RepeatButton>().Where(b => b.Name is "PART_LineUpButton" or "PART_LineDownButton").All(b => !b.IsEffectivelyVisible) == true, "the scrollbar has no arrow buttons");
                        if (thumb is { Bounds.Height: > 0 })
                        {
                            Point middle = new Rect(thumb.Bounds.Size).Center.Transform(thumb.TransformToVisual(window)!.Value);
                            Color drawn = RawFrame.Capture(window).Pixel((int)middle.X, (int)middle.Y);
                            Color brass = RenderHost.Resource<Color>("ScrollBarThumbBackgroundColor", theme);
                            Expect(found, name, Math.Abs(drawn.R - brass.R) + Math.Abs(drawn.G - brass.G) + Math.Abs(drawn.B - brass.B) <= 24, $"the thumb is brass ({drawn} for {brass})");
                        }

                        RenderHost.SaveCapture(window, $"themed/{name}-missed-words.png");
                    });

                    Show("04b-round-results-casual", theme, 1280, 800, (view, window) =>
                    {
                        Control note = view.GetVisualDescendants().OfType<Control>().Single(c => c.Name == "UnrankedNotePanel");
                        Expect(found, name, note is NineSliceFrame { Skin: not null } && note.IsEffectivelyVisible, "the unranked note is in the look's card frame");
                        RenderHost.SaveCapture(window, $"themed/{name}-unranked-note.png");
                    });

                    Show("02-game", theme, 1280, 800, (view, window) =>
                    {
                        List<Border> headers = [.. view.GetVisualDescendants().OfType<Border>().Where(b => b.Classes.Contains("group-header"))];
                        IBrush primary = RenderHost.Resource<IBrush>("PrimaryBrush", theme);
                        Expect(found, name, headers.Count > 0 && headers.TrueForAll(h => Same(h.Background, primary)), "the word list's group headers take the look's primary color");
                    });
                }

                return found;
            },
            TestContext.Current.CancellationToken);

        problems.Should().BeEmpty();
    }

    // The app palette's color, which a look without the token keeps (only the menu's own look leaves any out).
    private static Color PaletteColor(string token, ThemeVariant theme)
    {
        foreach (IStyle style in Application.Current!.Styles)
        {
            if (style is IResourceProvider palette && palette.TryGetResource(LookColorTokens.ResourceKey(token), theme, out object? value) && value is ISolidColorBrush brush)
            {
                return brush.Color;
            }
        }

        throw new InvalidOperationException($"The app palette has no {token}.");
    }

    // The control's text is the kit's ink on its parchment, at the screen's scale.
    private static void CheckPopup(List<string> found, string name, Control shown, double scale)
    {
        RenderHost.Pump(2);
        TopLevel? popup = TopLevel.GetTopLevel(shown);
        Expect(found, name, popup is not null && shown.IsEffectivelyVisible, "it opened");
        if (popup is null)
        {
            return;
        }

        RenderHost.SaveCapture(popup, $"themed/{name}.png");
        TextBlock text = RenderHost.Find<TextBlock>(shown);
        double drawn = text.TransformToVisual(popup)?.M11 ?? 0;
        Expect(found, name, Math.Abs(drawn - scale) < 0.01, $"it is drawn at {drawn:F2}, the screen at {scale:F2}");
        Color ink = RenderHost.Colors(text.Foreground!).Single();
        Color paper = RenderHost.Colors(text.GetVisualAncestors().Select(FillOf).First(fill => fill is ISolidColorBrush { Color.A: > 0 })!).Single();
        Expect(found, name, Wcag.ContrastRatio(ink, paper) >= 4.5, $"its text {Wcag.Hex(ink)} reads on {Wcag.Hex(paper)}");
    }

    private static IBrush? FillOf(Visual visual) => visual switch
    {
        ContentPresenter presenter => presenter.Background,
        Border border => border.Background,
        _ => null,
    };

    private static void Show(string screenId, ThemeVariant theme, int width, int height, Action<Control, Window> check)
    {
        ScreenSpec spec = Screens.All.Single(s => s.Id == screenId);
        Control view = spec.Create(theme);
        Window window = RenderHost.Show(view, theme, width, height);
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
