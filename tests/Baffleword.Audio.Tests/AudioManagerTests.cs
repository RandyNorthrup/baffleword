// <copyright file="AudioManagerTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Audio.Tests;

using AwesomeAssertions;
using Baffleword.Audio;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

/// <summary>
/// Tests for the <see cref="AudioManager"/> class.
/// </summary>
public sealed class AudioManagerTests : IDisposable
{
    private readonly Mock<ISoundEffectPlayer> _sfxMock = new();
    private readonly Mock<IMusicPlayer> _musicMock = new();
    private readonly AudioManager _sut;

    public AudioManagerTests()
    {
        _sut = new AudioManager(_sfxMock.Object, _musicMock.Object, NullLogger<AudioManager>.Instance);
    }

    public void Dispose()
    {
        _sut.Dispose();
    }

    [Fact]
    public void SoundEffects_ReturnsInjectedPlayer()
    {
        _sut.SoundEffects.Should().BeSameAs(_sfxMock.Object);
    }

    [Fact]
    public void Music_ReturnsInjectedPlayer()
    {
        _sut.Music.Should().BeSameAs(_musicMock.Object);
    }

    [Fact]
    public void Initialize_PreloadsAudio()
    {
        AudioBank bank = EmptyBank();

        _sut.Initialize(bank);

        _sfxMock.Verify(s => s.Preload(bank), Times.Once);
    }

    [Fact]
    public void Initialize_PointsMusicAtTheTracksAndStartsTheMenuTrack()
    {
        var calls = new List<string>();
        AudioBank bank = EmptyBank();
        _musicMock.Setup(m => m.LoadTracks(It.IsAny<AudioBank>())).Callback<AudioBank>(b => calls.Add(ReferenceEquals(b, bank) ? "load the bank" : "load another bank"));
        _musicMock.Setup(m => m.PlayTrack(It.IsAny<MusicTrack>())).Callback<MusicTrack>(t => calls.Add($"play {t}"));

        _sut.Initialize(bank);

        calls.Should().Equal("load the bank", "play Menu");
    }

    [Fact]
    public void Dispose_DisposesBothPlayers()
    {
        _sut.Dispose();

        _sfxMock.Verify(s => s.Dispose(), Times.Once);
        _musicMock.Verify(m => m.Dispose(), Times.Once);
    }

    [Fact]
    public void Dispose_CanBeCalledMultipleTimes()
    {
        _sut.Dispose();
        _sut.Dispose();

        _sfxMock.Verify(s => s.Dispose(), Times.Once);
    }

    private static AudioBank EmptyBank()
    {
        using var manifest = new MemoryStream("{}"u8.ToArray());
        return AudioBank.Load(manifest, _ => null);
    }
}
