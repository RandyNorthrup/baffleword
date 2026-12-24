// <copyright file="AwardCardRenderTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Styling;
using AwesomeAssertions;
using Baffleword.App.Controls;
using Baffleword.App.Looks;
using Baffleword.App.Views;
using Baffleword.Core.Setup;
using Xunit;

/// <summary>
/// The award card, rendered: every round's results are one award card in its look (the score and stats, the
/// best word and the found words, with the rosette on its corner labeled "New High Score!" for a top-50 entry and
/// "Well Played!" otherwise), every existing panel and button still shows (the Daily's streak and Share, the Custom rules,
/// the Casual completion, the board code, the missed words), the words run in two columns from a 1280 px window and in
/// one below, and the card fits 800 x 600. The readability gates judge the results screens, the trophy stage included.
/// </summary>
[Collection(HeadlessRenderGroup.Name)]
public sealed class AwardCardRenderTests
{
    [Fact(Timeout = 60_000)]
    public async Task ARankedRound_ShowsOneAwardCard_WithItsStats_ItsWords_AndTheRosetteForANewHighScore()
    {
        (List<string> Texts, bool HasRosette, string? Label, bool CodePanel, bool Missed, List<string> Buttons) shown = await RenderHost.Session.Dispatch(
            () =>
            {
                HeadlessTestApp.Looks.Show(LookContext.Round(PlayStyle.Tournament));
                var view = new RoundResultsView { DataContext = Screens.Results() };
                Window window = RenderHost.Show(view, ThemeVariant.Light, 900, 700);
                try
                {
                    NineSliceFrame card = RenderHost.Find<NineSliceFrame>(window, f => f.Name == "AwardCard");
                    List<string> texts = [.. RenderHost.FindAll<TextBlock>(card, t => t.IsEffectivelyVisible && !string.IsNullOrEmpty(t.Text)).Select(t => t.Text!)];
                    Image rosette = RenderHost.Find<Image>(card, i => i.Name == "RosetteImage");
                    TextBlock label = RenderHost.Find<TextBlock>(card, t => t.Name == "RosetteLabelText");
                    List<string> buttons = [.. RenderHost.FindAll<Button>(window, b => b.IsEffectivelyVisible).Select(b => b.Content as string ?? string.Empty)];
                    return (texts, rosette.IsEffectivelyVisible && rosette.Source is not null, label.IsEffectivelyVisible ? label.Text : null,
                        RenderHost.Find<NineSliceFrame>(window, f => f.Name == "BoardCodePanel").IsEffectivelyVisible,
                        RenderHost.Find<Expander>(window).IsEffectivelyVisible, buttons);
                }
                finally
                {
                    Close(window);
                }
            },
            TestContext.Current.CancellationToken);

        shown.Texts.Should().Contain(["Score", "Words Found", "Completion", "Longest Word", "STRAINER", "Your Words", "RETAINS", "+11"], "the card holds the score, the stats, the best word and the found words");
        shown.HasRosette.Should().BeTrue("the rosette sits on the card's corner");
        shown.Label.Should().Be("New High Score!", "a top-50 entry labels the rosette");
        shown.CodePanel.Should().BeTrue("the board code stays");
        shown.Missed.Should().BeTrue("the missed words stay");
        shown.Buttons.Should().Contain(["New Round", "Main Menu", "Copy"]);
    }

    [Fact(Timeout = 60_000)]
    public async Task EveryStylesPanels_StayBesideTheAwardCard()
    {
        (bool Daily, bool Share, bool Rules, bool Completion, string? CasualLabel) shown = await RenderHost.Session.Dispatch(
            () =>
            {
                HeadlessTestApp.Looks.Show(LookContext.Round(PlayStyle.Casual));
                Window daily = RenderHost.Show(new RoundResultsView { DataContext = Screens.DailyResults() }, ThemeVariant.Dark, 900, 700);
                Window custom = RenderHost.Show(new RoundResultsView { DataContext = Screens.CustomResults() }, ThemeVariant.Dark, 900, 700);
                Window casual = RenderHost.Show(new RoundResultsView { DataContext = Screens.CasualResults() }, ThemeVariant.Dark, 900, 700);
                try
                {
                    NineSliceFrame casualCard = RenderHost.Find<NineSliceFrame>(casual, f => f.Name == "AwardCard");
                    return (
                        RenderHost.Find<Border>(daily, b => b.Name == "StreakChip").IsEffectivelyVisible,
                        RenderHost.Find<NineSliceFrame>(daily, f => f.Name == "SharePanel").IsEffectivelyVisible,
                        RenderHost.Find<NineSliceFrame>(custom, f => f.Name == "RulesPanel").IsEffectivelyVisible,
                        RenderHost.Find<StackPanel>(casualCard, p => p.Name == "CompletionHero").IsEffectivelyVisible,
                        RenderHost.Find<TextBlock>(casualCard, t => t.Name == "RosetteLabelText").Text);
                }
                finally
                {
                    Close(daily);
                    Close(custom);
                    Close(casual);
                }
            },
            TestContext.Current.CancellationToken);

        shown.Should().Be((true, true, true, true, "Well Played!"), "the Daily's streak and Share, the Custom rules and the Casual completion all stay, and a round without a record is well played");
    }

    [Theory(Timeout = 60_000)]
    [InlineData(1280, 800, 2)]
    [InlineData(1920, 1080, 2)]
    [InlineData(800, 600, 1)]
    [InlineData(1024, 768, 1)]
    public async Task TheAwardCardsWords_RunInTwoColumnsFrom1280_AndInOneBelow(int width, int height, int columns)
    {
        (int Columns, int Rows) shown = await RenderHost.Session.Dispatch(
            () =>
            {
                HeadlessTestApp.Looks.Show(LookContext.Round(PlayStyle.Tournament));
                Window window = RenderHost.Show(new RoundResultsView { DataContext = Screens.Results() }, ThemeVariant.Light, width, height);
                try
                {
                    ItemsControl words = RenderHost.Find<ItemsControl>(window, i => i.Name == "FoundWordsList");
                    UniformGrid grid = RenderHost.Find<UniformGrid>(words);
                    int rows = RenderHost.FindAll<TextBlock>(words, t => t.Classes.Contains("points")).Select(t => Math.Round(t.TranslatePoint(default, window)!.Value.Y)).Distinct().Count();
                    return (grid.Columns, rows);
                }
                finally
                {
                    Close(window);
                }
            },
            TestContext.Current.CancellationToken);

        shown.Columns.Should().Be(columns);
        shown.Rows.Should().Be((int)Math.Ceiling(7.0 / columns), "the seven words fill the columns row by row");
    }

    [Fact(Timeout = 60_000)]
    public async Task TheAwardCard_FitsTheMinimumWindow_InBothThemes()
    {
        List<string> problems = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> found = [];
                HeadlessTestApp.Looks.Show(LookContext.Round(PlayStyle.Tournament));
                foreach (ThemeVariant theme in RenderHost.Themes)
                {
                    Window window = RenderHost.Show(new RoundResultsView { DataContext = Screens.Results() }, theme, 800, 600);
                    try
                    {
                        string name = RenderHost.Name(theme);
                        ScrollViewer scroller = RenderHost.Find<ScrollViewer>(window);
                        if (scroller.Extent.Width > scroller.Viewport.Width + 0.5)
                        {
                            found.Add($"{name}: the results scroll sideways");
                        }

                        NineSliceFrame card = RenderHost.Find<NineSliceFrame>(window, f => f.Name == "AwardCard");
                        Point origin = card.TranslatePoint(default, window)!.Value;
                        if (origin.X < 0 || origin.X + card.Bounds.Width > window.ClientSize.Width + 0.5)
                        {
                            found.Add($"{name}: the award card at {origin} ({card.Bounds.Size}) is wider than the window");
                        }

                        Control rosette = RenderHost.Find<StackPanel>(card, p => p.Name == "Rosette");
                        Point corner = rosette.TranslatePoint(default, window)!.Value;
                        if (corner.X + rosette.Bounds.Width > window.ClientSize.Width + 0.5)
                        {
                            found.Add($"{name}: the rosette runs off the window");
                        }

                        scroller.Offset = new Vector(0, Math.Max(0, scroller.Extent.Height - scroller.Viewport.Height));
                        RenderHost.Pump(4);
                        Button menu = RenderHost.Find<Button>(window, b => (b.Content as string) == "Main Menu");
                        var buttonRect = new Rect(menu.TranslatePoint(default, window)!.Value, menu.Bounds.Size);
                        if (!new Rect(window.ClientSize).Inflate(0.5).Contains(buttonRect))
                        {
                            found.Add($"{name}: Main Menu at {buttonRect} can't be scrolled into view");
                        }

                        RenderHost.SaveCapture(window, $"results/award-card-{name}-800x600.png");
                    }
                    finally
                    {
                        Close(window);
                    }
                }

                found.AddRange(RenderLogSink.Instance.Drain());
                HeadlessTestApp.Looks.Show(LookContext.Menus);
                return found;
            },
            TestContext.Current.CancellationToken);

        problems.Should().BeEmpty("the award card fits an 800 x 600 window, and the buttons scroll into view");
    }

    private static void Close(Window window)
    {
        (RenderHost.View(window).DataContext as IDisposable)?.Dispose();
        window.Close();
        RenderHost.Pump(1);
    }
}
