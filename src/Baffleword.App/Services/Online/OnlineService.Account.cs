// <copyright file="OnlineService.Account.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Services.Online;

using System.Text.Json;

/// <summary>Account capabilities and recovery, requested explicitly by the player.</summary>
public sealed partial class OnlineService
{
    /// <summary>Gets a value indicating whether this online service sends recovery email.</summary>
    public bool EmailAvailable { get; private set; }

    /// <summary>Gets a value indicating whether the service offers moderated text.</summary>
    public bool TextAvailable { get; private set; }

    /// <summary>Gets a value indicating whether this player previously enabled text.</summary>
    public bool TextEnabled { get; private set; }

    /// <summary>Loads the options actually available on this service.</summary>
    /// <returns>The updated service state.</returns>
    public async Task ReadOptionsAsync()
    {
        JsonElement data = Player is null
            ? await SendAsync<JsonElement>(HttpMethod.Get, "status", null, null).ConfigureAwait(false)
            : await GetAsync<JsonElement>("me").ConfigureAwait(false);
        EmailAvailable = Flag(data, "emailRecovery");
        TextAvailable = Flag(data, "friendText");
        TextEnabled = Flag(data, "allowFriendText");
    }

    /// <summary>Requests email verification or account recovery.</summary>
    /// <param name="address">Recipient entered by the player.</param>
    /// <returns>A confirmation message.</returns>
    public async Task<string> EmailAsync(string address)
    {
        JsonElement response = Player is null
            ? await SendAsync<JsonElement>(HttpMethod.Post, "recovery/email", new { address }, null).ConfigureAwait(false)
            : await PostAsync<JsonElement>("me/email", new { address }).ConfigureAwait(false);
        return response.GetProperty("message").GetString() ?? "Check your email.";
    }

    /// <summary>Verifies an address or authorizes this device with the mailed code.</summary>
    /// <param name="code">Single-use code entered by the player.</param>
    /// <returns>A task completing after verification.</returns>
    public async Task VerifyEmailAsync(string code)
    {
        if (Player is null)
        {
            string proof = NewProof();
            _login = await SendAsync<OnlineLogin>(HttpMethod.Post, "recovery/redeem", new { code, deviceProof = proof }, null).ConfigureAwait(false);
            _proof = proof;
            Persistent = await _vault.WriteAsync(proof).ConfigureAwait(false);
        }
        else
        {
            await PostAsync<JsonElement>("me/email/verify", new { code }).ConfigureAwait(false);
        }

        await ReadOptionsAsync().ConfigureAwait(false);
    }

    /// <summary>Replaces this account's device recovery key; every copy of the old one stops working.</summary>
    /// <returns>A task completing once the service holds the new key.</returns>
    public async Task ReplaceKeyAsync()
    {
        string proof = NewProof();
        await PostAsync<JsonElement>("me/device-key", new { deviceProof = proof }).ConfigureAwait(false);
        _proof = proof;
        Persistent = await _vault.WriteAsync(proof).ConfigureAwait(false);
    }

    /// <summary>Reads the Daily streak table.</summary>
    /// <param name="size">Board size.</param>
    /// <returns>Current streaks.</returns>
    public async Task<RankedTable> StreaksAsync(int size) =>
        await SendAsync<RankedTable>(HttpMethod.Get, $"streaks?size={size}", null, Player is null ? null : await AccessAsync().ConfigureAwait(false)).ConfigureAwait(false);

    /// <summary>Copies a complete, paged profile export without buffering the player's game history in memory.</summary>
    /// <param name="output">User-selected export stream.</param>
    /// <returns>A task completing when the JSON is written.</returns>
    public async Task ExportAsync(Stream output)
    {
        ArgumentNullException.ThrowIfNull(output);
        using var request = new HttpRequestMessage(HttpMethod.Get, "me/export/file");
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", await AccessAsync().ConfigureAwait(false));
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        using HttpResponseMessage response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        await response.Content.CopyToAsync(output, timeout.Token).ConfigureAwait(false);
    }

    private static bool Flag(JsonElement body, string key) => body.TryGetProperty(key, out JsonElement value) && value.ValueKind == JsonValueKind.True;
}
