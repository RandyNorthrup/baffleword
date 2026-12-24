// <copyright file="ButtonAndLayoutRenderTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Media;
using Avalonia.Styling;
using AwesomeAssertions;
using Baffleword.App.Controls;
using Baffleword.App.Services;
using Baffleword.App.Views;
using Xunit;

/// <summary>
/// Button labels use their button's contrast foreground, the results column keeps its
/// width when the missed-words list expands, and the main menu fits the minimum window size.
/// </summary>
[Collection(HeadlessRenderGroup.Name)]
public sealed class ButtonAndLayoutRenderTests
{
    private static readonly string[] _kinds = ["primary", "secondary", "secondary mode-selected", "danger"];
    private static readonly string[] _states = [":pointerover", ":pressed", ":disabled"];

    [Fact(Timeout = 60_000)]
    public async Task PrimaryAndSelectedButtonLabels_UseTheButtonsContrastForeground_InBothThemes()
    {
        List<string> failures = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> problems = [];
                foreach (ThemeVariant theme in RenderHost.Themes)
                {
                    Color onPrimary = RenderHost.Resource<ISolidColorBrush>("OnPrimaryBrush", theme).Color;
                    Color onSecondary = RenderHost.Resource<ISolidColorBrush>("OnSecondaryBrush", theme).Color;
                    Color onDanger = RenderHost.Resource<ISolidColorBrush>("OnDangerBrush", theme).Color;

                    // Primary: "New Round" on the results screen and "Resume" on the pause card.
                    CheckButtons(new RoundResultsView { DataContext = Screens.Results() }, theme, "primary", onPrimary, problems);
                    CheckButtons(new GameView { DataContext = Screens.Game(paused: true) }, theme, "primary", onPrimary, problems);

                    // Selected tabs: the High Scores mode and the Settings theme selectors.
                    CheckButtons(new HighScoresView { DataContext = Screens.HighScores() }, theme, "mode-selected", onPrimary, problems);
                    CheckButtons(new SettingsView { DataContext = Screens.Settings(ThemePreference.Dark) }, theme, "mode-selected", onPrimary, problems);

                    // Unselected secondary buttons are felt, with the felt's contrast color; Quit to Menu is the danger button.
                    CheckButtons(new MainMenuView { DataContext = Screens.MainMenu() }, theme, "secondary", onSecondary, problems);
                    CheckButtons(new GameView { DataContext = Screens.Game(paused: true) }, theme, "danger", onDanger, problems);
                }

                return problems;
            },
            TestContext.Current.CancellationToken);

        failures.Should().BeEmpty();
    }

    // Fluent repaints a hovered, pressed or disabled button's label in its own colors; the kit's frames must keep theirs.
    [Fact(Timeout = 60_000)]
    public async Task EveryKitButton_KeepsItsInk_AndNoFluentFill_WhileHoveredPressedOrDisabled()
    {
        List<string> failures = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> problems = [];
                foreach (ThemeVariant theme in RenderHost.Themes)
                {
                    foreach (string kind in _kinds)
                    {
                        CheckStates(new Button { Content = "Play" }, kind, theme, problems);
                    }

                    CheckStates(new RadioButton { Content = "Play" }, "chip", theme, problems);
                    CheckStates(new RadioButton { Content = "Play", IsChecked = true }, "chip", theme, problems);
                }

                return problems;
            },
            TestContext.Current.CancellationToken);

        failures.Should().BeEmpty();
    }

    [Fact(Timeout = 60_000)]
    public async Task ResultsColumn_KeepsItsWidth_WhenMissedWordsExpand()
    {
        (double collapsed, double expanded, double cardCollapsed, double cardExpanded) = await RenderHost.Session.Dispatch(
            () =>
            {
                var view = new RoundResultsView { DataContext = Screens.Results() };
                Window window = RenderHost.Show(view, ThemeVariant.Light);
                try
                {
                    StackPanel column = view.FindControl<StackPanel>("ResultsColumn")
                        ?? throw new InvalidOperationException("ResultsColumn not found");
                    NineSliceFrame scoreCard = RenderHost.Find<NineSliceFrame>(column, f => f.Name == "AwardCard");
                    double before = column.Bounds.Width;
                    double cardBefore = scoreCard.Bounds.Width;

                    RenderHost.Find<Expander>(window).IsExpanded = true;
                    RenderHost.Pump(6);

                    return (before, column.Bounds.Width, cardBefore, scoreCard.Bounds.Width);
                }
                finally
                {
                    window.Close();
                    RenderHost.Pump(1);
                }
            },
            TestContext.Current.CancellationToken);

        collapsed.Should().BeGreaterThan(0);
        expanded.Should().Be(collapsed, "the results column must not change width when the missed words expand");
        cardExpanded.Should().Be(cardCollapsed, "the award card must not resize when the missed words expand");
    }

    [Fact(Timeout = 60_000)]
    public async Task MainMenu_FitsTheMinimumWindowSize()
    {
        List<string> outside = await RenderHost.Session.Dispatch(
            () =>
            {
                Window window = RenderHost.Show(new MainMenuView { DataContext = Screens.MainMenu() }, ThemeVariant.Light, 800, 600);
                try
                {
                    var bounds = new Rect(window.ClientSize);
                    return RenderHost.FindAll<Control>(window, c => c is Button || (c is TextBlock t && !string.IsNullOrEmpty(t.Text)))
                        .Where(c => c.IsEffectivelyVisible)
                        .Select(c => (Control: c, Rect: new Rect(c.TranslatePoint(default, window)!.Value, c.Bounds.Size)))
                        .Where(x => !bounds.Contains(x.Rect))
                        .Select(x => $"{x.Control.GetType().Name} '{(x.Control as Button)?.Content ?? (x.Control as TextBlock)?.Text}' at {x.Rect}")
                        .ToList();
                }
                finally
                {
                    window.Close();
                    RenderHost.Pump(1);
                }
            },
            TestContext.Current.CancellationToken);

        outside.Should().BeEmpty("every main menu item must fit an 800 x 600 window");
    }

    private static void CheckStates(Button button, string classes, ThemeVariant theme, List<string> problems)
    {
        button.Classes.AddRange(classes.Split(' '));
        Window window = RenderHost.Show(button, theme);
        try
        {
            foreach (string state in _states)
            {
                ((IPseudoClasses)button.Classes).Set(state, true);
                RenderHost.Pump(1);
                string label = $".{classes}{state} ({RenderHost.Name(theme)})";
                ContentPresenter content = RenderHost.Find<ContentPresenter>(button, p => p.Name == "PART_ContentPresenter");
                Color ink = RenderHost.Colors(button.Foreground!).Single();
                Color shown = RenderHost.Colors(content.Foreground!).Single();
                if (shown != ink)
                {
                    problems.Add($"{label}: the label is {Wcag.Hex(shown)}, the button's ink is {Wcag.Hex(ink)}");
                }

                if (content.Background is ISolidColorBrush { Color.A: > 0 } fill)
                {
                    problems.Add($"{label}: a {Wcag.Hex(fill.Color)} fill covers the frame");
                }

                ((IPseudoClasses)button.Classes).Set(state, false);
            }
        }
        finally
        {
            window.Close();
            RenderHost.Pump(1);
        }
    }

    private static void CheckButtons(Control view, ThemeVariant theme, string buttonClass, Color expected, List<string> problems)
    {
        Window window = RenderHost.Show(view, theme);
        try
        {
            List<Button> buttons = RenderHost.FindAll<Button>(window, b => b.Classes.Contains(buttonClass) && b.IsEffectivelyVisible);
            if (buttons.Count == 0)
            {
                problems.Add($"{view.GetType().Name} ({RenderHost.Name(theme)}): no visible .{buttonClass} button");
            }

            foreach (Button button in buttons)
            {
                string label = $"{view.GetType().Name} '{button.Content}' .{buttonClass} ({RenderHost.Name(theme)})";
                Color buttonForeground = RenderHost.Colors(button.Foreground!).Single();
                if (buttonForeground != expected)
                {
                    problems.Add($"{label}: button foreground {Wcag.Hex(buttonForeground)}, expected {Wcag.Hex(expected)}");
                }

                List<TextBlock> texts = RenderHost.FindAll<TextBlock>(button, t => !string.IsNullOrEmpty(t.Text));
                if (texts.Count == 0)
                {
                    problems.Add($"{label}: no label text");
                }

                foreach (TextBlock text in texts)
                {
                    Color shown = RenderHost.Colors(text.Foreground!).Single();
                    if (shown != expected)
                    {
                        problems.Add($"{label}: label '{text.Text}' renders {Wcag.Hex(shown)}, expected the contrast color {Wcag.Hex(expected)}");
                    }
                }
            }
        }
        finally
        {
            window.Close();
            (view.DataContext as IDisposable)?.Dispose();
            RenderHost.Pump(1);
        }
    }
}
