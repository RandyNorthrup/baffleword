// <copyright file="ArcadeGameViewModel.Visitors.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using System.Globalization;
using Baffleword.App.Effects;
using Baffleword.Core.Achievements;
using Baffleword.Core.Arcade;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;

/// <content>Visitor visuals, audio, discoveries and durable loot for the running stage.</content>
public sealed partial class ArcadeGameViewModel
{
    private readonly HashSet<WeatherKind> _experiencedWeather = [];
    private readonly IArcadeRelicStore? _relics;
    private readonly IPlayerJournalStore? _playerJournal;
    private readonly SpritePackSlot _visitorPacks;
    private readonly SpritePackSlot _companionPacks;
    private DateOnly _journeyDay;
    private Guid _visitorStage;
    private int _iceThawed;
    private string _protection = string.Empty;
    private (bool Sloth, bool Lantern, bool Shield) _activeTools;
    private string? _visitorArtId;
    private Task _visitorSaves = Task.CompletedTask;

    /// <summary>Gets the encounter presentation separate from boss health.</summary>
    public VisitorStatusViewModel Visitor { get; } = new();

    /// <summary>Gets the sloth accompanying a scheduled visitor.</summary>
    public VisitorStatusViewModel Companion { get; } = new();

    private static string VisitReward(VisitNotice notice)
    {
        string keepsake = notice.Relics > 0 && notice.Creature.Relic is { } relic ? $" · {relic} ×{notice.Relics}" : string.Empty;
        return notice.Text + keepsake;
    }

    private void ObserveWeather(IReadOnlyList<WeatherNotice> notices)
    {
        if (_playerJournal is null)
        {
            return;
        }

        foreach (WeatherNotice notice in notices)
        {
            if (notice.Phase == WeatherPhase.Started)
            {
                _experiencedWeather.Add(notice.Kind);
            }
            else if (notice.Phase == WeatherPhase.Ended && _experiencedWeather.Remove(notice.Kind))
            {
                _visitorSaves = SaveWeatherAsync(_visitorSaves, notice.Kind);
            }
        }
    }

    private async Task RememberSpellAsync(Task earlier, string page, string world)
    {
        await earlier.ConfigureAwait(true);
        await SaveSeenAsync(page).ConfigureAwait(true);
        await SaveSeenAsync($"world/{world}/{page}").ConfigureAwait(true);
    }

    private async Task SaveWeatherAsync(Task earlier, WeatherKind survived)
    {
        await earlier.ConfigureAwait(true);
        try
        {
            int known = await _playerJournal!.WitnessWeatherAsync(survived).ConfigureAwait(true);
            if (known == WeatherKinds.Ids.Count && !_achievements.GetAllAchievements().Any(a => a.Key == "weather.all" && a.IsUnlocked))
            {
                await ReportSafelyAsync([new ArcadeCounterEvent("weather.all-survived", CounterKind.Total, 1)]).ConfigureAwait(true);
            }
        }
        catch (SqliteException error)
        {
            _logger.LogError(error, "Could not record witnessed weather");
        }
    }

    private async Task SaveBoardActivityAsync(ArcadeSession session)
    {
        if (_playerJournal is null)
        {
            return;
        }

        bool cleared = _run is not null && (session.Boss?.IsDefeated ?? (session.Score >= _run.Level.Target));
        var activity = new PlayerActivity(
            $"arcade-{_visitorStage:N}",
            _journeyDay,
            session.Words.Count,
            session.Score,
            session.Words.Count(w => w.Word.Length >= 5),
            session.SpellCount,
            session.CoinsEarned,
            cleared,
            _iceThawed);
        try
        {
            await _playerJournal.RecordAsync(activity).ConfigureAwait(true);
        }
        catch (SqliteException error)
        {
            _logger.LogError(error, "Could not record the Arcade stage in the player journal");
        }
    }

    // Brings the next visitor's artwork while the board plays on: asked for as the last visitor leaves, long before this
    // one arrives.
    private void PrepareVisitor(RoamingCreature? creature)
    {
        if (_visitorArtId == creature?.Id)
        {
            return;
        }

        _visitorArtId = creature?.Id;
        _ = TakeVisitorArtAsync(_visitorPacks, creature);
    }

    private void ReleaseVisitors()
    {
        _visitorPacks.Clear();
        _companionPacks.Clear();
        _visitorArtId = null;
    }

    private async Task TakeVisitorArtAsync(SpritePackSlot slot, RoamingCreature? creature)
    {
        IReadOnlyList<string> problems = await slot.TakeAsync(creature is null ? [] : VisitorArt.For(creature).Sheets(creature.Id)).ConfigureAwait(true);
        if (problems.Count > 0 && _logger.IsEnabled(LogLevel.Warning))
        {
            _logger.LogWarning("Could not load visitor artwork for {Creature}: {Problems}", creature?.Name, string.Join(" ", problems));
        }
    }

    private void PresentVisits(IReadOnlyList<VisitNotice> notices, bool announce = true)
    {
        if (_session is not { } session || notices.Count == 0)
        {
            return;
        }

        foreach (VisitNotice notice in notices)
        {
            _audio.SoundEffects.Play(VisitorCues.For(notice));
            if (announce && (notice.Points > 0 || notice.Coins > 0))
            {
                ShowFeedback($"{VisitReward(notice)} · +{notice.Points:N0} points", good: true, bad: false);
            }

            _visitorSaves = KeepVisitAsync(_visitorSaves, _visitorStage, notice);
        }

        UpdateActors(session, notices);
    }

    private void UpdateActors(ArcadeSession session, IReadOnlyList<VisitNotice> notices)
    {
        Visitor.Update(session, session.Visits, TileSize, TileGap, ReducedMotion, notices.LastOrDefault(n => n.Creature == session.Visits?.Creature));
        Companion.Update(session, session.Companion, TileSize, TileGap, ReducedMotion, notices.LastOrDefault(n => n.Creature == session.Companion?.Creature));
    }

    private async Task KeepVisitAsync(Task earlier, Guid stage, VisitNotice notice)
    {
        await earlier.ConfigureAwait(true);
        try
        {
            if (_relics is not null && notice.Relics > 0 && notice.Creature.Relic is { } name)
            {
                string key = string.Create(CultureInfo.InvariantCulture, $"{stage:N}-{notice.Creature.Id}-{notice.Number}");
                await _relics.CollectAsync(key, name, notice.Relics).ConfigureAwait(true);
            }

            if (notice.Charge || notice.ReturnedGems > 0)
            {
                await _economy.SaveAsync().ConfigureAwait(true);
                RefreshSlots();
            }

            if (notice.Phase == VisitPhase.Approach && !notice.Hit && _introStore is not null)
            {
                await SaveSeenAsync("visit-" + notice.Creature.Id).ConfigureAwait(true);
                IReadOnlySet<string> pages = await _introStore.LoadDiscoveriesAsync().ConfigureAwait(true);
                if (RoamingCreature.All.All(creature => pages.Contains("visit-" + creature.Id)) && !_achievements.GetAllAchievements().Any(badge => badge.Key == "creatures.hunter" && badge.IsUnlocked))
                {
                    await ReportSafelyAsync([new ArcadeCounterEvent("creatures.all-met", CounterKind.Total, 1)]).ConfigureAwait(true);
                }
            }

            await ReportSafelyAsync(notice.Counters).ConfigureAwait(true);
        }
        catch (Exception error) when (error is SqliteException or IOException)
        {
            _logger.LogError(error, "Could not save the visitor reward for {Creature}", notice.Creature.Name);
            if (!_disposed)
            {
                ShowFeedback("The creature reward could not be saved.", good: false, bad: true);
            }
        }
    }
}
