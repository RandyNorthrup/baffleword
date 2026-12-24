// <copyright file="ErrorBannerViewModel.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using System.Windows.Input;
using Baffleword.App.Services;

/// <summary>
/// The error banner's state: the message shown, whether it shows, and the Dismiss button. The window hides it again
/// after <see cref="Lifetime"/> unless a newer message replaced it.
/// </summary>
public sealed class ErrorBannerViewModel : ViewModelBase, IErrorBanner
{
    private string _message = string.Empty;
    private bool _isShown;
    private int _shown;

    /// <summary>
    /// Initializes a new instance of the <see cref="ErrorBannerViewModel"/> class.
    /// </summary>
    public ErrorBannerViewModel()
    {
        DismissCommand = new RelayCommand(Dismiss);
    }

    /// <summary>
    /// Gets how long a message shows before the banner hides by itself.
    /// </summary>
    public static TimeSpan Lifetime { get; } = TimeSpan.FromSeconds(7);

    /// <summary>
    /// Gets the message shown.
    /// </summary>
    public string Message
    {
        get => _message;
        private set => SetProperty(ref _message, value);
    }

    /// <summary>
    /// Gets a value indicating whether the banner shows.
    /// </summary>
    public bool IsShown
    {
        get => _isShown;
        private set => SetProperty(ref _isShown, value);
    }

    /// <summary>
    /// Gets which message shows: it counts up with every <see cref="Show(string)"/>, so the window's timer hides only the
    /// message it was started for.
    /// </summary>
    public int Shown => _shown;

    /// <summary>
    /// Gets the command that hides the banner.
    /// </summary>
    public ICommand DismissCommand { get; }

    /// <inheritdoc/>
    public void Show(string message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        Message = message;
        _shown++;
        IsShown = true;
        OnPropertyChanged(nameof(Shown));
    }

    /// <summary>
    /// Hides the banner.
    /// </summary>
    public void Dismiss() => IsShown = false;

    /// <summary>
    /// Hides the banner if it still shows the given message.
    /// </summary>
    /// <param name="shown">The <see cref="Shown"/> count the message had.</param>
    public void Expire(int shown)
    {
        if (shown == _shown)
        {
            Dismiss();
        }
    }
}
