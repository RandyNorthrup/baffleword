// <copyright file="OnlineService.Arcade.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Services.Online;

using System.Globalization;
using System.Text.Json;
using Baffleword.Core.Arcade;
using Baffleword.Core.Random;

/// <content>Server-issued Arcade courses verified by replaying the desktop engine.</content>
public sealed partial class OnlineService
{
    // The verifier replays the whole run, which may take it a minute.
    private static readonly TimeSpan _replayLimit = TimeSpan.FromSeconds(75);
    private static readonly TimeSpan _arcadeDelivery = TimeSpan.FromMinutes(3);

    /// <summary>Starts a ranked Weekly or Endless run.</summary>
    /// <param name="kind">Competitive game type.</param>
    /// <returns>The existing Arcade launch request with the verification ticket.</returns>
    public async Task<ArcadeLaunchRequest> StartArcadeAsync(string kind)
    {
        RankedArcadeTicket ticket = await PostAsync<RankedArcadeTicket>("arcade/rounds", new { kind, rules = ArcadeRecording.Version, dictionaryHash = OnlineProtocol.DictionaryHash }).ConfigureAwait(false);
        if (ticket.Rules != ArcadeRecording.Version)
        {
            throw new InvalidDataException("Update the game for the current Arcade rules.");
        }

        var seed = new BoardSeed(ulong.Parse(ticket.Seed, NumberStyles.HexNumber, CultureInfo.InvariantCulture));
        ArcadeLaunchRequest request = ticket.Week is { } week
            ? ArcadeLaunchRequest.ForChallenge(ArcadeChallenge.Weekly(ArcadeCatalog.Default, DateOnly.ParseExact(week, "yyyy-MM-dd", CultureInfo.InvariantCulture)))
            : ArcadeLaunchRequest.Endless(seed, sceneryWorldId: null);
        if (request.Seed != seed)
        {
            throw new InvalidDataException("The installed game did not reproduce the weekly seed.");
        }

        return request with { OnlineTicket = ticket };
    }

    /// <summary>Reads public or personal Arcade standings.</summary>
    /// <param name="query">Encoded standings filters.</param>
    /// <returns>The verified records.</returns>
    public async Task<RankedTable> ArcadeTableAsync(string query) =>
        await SendAsync<RankedTable>(HttpMethod.Get, "arcade/standings?" + query, null, Player is null ? null : await AccessAsync().ConfigureAwait(false)).ConfigureAwait(false);

    /// <summary>Sends checked, repeatable chunks and requests independent scoring.</summary>
    /// <param name="ticket">Original reservation.</param>
    /// <param name="recording">Exact simulation input.</param>
    /// <returns>Player-facing outcome.</returns>
    public Task<string> FinishArcadeAsync(RankedArcadeTicket ticket, ArcadeRecording recording)
    {
        ArgumentNullException.ThrowIfNull(ticket);
        ArgumentNullException.ThrowIfNull(recording);
        return Track(DeliverArcadeAsync(ticket, recording.ToArray()));
    }

    private async Task<string> DeliverArcadeAsync(RankedArcadeTicket ticket, byte[] bytes)
    {
        const int ChunkSize = 128 * 1024;
        int parts = 0;
        try
        {
            for (int offset = 0; offset < bytes.Length; offset += ChunkSize)
            {
                string content = Convert.ToBase64String(bytes, offset, Math.Min(ChunkSize, bytes.Length - offset));
                await PostReceiptAsync<JsonElement>($"arcade/rounds/{ticket.Id}/chunks/{parts}", new { ticket.Token, content }, _requestLimit, _arcadeDelivery).ConfigureAwait(false);
                parts++;
            }

            RankedReceipt verified = await PostReceiptAsync<RankedReceipt>($"arcade/rounds/{ticket.Id}/finish", new { ticket.Token, parts }, _replayLimit, _arcadeDelivery).ConfigureAwait(false);
            Result = verified.UnderReview ? "Arcade score received for review." : $"Online score verified · {OnlineProtocol.Points(verified.Points)}";
        }
        catch (Exception error) when (error is HttpRequestException or TaskCanceledException or JsonException or InvalidDataException)
        {
            Result = error is HttpRequestException { StatusCode: { } status } && status < System.Net.HttpStatusCode.InternalServerError
                ? error.Message
                : "The online score couldn't be verified, so it isn't in the standings. Your local result is saved.";
        }

        return Result;
    }
}
