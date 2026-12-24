// <copyright file="CustomSetupViewModelTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.ViewModels;

using AwesomeAssertions;
using Baffleword.App.Navigation;
using Baffleword.App.Services;
using Baffleword.App.ViewModels;
using Baffleword.Core.Models;
using Baffleword.Core.Setup;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

/// <summary>
/// The Custom setup screen: board, timer (1-10 minutes or off), minimum length (3-5, checked against the board) and
/// hints, starting from the last Custom rules and remembering the new ones.
/// </summary>
public sealed class CustomSetupViewModelTests
{
    private readonly Mock<INavigationService> _navigation = new();
    private readonly FakeGameSession _session = new();

    [Fact]
    public async Task WithNoLastCustomRules_StartsFromTheDefaults()
    {
        CustomSetupViewModel sut = await CreateAsync();

        sut.Setup.Should().Be(CustomRules.DefaultSetup);
        Selected(sut.Boards).Should().Be((int)GameMode.Standard);
        Selected(sut.Timers).Should().Be(3);
        Selected(sut.Lengths).Should().Be(3);
        sut.HintsEnabled.Should().BeTrue();
        sut.SummaryText.Should().Be("4 × 4 · 3:00 timer · words of 3+ letters · hints on");
        sut.IsValid.Should().BeTrue();
    }

    /// <summary>
    /// A Custom round that can't start says so in the error banner and stays on Custom to try again.
    /// </summary>
    [Fact]
    public void ARoundThatCannotStart_SaysSo_AndStaysToTryAgain()
    {
        var session = new Mock<IGameSession>();
        session.Setup(s => s.LoadLastSetupAsync(It.IsAny<PlayStyle>())).ReturnsAsync((GameSetup?)null);
        session.Setup(s => s.SelectAsync(It.IsAny<GameSetup>())).ThrowsAsync(new InvalidOperationException("database locked"));
        var errors = new ErrorBannerViewModel();
        var sut = new CustomSetupViewModel(_navigation.Object, session.Object, NullLogger<CustomSetupViewModel>.Instance, errors);

        sut.StartCommand.Execute(null);

        errors.Message.Should().Be("Couldn't start the round. Try again.");
        errors.IsShown.Should().BeTrue();
        _navigation.Verify(n => n.NavigateTo<GameViewModel>(), Times.Never);
        sut.StartCommand.CanExecute(null).Should().BeTrue("the player can try again");
    }

    [Fact]
    public void Options_AreTheThreeBoards_OffAndOneToTenMinutes_AndThreeToFiveLetters()
    {
        var sut = new CustomSetupViewModel(_navigation.Object, _session, NullLogger<CustomSetupViewModel>.Instance);

        sut.Boards.Select(b => b.Label).Should().Equal("4 × 4", "5 × 5", "6 × 6");
        sut.Boards.Select(b => b.Detail).Should().Equal("Standard", "Big Board", "Super Board");
        sut.Timers.Select(t => t.Label).Should().Equal("Off", "1", "2", "3", "4", "5", "6", "7", "8", "9", "10");
        sut.Timers[0].AutomationName.Should().Be("No timer");
        sut.Lengths.Select(l => l.Label).Should().Equal("3+", "4+", "5+");
    }

    [Fact]
    public async Task StartsFromTheLastCustomRules_EvenAfterAnotherStyleWasPlayed()
    {
        GameSetup last = GameSetup.Custom(GameMode.SuperBoard, TimeSpan.FromMinutes(10), 5, hintsEnabled: false);
        await _session.SelectAsync(last);
        await _session.SelectAsync(GameSetup.Tournament(GameMode.Standard));

        CustomSetupViewModel sut = await CreateAsync();

        sut.Setup.Should().Be(last);
        Selected(sut.Boards).Should().Be((int)GameMode.SuperBoard);
        Selected(sut.Timers).Should().Be(10);
        Selected(sut.Lengths).Should().Be(5);
        sut.HintsEnabled.Should().BeFalse();
        sut.SummaryText.Should().Be("6 × 6 · 10:00 timer · words of 5+ letters · hints off");
    }

    [Fact]
    public async Task ChoosingChips_ChangesTheRules_OneChoicePerGroup()
    {
        CustomSetupViewModel sut = await CreateAsync();

        sut.Boards[1].IsSelected = true;
        sut.Timers[0].IsSelected = true;
        sut.Lengths[2].IsSelected = true;
        sut.HintsEnabled = false;

        sut.Setup.Should().Be(GameSetup.Custom(GameMode.BigBoard, null, 5, hintsEnabled: false));
        sut.Boards.Count(b => b.IsSelected).Should().Be(1);
        sut.Timers.Count(t => t.IsSelected).Should().Be(1);
        sut.Lengths.Count(l => l.IsSelected).Should().Be(1);
        sut.SummaryText.Should().Be("5 × 5 · no timer · words of 5+ letters · hints off");
    }

    [Fact]
    public async Task TheBoardsOfficialLength_IsMarked_AndEveryAllowedLengthIsEnabled()
    {
        CustomSetupViewModel sut = await CreateAsync();

        sut.Boards[2].IsSelected = true;

        sut.Lengths.Single(l => l.Value == 4).Detail.Should().Be("official", "the Super Board counts words of 4 or more");
        sut.Lengths.Where(l => l.Value != 4).Should().OnlyContain(l => l.Detail.Length == 0);
        sut.Lengths.Should().OnlyContain(l => l.IsEnabled, "3 to 5 letters fit every board");
    }

    [Fact]
    public async Task Start_SelectsTheCustomSetup_RemembersIt_AndStartsTheRound()
    {
        CustomSetupViewModel sut = await CreateAsync();
        sut.Boards[2].IsSelected = true;
        sut.Timers[10].IsSelected = true;
        sut.Lengths[2].IsSelected = true;

        sut.StartCommand.Execute(null);

        GameSetup expected = GameSetup.Custom(GameMode.SuperBoard, TimeSpan.FromMinutes(10), 5, hintsEnabled: true);
        _session.Selected.Should().Equal(expected);
        (await _session.LoadLastSetupAsync(PlayStyle.Custom)).Should().Be(expected, "the session remembers the last Custom rules");
        _navigation.Verify(n => n.NavigateTo<GameViewModel>(), Times.Once);
    }

    [Fact]
    public async Task Start_TwiceQuickly_StartsOneRound()
    {
        CustomSetupViewModel sut = await CreateAsync();

        sut.StartCommand.Execute(null);
        sut.StartCommand.Execute(null);

        _navigation.Verify(n => n.NavigateTo<GameViewModel>(), Times.Once);
    }

    [Fact]
    public async Task AStoredSetupThatBreaksTheRules_IsIgnored()
    {
        // A Tournament setup is not Custom rules; the screen keeps its defaults.
        _session.LastByStyle[PlayStyle.Custom] = GameSetup.Tournament(GameMode.BigBoard);

        CustomSetupViewModel sut = await CreateAsync();

        sut.Setup.Should().Be(CustomRules.DefaultSetup);
    }

    [Fact]
    public void Back_ReturnsToThePlayHub()
    {
        var sut = new CustomSetupViewModel(_navigation.Object, _session, NullLogger<CustomSetupViewModel>.Instance);

        sut.BackCommand.Execute(null);

        _navigation.Verify(n => n.NavigateTo<PlayViewModel>(), Times.Once);
    }

    [Fact]
    public void DescribeRules_ReadsLikeTheResultsLine()
    {
        CustomSetupViewModel.DescribeRules(GameMode.BigBoard, TimeSpan.FromMinutes(7), 4, hintsEnabled: true)
            .Should().Be("5 × 5 · 7:00 timer · words of 4+ letters · hints on");
    }

    [Fact]
    public async Task TheVariantToggles_AddNumbersOrCipher_ToTheRound()
    {
        CustomSetupViewModel sut = await CreateAsync();

        sut.NumbersEnabled.Should().BeFalse();
        sut.CipherEnabled.Should().BeFalse();
        sut.CipherEnabled = true;

        sut.IsValid.Should().BeTrue();
        sut.Variants.Should().Be(GameVariants.Cipher);
        sut.Setup.Should().Be(GameSetup.Custom(GameMode.Standard, TimeSpan.FromMinutes(3), 3, hintsEnabled: true, GameVariants.Cipher));
        sut.SummaryText.Should().Be("4 × 4 · 3:00 timer · words of 3+ letters · hints on · Cipher");

        sut.StartCommand.Execute(null);
        await WaitForAsync(() => _session.Selected.Count == 1);

        _session.Selected.Should().Equal(GameSetup.Custom(GameMode.Standard, TimeSpan.FromMinutes(3), 3, hintsEnabled: true, GameVariants.Cipher));
        _navigation.Verify(n => n.NavigateTo<GameViewModel>(), Times.Once);
    }

    [Fact]
    public async Task NumbersAndCipherTogether_AreRefused_WithTheReason_AndTheRoundCannotStart()
    {
        CustomSetupViewModel sut = await CreateAsync();

        sut.NumbersEnabled = true;
        sut.CipherEnabled = true;

        sut.IsValid.Should().BeFalse();
        sut.Problems.Should().Equal(VariantRules.CombinedVariantsProblem);
        sut.ValidationText.Should().Be(VariantRules.CombinedVariantsProblem);
        sut.Setup.Should().BeNull();
        sut.StartCommand.CanExecute(null).Should().BeFalse();
        sut.SummaryText.Should().EndWith("· Numbers + Cipher");

        sut.CipherEnabled = false;

        sut.IsValid.Should().BeTrue("turning one off makes the rules valid again");
        sut.Setup!.IsNumbers.Should().BeTrue();
        sut.StartCommand.CanExecute(null).Should().BeTrue();
    }

    [Fact]
    public async Task TheLastCustomVariant_IsRemembered()
    {
        await _session.SelectAsync(GameSetup.Custom(GameMode.BigBoard, null, 4, hintsEnabled: false, GameVariants.Numbers));

        CustomSetupViewModel sut = await CreateAsync();

        sut.NumbersEnabled.Should().BeTrue();
        sut.CipherEnabled.Should().BeFalse();
        sut.Setup.Should().Be(GameSetup.Custom(GameMode.BigBoard, null, 4, hintsEnabled: false, GameVariants.Numbers));
    }

    private static int Selected(IReadOnlyList<SetupChoiceViewModel> group) => group.Single(choice => choice.IsSelected).Value;

    private static async Task WaitForAsync(Func<bool> condition)
    {
        for (int i = 0; i < 200 && !condition(); i++)
        {
            await Task.Delay(5);
        }

        condition().Should().BeTrue();
    }

    private async Task<CustomSetupViewModel> CreateAsync()
    {
        var sut = new CustomSetupViewModel(_navigation.Object, _session, NullLogger<CustomSetupViewModel>.Instance);
        await sut.LoadTask;
        return sut;
    }
}
