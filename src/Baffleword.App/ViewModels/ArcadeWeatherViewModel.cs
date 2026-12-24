// <copyright file="ArcadeWeatherViewModel.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using System.Globalization;
using Baffleword.App.Effects;
using Baffleword.Core.Arcade;
using Baffleword.Fx;
using Baffleword.Fx.Engine;

/// <summary>
/// The weather on the Arcade game screen, beside the game's view model, which hands it the
/// session's notices: an event is announced by a HUD banner (its icon, its name and what to do) and a sky tint at least
/// 2 s before it starts; while it plays, the sky keeps its tint, its particles fall over the board (rain, snow, embers,
/// golden motes) and its band is drawn (a Thunderstorm's clouds, a Wind Gust's streaks across the line it marked). The
/// banner stays until a moment after the event starts. Reduced motion keeps the banner and the tint, stills the band and
/// draws no particles (the effects engine holds an ambience still under reduced motion).
/// </summary>
public sealed class ArcadeWeatherViewModel : ViewModelBase
{
    /// <summary>
    /// The thickness a Wind Gust's band is laid out at, as a share of a board step: its sheet spans four steps of 204 of
    /// its pixels and, drawn with no tile, scales by the thickness over 192.
    /// </summary>
    public const double BandTileShare = 192.0 / 204.0;

    /// <summary>How long the banner stays once its event has started.</summary>
    public static readonly TimeSpan BannerHold = TimeSpan.FromSeconds(2);

    private readonly IFxService _effects;
    private readonly WeatherTuning _tuning;
    private readonly List<WeatherKind> _active = [];
    private TimeSpan? _bannerUntil;
    private WeatherKind? _banner;
    private string _bannerTitle = string.Empty;
    private string _bannerText = string.Empty;
    private WeatherKind? _sky;
    private WeatherLine? _markedLine;
    private string? _particles;
    private FxRect _area;

    /// <summary>
    /// Initializes a new instance of the <see cref="ArcadeWeatherViewModel"/> class.
    /// </summary>
    /// <param name="effects">The effects the particles are started and stopped through.</param>
    /// <param name="tuning">The weather's numbers, which the banner's text says.</param>
    public ArcadeWeatherViewModel(IFxService effects, WeatherTuning tuning)
    {
        _effects = effects ?? throw new ArgumentNullException(nameof(effects));
        _tuning = tuning ?? throw new ArgumentNullException(nameof(tuning));
    }

    /// <summary>Gets how a band's sheet plays (a Thunderstorm's clouds, a Wind Gust's streaks): looping, still under
    /// reduced motion.</summary>
    public static SpriteClip BandClip => SpriteClip.Loop;

    /// <summary>Gets a value indicating whether the banner shows.</summary>
    public bool IsBannerShowing => _banner is not null;

    /// <summary>Gets the banner's event, while it shows.</summary>
    public WeatherKind? Banner
    {
        get
        {
            return _banner;
        }

        private set
        {
            if (SetProperty(ref _banner, value))
            {
                OnPropertyChanged(nameof(IsBannerShowing));
                OnPropertyChanged(nameof(BannerIcon));
            }
        }
    }

    /// <summary>Gets the banner's icon (an Arcade icon's name).</summary>
    public string? BannerIcon => Banner is { } kind ? ArcadeTileArt.Icon(kind) : null;

    /// <summary>Gets the banner's title: "Eruption in 2 s" as it is announced, "Eruption!" as it starts.</summary>
    public string BannerTitle
    {
        get => _bannerTitle;
        private set => SetProperty(ref _bannerTitle, value);
    }

    /// <summary>Gets the banner's line: what the event does, and how to meet it.</summary>
    public string BannerText
    {
        get => _bannerText;
        private set => SetProperty(ref _bannerText, value);
    }

    /// <summary>Gets the event whose tint the sky shows: the one announced or playing most recently.</summary>
    public WeatherKind? Sky
    {
        get
        {
            return _sky;
        }

        private set
        {
            if (SetProperty(ref _sky, value))
            {
                OnPropertyChanged(nameof(IsGoldenHourSky));
                OnPropertyChanged(nameof(IsBlizzardSky));
                OnPropertyChanged(nameof(IsEruptionSky));
                OnPropertyChanged(nameof(IsStormSky));
                OnPropertyChanged(nameof(IsWindSky));
                OnPropertyChanged(nameof(IsFloodSky));
                OnPropertyChanged(nameof(HasSky));
            }
        }
    }

    /// <summary>Gets a value indicating whether the sky has a weather's tint.</summary>
    public bool HasSky => Sky is not null;

    /// <summary>Gets a value indicating whether the sky shows Golden Hour's warm light.</summary>
    public bool IsGoldenHourSky => Sky == WeatherKind.GoldenHour;

    /// <summary>Gets a value indicating whether the sky shows a Blizzard's white-out.</summary>
    public bool IsBlizzardSky => Sky == WeatherKind.Blizzard;

    /// <summary>Gets a value indicating whether the sky shows an Eruption's glow.</summary>
    public bool IsEruptionSky => Sky == WeatherKind.Eruption;

    /// <summary>Gets a value indicating whether the sky shows a Thunderstorm's dark.</summary>
    public bool IsStormSky => Sky == WeatherKind.Thunderstorm;

    /// <summary>Gets a value indicating whether the sky shows a Wind Gust's gray.</summary>
    public bool IsWindSky => Sky == WeatherKind.WindGust;

    /// <summary>Gets a value indicating whether the sky shows a Flood's rain.</summary>
    public bool IsFloodSky => Sky == WeatherKind.Flood;

    /// <summary>Gets a value indicating whether a Thunderstorm plays, so its clouds are drawn over the board.</summary>
    public bool IsStorming => _active.Contains(WeatherKind.Thunderstorm);

    /// <summary>Gets the line a coming or blowing Wind Gust has marked, or <see langword="null"/>.</summary>
    public WeatherLine? MarkedLine
    {
        get
        {
            return _markedLine;
        }

        private set
        {
            if (SetProperty(ref _markedLine, value))
            {
                OnPropertyChanged(nameof(IsLineMarked));
            }
        }
    }

    /// <summary>Gets a value indicating whether a Wind Gust has marked a line, so its streaks are drawn across it.</summary>
    public bool IsLineMarked => MarkedLine is not null;

    /// <summary>Gets the ambient particles falling now, by preset id, or <see langword="null"/>.</summary>
    public string? Particles => _particles;

    /// <summary>
    /// Takes a tick's weather notices, in order, and moves the banner on.
    /// </summary>
    /// <param name="notices">The notices.</param>
    /// <param name="now">The session's play time now.</param>
    /// <param name="area">The area the particles fall over (the board and a margin round it), in the effects layer's
    /// coordinates, or <see langword="null"/> when it isn't laid out yet.</param>
    public void Apply(IReadOnlyList<WeatherNotice> notices, TimeSpan now, FxRect? area)
    {
        ArgumentNullException.ThrowIfNull(notices);
        if (area is { IsEmpty: false } laidOut)
        {
            _area = laidOut;
        }

        foreach (WeatherNotice notice in notices)
        {
            switch (notice.Phase)
            {
                case WeatherPhase.Announced:
                    if (notice.Line is { } line)
                    {
                        MarkedLine = line;
                    }

                    ShowBanner(notice.Kind, string.Create(CultureInfo.InvariantCulture, $"{Name(notice.Kind)} in {Math.Max(1, Math.Ceiling((notice.StartsAt - now).TotalSeconds)):0} s"), until: null);
                    Sky = notice.Kind;
                    break;
                case WeatherPhase.Started:
                    _active.Add(notice.Kind);
                    ShowBanner(notice.Kind, Name(notice.Kind) + "!", until: now + BannerHold);
                    Sky = notice.Kind;
                    OnPropertyChanged(nameof(IsStorming));
                    break;
                case WeatherPhase.Ended:
                    _active.Remove(notice.Kind);
                    if (notice.Kind == WeatherKind.WindGust)
                    {
                        MarkedLine = null;
                    }

                    Sky = _active.Count > 0 ? _active[^1] : null;
                    OnPropertyChanged(nameof(IsStorming));
                    break;
                default:
                    break;
            }
        }

        if (_bannerUntil is { } until && now >= until)
        {
            Banner = null;
            _bannerUntil = null;
        }

        StartParticles();
    }

    /// <summary>
    /// Starts the particles again over the area, as when the game resumes (pausing clears the effects).
    /// </summary>
    /// <param name="area">The area, or <see langword="null"/> to keep the last.</param>
    public void Resume(FxRect? area)
    {
        if (area is { IsEmpty: false } laidOut)
        {
            _area = laidOut;
        }

        _particles = null;
        StartParticles();
    }

    /// <summary>Clears the weather: no banner, tint, band or particles, as a level ends or a new one starts.</summary>
    public void Clear()
    {
        _active.Clear();
        Banner = null;
        _bannerUntil = null;
        Sky = null;
        MarkedLine = null;
        OnPropertyChanged(nameof(IsStorming));
        if (_particles is not null)
        {
            _particles = null;
            _effects.SetAmbient(null, _area);
        }
    }

    /// <summary>
    /// Gets a value indicating whether a square lies on the line a Wind Gust has marked.
    /// </summary>
    /// <param name="square">The square.</param>
    /// <returns><see langword="true"/> when it does.</returns>
    public bool Marks(TilePosition square) =>
        MarkedLine is { } line && (line.IsRow ? square.Row == line.Index : square.Column == line.Index);

    private static string Name(WeatherKind kind) => kind switch
    {
        WeatherKind.GoldenHour => "Golden Hour",
        WeatherKind.Blizzard => "Blizzard",
        WeatherKind.Eruption => "Eruption",
        WeatherKind.Thunderstorm => "Thunderstorm",
        WeatherKind.WindGust => "Wind Gust",
        WeatherKind.Flood => "Flood",
        WeatherKind.BoardTurn => "Board Turn",
        WeatherKind.Sandstorm => "Sandstorm",
        WeatherKind.Overclock => "Overclock",
        WeatherKind.Eclipse => "Eclipse",
        WeatherKind.MeteorShower => "Meteor Shower",
        WeatherKind.PowerSurge => "Power Surge",
        WeatherKind.Monsoon => "Monsoon",
        WeatherKind.Riptide => "Riptide",
        WeatherKind.Earthquake => "Earthquake",
        WeatherKind.Tornado => "Tornado",
        WeatherKind.Heatwave => "Heatwave",
        WeatherKind.Aurora => "Aurora",
        WeatherKind.Rainbow => "Rainbow",
        WeatherKind.Fireworks => "Fireworks",
        _ => kind.ToString(),
    };

    private string Line(WeatherKind kind) => kind switch
    {
        WeatherKind.GoldenHour => string.Create(CultureInfo.InvariantCulture, $"Coins fall with the new tiles for {_tuning.GoldenHourTime.TotalSeconds:0} s."),
        WeatherKind.Blizzard => string.Create(CultureInfo.InvariantCulture, $"A tile freezes every {_tuning.BlizzardFrostInterval.TotalSeconds:0} s."),
        WeatherKind.Eruption => string.Create(CultureInfo.InvariantCulture, $"{_tuning.EruptionBombs} lava bombs land. Find words next to the lava."),
        WeatherKind.Thunderstorm => "Lightning strikes. Use the charged tiles.",
        WeatherKind.WindGust => MarkedLine is { IsRow: false } ? "The marked column's letters will change." : "The marked row's letters will change.",
        WeatherKind.Flood => "Water rises from below. Long words drain it.",
        WeatherKind.BoardTurn => "The board turns a quarter turn clockwise. An Anchor holds it still.",
        WeatherKind.Sandstorm => "Wind-borne sand buries letters. Use a neighboring word to uncover them.",
        WeatherKind.Overclock => "The clock drains faster. Gears rotate four tiles and conveyors shift rows.",
        WeatherKind.Eclipse => "Cursed letters hide beneath a veil. Use them from memory or uncover them with a four-letter word next to them.",
        WeatherKind.MeteorShower => "Meteors leave stars and stone craters. Trace beside a crater with six letters to clear it.",
        WeatherKind.PowerSurge => "Glitch tiles retune. Watch the TV for its live channel, then trace through it.",
        WeatherKind.Monsoon => "The river rises. Long words lower the water while river tiles push a column downstream.",
        WeatherKind.Riptide => "A current shifts a column. Spot a bubble before it floats higher.",
        WeatherKind.Earthquake => "Shifts adjacent dice in pairs. Anchor the board or spell BRACE.",
        WeatherKind.Tornado => "Rotates a three-by-three patch. An Anchor or CALM holds the dice.",
        WeatherKind.Heatwave => "Melts ice and drains time fifty percent faster. Spell COOL to end the heat.",
        WeatherKind.Aurora => "Words score double for ten seconds under the northern lights.",
        WeatherKind.Rainbow => "The next accepted word earns triple points.",
        WeatherKind.Fireworks => "Sparks reveal a golden ticket. The smoke briefly covers nearby letters.",
        _ => string.Empty,
    };

    private void ShowBanner(WeatherKind kind, string title, TimeSpan? until)
    {
        Banner = kind;
        BannerTitle = title;
        BannerText = Line(kind);
        _bannerUntil = until;
    }

    // The particles of the event playing most recently, over the board; none when nothing with particles plays.
    private void StartParticles()
    {
        string? wanted = null;
        for (int i = _active.Count - 1; i >= 0 && wanted is null; i--)
        {
            wanted = ArcadeTileArt.Particles(_active[i]);
        }

        if (wanted == _particles || (wanted is not null && _area.IsEmpty))
        {
            return;
        }

        _particles = wanted;
        _effects.SetAmbient(wanted, _area);
    }
}
