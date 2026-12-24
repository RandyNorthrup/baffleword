// <copyright file="ArcadeWeatherViewModelTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.ViewModels;

using AwesomeAssertions;
using Baffleword.App.ViewModels;
using Baffleword.Core.Arcade;
using Baffleword.Fx;
using Baffleword.Fx.Engine;
using Xunit;

/// <summary>
/// The weather on the game screen. An announced event shows its banner (its icon, "Eruption in 2 s" and what
/// it does) and its sky; as it starts the banner says so and stays 2 s, its particles fall over the board, and the sky
/// keeps the latest event playing; a Wind Gust's banner names the line it marked, a row or a column; as everything ends
/// the sky clears and the particles lift; pausing clears the effects, so resuming starts the particles again; and a new
/// level clears it all.
/// </summary>
public sealed class ArcadeWeatherViewModelTests
{
    private static readonly FxRect _area = new(0f, 0f, 400f, 400f);

    private readonly RecordingFxService _effects = new();

    [Fact]
    public void AnAnnouncedEvent_ShowsItsBannerAndSky_ThenStarts_AndTheBannerStays2s()
    {
        ArcadeWeatherViewModel weather = Weather();

        weather.Apply([Notice(WeatherKind.Eruption, WeatherPhase.Announced, startsAt: 10)], At(8), _area);
        (string, string, string?, WeatherKind?, bool) announced = (weather.BannerTitle, weather.BannerText, weather.BannerIcon, weather.Sky, weather.IsEruptionSky);
        bool particlesEarly = _effects.CommandsOf<SetAmbientCommand>().Count > 0;
        weather.Apply([Notice(WeatherKind.Eruption, WeatherPhase.Started, startsAt: 10)], At(10), _area);
        string started = weather.BannerTitle;
        weather.Apply([], At(11.9), _area);
        bool stillShowing = weather.IsBannerShowing;
        weather.Apply([], At(12), _area);

        announced.Should().Be(("Eruption in 2 s", "3 lava bombs land. Find words next to the lava.", "weather_eruption", WeatherKind.Eruption, true));
        particlesEarly.Should().BeFalse();
        started.Should().Be("Eruption!");
        stillShowing.Should().BeTrue();
        weather.IsBannerShowing.Should().BeFalse("the banner leaves 2 s after its event starts");
        _effects.CommandsOf<SetAmbientCommand>().Should().ContainSingle().Which.Should().Be(new SetAmbientCommand(WeatherPresets.EruptionId, _area));
    }

    [Fact]
    public void TheSky_KeepsTheLatestEventPlaying_AndClearsAsTheLastEnds_LiftingTheParticles()
    {
        ArcadeWeatherViewModel weather = Weather();

        weather.Apply([Notice(WeatherKind.Flood, WeatherPhase.Started, startsAt: 2), Notice(WeatherKind.WindGust, WeatherPhase.Announced, startsAt: 6, line: new(IsRow: false, Index: 2))], At(4), _area);
        string gustLine = weather.BannerText;
        weather.Apply([Notice(WeatherKind.WindGust, WeatherPhase.Started, startsAt: 6), Notice(WeatherKind.WindGust, WeatherPhase.Ended, startsAt: 6)], At(7), _area);
        WeatherKind? afterTheGust = weather.Sky;
        weather.Apply([Notice(WeatherKind.Flood, WeatherPhase.Ended, startsAt: 2)], At(26), _area);

        gustLine.Should().Be("The marked column's letters will change.");
        afterTheGust.Should().Be(WeatherKind.Flood, "the flood still plays");
        weather.Sky.Should().BeNull();
        weather.MarkedLine.Should().BeNull();
        _effects.CommandsOf<SetAmbientCommand>().Select(command => command.PresetId).Should().Equal(WeatherPresets.FloodId, null);
    }

    [Fact]
    public void AWindGust_MarksItsLine_ForTheScreen()
    {
        ArcadeWeatherViewModel weather = Weather();

        weather.Apply([Notice(WeatherKind.WindGust, WeatherPhase.Announced, startsAt: 3, line: new(IsRow: true, Index: 1))], At(1), _area);

        weather.IsLineMarked.Should().BeTrue();
        weather.Marks(new TilePosition(1, 3)).Should().BeTrue();
        weather.Marks(new TilePosition(2, 1)).Should().BeFalse();
        weather.BannerText.Should().Be("The marked row's letters will change.");
    }

    [Fact]
    public void Resuming_StartsTheParticlesAgain_AndANewLevel_ClearsItAll()
    {
        ArcadeWeatherViewModel weather = Weather();
        weather.Apply([Notice(WeatherKind.Blizzard, WeatherPhase.Started, startsAt: 2)], At(2), _area);

        weather.Resume(area: null);
        weather.Clear();

        _effects.CommandsOf<SetAmbientCommand>().Select(command => command.PresetId).Should().Equal(WeatherPresets.BlizzardId, WeatherPresets.BlizzardId, null);
        (weather.IsBannerShowing, weather.Sky, weather.IsStorming, weather.Particles).Should().Be((false, null, false, null));
    }

    [Fact]
    public void BeforeTheBoardIsLaidOut_TheParticlesWait_ForAnArea()
    {
        ArcadeWeatherViewModel weather = Weather();

        weather.Apply([Notice(WeatherKind.GoldenHour, WeatherPhase.Started, startsAt: 2)], At(2), area: null);
        int beforeTheLayout = _effects.CommandsOf<SetAmbientCommand>().Count;
        weather.Apply([], At(2.5), _area);

        beforeTheLayout.Should().Be(0);
        _effects.CommandsOf<SetAmbientCommand>().Should().ContainSingle().Which.PresetId.Should().Be(WeatherPresets.GoldenHourId);
    }

    private static TimeSpan At(double seconds) => TimeSpan.FromSeconds(seconds);

    private static WeatherNotice Notice(WeatherKind kind, WeatherPhase phase, double startsAt, WeatherLine? line = null) =>
        new(kind, phase, At(startsAt), line);

    private ArcadeWeatherViewModel Weather() => new(_effects, ArcadeTuning.Shipped.Weather);
}
