// <copyright file="FakeClipboard.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests;

using Baffleword.App.Services;

/// <summary>
/// A clipboard that records what is copied, and can be told to fail.
/// </summary>
internal sealed class FakeClipboard : IClipboardService
{
    public List<string> Copied { get; } = [];

    public bool Fails { get; set; }

    public string? Text => Copied.Count > 0 ? Copied[^1] : null;

    public string? Pasted { get; set; }

    public Task<bool> SetTextAsync(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (Fails)
        {
            return Task.FromResult(false);
        }

        Copied.Add(text);
        return Task.FromResult(true);
    }

    public Task<string?> GetTextAsync() => Task.FromResult(Pasted);
}
