// <copyright file="OnboardingTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.ViewModels;

using AwesomeAssertions;
using Baffleword.App.Navigation;
using Baffleword.App.Services;
using Baffleword.App.Tests.Looks;
using Baffleword.App.ViewModels;
using Baffleword.Core.Setup;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

/// <summary>
/// The first Play opens the tracing tutorial (trace the lit word and let go, Rotate, Pause) once, then
/// plays the round chosen; it is replayable from How to Play and Settings, coming back there; the first Arcade run
/// waits behind the primer once; and the tutorial and the primer are remembered on the real settings database.
/// </summary>
public sealed class OnboardingTests : IDisposable
{
    private readonly Mock<INavigationService> _navigation = new();
    private readonly FakeGameSession _session = new();
    private readonly SqliteSettings _database = new();

    public void Dispose() => _database.Dispose();

    [Fact]
    public async Task TheFirstPlay_OpensTheTracingTutorialOnce_ThenPlaysTheRoundChosen()
    {
        var onboarding = new Onboarding(await _database.OpenAsync(), NullLogger<Onboarding>.Instance);
        using PlayViewModel hub = Hub(onboarding);
        GameSetup chosen = hub.Sections[0].Cards[0].Setup;

        hub.Sections[0].Cards[0].PlayCommand.Execute(null);
        await WaitAsync(() => _navigation.Invocations.Count > 0);

        _navigation.Verify(n => n.NavigateTo<TutorialViewModel>(), Times.Once);
        _navigation.Verify(n => n.NavigateTo<GameViewModel>(), Times.Never);
        _session.Selected.Should().BeEmpty("the round waits until the tutorial ends");
        (onboarding.PendingRound, onboarding.ReturnTo).Should().Be((chosen, TutorialReturn.PlayRound));

        TutorialViewModel tutorial = Tutorial(onboarding);
        PlayThrough(tutorial);
        tutorial.FinishText.Should().Be("Play");
        await tutorial.FinishAsync();

        _session.Selected.Should().Equal(chosen);
        _navigation.Verify(n => n.NavigateTo<GameViewModel>(), Times.Once);
        (await onboarding.NeedsTracingAsync()).Should().BeFalse();

        using PlayViewModel again = Hub(onboarding);
        again.Sections[0].Cards[0].PlayCommand.Execute(null);
        await WaitAsync(() => _session.Selected.Count == 2);
        _navigation.Verify(n => n.NavigateTo<TutorialViewModel>(), Times.Once, "the tutorial shows once");
    }

    [Fact]
    public void TheTutorial_LeadsFromTheLitWord_ToRotate_ToPause_ToPlay()
    {
        var onboarding = new Onboarding(new InMemorySettingsRepository(), NullLogger<Onboarding>.Instance);
        onboarding.Request(GameSetup.Tournament(Core.Models.GameMode.Standard), TutorialReturn.PlayRound);
        TutorialViewModel sut = Tutorial(onboarding);

        sut.Step.Should().Be(TutorialStep.Trace);
        sut.CoachText.Should().Contain("Drag from the C through the A to the T, then let go");
        sut.Tiles.Where(t => t.IsLit).Select(t => t.Letter).Should().Equal("C", "A", "T");
        sut.FinishText.Should().Be("Skip");

        Trace(sut, 0, 4, 2);
        sut.Step.Should().Be(TutorialStep.Trace, "CRT isn't the lit word");
        sut.FeedbackText.Should().Be("CRT isn't the lit word. Start on the C, drag through the A to the T, then let go.");

        Trace(sut, 0, 2);
        sut.Step.Should().Be(TutorialStep.Trace, "C and T don't touch, so the trace stops at C");

        Trace(sut, 0, 1, 2);
        sut.Step.Should().Be(TutorialStep.Rotate);
        sut.FeedbackText.Should().Be("+1 pt! CAT is your first word.");
        sut.IsRotateTarget.Should().BeTrue();
        sut.PauseCommand.CanExecute(null).Should().BeFalse("one step at a time");

        sut.RotateCommand.Execute(null);
        sut.Tiles.Select(t => t.Letter).Should().Equal("D", "O", "C", "E", "R", "A", "N", "S", "T");
        sut.Step.Should().Be(TutorialStep.Pause);
        sut.IsPauseTarget.Should().BeTrue();

        sut.PauseCommand.Execute(null);
        sut.Step.Should().Be(TutorialStep.Done);
        sut.CoachText.Should().Be("That's all there is to it. Find as many words as you can!");
    }

    [Fact]
    public async Task SkippingTheTutorial_RemembersIt_AndStillPlaysTheRound()
    {
        var onboarding = new Onboarding(new InMemorySettingsRepository(), NullLogger<Onboarding>.Instance);
        GameSetup chosen = GameSetup.Casual(Core.Models.GameMode.BigBoard);
        onboarding.Request(chosen, TutorialReturn.PlayRound);
        TutorialViewModel sut = Tutorial(onboarding);

        sut.HandleEscape().Should().BeTrue("Escape skips");
        await sut.FinishAsync();

        (await onboarding.NeedsTracingAsync()).Should().BeFalse();
        _session.Selected.Should().Equal(chosen);
    }

    [Fact]
    public async Task ReplayingFromHowToPlay_ComesBackToHowToPlay()
    {
        var onboarding = new Onboarding(new InMemorySettingsRepository(), NullLogger<Onboarding>.Instance);
        var guide = new HowToPlayViewModel(_navigation.Object, onboarding);

        guide.ReplayTutorialCommand.Execute(null);
        TutorialViewModel tutorial = Tutorial(onboarding);
        PlayThrough(tutorial);
        tutorial.FinishText.Should().Be("Done", "a replay leads into no round");
        await tutorial.FinishAsync();

        _navigation.Verify(n => n.NavigateTo<TutorialViewModel>(), Times.Once);
        _navigation.Verify(n => n.NavigateTo<HowToPlayViewModel>(), Times.Once);
        _session.Selected.Should().BeEmpty();
    }

    [Fact]
    public async Task ReplayingFromSettings_ComesBackToSettings()
    {
        var onboarding = new Onboarding(new InMemorySettingsRepository(), NullLogger<Onboarding>.Instance);
        onboarding.Request(null, TutorialReturn.Settings);

        await Tutorial(onboarding).FinishAsync();

        _navigation.Verify(n => n.NavigateTo<SettingsViewModel>(), Times.Once);
    }

    [Fact]
    public async Task TheFirstArcadeRun_WaitsBehindThePrimerOnce()
    {
        var host = new ArcadeTestHost();
        var onboarding = new Onboarding(await _database.OpenAsync(), NullLogger<Onboarding>.Instance);
        using var hub = new ArcadeHubViewModel(host.Progress, host.Economy, host.Launch, host.Navigation.Object, NullLogger<ArcadeHubViewModel>.Instance, onboarding: onboarding);
        await hub.Initialization;

        hub.PlayEndlessCommand.Execute(null);
        await WaitAsync(() => hub.ShowPrimer);

        hub.ShowPrimer.Should().BeTrue();
        host.Navigation.Verify(n => n.NavigateTo<ArcadeGameViewModel>(), Times.Never, "the run waits behind the primer");
        ArcadeHubViewModel.PrimerPoints.Should().Contain(point => point.Contains("keys 1, 2 and 3", StringComparison.Ordinal))
            .And.Contain(point => point.Contains("coins", StringComparison.Ordinal))
            .And.Contain(point => point.Contains("shop", StringComparison.Ordinal));

        hub.ContinueFromPrimerCommand.Execute(null);
        await WaitAsync(() => host.Navigation.Invocations.Count > 0);

        hub.ShowPrimer.Should().BeFalse();
        host.Navigation.Verify(n => n.NavigateTo<ArcadeGameViewModel>(), Times.Once);

        var restarted = new Onboarding(await _database.OpenAsync(), NullLogger<Onboarding>.Instance);
        using var later = new ArcadeHubViewModel(host.Progress, host.Economy, host.Launch, host.Navigation.Object, NullLogger<ArcadeHubViewModel>.Instance, onboarding: restarted);
        await later.Initialization;
        later.PlayEndlessCommand.Execute(null);
        await WaitAsync(() => host.Navigation.Invocations.Count(i => i.Method.Name == nameof(INavigationService.NavigateTo)) == 2);
        later.ShowPrimer.Should().BeFalse("the primer shows once, remembered across a restart");
    }

    private static void PlayThrough(TutorialViewModel tutorial)
    {
        Trace(tutorial, 0, 1, 2);
        tutorial.RotateCommand.Execute(null);
        tutorial.PauseCommand.Execute(null);
        tutorial.Step.Should().Be(TutorialStep.Done);
    }

    private static void Trace(TutorialViewModel tutorial, params int[] tiles)
    {
        tutorial.BeginTrace(tutorial.Tiles[tiles[0]]);
        foreach (int index in tiles.Skip(1))
        {
            tutorial.ExtendTrace(tutorial.Tiles[index]);
        }

        tutorial.EndTrace();
    }

    private static async Task WaitAsync(Func<bool> condition)
    {
        for (int i = 0; i < 200 && !condition(); i++)
        {
            await Task.Delay(10);
        }
    }

    private PlayViewModel Hub(IOnboarding onboarding) =>
        new(_navigation.Object, _session, StubDaily.Create(), new FakeClipboard(), NoLooks.Service(), NullLogger<PlayViewModel>.Instance, onboarding: onboarding);

    private TutorialViewModel Tutorial(IOnboarding onboarding) =>
        new(_navigation.Object, _session, onboarding, NullLogger<TutorialViewModel>.Instance);
}
