// <copyright file="RankedArcadeRecordingTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Arcade;

using AwesomeAssertions;
using Baffleword.Core.Arcade;
using Baffleword.Core.Random;
using Baffleword.Core.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

public sealed class RankedArcadeRecordingTests
{
    [Fact]
    public void ReplayingTheWeeklyCourseReconstructsAllThreeScoresFromInputAlone()
    {
        var solver = new BoardSolver(ShippedWords.Dictionary, NullLogger<BoardSolver>.Instance);
        RecordedCourse course = RecordedCourse.Play(new DateOnly(2026, 11, 23), solver);

        var result = ArcadeRecording.Verify(course.Input, course.Seed, course.Week, ShippedWords.Dictionary, solver, course.Played, TestContext.Current.CancellationToken);
        result.Score.Should().Be(course.Score);
        result.Words.Should().Be(course.Words);
        result.Clears.Should().Be(3);
        result.Milliseconds.Should().Be((long)course.Played.TotalMilliseconds);
    }

    [Fact]
    public void AnUnfinishedRunAndUnplayedTimeCannotBeRanked()
    {
        var input = new ArcadeRecording();
        var seed = new BoardSeed(42);
        var solver = new BoardSolver(ShippedWords.Dictionary, NullLogger<BoardSolver>.Instance);
        input.Advance(TimeSpan.FromSeconds(5));
        Action early = () => ArcadeRecording.Verify(input.ToArray(), seed, null, ShippedWords.Dictionary, solver, TimeSpan.FromSeconds(6), TestContext.Current.CancellationToken);
        early.Should().Throw<InvalidDataException>().WithMessage("*unfinished*");
        Action tooFast = () => ArcadeRecording.Verify(input.ToArray(), seed, null, ShippedWords.Dictionary, solver, TimeSpan.FromSeconds(1), TestContext.Current.CancellationToken);
        tooFast.Should().Throw<InvalidDataException>().WithMessage("*clock*");
    }
}
