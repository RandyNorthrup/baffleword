// <copyright file="AchievementsViewModelTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.ViewModels;

using AwesomeAssertions;
using Baffleword.App.Navigation;
using Baffleword.App.Services;
using Baffleword.App.ViewModels;
using Baffleword.Core.Achievements;
using Baffleword.Core.Models;
using Baffleword.Core.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

public sealed class AchievementsViewModelTests
{
    private readonly Mock<IAchievementService> _achievementService = new();
    private readonly Mock<INavigationService> _navigation = new();

    [Fact]
    public void BackCommand_NavigatesToMainMenu()
    {
        _achievementService.Setup(s => s.GetAllAchievements())
            .Returns(new List<Achievement>());

        var sut = new AchievementsViewModel(_achievementService.Object, _navigation.Object);

        sut.BackCommand.Execute(null);

        _navigation.Verify(n => n.NavigateTo<MainMenuViewModel>(), Times.Once);
    }

    [Fact]
    public void Achievements_LoadedFromService()
    {
        var achievements = new List<Achievement>
        {
            new() { Id = 1, Name = "First Words", Description = "Find your first word", IsUnlocked = true },
            new() { Id = 2, Name = "Word Hoarder", Description = "Find 10 words in one round", IsUnlocked = false },
        };

        _achievementService.Setup(s => s.GetAllAchievements()).Returns(achievements);

        var sut = new AchievementsViewModel(_achievementService.Object, _navigation.Object);

        sut.Achievements.Should().HaveCount(2);
        sut.Achievements[0].Name.Should().Be("First Words");
        sut.Achievements[1].IsUnlocked.Should().BeFalse();
        sut.Sections.Should().ContainSingle().Which.Title.Should().Be(AchievementSectionViewModel.UncategorizedTitle);
    }

    [Fact]
    public void Achievements_EmptyWhenServiceReturnsEmpty()
    {
        _achievementService.Setup(s => s.GetAllAchievements())
            .Returns(new List<Achievement>());

        var sut = new AchievementsViewModel(_achievementService.Object, _navigation.Object);

        sut.Achievements.Should().BeEmpty();
        sut.Sections.Should().BeEmpty();
    }

    [Fact]
    public void Constructor_ThrowsOnNullAchievementService()
    {
        FluentActions.Invoking(() => new AchievementsViewModel(null!, _navigation.Object))
            .Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Constructor_ThrowsOnNullNavigation()
    {
        FluentActions.Invoking(() => new AchievementsViewModel(_achievementService.Object, null!))
            .Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Sections_FollowTheCategoryOrder_WithHeadersAndCounts()
    {
        AchievementService service = Service();
        service.CheckAchievements(Round(), new GameStatistics { TotalRoundsPlayed = 12 });

        var sut = new AchievementsViewModel(service, _navigation.Object);

        sut.Sections.Select(s => (s.Title, s.Achievements.Count)).Should().Equal(
            ("Milestones", 6),
            ("Word Hunting", 11),
            ("Scoring", 3),
            ("Bigger Boards", 6),
            ("Modes", 18),
            ("Arcade", 16),
            ("Worlds and Bosses", 36),
            ("Mechanics", 34),
            ("Combo and Fever", 13),
            ("Spells", 5),
            ("Creatures", 32),
            ("Economy and Collection", 11),
            ("Secret", 6),
            ("Math", 16));
        sut.Sections[0].Summary.Should().Be("2 of 6 unlocked", "First Words and Dedicated");
        sut.Summary.Should().Be($"{sut.Achievements.Count(a => a.IsUnlocked)} of 213 unlocked");
    }

    [Fact]
    public void OnlyAvailableAchievements_AppearOnTheScreen()
    {
        new AchievementsViewModel(Service(), _navigation.Object).Achievements
            .Should().HaveCount(213).And.OnlyContain(a => a.Achievement.Definition!.IsAvailable(FeatureAvailability.Shipped));

        var everything = new AchievementsViewModel(Service(FeatureAvailability.All), _navigation.Object);
        everything.Achievements.Should().HaveCount(213);
        everything.Sections.Select(s => s.Category).Should().BeInAscendingOrder().And.HaveCount(14);
    }

    [Fact]
    public void LockedCounterAchievements_ShowTheirProgress()
    {
        AchievementService service = Service();
        service.CheckAchievements(Round(), new GameStatistics { TotalRoundsPlayed = 37, TotalWordsFound = 412 });

        var sut = new AchievementsViewModel(service, _navigation.Object);

        AchievementCardViewModel veteran = Card(sut, "core.veteran");
        veteran.ShowsProgress.Should().BeTrue();
        veteran.ShowsLockedLabel.Should().BeFalse();
        veteran.ProgressText.Should().Be("37/50");
        veteran.ProgressValue.Should().Be(37);
        veteran.ProgressMaximum.Should().Be(50);
        Card(sut, "core.vocabulary-builder").ProgressText.Should().Be("412/500");
    }

    [Fact]
    public void UnlockedAndOneShotAchievements_ShowNoProgressBar()
    {
        AchievementService service = Service();
        service.CheckAchievements(Round(), new GameStatistics { TotalRoundsPlayed = 37 });

        var sut = new AchievementsViewModel(service, _navigation.Object);

        Card(sut, "core.dedicated").ShowsProgress.Should().BeFalse("it is unlocked");
        Card(sut, "core.word-hoarder").ShowsProgress.Should().BeFalse("a round achievement has no counter");
        Card(sut, "core.word-hoarder").ShowsLockedLabel.Should().BeTrue();
    }

    [Fact]
    public void SecretAchievements_ShowQuestionMarksAndTheSecretBadge_UntilUnlocked()
    {
        AchievementService service = Service(FeatureAvailability.All);

        AchievementCardViewModel hidden = Card(new AchievementsViewModel(service, _navigation.Object), "secret.nine-lives");
        hidden.IsHidden.Should().BeTrue();
        hidden.Name.Should().Be("???", "a locked secret keeps its name hidden");
        hidden.Description.Should().Be(AchievementCardViewModel.HiddenDescription).And.NotContain("bomb");
        hidden.ShowsProgress.Should().BeFalse();
        AchievementBadges.GetDisplayBadgeUri(hidden.Achievement).Should().Be(AchievementBadges.SecretLockedBadgeUri);

        service.RecordEvent("bombs.nine-explosion-runs").Should().ContainSingle();
        AchievementCardViewModel revealed = Card(new AchievementsViewModel(service, _navigation.Object), "secret.nine-lives");
        revealed.IsHidden.Should().BeFalse();
        revealed.Name.Should().Be("Nine Lives");
        revealed.Description.Should().Be("Survive 9 bomb explosions in one run");
        AchievementBadges.GetDisplayBadgeUri(revealed.Achievement).Should().Be(new Uri(AchievementBadges.AssetFolder + "ach_secret.nine-lives.png"));
    }

    private static AchievementService Service(IFeatureAvailability? features = null) =>
        new(NullLogger<AchievementService>.Instance, features: features);

    private static AchievementCardViewModel Card(AchievementsViewModel viewModel, string key) =>
        viewModel.Achievements.Single(a => a.Achievement.Key == key);

    private static GameRound Round()
    {
        BoardCell[][] cells = [.. Enumerable.Range(0, 4).Select(r => Enumerable.Range(0, 4).Select(c => new BoardCell("A", r, c)).ToArray())];
        var round = new GameRound(new GameBoard(cells), TimeSpan.FromMinutes(3), 3);
        round.AddWordResult(new WordResult("CAT", WordStatus.Valid, 1, TimeSpan.FromSeconds(30)));
        return round;
    }
}
