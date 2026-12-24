// <copyright file="GameViewModel.Online.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using System.Net.WebSockets;
using System.Text.Json;
using Avalonia.Threading;
using Baffleword.App.Services.Online;
using Baffleword.Audio;
using Baffleword.Core.Models;
using Microsoft.Extensions.Logging;

/// <summary>Server-acknowledged moves and live scores on the usual word board.</summary>
public sealed partial class GameViewModel
{
    private static readonly TimeSpan _lastWordsLimit = TimeSpan.FromSeconds(4);

    private readonly HashSet<string> _movesInFlight = new(StringComparer.Ordinal);
    private CancellationTokenSource? _feedCancellation;
    private Task _matchSubmissions = Task.CompletedTask;
    private string _matchLine = string.Empty;
    private string _matchMessage = string.Empty;

    /// <summary>Gets a value indicating whether another player is on the same board.</summary>
    public bool IsLiveMatch => _onlineRound?.Match is not null;

    /// <summary>Gets the live opponent score and game format.</summary>
    public string MatchLine { get => _matchLine; private set => SetProperty(ref _matchLine, value); }

    /// <summary>Gets the most recent quick message from the opponent.</summary>
    public string MatchMessage { get => _matchMessage; private set => SetProperty(ref _matchMessage, value); }

    /// <summary>Gets a value indicating whether this ranked board may be submitted early.</summary>
    public bool CanSubmitOnline => IsOnlineRound && !IsLiveMatch;

    /// <summary>Gets the action that banks a ranked board early.</summary>
    public RelayCommand SubmitOnlineCommand { get; }

    /// <summary>Gets the action for a quick message to this opponent.</summary>
    public RelayCommand QuickChatCommand { get; }

    /// <summary>Gets the action to block or report the current opponent.</summary>
    public RelayCommand OpponentActionCommand { get; }

    // Whether the round is still on this screen: read afresh after every wait for the service.
    [System.Diagnostics.CodeAnalysis.MemberNotNullWhen(true, nameof(_currentRound))]
    private bool IsBoardOpen => !_disposed && _currentRound is not null;

    private async Task ManageOpponentAsync(string action)
    {
        if (_onlineRound?.Match?.Opponent is not { } handle || _online is null)
        {
            return;
        }

        try
        {
            if (action == "block")
            {
                await _online.PostAsync<JsonElement>("friends/block", new { handle }).ConfigureAwait(true);
                MatchMessage = "Opponent blocked.";
            }
            else if (action == "report")
            {
                await _online.PostAsync<JsonElement>("reports", new { handle, reason = "play" }).ConfigureAwait(true);
                MatchMessage = "Opponent reported.";
            }
        }
        catch (Exception error) when (error is HttpRequestException or TaskCanceledException or JsonException)
        {
            MatchMessage = "The action could not be saved. Try again.";
        }
    }

    private void StartMatchFeed()
    {
        StopMatchFeed();
        OnPropertyChanged(nameof(IsLiveMatch));
        OnPropertyChanged(nameof(CanSubmitOnline));
        if (_onlineRound?.Match is not { Id: { } id } match || _online is null)
        {
            return;
        }

        _feedCancellation = new CancellationTokenSource();
        PresentMatch(match);
        _ = ReceiveMatchAsync(id, _feedCancellation.Token);
    }

    private void StopMatchFeed()
    {
        _feedCancellation?.Cancel();
        _feedCancellation?.Dispose();
        _feedCancellation = null;
    }

    private async Task ReceiveMatchAsync(string id, CancellationToken stop)
    {
        void Receive(MatchState value) => Dispatcher.UIThread.Post(() => PresentMatch(value));
        try
        {
            while (!stop.IsCancellationRequested)
            {
                try
                {
                    await _online!.WatchMatchAsync(id, Receive, stop).ConfigureAwait(false);
                }
                catch (Exception error) when (error is WebSocketException or HttpRequestException or InvalidDataException or JsonException)
                {
                    // An HTTP snapshot restores both scores when a socket is interrupted.
                }

                stop.ThrowIfCancellationRequested();
                try
                {
                    MatchState latest = await _online!.GetAsync<MatchState>("matches/" + id).ConfigureAwait(false);
                    Receive(latest);
                    if (latest.State == "finished")
                    {
                        return;
                    }
                }
                catch (Exception error) when (!stop.IsCancellationRequested && error is HttpRequestException or TaskCanceledException)
                {
                    Dispatcher.UIThread.Post(() =>
                    {
                        if (!_disposed)
                        {
                            MatchMessage = "Reconnecting to the match…";
                        }
                    });
                }

                await Task.Delay(TimeSpan.FromSeconds(2), stop).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            // The board closed.
        }
    }

    private void PresentMatch(MatchState match)
    {
        if (_disposed || _onlineRound?.Match is not { } previous || previous.Id != match.Id || previous.ServerNow > match.ServerNow)
        {
            return;
        }

        _onlineRound.Match = match;
        RestoreMatchWords();
        MatchLine = $"{match.Opponent} · {OnlineProtocol.Points(match.OpponentScore)}";
        if (!string.IsNullOrEmpty(match.Message))
        {
            MatchMessage = $"{match.Opponent} · {match.Message}";
        }

        if (match.State == "finished" && _currentRound is not null)
        {
            if (IsPaused)
            {
                OnResume();
            }

            _ = EndRoundAsync(SoundEffect.RoundEnd);
        }
    }

    // Adds the words the service holds for this player that the board doesn't show yet: found before a reconnection, or
    // confirmed while the round was paused, which a resume brings in.
    private void RestoreMatchWords()
    {
        if (_currentRound is not { State: GameRoundState.Playing } round || _onlineRound?.Match?.Mine is not { Count: > 0 } own)
        {
            return;
        }

        bool changed = false;
        foreach (string word in own.Where(w => !_movesInFlight.Contains(w) && !FoundWords.Any(result => result.Word == w)).ToArray())
        {
            WordResult restored = _gameEngine.SubmitWord(word);
            if (restored.Status == WordStatus.Valid)
            {
                FoundWords.Add(restored);
                WordsLeft?.CountFound(restored.Word);
                changed = true;
            }
        }

        if (changed)
        {
            SortFoundWords();
            Score = round.Score;
            OnPropertyChanged(nameof(FoundCountText));
        }
    }

    private async Task SubmitToMatchAsync(Task before, string id, string word, int[] path)
    {
        await before.ConfigureAwait(true);
        if (!IsBoardOpen || _online is null)
        {
            return;
        }

        try
        {
            MatchMove move = await _online.PostAsync<MatchMove>($"matches/{id}/word", new { path }).ConfigureAwait(true);
            if (!IsBoardOpen || _onlineRound?.Match?.Id != id)
            {
                return;
            }

            if (move.Accepted && _currentRound.State == GameRoundState.Playing)
            {
                AcceptDraggedWord(word, path);
            }
            else if (!move.Accepted)
            {
                LastSubmissionFeedback = $"{word} · already scored or the match has ended";
            }

            PresentMatch(move.Match);
        }
        catch (Exception error) when (error is HttpRequestException or TaskCanceledException or JsonException or InvalidDataException)
        {
            LastSubmissionFeedback = error is HttpRequestException { StatusCode: not null } ? error.Message : "Move unconfirmed. Check the connection and trace again.";
            _effects.WordRejected(path);
        }
        catch (InvalidOperationException error)
        {
            // The round moved on under the reply. The next words must still go out, so the chain never carries a failure.
            _logger.LogWarning(error, "A confirmed match word could not join the board");
        }
        finally
        {
            _movesInFlight.Remove(word);
        }
    }

    private async Task SendQuickAsync(string phrase)
    {
        if (_onlineRound?.Match is not { Id: { } id, Opponent: { } name } || _online is null)
        {
            return;
        }

        try
        {
            await _online.PostAsync<JsonElement>("chat", new { match = id, handle = name, phrase }).ConfigureAwait(true);
            MatchMessage = "You · " + phrase;
        }
        catch (Exception error) when (error is HttpRequestException or TaskCanceledException or JsonException)
        {
            MatchMessage = "Quick message could not be delivered.";
        }
    }

    private async Task SubmitOnlineAsync()
    {
        if (CanSubmitOnline && IsPaused && _currentRound is not null)
        {
            OnResume();
            await EndRoundAsync(SoundEffect.RoundEnd).ConfigureAwait(true);
        }
    }

    private async Task ConcedeAsync(string id)
    {
        try
        {
            await _online!.PostAsync<MatchState>($"matches/{id}/concede", new { }).ConfigureAwait(false);
        }
        catch (Exception error) when (error is HttpRequestException or TaskCanceledException or JsonException)
        {
            // If the device goes offline, the room still closes and settles at its deadline.
        }
    }
}
