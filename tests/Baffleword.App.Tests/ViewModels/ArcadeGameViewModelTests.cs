// <copyright file="ArcadeGameViewModelTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.ViewModels;

using AwesomeAssertions;
using Baffleword.App.Looks;
using Baffleword.App.Services;
using Baffleword.App.ViewModels;
using Baffleword.Core.Arcade;
using Baffleword.Fx;
using Moq;
using Xunit;

/// <summary>
/// The Arcade game screen. A Level Run opens on its world's first level with the HUD filled in (the run, the
/// score against the target and its stars, the clock, the combo, the coins and the slots); a traced word scores, steps
/// the combo and cascades the board, while a trace that isn't a word is refused with the reason; the clock runs on play
/// time and holds while paused; and Endless opens with its own clock and no target. Words are traced, never typed.
/// </summary>
public sealed class ArcadeGameViewModelTests
{
    [Fact]
    public async Task ALevelRun_OpensOnItsWorldsFirstLevel_WithTheHudFilledIn()
    {
        var host = new ArcadeTestHost();

        using ArcadeGameViewModel game = await host.GameAsync();

        game.Phase.Should().Be(ArcadePhase.Playing);
        (game.Title, game.LevelText).Should().Be(("Verdant Meadow", "Level 1 of 11"));
        game.StarScores.Should().Equal(ArcadeCatalog.Default.GetWorld("meadow").Levels[0].StarScores);
        game.TargetText.Should().Be($"Target {game.StarScores[0]:N0}");
        (game.Score, game.StarsNow, game.Star1).Should().Be((0, 0, false));
        game.TimeText.Should().Be("1:40", "Verdant Meadow's first level has 100 seconds");
        game.TimeProgress.Should().Be(1);
        (game.ComboText, game.IsFever, game.ClockStateText).Should().Be(("×1.00", false, string.Empty));
        game.Coins.Should().Be(100, "a new wallet holds the catalog's starting coins");
        game.Slots.Should().HaveCount(3).And.AllSatisfy(slot => slot.IsEmpty.Should().BeTrue());
        game.Tiles.Should().HaveCount(16);
        game.Look.Should().Be(LookContext.ArcadeWorld("verdant-meadow"));
        game.Mode.Should().Be(ArcadeMode.LevelRun);
    }

    [Fact]
    public async Task ATracedWord_Scores_StepsTheCombo_AndCascadesTheBoard()
    {
        var host = new ArcadeTestHost();
        using ArcadeGameViewModel game = await host.GameAsync();
        ArcadeCascadeEventArgs? cascade = null;
        game.CascadePlayed += (_, change) => cascade = change;

        ArcadeTileViewModel[] traced = host.TraceFreshWord(game);

        string word = string.Concat(traced.Select(tile => tile.Face));
        game.Score.Should().BeGreaterThan(0);
        game.FeedbackText.Should().StartWith($"{word} +");
        (game.IsFeedbackGood, game.IsFeedbackBad).Should().Be((true, false));
        game.ComboText.Should().Be("×1.25");
        cascade.Should().NotBeNull();
        cascade!.Cascade.Burst.Select(burst => burst.TileId).Should().BeEquivalentTo(traced.Select(tile => tile.Id));
        traced.Should().AllSatisfy(tile => tile.IsBursting.Should().BeTrue("the used tiles pop before they leave"));
        game.Tiles.Count(tile => !tile.IsBursting).Should().Be(16, "the new tiles drop into the gaps");
        host.Effects.Commands.Should().ContainSingle(command => command.Kind == FxCommandKind.WordAccepted);

        await host.PlayForAsync(game, TimeSpan.FromSeconds(1));

        game.Tiles.Should().HaveCount(16, "the burst tiles have left");
        game.Tiles.Should().NotContain(traced);
    }

    [Fact]
    public async Task ATraceThatIsntAWord_IsRefused_WithTheReason()
    {
        var host = new ArcadeTestHost();
        using ArcadeGameViewModel game = await host.GameAsync();
        ArcadeTileViewModel[] run = ArcadeTestHost.FreshRun(game);

        ArcadeTestHost.Trace(game, run);

        game.Score.Should().Be(0);
        game.FeedbackText.Should().Be($"{string.Concat(run.Select(tile => tile.Face))} isn't a word");
        (game.IsFeedbackGood, game.IsFeedbackBad).Should().Be((false, true));
        host.Effects.Commands.Should().ContainSingle(command => command.Kind == FxCommandKind.WordRejected);
        run.Should().AllSatisfy(tile => (tile.IsBursting, tile.IsSelected).Should().Be((false, false)));
    }

    [Fact]
    public async Task ASingleTile_OrAJumpToATileThatDoesntTouch_IsNeverTraced()
    {
        var host = new ArcadeTestHost();
        using ArcadeGameViewModel game = await host.GameAsync();

        game.BeginDragSelection(ArcadeTestHost.TileAt(game, 0, 0));
        game.ExtendDragSelection(ArcadeTestHost.TileAt(game, 2, 2));
        game.CurrentWord.Should().Be(ArcadeTestHost.TileAt(game, 0, 0).Letter, "a tile two squares away isn't added");
        game.EndDragSelection();

        game.FeedbackText.Should().NotContain("isn't a word", "a single tile is never judged");
        host.Effects.Commands.Should().NotContain(command => command.Kind == FxCommandKind.WordRejected);
        game.Tiles.Should().AllSatisfy(tile => tile.IsSelected.Should().BeFalse());
    }

    [Fact]
    public async Task GoingBackOntoTheTileBefore_TakesTheLastTileOffTheTrace()
    {
        var host = new ArcadeTestHost();
        using ArcadeGameViewModel game = await host.GameAsync();
        ArcadeTileViewModel first = ArcadeTestHost.TileAt(game, 0, 0);
        ArcadeTileViewModel second = ArcadeTestHost.TileAt(game, 0, 1);

        game.BeginDragSelection(first);
        game.ExtendDragSelection(second);
        game.ExtendDragSelection(first);

        game.CurrentWord.Should().Be(first.Letter);
        second.IsSelected.Should().BeFalse();
    }

    [Fact]
    public async Task TheClock_RunsOnPlayTime_AndHoldsWhilePaused()
    {
        var host = new ArcadeTestHost();
        using ArcadeGameViewModel game = await host.GameAsync();

        await host.PlayForAsync(game, TimeSpan.FromSeconds(10));
        game.TimeText.Should().Be("1:30");

        game.PauseCommand.Execute(null);
        game.IsPaused.Should().BeTrue();
        game.IsOverlayOpen.Should().BeTrue();
        await host.PlayForAsync(game, TimeSpan.FromSeconds(10));
        game.TimeText.Should().Be("1:30", "a paused level's clock holds");
        game.Slots.Should().AllSatisfy(slot => slot.CanUse.Should().BeFalse());

        game.ResumeCommand.Execute(null);
        await host.PlayForAsync(game, TimeSpan.FromSeconds(5));
        game.TimeText.Should().Be("1:25");
        game.IsTimeLow.Should().BeFalse();
    }

    // A level in play pauses when the window deactivates or is minimized, with its pause overlay and
    // without the Pause sound, and its clock holds until Resume.
    [Fact]
    public async Task LosingTheWindow_PausesALevelInPlay_AndItsClockHolds()
    {
        var host = new ArcadeTestHost();
        using ArcadeGameViewModel game = await host.GameAsync();
        await host.PlayForAsync(game, TimeSpan.FromSeconds(10));

        game.PauseWhenInactive().Should().BeTrue();

        game.IsPaused.Should().BeTrue();
        game.IsOverlayOpen.Should().BeTrue();
        await host.PlayForAsync(game, TimeSpan.FromSeconds(20));
        game.TimeText.Should().Be("1:30", "the clock holds while the player is away");
        host.Sounds.Verify(s => s.Play(Baffleword.Audio.SoundEffect.Pause), Times.Never);
        game.PauseWhenInactive().Should().BeFalse("a paused level stays as it is");
    }

    // Between levels nothing pauses, and Escape never ends the run.
    [Fact]
    public async Task BetweenLevels_LosingTheWindowAndEscape_LeaveTheResultAlone()
    {
        var host = new ArcadeTestHost(ArcadeTestHost.ShortWorld());
        using ArcadeGameViewModel game = await host.GameAsync();
        host.TraceFreshWord(game);
        await host.PlayForAsync(game, TimeSpan.FromSeconds(61));
        game.Phase.Should().Be(ArcadePhase.LevelComplete);

        game.PauseWhenInactive().Should().BeFalse();
        game.HandleEscape().Should().BeFalse();

        game.Phase.Should().Be(ArcadePhase.LevelComplete);
        game.IsPaused.Should().BeFalse();
    }

    // Grok round 1, finding 1: losing the window mid-trace cancels the trace; it is never judged.
    [Fact]
    public async Task LosingTheWindow_MidTrace_CancelsTheTrace_WithoutJudgingIt()
    {
        var host = new ArcadeTestHost();
        using ArcadeGameViewModel game = await host.GameAsync();
        ArcadeTileViewModel[] run = ArcadeTestHost.FreshRun(game);
        host.Words.LoadWords([string.Concat(run.Select(tile => tile.Face))]);
        string combo = game.ComboText;
        game.BeginDragSelection(run[0]);
        foreach (ArcadeTileViewModel tile in run.Skip(1))
        {
            game.ExtendDragSelection(tile);
        }

        game.PauseWhenInactive().Should().BeTrue();

        (game.Score, game.ComboText, game.IsDragging).Should().Be((0, combo, false), "an unreleased trace is canceled, not submitted");
        game.CurrentWord.Should().BeEmpty();
        game.Tiles.Should().OnlyContain(tile => !tile.IsSelected);
        game.EndDragSelection();
        game.Score.Should().Be(0, "a pointer released after the pause submits nothing");
    }

    // Grok round 1, finding 2: while a level is ending, nothing pauses it, and its run is recorded once.
    [Fact]
    public async Task WhileALevelEnds_LosingTheWindowAndEscape_DoNotPause_AndTheRunIsRecordedOnce()
    {
        var host = new ArcadeTestHost(ArcadeTestHost.ShortWorld());
        ArcadeGameViewModel game = await host.GameAsync();
        var gate = new TaskCompletionSource();
        host.ProgressStore.LevelGate = gate.Task;

        // The level runs out with no score: its result is being recorded, held open here.
        Task ending = host.PlayForAsync(game, TimeSpan.FromSeconds(61));
        ending.IsCompleted.Should().BeFalse("the level's result is still being recorded");

        bool paused = game.PauseWhenInactive();
        bool escaped = game.HandleEscape();
        bool canPause = game.PauseCommand.CanExecute(null);
        gate.SetResult();
        await ending;
        bool pausedAfter = game.IsPaused;
        game.Dispose();

        (paused, escaped, canPause, pausedAfter).Should().Be((false, false, false, false), "a level that is ending can't be paused");
        host.ProgressStore.Runs.Should().ContainSingle("the run is recorded once");
    }

    // Merge with M7: the screen's Escape binding (EscapeCommand) pauses a level and, pressed again, resumes it.
    [Fact]
    public async Task TheScreensEscape_PausesALevel_AndResumesIt()
    {
        var host = new ArcadeTestHost();
        using ArcadeGameViewModel game = await host.GameAsync();

        game.EscapeCommand.Execute(null);
        game.IsPaused.Should().BeTrue();
        game.EscapeCommand.Execute(null);

        game.IsPaused.Should().BeFalse("Escape on the pause menu resumes, as the window's Escape does");
        game.Phase.Should().Be(ArcadePhase.Playing);
    }

    // Escape that the screen's own binding didn't take resumes a paused level.
    [Fact]
    public async Task Escape_PausesALevel_AndResumesIt()
    {
        var host = new ArcadeTestHost();
        using ArcadeGameViewModel game = await host.GameAsync();

        game.HandleEscape().Should().BeTrue();
        game.IsPaused.Should().BeTrue();
        game.HandleEscape().Should().BeTrue();

        game.IsPaused.Should().BeFalse();
        game.Phase.Should().Be(ArcadePhase.Playing);
    }

    [Fact]
    public async Task Endless_OpensWithItsOwnClock_AndNoTarget()
    {
        var host = new ArcadeTestHost(launch: ArcadeLaunchRequest.Endless(ArcadeTestHost.Seed));

        using ArcadeGameViewModel game = await host.GameAsync();

        (game.Title, game.LevelText, game.HasTarget).Should().Be(("Endless", "Wave 1", false));
        game.TimeText.Should().Be("1:00");
        game.TimeProgress.Should().BeApproximately(60 / 90.0, 1e-9, "the clock shows against its 90 s maximum");
        game.Look.Should().Be(LookContext.ArcadeWorld("verdant-meadow"), "with no world reached, Endless wears the first");
        game.IsEndless.Should().BeTrue();

        ArcadeTileViewModel[] traced = host.TraceFreshWord(game);
        game.FeedbackText.Should().Contain("+2 s", $"{traced.Length}-letter words add 2 seconds in Endless");
    }
}
