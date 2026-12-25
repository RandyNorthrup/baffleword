// <copyright file="ProgramTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests;

using AwesomeAssertions;
using Baffleword.App;
using Xunit;

public sealed class ProgramTests
{
    [Fact]
    public void MarkAsRunning_OnWindows_HoldsTheNameTheInstallerLooksFor()
    {
        using Mutex? first = Program.MarkAsRunning();
        using Mutex? second = Program.MarkAsRunning();

        (first is not null).Should().Be(OperatingSystem.IsWindows());
        (second is not null).Should().Be(OperatingSystem.IsWindows());
        if (OperatingSystem.IsWindows())
        {
            Mutex.TryOpenExisting(Program.RunningName, out Mutex? found).Should().BeTrue();
            found!.Dispose();
        }
    }
}
