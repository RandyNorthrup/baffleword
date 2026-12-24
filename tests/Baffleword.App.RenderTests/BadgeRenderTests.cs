// <copyright file="BadgeRenderTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using AwesomeAssertions;
using Baffleword.App.Converters;
using Baffleword.App.Services;
using Baffleword.App.ViewModels;
using Baffleword.App.Views;
using Baffleword.Core.Achievements;
using Baffleword.Core.Models;
using Xunit;

/// <summary>
/// Achievement cards show their badge (or the locked badge), and the unlock toast shows
/// the badge over the burst.
/// </summary>
[Collection(HeadlessRenderGroup.Name)]
public sealed class BadgeRenderTests
{
    private const int CatalogEntries = 213;
    private const int BadgePixels = 256;

    [Fact(Timeout = 60_000)]
    public async Task EveryCatalogBadge_AndTheLockedBadges_HaveDecodableArt()
    {
        List<(string Badge, PixelSize? Size)> badges = await RenderHost.Session.Dispatch(
            () => AchievementCatalog.Default.Achievements
                .Select(AchievementBadges.GetBadgeUri)
                .Append(AchievementBadges.LockedBadgeUri)
                .Append(AchievementBadges.SecretLockedBadgeUri)
                .Select(uri => (uri.ToString(), AchievementBadgeConverter.LoadBadge(uri)?.PixelSize))
                .ToList(),
            TestContext.Current.CancellationToken);

        badges.Should().HaveCount(CatalogEntries + 2);
        badges.Where(b => b.Size != new PixelSize(BadgePixels, BadgePixels)).Should().BeEmpty("every badge is a decodable 256 px PNG");
    }

    [Fact(Timeout = 60_000)]
    public async Task AchievementCards_ShowTheirBadge_OrTheLockedBadge_InBothThemes()
    {
        int[] unlocked = [1, 2, 4, 6, 8, 11, 14, 15, 19, 21, 23, 25];
        List<string> failures = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> problems = [];
                Bitmap? locked = AchievementBadgeConverter.LoadBadge(AchievementBadges.LockedBadgeUri);
                Bitmap? secretLocked = AchievementBadgeConverter.LoadBadge(AchievementBadges.SecretLockedBadgeUri);
                foreach (ThemeVariant theme in RenderHost.Themes)
                {
                    var viewModel = new AchievementsViewModel(Screens.AchievementCatalog(unlocked), Screens.Navigation());
                    Window window = RenderHost.Show(new AchievementsView { DataContext = viewModel }, theme);
                    try
                    {
                        List<Border> cards = RenderHost.FindAll<Border>(window, b => b.Classes.Contains("achievement-card"));
                        if (cards.Count != CatalogEntries)
                        {
                            problems.Add($"{RenderHost.Name(theme)}: {cards.Count} cards realized, expected {CatalogEntries}");
                        }

                        foreach (Border card in cards)
                        {
                            Achievement achievement = ((AchievementCardViewModel)card.DataContext!).Achievement;
                            Image badge = RenderHost.Find<Image>(card, i => i.Classes.Contains("badge"));
                            Bitmap? lockedArt = achievement.Definition!.IsSecret ? secretLocked : locked;
                            Bitmap? expected = achievement.IsUnlocked
                                ? AchievementBadgeConverter.LoadBadge(AchievementBadges.GetBadgeUri(achievement.Id))
                                : lockedArt;
                            string label = $"{RenderHost.Name(theme)} #{achievement.Id} ({(achievement.IsUnlocked ? "unlocked" : "locked")})";

                            if (badge.Source is not Bitmap shown || !ReferenceEquals(shown, expected))
                            {
                                problems.Add($"{label}: badge source is not the expected art");
                            }

                            if (achievement.IsUnlocked && (ReferenceEquals(badge.Source, locked) || ReferenceEquals(badge.Source, secretLocked)))
                            {
                                problems.Add($"{label}: shows the locked badge");
                            }

                            if (badge.Bounds.Width is < 72 or > 96)
                            {
                                problems.Add($"{label}: badge is {badge.Bounds.Width} px wide, expected 72-96");
                            }

                            bool dimmed = badge.Opacity < 1;
                            if (dimmed == achievement.IsUnlocked)
                            {
                                problems.Add($"{label}: badge opacity {badge.Opacity}");
                            }
                        }
                    }
                    finally
                    {
                        window.Close();
                        RenderHost.Pump(1);
                    }
                }

                return problems;
            },
            TestContext.Current.CancellationToken);

        failures.Should().BeEmpty();
    }

    [Fact(Timeout = 60_000)]
    public async Task UnlockToast_ShowsTheBadgeOverTheBurst_InBothThemes()
    {
        List<string> failures = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> problems = [];
                foreach (ThemeVariant theme in RenderHost.Themes)
                {
                    // A toast always shows the achievement's own art, even if its unlock state lags.
                    Achievement achievement = ToastCapture.SampleAchievement;
                    achievement.IsUnlocked = false;
                    (MainWindow window, Border toast) = ToastCapture.ShowToast(theme, achievement);
                    try
                    {
                        Image badge = RenderHost.Find<Image>(toast, i => i.Classes.Contains("badge"));
                        Image burst = RenderHost.Find<Image>(toast, i => i.Classes.Contains("toast-burst"));
                        string name = RenderHost.Name(theme);

                        if (!ReferenceEquals(badge.Source, AchievementBadgeConverter.LoadBadge(AchievementBadges.GetBadgeUri(achievement.Id))))
                        {
                            problems.Add($"{name}: toast badge is not achievement {achievement.Id}'s art");
                        }

                        if (burst.Source is not Bitmap { PixelSize.Width: 768 })
                        {
                            problems.Add($"{name}: toast burst did not load");
                        }

                        Rect badgeRect = new(badge.TranslatePoint(default, toast)!.Value, badge.Bounds.Size);
                        Rect burstRect = new(burst.TranslatePoint(default, toast)!.Value, burst.Bounds.Size);
                        if (!burstRect.Contains(badgeRect.Center) || badge.Bounds.Width < 48)
                        {
                            problems.Add($"{name}: badge {badgeRect} is not over the burst {burstRect}");
                        }

                        List<string> texts = RenderHost.FindAll<TextBlock>(toast).Select(t => t.Text ?? string.Empty).ToList();
                        if (!texts.SequenceEqual(["Achievement Unlocked", achievement.Name, achievement.Description]))
                        {
                            problems.Add($"{name}: toast text is [{string.Join(" | ", texts)}]");
                        }

                        if (toast.Opacity < 0.999 || Math.Abs(ToastCapture.OffsetX(toast)) > 0.01)
                        {
                            problems.Add($"{name}: toast did not finish sliding in (opacity {toast.Opacity}, x {ToastCapture.OffsetX(toast)})");
                        }
                    }
                    finally
                    {
                        window.Close();
                        RenderHost.Pump(1);
                    }
                }

                return problems;
            },
            TestContext.Current.CancellationToken);

        failures.Should().BeEmpty();
    }
}
