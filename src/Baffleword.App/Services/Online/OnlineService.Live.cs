// <copyright file="OnlineService.Live.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Services.Online;

using System.Buffers;
using System.Net.WebSockets;
using System.Text.Json;
using Baffleword.Core.Setup;

/// <summary>The same device session for match streams and scheduled events.</summary>
public sealed partial class OnlineService
{
    /// <summary>Opens one of the cup's three scored boards.</summary>
    /// <param name="id">Current tournament.</param>
    /// <param name="stage">One-based board number.</param>
    /// <returns>The standard game setup.</returns>
    public async Task<GameSetup> EnterCupAsync(string id, int stage)
    {
        RankedTicket ticket = await PostAsync<RankedTicket>($"events/{id}/enter", new { stage, dictionaryHash = OnlineProtocol.DictionaryHash }).ConfigureAwait(false);
        _pending = new OnlineRound(ticket, _clock);
        Result = string.Empty;
        return _pending.Setup;
    }

    /// <summary>Opens the shared board after the service's countdown.</summary>
    /// <param name="match">Current paired match.</param>
    /// <returns>A playable setup.</returns>
    public GameSetup OpenMatch(MatchState match)
    {
        ArgumentNullException.ThrowIfNull(match);
        if (match is not { State: "playing", Id: not null, Seed: not null, Board: not null })
        {
            throw new InvalidOperationException("The match board is not open yet.");
        }

        int remaining = (int)Math.Clamp(match.Ends - match.ServerNow, 0, int.MaxValue);
        var ticket = new RankedTicket(match.Id, match.Format == "claim" ? "Claim" : "Race", match.Size, match.Seed, match.Board, match.Opens, remaining, match.Id, OnlineProtocol.DictionaryHash, string.Empty);
        _pending = new OnlineRound(ticket, _clock) { Match = match };
        Result = string.Empty;
        return _pending.Setup;
    }

    /// <summary>Leaves matchmaking and returns the updated state.</summary>
    /// <returns>Current queue state.</returns>
    public async Task<MatchState> LeaveQueueAsync() => await SendAsync<MatchState>(HttpMethod.Delete, "matchmaking", null, await AccessAsync().ConfigureAwait(false)).ConfigureAwait(false);

    /// <summary>Receives authoritative score changes until canceled or disconnected.</summary>
    /// <param name="id">Match id.</param>
    /// <param name="received">Runs for each score change.</param>
    /// <param name="cancellationToken">Canceled as soon as the player leaves.</param>
    /// <returns>A task ending with the connection.</returns>
    public async Task WatchMatchAsync(string id, Action<MatchState> received, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(received);
        using var socket = new ClientWebSocket();
        var url = new UriBuilder(new Uri(_http.BaseAddress!, $"matches/{id}/socket")) { Scheme = _http.BaseAddress!.Scheme == Uri.UriSchemeHttps ? "wss" : "ws" };
        socket.Options.SetRequestHeader("Authorization", "Bearer " + await AccessAsync().ConfigureAwait(false));
        await socket.ConnectAsync(url.Uri, cancellationToken).ConfigureAwait(false);
        byte[] buffer = ArrayPool<byte>.Shared.Rent(4096);
        try
        {
            while (socket.State == WebSocketState.Open)
            {
                using var frame = new MemoryStream();
                ValueWebSocketReceiveResult part;
                do
                {
                    part = await socket.ReceiveAsync(buffer.AsMemory(), cancellationToken).ConfigureAwait(false);
                    if (part.MessageType == WebSocketMessageType.Close)
                    {
                        return;
                    }

                    if (frame.Length + part.Count > 128 * 1024)
                    {
                        throw new InvalidDataException("Match update exceeds the supported size.");
                    }

                    await frame.WriteAsync(buffer.AsMemory(0, part.Count), cancellationToken).ConfigureAwait(false);
                }
                while (!part.EndOfMessage);

                frame.Position = 0;
                MatchState? update = await JsonSerializer.DeserializeAsync<MatchState>(frame, JsonSerializerOptions.Web, cancellationToken).ConfigureAwait(false);
                if (update?.Id == id)
                {
                    received(update);
                }
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    /// <summary>Changes the public handle and immediately refreshes the local identity.</summary>
    /// <param name="name">New public handle.</param>
    /// <returns>A task completing after acknowledgement.</returns>
    public async Task RenameAsync(string name)
    {
        OnlinePlayer changed = await PostAsync<OnlinePlayer>("me/handle", new { handle = name }).ConfigureAwait(false);
        if (_login is { } credentials)
        {
            _login = credentials with { Player = changed };
        }
    }
}
