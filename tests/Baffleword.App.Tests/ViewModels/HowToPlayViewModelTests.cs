// <copyright file="HowToPlayViewModelTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.ViewModels;

using AwesomeAssertions;
using Baffleword.App.Navigation;
using Baffleword.App.ViewModels;
using Moq;
using Xunit;

/// <summary>
/// How to Play is in sections (Basics, Play styles, Daily, Variants, Arcade, Scoring), one shown at a
/// time and chosen from its tab; its lists are real bullets, never typed dashes; and the Arcade section covers today's
/// mechanics: levels and stars, Endless, combo and Fever, gold tiles and wildcards, coins, the shop, the consumables and
/// the 1 to 3 keys.
/// </summary>
public sealed class HowToPlayViewModelTests
{
    private readonly Mock<INavigationService> _navigation = new();

    [Fact]
    public void Constructor_ThrowsOnNullNavigation()
    {
        var act = () => new HowToPlayViewModel(null!);
        act.Should().Throw<ArgumentNullException>().WithParameterName("navigation");
    }

    [Fact]
    public void BackCommand_NavigatesToMainMenu()
    {
        var sut = new HowToPlayViewModel(_navigation.Object);

        sut.BackCommand.Execute(null);

        _navigation.Verify(n => n.NavigateTo<MainMenuViewModel>(), Times.Once);
    }

    [Fact]
    public void TheGuide_IsInItsSixSections_OpeningOnBasics()
    {
        var sut = new HowToPlayViewModel(_navigation.Object);

        sut.Sections.Select(s => s.Title).Should().Equal("Basics", "Play Styles", "Daily", "Variants", "Arcade", "Math", "Scoring");
        sut.Selected.Title.Should().Be("Basics");
        sut.Sections.Should().ContainSingle(s => s.IsSelected).Which.Should().BeSameAs(sut.Selected);
        sut.Sections.Should().OnlyContain(s => s.Blocks.Count > 0, "no section is empty");
    }

    [Fact]
    public void ChoosingATab_ShowsItsSection()
    {
        var sut = new HowToPlayViewModel(_navigation.Object);
        var changed = new List<string?>();
        sut.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        sut.Sections[4].SelectCommand.Execute(null);

        sut.Selected.Title.Should().Be("Arcade");
        sut.Sections.Where(s => s.IsSelected).Select(s => s.Title).Should().Equal("Arcade");
        changed.Should().Contain(nameof(HowToPlayViewModel.Selected));
    }

    [Fact]
    public void EveryList_IsRealBullets_NeverTypedDashes()
    {
        var sut = new HowToPlayViewModel(_navigation.Object);

        List<string> lines = [.. sut.Sections.SelectMany(s => s.Blocks).SelectMany(b => b.Items.Prepend(b.Text))];

        sut.Sections.SelectMany(s => s.Blocks).Count(b => b.Kind == HowToPlayBlockKind.Bullets).Should().BeGreaterThan(10);
        lines.Where(line => line.Length > 0).Should().NotContain(line => line.StartsWith("- ", StringComparison.Ordinal) || line.StartsWith('•'), "a list is drawn as bullets, not typed");
        sut.Sections.SelectMany(s => s.Blocks).Where(b => b.Kind == HowToPlayBlockKind.Bullets).Should().OnlyContain(b => b.Items.Count > 0 && b.Items.All(item => item.Length > 0));
    }

    [Theory]
    [InlineData("Level Run")]
    [InlineData("three stars")]
    [InlineData("Endless")]
    [InlineData("combo")]
    [InlineData("Fever")]
    [InlineData("Gold tiles")]
    [InlineData("Wildcards")]
    [InlineData("coins")]
    [InlineData("shop")]
    [InlineData("Slow-mo")]
    [InlineData("Clock Freeze")]
    [InlineData("+15 s")]
    [InlineData("Shake")]
    [InlineData("Hint")]
    [InlineData("keys 1, 2 and 3")]
    [InlineData("Boss Fights")]
    [InlineData("Extra Life")]
    [InlineData("Lightning Rod")]
    public void TheArcadeSection_CoversTodaysMechanics(string mechanic)
    {
        var sut = new HowToPlayViewModel(_navigation.Object);

        HowToPlaySectionViewModel arcade = sut.Sections.Single(s => s.Title == "Arcade");
        string text = string.Join("\n", arcade.Blocks.SelectMany(b => b.Items.Prepend(b.Text)));

        text.Should().Contain(mechanic);
    }
}
