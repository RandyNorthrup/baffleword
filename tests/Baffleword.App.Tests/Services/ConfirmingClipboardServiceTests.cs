// <copyright file="ConfirmingClipboardServiceTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.Services;

using AwesomeAssertions;
using Baffleword.App.Services;
using Baffleword.Audio;
using Moq;
using Xunit;

/// <summary>
/// Copying to share (a result, a Daily or a board code) confirms itself with the share pop when the copy
/// lands, and stays quiet when it fails or when the player pastes.
/// </summary>
public sealed class ConfirmingClipboardServiceTests
{
    private readonly FakeClipboard _clipboard = new();
    private readonly Mock<ISoundEffectPlayer> _sounds = new();

    [Fact]
    public async Task ACopyThatLands_ConfirmsWithTheSharePop()
    {
        var sut = new ConfirmingClipboardService(_clipboard, _sounds.Object);

        bool copied = await sut.SetTextAsync("Baffleword Daily 2026-11-16: 42 points");

        copied.Should().BeTrue();
        _clipboard.Text.Should().Be("Baffleword Daily 2026-11-16: 42 points");
        _sounds.Verify(s => s.Play(SoundEffect.ShareConfirm), Times.Once);
    }

    [Fact]
    public async Task ACopyThatFails_StaysQuiet()
    {
        _clipboard.Fails = true;
        var sut = new ConfirmingClipboardService(_clipboard, _sounds.Object);

        bool copied = await sut.SetTextAsync("BW1-ABCD");

        copied.Should().BeFalse();
        _sounds.Verify(s => s.Play(It.IsAny<SoundEffect>()), Times.Never);
    }

    [Fact]
    public async Task APaste_StaysQuiet()
    {
        _clipboard.Pasted = "BW1-ABCD";
        var sut = new ConfirmingClipboardService(_clipboard, _sounds.Object);

        string? pasted = await sut.GetTextAsync();

        pasted.Should().Be("BW1-ABCD");
        _sounds.Verify(s => s.Play(It.IsAny<SoundEffect>()), Times.Never);
    }
}
