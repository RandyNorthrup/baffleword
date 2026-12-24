// <copyright file="ConfirmingClipboardService.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Services;

using Baffleword.Audio;

/// <summary>
/// The clipboard as the player uses it: a copy that lands (a result, a Daily or a board code, copied to share)
/// confirms itself with the share pop, so it is heard as well as read; a failed copy and a paste stay quiet.
/// </summary>
/// <param name="inner">The platform clipboard.</param>
/// <param name="sounds">The sound effects.</param>
internal sealed class ConfirmingClipboardService(IClipboardService inner, ISoundEffectPlayer sounds) : IClipboardService
{
    private readonly IClipboardService _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private readonly ISoundEffectPlayer _sounds = sounds ?? throw new ArgumentNullException(nameof(sounds));

    /// <inheritdoc/>
    public async Task<bool> SetTextAsync(string text)
    {
        bool copied = await _inner.SetTextAsync(text).ConfigureAwait(true);
        if (copied)
        {
            _sounds.Play(SoundEffect.ShareConfirm);
        }

        return copied;
    }

    /// <inheritdoc/>
    public Task<string?> GetTextAsync() => _inner.GetTextAsync();
}
