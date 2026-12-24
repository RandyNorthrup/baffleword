// <copyright file="MusicDirector.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Services;

using System.ComponentModel;
using Baffleword.App.Navigation;
using Baffleword.App.ViewModels;
using Baffleword.Audio;
using Baffleword.Core.Results;
using Microsoft.Extensions.Logging;

/// <summary>
/// Chooses the music for each screen as the player navigates:
/// <list type="bullet">
/// <item><description>the menu loop on the main menu and the screens opened from it (the Play hub and the Custom
/// setup screen, high scores, achievements, statistics, about, how to play);</description></item>
/// <item><description>one of the three focus loops for each new round, in rotation, in every play style (Tournament,
/// Casual, Custom, Daily, Practice and board-code rounds alike) and with either variant (Numbers and Cipher rounds play
/// the focus loops too);</description></item>
/// <item><description>the results jingle on the results screen, with the high-score fanfare on top when the round
/// set a new high score, and a short "tada" flourish (<see cref="SoundEffect.NewHighScore"/>) when a Daily was
/// completed.</description></item>
/// </list>
/// Settings never changes the music, so opening it from the menu keeps the menu loop and opening it from the pause
/// menu keeps the round's loop. Pausing keeps the round's loop playing, and returning to the same round does not
/// restart or advance it. The music player crossfades, so every change is smooth.
/// </summary>
public sealed class MusicDirector : IDisposable
{
    private static readonly MusicTrack[] _focusRotation = [MusicTrack.Focus1, MusicTrack.Focus2, MusicTrack.Focus3];

    private readonly INavigationService _navigation;
    private readonly IAudioManager _audioManager;
    private readonly ILogger<MusicDirector> _logger;
    private ViewModelBase? _currentRound;
    private RoundResultsViewModel? _watchedResults;
    private bool _highScoreCelebrated;
    private bool _dailyCelebrated;
    private ArcadeGameViewModel? _watchedArcade;
    private MathGameViewModel? _watchedMath;
    private BossStageViewModel? _watchedBoss;
    private MusicTrack _roundLoop;
    private ArcadePhase? _celebratedPhase;
    private int _nextFocus;
    private bool _started;
    private bool _disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="MusicDirector"/> class.
    /// </summary>
    /// <param name="navigation">The navigation service whose screen changes choose the music.</param>
    /// <param name="audioManager">The audio manager that plays the music.</param>
    /// <param name="logger">The logger instance.</param>
    public MusicDirector(INavigationService navigation, IAudioManager audioManager, ILogger<MusicDirector> logger)
    {
        _navigation = navigation ?? throw new ArgumentNullException(nameof(navigation));
        _audioManager = audioManager ?? throw new ArgumentNullException(nameof(audioManager));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>
    /// Starts following navigation and picks the music for the current screen.
    /// </summary>
    public void Start()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_started)
        {
            return;
        }

        _started = true;
        _navigation.NavigationChanged += OnNavigationChanged;
        OnScreenChanged(_navigation.CurrentViewModel);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _navigation.NavigationChanged -= OnNavigationChanged;
        WatchResults(null);
        WatchArcade(null);
        WatchMath(null);
        _disposed = true;
    }

    /// <summary>
    /// Gets the focus loop for the next new round, advancing the rotation.
    /// </summary>
    /// <returns>Focus 1, 2 and 3 in turn.</returns>
    private MusicTrack NextFocusTrack()
    {
        MusicTrack track = _focusRotation[_nextFocus];
        _nextFocus = (_nextFocus + 1) % _focusRotation.Length;
        return track;
    }

    private void OnNavigationChanged(object? sender, EventArgs e) => OnScreenChanged(_navigation.CurrentViewModel);

    private void OnScreenChanged(ViewModelBase? screen)
    {
        // The Arcade's run is watched for its results; every other screen lets the last run go.
        WatchArcade(screen as ArcadeGameViewModel);
        WatchMath(screen as MathGameViewModel);
        switch (screen)
        {
            case MathGameViewModel math:
                WatchResults(null);
                PlayMath(math);
                break;
            case GameViewModel or ArcadeGameViewModel:
                // Back from the pause menu's settings is the same round (or Arcade run): keep its loop where it is.
                if (!ReferenceEquals(screen, _currentRound))
                {
                    _currentRound = screen;
                    _roundLoop = NextFocusTrack();
                }

                PlayRoundLoop();
                WatchResults(null);
                break;
            case RoundResultsViewModel results:
                _currentRound = null;
                Play(MusicTrack.ResultsClear);
                WatchResults(results);
                break;
            case SettingsViewModel:
                // Settings keeps whatever is playing: the menu loop from the menu, the round's loop from pause.
                break;
            case MainMenuViewModel or PlayViewModel or CustomSetupViewModel or HighScoresViewModel or AchievementsViewModel
                or StatisticsViewModel or AboutViewModel or HowToPlayViewModel or TutorialViewModel or ArcadeHubViewModel or MathRecordsViewModel or OnlineLobbyViewModel:
                _currentRound = null;
                WatchResults(null);
                Play(MusicTrack.Menu);
                break;
            default:
                break;
        }
    }

    private void WatchMath(MathGameViewModel? math)
    {
        if (ReferenceEquals(math, _watchedMath))
        {
            return;
        }

        _watchedMath?.PropertyChanged -= OnMathChanged;
        _watchedMath = math;
        _watchedMath?.PropertyChanged += OnMathChanged;
    }

    private void OnMathChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (string.IsNullOrEmpty(e.PropertyName) && sender is MathGameViewModel math)
        {
            PlayMath(math);
        }
    }

    private void PlayMath(MathGameViewModel math)
    {
        if (math.IsSetup)
        {
            _currentRound = null;
            Play(MusicTrack.Menu);
        }
        else if (math.Results)
        {
            if (ReferenceEquals(_currentRound, math))
            {
                _currentRound = null;
                Play(MusicTrack.ResultsClear);
            }
        }
        else if (!ReferenceEquals(_currentRound, math))
        {
            _currentRound = math;
            _roundLoop = NextFocusTrack();
            Play(_roundLoop);
        }
    }

    private void WatchResults(RoundResultsViewModel? results)
    {
        if (ReferenceEquals(results, _watchedResults))
        {
            return;
        }

        _watchedResults?.PropertyChanged -= OnResultsPropertyChanged;
        _watchedResults = results;
        _highScoreCelebrated = false;
        _dailyCelebrated = false;
        if (results is null)
        {
            return;
        }

        results.PropertyChanged += OnResultsPropertyChanged;

        // The results may already be loaded when the screen appears.
        if (results.IsNewHighScore)
        {
            CelebrateHighScore();
        }

        if (results.IsDailyComplete)
        {
            CelebrateDaily();
        }
    }

    // The Arcade's results are phases of its game screen: a world cleared gets the results jingle and a new Endless best
    // the high-score fanfare, over the run's loop, once each time the phase is reached.
    private void WatchArcade(ArcadeGameViewModel? game)
    {
        if (ReferenceEquals(game, _watchedArcade))
        {
            return;
        }

        _watchedArcade?.PropertyChanged -= OnArcadePropertyChanged;
        _watchedArcade = game;
        _celebratedPhase = null;
        _watchedArcade?.PropertyChanged += OnArcadePropertyChanged;
        WatchBoss(game?.BossStatus);
    }

    private void WatchBoss(BossStageViewModel? boss)
    {
        _watchedBoss?.PropertyChanged -= OnBossChanged;
        _watchedBoss = boss;
        _watchedBoss?.PropertyChanged += OnBossChanged;
    }

    private void OnBossChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(BossStageViewModel.IsEnraged))
        {
            PlayRoundLoop();
        }
    }

    private void PlayRoundLoop()
    {
        MusicTrack track = _watchedBoss?.BossId switch
        {
            "sphinx" => _watchedBoss.IsEnraged ? MusicTrack.BossSphinxPhase2 : MusicTrack.BossSphinx,
            "steampunk-robot" => _watchedBoss.IsEnraged ? MusicTrack.BossSteampunkRobotPhase2 : MusicTrack.BossSteampunkRobot,
            "wizard" => _watchedBoss.IsEnraged ? MusicTrack.BossWizardPhase2 : MusicTrack.BossWizard,
            "alien-ufo" => _watchedBoss.IsEnraged ? MusicTrack.BossAlienUfoPhase2 : MusicTrack.BossAlienUfo,
            "glitch-virus" => _watchedBoss.IsEnraged ? MusicTrack.BossGlitchVirusPhase2 : MusicTrack.BossGlitchVirus,
            "black-panther" => _watchedBoss.IsEnraged ? MusicTrack.BossBlackPantherPhase2 : MusicTrack.BossBlackPanther,
            "giant-octopus" => _watchedBoss.IsEnraged ? MusicTrack.BossGiantOctopusPhase2 : MusicTrack.BossGiantOctopus,
            "jester-in-the-box" => _watchedBoss.IsEnraged ? MusicTrack.BossJesterInTheBoxPhase2 : MusicTrack.BossJesterInTheBox,
            "mole-king" => _watchedBoss.IsEnraged ? MusicTrack.BossMoleKingPhase2 : MusicTrack.BossMoleKing,
            "ice-dragon" => _watchedBoss.IsEnraged ? MusicTrack.BossIceDragonPhase2 : MusicTrack.BossIceDragon,
            "fire-dragon" => _watchedBoss.IsEnraged ? MusicTrack.BossFireDragonPhase2 : MusicTrack.BossFireDragon,
            "thunderbird" => _watchedBoss.IsEnraged ? MusicTrack.BossThunderbirdPhase2 : MusicTrack.BossThunderbird,
            _ => _roundLoop,
        };
        Play(track);
    }

    private void OnArcadePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (!ReferenceEquals(sender, _watchedArcade) || sender is not ArcadeGameViewModel game)
        {
            return;
        }

        if (e.PropertyName == nameof(ArcadeGameViewModel.BossStatus))
        {
            WatchBoss(game.BossStatus);
            PlayRoundLoop();
        }

        if (e.PropertyName != nameof(ArcadeGameViewModel.Phase))
        {
            return;
        }

        if (game.Phase == ArcadePhase.Playing)
        {
            _celebratedPhase = null;
            return;
        }

        MusicTrack? stinger = game.Phase switch
        {
            ArcadePhase.WorldCleared => MusicTrack.ResultsClear,
            ArcadePhase.EndlessOver when game.Trophy == TrophyMoment.EndlessBest => MusicTrack.NewHighScore,
            _ => null,
        };
        if (stinger is { } track && _celebratedPhase != game.Phase)
        {
            _celebratedPhase = game.Phase;
            _audioManager.Music.PlayStinger(track);
            if (_logger.IsEnabled(LogLevel.Debug))
            {
                _logger.LogDebug("Arcade {Phase}: playing the {Track} stinger", game.Phase, track);
            }
        }
    }

    private void OnResultsPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (!ReferenceEquals(sender, _watchedResults) || sender is not RoundResultsViewModel results)
        {
            return;
        }

        // LoadResults raises one change for every property at once (an empty name).
        bool all = string.IsNullOrEmpty(e.PropertyName);
        if ((all || e.PropertyName == nameof(RoundResultsViewModel.IsNewHighScore)) && results.IsNewHighScore)
        {
            CelebrateHighScore();
        }

        if ((all || e.PropertyName == nameof(RoundResultsViewModel.IsDailyComplete)) && results.IsDailyComplete)
        {
            CelebrateDaily();
        }
    }

    private void CelebrateHighScore()
    {
        // Once per results screen: the fanfare plays over the jingle, which ducks beneath it.
        if (_highScoreCelebrated)
        {
            return;
        }

        _highScoreCelebrated = true;
        _audioManager.Music.PlayStinger(MusicTrack.NewHighScore);
        _logger.LogDebug("New high score: playing the fanfare stinger");
    }

    private void CelebrateDaily()
    {
        // Once per results screen: a completed Daily gets its own warm "done for today" flourish over the results jingle.
        if (_dailyCelebrated)
        {
            return;
        }

        _dailyCelebrated = true;
        _audioManager.SoundEffects.Play(SoundEffect.DailyComplete);
        _logger.LogDebug("Daily complete: playing the flourish");
    }

    private void Play(MusicTrack track)
    {
        if (_audioManager.Music.CurrentTrack == track && _audioManager.Music.IsPlaying)
        {
            return;
        }

        _audioManager.Music.PlayTrack(track);
        if (_logger.IsEnabled(LogLevel.Debug))
        {
            _logger.LogDebug("Music: {Track}", track);
        }
    }
}
