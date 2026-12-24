// <copyright file="AppExitTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.Services;

using AwesomeAssertions;
using Baffleword.App.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

/// <summary>
/// Quit saves the window's state before the lifetime shuts down, and still exits if the save fails.
/// </summary>
public sealed class AppExitTests
{
    [Fact]
    public async Task Exit_SavesTheWindowState_ThenShutsDown()
    {
        var calls = new List<string>();
        var sut = new AppExit(
            () =>
            {
                calls.Add("save");
                return Task.CompletedTask;
            },
            () => calls.Add("shutdown"),
            NullLogger<AppExit>.Instance);

        await sut.ExitAsync();

        calls.Should().Equal("save", "shutdown");
    }

    [Fact]
    public async Task Exit_WhenTheSaveFails_StillShutsDown()
    {
        bool shutDown = false;
        var sut = new AppExit(() => throw new IOException("disk full"), () => shutDown = true, NullLogger<AppExit>.Instance);

        await sut.ExitAsync();

        shutDown.Should().BeTrue();
    }
}
