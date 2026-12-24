// <copyright file="ErrorBannerViewModelTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.ViewModels;

using AwesomeAssertions;
using Baffleword.App.Services;
using Baffleword.App.ViewModels;
using Baffleword.Core.Models;
using Xunit;

/// <summary>
/// The error banner shows one short sentence, the newest replacing the last; Dismiss hides it, and so does
/// its timer, but only for the message it was started for.
/// </summary>
public sealed class ErrorBannerViewModelTests
{
    [Fact]
    public void AMessage_Shows_UntilDismissed()
    {
        var sut = new ErrorBannerViewModel();

        sut.IsShown.Should().BeFalse("nothing has failed");
        sut.Show(ErrorMessages.RoundStartFailed);
        sut.IsShown.Should().BeTrue();
        sut.Message.Should().Be("Couldn't start the round. Try again.");

        sut.DismissCommand.Execute(null);

        sut.IsShown.Should().BeFalse();
    }

    [Fact]
    public void ANewerMessage_ReplacesTheLast_AndOutlivesItsTimer()
    {
        var sut = new ErrorBannerViewModel();
        sut.Show(ErrorMessages.DailiesLoadFailed);
        int first = sut.Shown;

        sut.Show(ErrorMessages.DailyAlreadyPlayed(GameMode.Standard));
        sut.Expire(first);

        sut.IsShown.Should().BeTrue("the first message's timer doesn't hide the second");
        sut.Message.Should().Be("You've already played today's Standard Daily.");
        sut.Expire(sut.Shown);
        sut.IsShown.Should().BeFalse();
    }

    [Theory]
    [InlineData(GameMode.Standard, "You've already played today's Standard Daily.")]
    [InlineData(GameMode.BigBoard, "You've already played today's Big Board Daily.")]
    [InlineData(GameMode.SuperBoard, "You've already played today's Super Board Daily.")]
    public void AnAlreadyPlayedDaily_IsNamedByItsBoard(GameMode board, string message) =>
        ErrorMessages.DailyAlreadyPlayed(board).Should().Be(message);
}
