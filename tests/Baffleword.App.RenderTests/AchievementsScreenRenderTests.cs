// <copyright file="AchievementsScreenRenderTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.VisualTree;
using AwesomeAssertions;
using Baffleword.App.Converters;
using Baffleword.App.Services;
using Baffleword.App.ViewModels;
using Baffleword.App.Views;
using Baffleword.Core.Achievements;
using Baffleword.Core.Models;
using Baffleword.Core.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

/// <summary>
/// M2: the Achievements screen shows category sections, progress bars with "37/50" text on counter
/// achievements, tier-framed badges and hidden secrets, in both themes. Captures go to
/// <see cref="RenderHost.CaptureDirectory"/> (the folder in BAFFLEWORD_UI_CAPTURE_DIR when it is set).
/// </summary>
[Collection(HeadlessRenderGroup.Name)]
public sealed class AchievementsScreenRenderTests
{
    private static readonly DateTime _unlockedAt = new(2026, 10, 19, 18, 30, 0, DateTimeKind.Utc);
    private static readonly string[] _hiddenSecretTexts = ["Pacifist", "Night Owl", "Speak of the Devil", "Beat a boss using only 3-letter words"];
    private static readonly string[] _hiddenSecretKeys = ["secret.pacifist", "secret.night-owl"];
    private static readonly int[] _shippedUnlocks = [1, 2, 4, 6, 11, 14, 15, 19, 21, 23];
    private static readonly int[] _previewUnlocks = [1, 2, 4, 6, 11, 14];

    [Fact(Timeout = 60_000)]
    public async Task ShippedAchievements_ShowSectionsProgressAndDates_InBothThemes()
    {
        List<string> failures = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> problems = [];
                RenderLogSink.Instance.Drain();
                foreach (ThemeVariant theme in RenderHost.Themes)
                {
                    string name = RenderHost.Name(theme);
                    Window window = RenderHost.Show(new AchievementsView { DataContext = new AchievementsViewModel(ShippedService(), Screens.Navigation()) }, theme);
                    try
                    {
                        List<string> titles = [.. RenderHost.FindAll<TextBlock>(window, t => t.Classes.Contains("section-title")).Select(t => t.Text ?? string.Empty)];
                        if (!titles.SequenceEqual(["Milestones", "Word Hunting", "Scoring", "Bigger Boards", "Modes", "Arcade", "Worlds and Bosses", "Mechanics", "Combo and Fever", "Spells", "Creatures", "Economy and Collection", "Secret", "Math"]))
                        {
                            problems.Add($"{name}: section headers are [{string.Join(", ", titles)}]");
                        }

                        CheckCards(window, name, problems);
                        CheckProgress(window, theme, "core.veteran", Progress(37, 50), problems);
                        CheckProgress(window, theme, "core.word-scholar", Progress(412, 1000), problems);

                        Border dedicated = CardFor(window, "core.dedicated");
                        string expectedDate = TimeZoneInfo.ConvertTimeFromUtc(_unlockedAt, TimeZoneInfo.Local).ToString("MMM d, yyyy", CultureInfo.CurrentCulture);
                        if (!RenderHost.FindAll<TextBlock>(dedicated, t => t.Classes.Contains("unlocked-date") && t.IsEffectivelyVisible).Any(t => t.Text == expectedDate))
                        {
                            problems.Add($"{name}: Dedicated does not show its local unlock date {expectedDate}");
                        }

                        if (RenderHost.FindAll<ProgressBar>(dedicated, p => p.IsEffectivelyVisible).Count > 0)
                        {
                            problems.Add($"{name}: an unlocked counter achievement still shows a progress bar");
                        }

                        problems.AddRange(ThemeRenderTests.LowContrastText(window).Select(p => $"{name}: {p}"));
                        RenderHost.SaveCapture(window, $"{name}-ach-01-milestones.png");
                        ScrollTo(window, "Bigger Boards");
                        problems.AddRange(ThemeRenderTests.LowContrastText(window).Select(p => $"{name} (scrolled): {p}"));
                        RenderHost.SaveCapture(window, $"{name}-ach-02-bigger-boards.png");
                    }
                    finally
                    {
                        window.Close();
                        RenderHost.Pump(1);
                    }

                    problems.AddRange(RenderLogSink.Instance.Drain().Select(entry => $"{name}: {entry}"));
                }

                return problems;
            },
            TestContext.Current.CancellationToken);

        failures.Should().BeEmpty();
    }

    [Fact(Timeout = 60_000)]
    public async Task EveryFeaturePreview_ShowsTierFramesAndHiddenSecrets_InBothThemes()
    {
        List<string> failures = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> problems = [];
                RenderLogSink.Instance.Drain();
                Bitmap? secretBadge = AchievementBadgeConverter.LoadBadge(AchievementBadges.SecretLockedBadgeUri);
                foreach (ThemeVariant theme in RenderHost.Themes)
                {
                    string name = RenderHost.Name(theme);
                    Window window = RenderHost.Show(new AchievementsView { DataContext = new AchievementsViewModel(PreviewService(), Screens.Navigation()) }, theme);
                    try
                    {
                        List<string> texts = [.. RenderHost.FindAll<TextBlock>(window).Select(t => t.Text ?? string.Empty)];
                        foreach (string hidden in _hiddenSecretTexts)
                        {
                            if (texts.Contains(hidden))
                            {
                                problems.Add($"{name}: hidden secret text '{hidden}' is on screen");
                            }
                        }

                        foreach (string key in _hiddenSecretKeys)
                        {
                            Border card = CardFor(window, key);
                            Image badge = RenderHost.Find<Image>(card, i => i.Classes.Contains("badge"));
                            if (!ReferenceEquals(badge.Source, secretBadge) || !card.Classes.Contains("secret"))
                            {
                                problems.Add($"{name}: {key} does not show the shared secret badge");
                            }

                            if (RenderHost.Find<TextBlock>(card, t => t.Classes.Contains("achievement-name")).Text != "???")
                            {
                                problems.Add($"{name}: {key} does not show ???");
                            }
                        }

                        if (RenderHost.Find<TextBlock>(CardFor(window, "secret.nine-lives"), t => t.Classes.Contains("achievement-name")).Text != "Nine Lives")
                        {
                            problems.Add($"{name}: an unlocked secret is still hidden");
                        }

                        CheckCards(window, name, problems);
                        CheckProgress(window, theme, "ice.icebreaker.platinum", Progress(600, 2000), problems);

                        ScrollTo(window, "Mechanics");
                        problems.AddRange(ThemeRenderTests.LowContrastText(window).Select(p => $"{name} (mechanics): {p}"));
                        RenderHost.SaveCapture(window, $"{name}-ach-03-preview-mechanics.png");
                        ScrollTo(window, "Secret");
                        problems.AddRange(ThemeRenderTests.LowContrastText(window).Select(p => $"{name} (secret): {p}"));
                        RenderHost.SaveCapture(window, $"{name}-ach-04-preview-secret.png");
                    }
                    finally
                    {
                        window.Close();
                        RenderHost.Pump(1);
                    }

                    problems.AddRange(RenderLogSink.Instance.Drain().Select(entry => $"{name}: {entry}"));
                }

                return problems;
            },
            TestContext.Current.CancellationToken);

        failures.Should().BeEmpty();
    }

    /// <summary>
    /// The shipped build: classic achievements only, 37 rounds and 412 words played, a few unlocked.
    /// </summary>
    private static AchievementService ShippedService()
    {
        var service = new AchievementService(NullLogger<AchievementService>.Instance, timeProvider: new FixedTimeProvider(new DateTimeOffset(_unlockedAt)));
        service.LoadState([
            .. _shippedUnlocks
                .Select(id => new Achievement { Id = id, IsUnlocked = true, UnlockedAt = _unlockedAt })
        ]);
        var round = new GameRound(BoardOf(4), TimeSpan.FromMinutes(3), 3);
        round.AddWordResult(new WordResult("XYZ", WordStatus.NotInDictionary, 0, TimeSpan.FromSeconds(40)));
        service.CheckAchievements(round, new GameStatistics { TotalRoundsPlayed = 37, TotalWordsFound = 412, HighestRoundScore = 500 });
        return service;
    }

    /// <summary>
    /// Every feature switched on, as a preview of later milestones: some tiers and one secret unlocked.
    /// </summary>
    private static AchievementService PreviewService()
    {
        AchievementService service = new(
            NullLogger<AchievementService>.Instance,
            features: FeatureAvailability.All,
            timeProvider: new FixedTimeProvider(new DateTimeOffset(_unlockedAt)));
        service.LoadState([
            .. _previewUnlocks
                .Select(id => new Achievement { Id = id, IsUnlocked = true, UnlockedAt = _unlockedAt })
        ]);
        service.RecordEvent("ice.layers-thawed", 600);
        service.RecordEvent("vines.cut", 120);
        service.RecordEvent("bombs.defused", 1000);
        service.RecordEvent("lightning.chains", 30);
        service.RecordEvent("bombs.close-calls");
        service.RecordEvent("bombs.nine-explosion-runs");
        service.RecordBest("daily.best-streak", 9);
        return service;
    }

    private static string Progress(long current, long target) =>
        new AchievementProgress(current, target).ToDisplayText(CultureInfo.CurrentCulture);

    private static GameBoard BoardOf(int size) =>
        new([.. Enumerable.Range(0, size).Select(r => Enumerable.Range(0, size).Select(c => new BoardCell("A", r, c)).ToArray())]);

    private static Border CardFor(Window window, string key) =>
        RenderHost.Find<Border>(window, b => b.Classes.Contains("achievement-card") && b.DataContext is AchievementCardViewModel card && card.Achievement.Key == key);

    private static void CheckCards(Window window, string name, List<string> problems)
    {
        foreach (Border card in RenderHost.FindAll<Border>(window, b => b.Classes.Contains("achievement-card")))
        {
            var viewModel = (AchievementCardViewModel)card.DataContext!;
            Image badge = RenderHost.Find<Image>(card, i => i.Classes.Contains("badge"));
            Bitmap? expected = AchievementBadgeConverter.LoadBadge(AchievementBadges.GetDisplayBadgeUri(viewModel.Achievement));
            if (expected is null || !ReferenceEquals(badge.Source, expected))
            {
                problems.Add($"{name}: {viewModel.Achievement.Key} badge is not {AchievementBadges.GetDisplayBadgeUri(viewModel.Achievement)}");
            }

            if (badge.Bounds.Width is < 72 or > 96)
            {
                problems.Add($"{name}: {viewModel.Achievement.Key} badge is {badge.Bounds.Width} px wide, expected 72-96");
            }
        }
    }

    private static void CheckProgress(Window window, ThemeVariant theme, string key, string text, List<string> problems)
    {
        string name = RenderHost.Name(theme);
        Border card = CardFor(window, key);
        ProgressBar? bar = RenderHost.FindAll<ProgressBar>(card, p => p.IsEffectivelyVisible).FirstOrDefault();
        if (bar is null)
        {
            problems.Add($"{name}: {key} has no visible progress bar");
            return;
        }

        if (!RenderHost.FindAll<TextBlock>(card, t => t.Classes.Contains("progress-text")).Any(t => t.Text == text && t.IsEffectivelyVisible))
        {
            problems.Add($"{name}: {key} does not show '{text}'");
        }

        IReadOnlyList<Color> fill = RenderHost.Colors(bar.Foreground!);
        IReadOnlyList<Color> track = RenderHost.Colors(bar.Background!);
        if (!fill.SequenceEqual(RenderHost.Colors(RenderHost.Resource<IBrush>("PrimaryBrush", theme)))
            || !track.SequenceEqual(RenderHost.Colors(RenderHost.Resource<IBrush>("AccentSubtleBrush", theme))))
        {
            problems.Add($"{name}: {key} progress bar does not use the theme's Primary/AccentSubtle brushes");
        }

        // The filled part of the bar is drawn by the template's indicator; it must be visibly wide.
        Visual? indicator = bar.GetVisualDescendants().OfType<Border>().FirstOrDefault(b => b.Name == "PART_Indicator");
        double expectedWidth = bar.Bounds.Width * (bar.Value - bar.Minimum) / (bar.Maximum - bar.Minimum);
        if (indicator is null || Math.Abs(indicator.Bounds.Width - expectedWidth) > 1.5)
        {
            problems.Add($"{name}: {key} progress fill is {indicator?.Bounds.Width:F1} px, expected {expectedWidth:F1}");
        }
    }

    private static void ScrollTo(Window window, string sectionTitle)
    {
        ScrollViewer scroller = RenderHost.Find<ScrollViewer>(window);
        TextBlock title = RenderHost.Find<TextBlock>(window, t => t.Classes.Contains("section-title") && t.Text == sectionTitle);
        Point? top = title.TranslatePoint(default, (Visual)scroller.Content!);
        scroller.Offset = new Vector(0, Math.Max(0, (top?.Y ?? 0) - 8));
        RenderHost.Pump(6);
    }
}
