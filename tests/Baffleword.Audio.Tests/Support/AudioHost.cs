// <copyright file="AudioHost.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Audio.Tests.Support;

using Xunit;

/// <summary>
/// Gates tests that need SoundFlow's native null playback backend, which some hosts cannot start.
/// </summary>
/// <remarks>
/// CI runners proved this: the Linux miniaudio build reports <c>NoBackend</c> for the null backend, and the
/// Windows runner fails to initialize the null device. Those exact capability failures skip the test with the
/// device log as the reason; any other start-up failure still fails it. The audio logic itself is covered on
/// every host by the offline-render tests, which need no device.
/// </remarks>
internal static class AudioHost
{
    private static readonly string[] _capabilityFailures =
    [
        "Unable to init MiniAudio context",
        "Unable to init device",
    ];

    /// <summary>
    /// Skips the current test when the device is unavailable only because the host lacks the null backend.
    /// </summary>
    /// <param name="isAvailable">Whether the device initialized.</param>
    /// <param name="deviceLog">The captured device log.</param>
    public static void SkipUnlessNullBackendAvailable(bool isAvailable, string deviceLog)
    {
        if (!isAvailable && _capabilityFailures.Any(failure => deviceLog.Contains(failure, StringComparison.Ordinal)))
        {
            Assert.Skip($"SoundFlow's null audio backend is unavailable on this host:{Environment.NewLine}{deviceLog}");
        }
    }
}
