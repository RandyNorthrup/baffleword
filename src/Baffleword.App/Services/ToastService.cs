// <copyright file="ToastService.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Services;

using System.Collections.ObjectModel;
using Baffleword.Audio;
using Baffleword.Core.Models;

/// <summary>
/// Manages app-wide achievement toast notifications. Each toast arrives with a whoosh as it slides in.
/// </summary>
public sealed class ToastService : IToastService
{
    private readonly IAudioManager _audioManager;
    private readonly Queue<Achievement> _waiting = new();

    /// <summary>
    /// Initializes a new instance of the <see cref="ToastService"/> class.
    /// </summary>
    /// <param name="audioManager">The audio manager that plays the toast's whoosh.</param>
    public ToastService(IAudioManager audioManager)
    {
        _audioManager = audioManager ?? throw new ArgumentNullException(nameof(audioManager));
    }

    /// <inheritdoc/>
    public ObservableCollection<Achievement> Toasts { get; } = [];

    /// <inheritdoc/>
    public void Show(Achievement achievement)
    {
        ArgumentNullException.ThrowIfNull(achievement);
        if (Toasts.Count > 0)
        {
            _waiting.Enqueue(achievement);
            return;
        }

        Toasts.Add(achievement);
        _audioManager.SoundEffects.Play(SoundEffect.ToastWhoosh);
    }

    /// <inheritdoc/>
    public void Dismiss(Achievement achievement)
    {
        if (Toasts.Remove(achievement) && _waiting.TryDequeue(out var next))
        {
            Show(next);
        }
    }
}
