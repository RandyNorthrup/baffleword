// <copyright file="OnlineLobbyViewModel.Competition.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using System.Text.Json;
using Baffleword.App.Services.Online;

/// <content>Matchmaking, Word Cup and private conversations.</content>
public sealed partial class OnlineLobbyViewModel
{
    // Reads of a search or a countdown that may fail in a row before it is given up.
    private const int MissesAllowed = 10;

    // How long a finished round's receipt can take: the verifier replays an Arcade run.
    private static readonly TimeSpan _receiptLimit = TimeSpan.FromMinutes(3);

    private CancellationTokenSource? _queuePoll;
    private MatchState? _match;
    private string? _event;
    private string _cupWeek = string.Empty;
    private string _matchStatus = string.Empty;
    private string _cup = string.Empty;
    private string _message = string.Empty;
    private string _phrase = QuickMessages[0];
    private int _format;
    private int _cupStage = 1;
    private bool _allowText;
    private bool _confirmAge;

    /// <summary>Gets the live game formats.</summary>
    public static IReadOnlyList<string> Formats { get; } = ["Race", "Claim"];

    /// <summary>Gets the quick-chat vocabulary.</summary>
    public static IReadOnlyList<string> QuickMessages { get; } = ["Good luck!", "Nice word!", "Well played!", "Hello!", "Thanks!", "Great game!"];

    /// <summary>Gets the scheduled event's board numbers.</summary>
    public IReadOnlyList<int> CupBoards { get; private set; } = [1, 2, 3];

    /// <summary>Gets a value indicating whether match controls are visible.</summary>
    public bool Matches => Tab == 3 && SignedIn;

    /// <summary>Gets a value indicating whether the event section is visible.</summary>
    public bool Events => Tab == 4 && SignedIn;

    /// <summary>Gets or sets the selected match format.</summary>
    public int Format { get => _format; set => SetProperty(ref _format, value); }

    /// <summary>Gets or sets a board in the weekly cup.</summary>
    public int CupStage { get => _cupStage; set => SetProperty(ref _cupStage, value); }

    /// <summary>Gets the state of the queue or match.</summary>
    public string MatchStatus { get => _matchStatus; private set => SetProperty(ref _matchStatus, value); }

    /// <summary>Gets the event schedule and progress.</summary>
    public string Cup { get => _cup; private set => SetProperty(ref _cup, value); }

    /// <summary>Gets the boards already started in this event.</summary>
    public IReadOnlyList<string> CupResults { get; private set; } = [];

    /// <summary>Gets scheduled weeks, newest first.</summary>
    public IReadOnlyList<string> CupHistory { get; private set; } = [];

    /// <summary>Gets or sets the week whose standings the player wants to read.</summary>
    public string CupWeek
    {
        get
        {
            return _cupWeek;
        }

        set
        {
            if (SetProperty(ref _cupWeek, value ?? string.Empty))
            {
                OnPropertyChanged(nameof(CurrentCup));
                OnPropertyChanged(nameof(CanEnterCup));
            }
        }
    }

    /// <summary>Gets a value indicating whether the selected event is still open.</summary>
    public bool CurrentCup => HasCup && CupWeek == _event;

    /// <summary>Gets a value indicating whether the player can start an unused cup board.</summary>
    public bool CanEnterCup => CurrentCup && CupBoards.Count > 0;

    /// <summary>Gets a value indicating whether the player can leave an active search.</summary>
    public bool Searching => _match?.State is "waiting" or "countdown";

    /// <summary>Gets a value indicating whether an existing event is available.</summary>
    public bool HasCup => _event is not null;

    /// <summary>Gets or sets a message to a friend.</summary>
    public string Message { get => _message; set => SetProperty(ref _message, value ?? string.Empty); }

    /// <summary>Gets or sets the quick message.</summary>
    public string Phrase { get => _phrase; set => SetProperty(ref _phrase, value); }

    /// <summary>Gets or sets a value indicating whether friends-only text is desired.</summary>
    public bool AllowText { get => _allowText; set => SetProperty(ref _allowText, value); }

    /// <summary>Gets or sets a value indicating whether the player confirmed the text-chat age requirement.</summary>
    public bool ConfirmAge { get => _confirmAge; set => SetProperty(ref _confirmAge, value); }

    /// <summary>Gets the current private conversation.</summary>
    public IReadOnlyList<string> Conversation { get; private set; } = [];

    /// <summary>Gets a value indicating whether a received message can be reported.</summary>
    public bool CanReportChat { get; private set; }

    /// <summary>Gets the match or event action.</summary>
    public RelayCommand CompetitionAction { get; }

    private void BeginPolling()
    {
        if (_queuePoll is null)
        {
            _queuePoll = new CancellationTokenSource();
            _ = PollQueueAsync(_queuePoll.Token);
        }
    }

    private void StopPolling()
    {
        _queuePoll?.Cancel();
        _queuePoll?.Dispose();
        _queuePoll = null;
    }

    private async Task CancelSearchOnExitAsync()
    {
        try
        {
            await _service.LeaveQueueAsync().ConfigureAwait(false);
        }
        catch (Exception error) when (error is HttpRequestException or OperationCanceledException or InvalidOperationException)
        {
            // A disconnected search expires when its heartbeat stops.
        }
    }

    private async Task PollQueueAsync(CancellationToken stop)
    {
        int misses = 0;
        try
        {
            while (!stop.IsCancellationRequested)
            {
                await Task.Delay(TimeSpan.FromSeconds(1), stop).ConfigureAwait(true);
                if (Busy)
                {
                    continue;
                }

                string path = _match?.Id is { } id ? "matches/" + id : "matchmaking";
                MatchState next;
                try
                {
                    next = await _service.GetAsync<MatchState>(path).ConfigureAwait(true);
                    misses = 0;
                }
                catch (Exception error) when (!stop.IsCancellationRequested && ++misses < MissesAllowed
                    && error is OperationCanceledException or HttpRequestException { StatusCode: null or >= System.Net.HttpStatusCode.InternalServerError })
                {
                    MatchStatus = "Reconnecting…";
                    continue;
                }

                if (!stop.IsCancellationRequested)
                {
                    await FollowAsync(next).ConfigureAwait(true);
                }
            }
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            // The player left matchmaking.
        }
        catch (Exception error) when (error is HttpRequestException or OperationCanceledException or JsonException or InvalidOperationException)
        {
            StopPolling();
            MatchStatus = "Connection lost. Press Check Match to reconnect.";
        }
    }

    private async Task FollowAsync(MatchState match)
    {
        if (_disposed)
        {
            return;
        }

        _match = match;
        OnPropertyChanged(nameof(Searching));
        MatchStatus = match.State switch
        {
            "waiting" => "Finding an opponent…",
            "countdown" => $"Playing {match.Opponent} in {Math.Max(1, (int)Math.Ceiling((match.Opens - match.ServerNow) / 1000d))} s",
            "playing" => $"Playing {match.Opponent}",
            "finished" when match.Unrated => "The match didn't count: a player never joined. Find another opponent.",
            "finished" => $"Match finished · {match.Score} to {match.OpponentScore}",
            _ => "Ready to find an opponent.",
        };
        if (match.State is "waiting" or "countdown")
        {
            BeginPolling();
        }
        else
        {
            StopPolling();
        }

        if (match.State == "playing")
        {
            await _session.SelectAsync(_service.OpenMatch(match)).ConfigureAwait(true);
            if (!_disposed)
            {
                _navigation.NavigateTo<GameViewModel>();
            }
        }
    }

    private async Task CompeteAsync(string action)
    {
        switch (action)
        {
            case "queue":
                await FollowAsync(await _service.PostAsync<MatchState>("matchmaking", new { size = Size, format = Format == 1 ? "claim" : "race" }).ConfigureAwait(true)).ConfigureAwait(true);
                break;
            case "leave":
                await FollowAsync(await _service.LeaveQueueAsync().ConfigureAwait(true)).ConfigureAwait(true);
                break;
            case "match":
                await FollowAsync(await _service.GetAsync<MatchState>("matchmaking").ConfigureAwait(true)).ConfigureAwait(true);
                break;
            case "cup":
                JsonElement e = await _service.GetAsync<JsonElement>("events").ConfigureAwait(true);
                _event = e.GetProperty("id").GetString();
                CupHistory = [.. e.GetProperty("history").EnumerateArray().Select(row => row.GetProperty("id").GetString() ?? string.Empty)];
                CupWeek = _event ?? string.Empty;
                int width = e.GetProperty("size").GetInt32();
                JsonElement[] playedStages = [.. e.GetProperty("stages").EnumerateArray()];
                int played = playedStages.Length;
                CupBoards = [.. Enumerable.Range(1, 3).Except(playedStages.Select(row => row.GetProperty("stage").GetInt32()))];
                CupStage = CupBoards.Count > 0 ? CupBoards[0] : 0;
                CupResults = [
                    .. playedStages.Select(row =>
                    {
                        int number = row.GetProperty("stage").GetInt32();
                        return row.GetProperty("points").ValueKind == JsonValueKind.Number ? $"Board {number} · {OnlineProtocol.Points(row.GetProperty("points").GetInt32())}" : $"Board {number} · attempt started";
                    })
                ];
                var ends = DateTimeOffset.FromUnixTimeMilliseconds(e.GetProperty("closes").GetInt64()).UtcDateTime;
                Cup = $"{width} × {width} · {played} of 3 boards started · ends {ends:MMM d} UTC";
                Entries = (await _service.GetAsync<RankedTable>($"events/{_event}/standings").ConfigureAwait(true)).Entries;
                break;
            case "history" when CupHistory.Contains(CupWeek):
                Entries = (await _service.GetAsync<RankedTable>($"events/{CupWeek}/standings").ConfigureAwait(true)).Entries;
                Status = Entries.Count == 0 ? "No verified cup scores for that week." : $"Standings · week of {CupWeek}";
                return;
            case "enter" when _event is not null && CanEnterCup:
                var setup = await _service.EnterCupAsync(_event, CupStage).ConfigureAwait(true);
                if (!_disposed)
                {
                    await _session.SelectAsync(setup).ConfigureAwait(true);
                    if (!_disposed)
                    {
                        _navigation.NavigateTo<GameViewModel>();
                    }
                }

                break;
            case "phrase":
            case "text":
                object body = action == "phrase" ? new { handle = SelectedContact?.Handle, phrase = Phrase } : new { handle = SelectedContact?.Handle, content = Message };
                JsonElement sent = await _service.PostAsync<JsonElement>("chat", body).ConfigureAwait(true);
                Message = string.Empty;
                await ReadConversationAsync().ConfigureAwait(true);
                if (sent.GetProperty("state").GetString() == "pending")
                {
                    Status = "Message submitted for moderation.";
                    return;
                }

                break;
            case "read":
                await ReadConversationAsync().ConfigureAwait(true);
                break;
            case "preferences":
                await _service.PostAsync<JsonElement>("me/chat", new { allowFriendText = AllowText, ageConfirmed = ConfirmAge }).ConfigureAwait(true);
                await _service.ReadOptionsAsync().ConfigureAwait(true);
                AllowText = _service.TextEnabled;
                Status = AllowText ? "Friends-only text enabled." : "Quick messages only.";
                return;
        }

        Status = string.Empty;
    }

    private async Task ReadConversationAsync()
    {
        JsonElement feed = await _service.GetAsync<JsonElement>("chat?handle=" + Uri.EscapeDataString(SelectedContact?.Handle ?? string.Empty)).ConfigureAwait(true);
        JsonElement[] messages = [.. feed.GetProperty("messages").EnumerateArray()];
        CanReportChat = messages.Any(m => m.GetProperty("sender").GetString() != _service.Player?.Id);
        Conversation = [
            .. messages.Select(m =>
            {
                string author = m.GetProperty("sender").GetString() == _service.Player?.Id ? "You" : SelectedContact?.Handle ?? string.Empty;
                string? words = m.GetProperty("phrase").GetString() ?? m.GetProperty("content").GetString();
                return $"{author} · {words}";
            })
        ];
    }
}
