// <copyright file="ToastServiceTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.Services;

using AwesomeAssertions;
using Baffleword.App.Services;
using Baffleword.Audio;
using Baffleword.Core.Models;
using Moq;
using Xunit;

/// <summary>
/// A toast arrives with the toast whoosh.
/// </summary>
public sealed class ToastServiceTests
{
    private readonly Mock<IAudioManager> _audioManager = new();
    private readonly Mock<ISoundEffectPlayer> _soundEffects = new();

    public ToastServiceTests()
    {
        _audioManager.Setup(a => a.SoundEffects).Returns(_soundEffects.Object);
    }

    [Fact]
    public void Constructor_ThrowsOnNullAudioManager()
    {
        ((Action)(() => _ = new ToastService(null!))).Should().Throw<ArgumentNullException>().WithParameterName("audioManager");
    }

    [Fact]
    public void Show_AddsTheToast_AndPlaysTheWhoosh()
    {
        var sut = new ToastService(_audioManager.Object);
        var achievement = new Achievement { Id = 5, Name = "Double Century" };

        sut.Show(achievement);

        sut.Toasts.Should().ContainSingle().Which.Should().BeSameAs(achievement);
        _soundEffects.Verify(p => p.Play(SoundEffect.ToastWhoosh), Times.Once);
    }

    [Fact]
    public void Show_EachToast_HasItsOwnWhoosh()
    {
        var sut = new ToastService(_audioManager.Object);
        var first = new Achievement { Id = 1 };
        var second = new Achievement { Id = 2 };
        sut.Show(first);
        sut.Show(second);
        sut.Toasts.Should().ContainSingle().Which.Should().BeSameAs(first);
        _soundEffects.Verify(p => p.Play(SoundEffect.ToastWhoosh), Times.Once);
        sut.Dismiss(first);
        sut.Toasts.Should().ContainSingle().Which.Should().BeSameAs(second);
        sut.Dismiss(first);
        sut.Dismiss(second);
        sut.Toasts.Should().BeEmpty();
        _soundEffects.Verify(p => p.Play(SoundEffect.ToastWhoosh), Times.Exactly(2));
    }

    [Fact]
    public void Show_Null_Throws_WithoutASound()
    {
        var sut = new ToastService(_audioManager.Object);

        ((Action)(() => sut.Show(null!))).Should().Throw<ArgumentNullException>();
        _soundEffects.Verify(p => p.Play(It.IsAny<SoundEffect>()), Times.Never);
    }
}
