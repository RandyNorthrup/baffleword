// <copyright file="OnlineService.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Services.Online;

using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Baffleword.Core.Setup;

/// <summary>The opt-in device account, verified standings and signed round handoff.</summary>
public sealed partial class OnlineService : IDisposable
{
    private static readonly TimeSpan _requestLimit = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan _firstRetry = TimeSpan.FromMilliseconds(350);
    private static readonly TimeSpan _longestRetry = TimeSpan.FromSeconds(5);

    // The service takes a word round's result until 45 seconds after its clock runs out.
    private static readonly TimeSpan _wordDelivery = TimeSpan.FromSeconds(40);
    private static readonly TimeSpan _matchSettling = TimeSpan.FromSeconds(12);

    private readonly HttpMessageHandler _handler;
    private readonly HttpClient _http;
    private readonly OnlineVault _vault;
    private readonly TimeProvider _clock;
    private readonly SemaphoreSlim _authentication = new(1, 1);
    private OnlineLogin? _login;
    private OnlineRound? _pending;
    private string? _proof;
    private Task _delivery = Task.CompletedTask;
    private bool _disposed;

    /// <summary>Initializes a new instance of the <see cref="OnlineService"/> class.</summary>
    /// <param name="endpoint">Address of the v1 game service.</param>
    /// <param name="vault">Operating-system device identity store.</param>
    /// <param name="clock">Game clock.</param>
    public OnlineService(Uri endpoint, OnlineVault vault, TimeProvider clock)
        : this(endpoint, vault, clock, new HttpClientHandler { AllowAutoRedirect = false, CheckCertificateRevocationList = true })
    {
    }

    /// <summary>Initializes a new instance of the <see cref="OnlineService"/> class over its own connection.</summary>
    /// <param name="endpoint">Address of the v1 game service.</param>
    /// <param name="vault">Operating-system device identity store.</param>
    /// <param name="clock">Game clock.</param>
    /// <param name="handler">Carries the requests; the service disposes it.</param>
    internal OnlineService(Uri endpoint, OnlineVault vault, TimeProvider clock, HttpMessageHandler handler)
    {
        _handler = handler;
        _http = new HttpClient(_handler, disposeHandler: false) { BaseAddress = endpoint, Timeout = Timeout.InfiniteTimeSpan, MaxResponseContentBufferSize = 2 * 1024 * 1024 };
        _vault = vault;
        _clock = clock;
    }

    /// <summary>Gets the signed-in player, or null when playing locally.</summary>
    public OnlinePlayer? Player => _login?.Player;

    /// <summary>Gets a value indicating whether the device credential is available after restarting.</summary>
    public bool Persistent { get; private set; }

    /// <summary>Gets the most recent online score or connection message.</summary>
    public string Result { get; private set; } = string.Empty;

    /// <summary>Gets a value indicating whether a finished round's score is still on its way to the service.</summary>
    public bool IsDelivering => !_delivery.IsCompleted;

    /// <summary>Gets the offline-safe default or an explicitly configured local development service.</summary>
    /// <returns>Validated API address.</returns>
    public static Uri Endpoint()
    {
        string? configured = Environment.GetEnvironmentVariable("BAFFLEWORD_ONLINE_URL");
        if (Uri.TryCreate(configured, UriKind.Absolute, out Uri? uri) &&
            uri.UserInfo.Length == 0 && uri.Query.Length == 0 && uri.Fragment.Length == 0 &&
            (uri.Scheme == Uri.UriSchemeHttps || (uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback)))
        {
            var builder = new UriBuilder(uri) { Path = "v1/" };
            return builder.Uri;
        }

        return new UriBuilder(Uri.UriSchemeHttps, "api.baffleword.com") { Path = "v1/" }.Uri;
    }

    /// <summary>Creates or reconnects the device account after the player accepts the notice.</summary>
    /// <param name="handle">Requested public handle.</param>
    /// <param name="recovery">Optional device recovery key supplied by its owner.</param>
    /// <returns>A task completing once signed in.</returns>
    public async Task JoinAsync(string handle, string? recovery = null)
    {
        await _authentication.WaitAsync().ConfigureAwait(false);
        try
        {
            string? saved = await _vault.ReadAsync().ConfigureAwait(false);
            string proof = string.IsNullOrWhiteSpace(recovery) ? _proof ?? saved ?? NewProof() : recovery.Trim();
            if (proof.Length != 43 || proof.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('-' or '_')))
            {
                throw new ArgumentException("Enter a valid device recovery key.", nameof(recovery));
            }

            if (saved is null && _proof is null && string.IsNullOrWhiteSpace(recovery))
            {
                _proof = proof;
                Persistent = await _vault.WriteAsync(proof).ConfigureAwait(false);
            }

            OnlineLogin login = await SendAsync<OnlineLogin>(HttpMethod.Post, "players", new { handle, deviceProof = proof, consent = OnlineProtocol.Consent }, null).ConfigureAwait(false);
            _proof = proof;
            _login = login;
            Persistent = saved == proof || (Persistent && _proof == proof && string.IsNullOrWhiteSpace(recovery)) || await _vault.WriteAsync(proof).ConfigureAwait(false);
            Result = string.Empty;
        }
        finally
        {
            _authentication.Release();
        }
    }

    /// <summary>Returns a backup key only in response to the player's explicit copy action.</summary>
    /// <returns>The current credential.</returns>
    public string RecoveryKey() => Player is not null ? _proof ?? string.Empty : string.Empty;

    /// <summary>Requests a competition board and saves it until the existing game screen opens.</summary>
    /// <param name="style">Tournament, daily or seeded.</param>
    /// <param name="size">Four, five or six.</param>
    /// <param name="seed">A board code's seed for seeded play only.</param>
    /// <param name="variant">The display encoded in a shared board.</param>
    /// <returns>The setup to select in the normal game session.</returns>
    public async Task<GameSetup> StartAsync(string style, int size, string? seed, string variant = "letters")
    {
        RankedTicket ticket = await PostAsync<RankedTicket>("rounds", new { style, size, seed, variant, dictionaryHash = OnlineProtocol.DictionaryHash }).ConfigureAwait(false);
        if (ticket.DictionaryHash != OnlineProtocol.DictionaryHash)
        {
            throw new InvalidDataException("The ranked dictionary differs from the installed game.");
        }

        _pending = new OnlineRound(ticket, _clock);
        Result = string.Empty;
        return _pending.Setup;
    }

    /// <summary>Transfers a matching ranked ticket into the round once.</summary>
    /// <param name="setup">Actual selected setup.</param>
    /// <returns>The competitive round, or null for ordinary offline play.</returns>
    public OnlineRound? Take(GameSetup setup)
    {
        OnlineRound? pending = _pending;
        _pending = null;
        return ReferenceEquals(pending?.Setup, setup) ? pending : null;
    }

    /// <summary>Submits accepted paths and records the server's result.</summary>
    /// <param name="round">The completed ranked game.</param>
    /// <returns>A result message suitable for the scorecard.</returns>
    public Task<string> FinishAsync(OnlineRound round)
    {
        ArgumentNullException.ThrowIfNull(round);
        return Track(DeliverAsync(round));
    }

    /// <summary>Waits for scores still on their way, as the game closes or a screen wants the last receipt.</summary>
    /// <param name="limit">The longest wait.</param>
    /// <returns>A task completing once they are delivered, or the wait is over.</returns>
    public Task SettleAsync(TimeSpan limit) => Task.WhenAny(_delivery, Task.Delay(limit, _clock));

    /// <summary>Reads public or personal standings.</summary>
    /// <param name="query">Encoded filters.</param>
    /// <returns>The visible table.</returns>
    public async Task<RankedTable> StandingsAsync(string query) =>
        await SendAsync<RankedTable>(HttpMethod.Get, "standings?" + query, null, Player is null ? null : await AccessAsync().ConfigureAwait(false)).ConfigureAwait(false);

    /// <summary>Reads a private online resource.</summary>
    /// <typeparam name="T">Response body.</typeparam>
    /// <param name="path">Relative API path.</param>
    /// <returns>Decoded response.</returns>
    public Task<T> GetAsync<T>(string path) => AuthorizedAsync<T>(HttpMethod.Get, path, null);

    /// <summary>Submits a signed-in game action.</summary>
    /// <typeparam name="T">Response body.</typeparam>
    /// <param name="path">Relative API path.</param>
    /// <param name="body">Request data.</param>
    /// <returns>Decoded response.</returns>
    public Task<T> PostAsync<T>(string path, object body) => AuthorizedAsync<T>(HttpMethod.Post, path, body);

    /// <summary>Signs this device out, and closes its server session when the service can be reached.</summary>
    /// <returns>A task completing once signed out.</returns>
    public async Task SignOutAsync()
    {
        try
        {
            if (_login is not null)
            {
                await SendAsync<JsonElement>(HttpMethod.Delete, "sessions/current", null, await AccessAsync().ConfigureAwait(false)).ConfigureAwait(false);
            }
        }
        catch (Exception error) when (error is HttpRequestException or TaskCanceledException or InvalidDataException or JsonException)
        {
            // The device is signed out all the same; a session nobody uses expires on the service.
        }
        finally
        {
            _login = null;
            _pending = null;
        }
    }

    /// <summary>Deletes the currently signed-in profile after the player confirms the handle.</summary>
    /// <param name="handle">Typed confirmation.</param>
    /// <returns>A task completing after server confirmation.</returns>
    public async Task DeleteAsync(string handle)
    {
        await SendAsync<JsonElement>(HttpMethod.Delete, "me", new { confirmHandle = handle }, await AccessAsync().ConfigureAwait(false)).ConfigureAwait(false);
        _login = null;
        _pending = null;
        _proof = null;
        await _vault.ForgetAsync().ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (!_disposed)
        {
            _disposed = true;
            _http.Dispose();
            _handler.Dispose();
            _authentication.Dispose();
        }
    }

    /// <summary>Gets the outcome line for a finished match.</summary>
    /// <param name="final">The match's last state.</param>
    /// <param name="player">The local player's id.</param>
    /// <returns>The line for the scorecard.</returns>
    internal static string OutcomeOf(MatchState final, string? player)
    {
        ArgumentNullException.ThrowIfNull(final);
        string outcome = final.Forfeit switch
        {
            { } quitter when quitter == player => "Match conceded",
            not null => "Opponent conceded",
            _ when final.Unrated => "Unrated · your opponent never joined",
            _ when final.Score == final.OpponentScore => "Draw",
            _ when final.Score > final.OpponentScore => "You won",
            _ => "Opponent won",
        };
        return $"{outcome} · {final.Score} to {final.OpponentScore}";
    }

    private static string NewProof() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static bool IsPassing(Exception error) => error is TaskCanceledException or HttpRequestException { StatusCode: null or >= System.Net.HttpStatusCode.InternalServerError };

    // Remembers a delivery until it ends, so closing the game can give it a moment.
    private Task<string> Track(Task<string> delivery)
    {
        _delivery = _delivery.IsCompleted ? delivery : Task.WhenAll(_delivery, delivery);
        return delivery;
    }

    private async Task<string> DeliverAsync(OnlineRound round)
    {
        try
        {
            if (round.Match?.Id is { } matchId)
            {
                Result = OutcomeOf(await SettledMatchAsync(matchId).ConfigureAwait(false), Player?.Id);
                return Result;
            }

            RankedReceipt reply = await PostReceiptAsync<RankedReceipt>($"rounds/{round.Ticket.Id}/finish", new { round.Ticket.Token, round.Traces }, _requestLimit, _wordDelivery).ConfigureAwait(false);
            Result = reply.UnderReview ? "Online score received for review." : $"Online score verified · {OnlineProtocol.Points(reply.Points)}";
        }
        catch (Exception error) when (error is HttpRequestException or TaskCanceledException or InvalidDataException or JsonException)
        {
            Result = error is HttpRequestException { StatusCode: { } status } && status < System.Net.HttpStatusCode.InternalServerError
                ? error.Message
                : "The online score couldn't be delivered, so it isn't in the standings. The round still counts in your statistics.";
        }

        return Result;
    }

    // The match's last state: this clock may run out a moment before the service closes the board.
    private async Task<MatchState> SettledMatchAsync(string id)
    {
        long started = _clock.GetTimestamp();
        while (true)
        {
            try
            {
                MatchState now = await GetAsync<MatchState>("matches/" + id).ConfigureAwait(false);
                if (now.State == "finished" || _clock.GetElapsedTime(started) > _matchSettling)
                {
                    return now;
                }
            }
            catch (Exception error) when (IsPassing(error) && _clock.GetElapsedTime(started) < _matchSettling)
            {
                // The next read may get through.
            }

            await Task.Delay(TimeSpan.FromSeconds(1), _clock).ConfigureAwait(false);
        }
    }

    private async Task<T> AuthorizedAsync<T>(HttpMethod method, string path, object? body, TimeSpan? limit = null)
    {
        string token = await AccessAsync().ConfigureAwait(false);
        try
        {
            return await SendAsync<T>(method, path, body, token, limit).ConfigureAwait(false);
        }
        catch (HttpRequestException error) when (error.StatusCode == System.Net.HttpStatusCode.Unauthorized)
        {
            string replacement = await AccessAsync(token).ConfigureAwait(false);
            return await SendAsync<T>(method, path, body, replacement, limit).ConfigureAwait(false);
        }
    }

    // Sends a result until it gets through or its time is up. Chunks and completed submissions are keyed by their original
    // ticket and input, so one that arrived without its answer coming back is safe to send again.
    private async Task<T> PostReceiptAsync<T>(string path, object body, TimeSpan limit, TimeSpan window)
    {
        long started = _clock.GetTimestamp();
        TimeSpan pause = _firstRetry;
        while (true)
        {
            try
            {
                return await AuthorizedAsync<T>(HttpMethod.Post, path, body, limit).ConfigureAwait(false);
            }
            catch (Exception error) when (IsPassing(error) && _clock.GetElapsedTime(started) + pause < window)
            {
                await Task.Delay(pause, _clock).ConfigureAwait(false);
                pause = pause * 2 > _longestRetry ? _longestRetry : pause * 2;
            }
        }
    }

    private async Task<string> AccessAsync(string? rejected = null)
    {
        await _authentication.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_login is null)
            {
                throw new HttpRequestException("Sign in to online play.", null, System.Net.HttpStatusCode.Unauthorized);
            }

            if (_login.Access == rejected || _login.Expires - _clock.GetUtcNow().ToUnixTimeMilliseconds() < 15_000)
            {
                try
                {
                    _login = await SendAsync<OnlineLogin>(HttpMethod.Post, "sessions/refresh", new { _login.Refresh }, null).ConfigureAwait(false);
                }
                catch (HttpRequestException error) when (error.StatusCode is System.Net.HttpStatusCode.Unauthorized or System.Net.HttpStatusCode.Forbidden)
                {
                    // The service closed this session (signed out elsewhere, suspended, or replaced): the player signs in again.
                    _login = null;
                    throw new HttpRequestException(error.StatusCode == System.Net.HttpStatusCode.Forbidden ? error.Message : "Your online session ended. Connect again.", error, error.StatusCode);
                }
            }

            return _login.Access;
        }
        finally
        {
            _authentication.Release();
        }
    }

    private async Task<T> SendAsync<T>(HttpMethod method, string path, object? body, string? access, TimeSpan? limit = null)
    {
        if (!Uri.TryCreate(path, UriKind.Relative, out Uri? relative) || path.StartsWith('/') || path.Contains('\\', StringComparison.Ordinal))
        {
            throw new ArgumentException("Invalid online game resource.", nameof(path));
        }

        using var request = new HttpRequestMessage(method, relative);
        if (access is not null)
        {
            request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", access);
        }

        if (body is not null)
        {
            request.Content = JsonContent.Create(body, body.GetType());
        }

        using var timeout = new CancellationTokenSource(limit ?? _requestLimit);
        using HttpResponseMessage response = await _http.SendAsync(request, timeout.Token).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            string message = "Online play is temporarily unavailable.";
            if (response.Content.Headers.ContentType?.MediaType == "application/json")
            {
                using JsonDocument detail = JsonDocument.Parse(await response.Content.ReadAsStringAsync().ConfigureAwait(false));
                if (detail.RootElement.TryGetProperty("message", out JsonElement value))
                {
                    message = value.GetString() ?? message;
                }
            }

            throw new HttpRequestException(message, null, response.StatusCode);
        }

        return await response.Content.ReadFromJsonAsync<T>().ConfigureAwait(false) ?? throw new InvalidDataException("The service returned an empty response.");
    }
}
