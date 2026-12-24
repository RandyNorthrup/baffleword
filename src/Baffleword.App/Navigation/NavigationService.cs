// <copyright file="NavigationService.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Navigation;

using Baffleword.App.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

/// <summary>
/// DI-backed navigation service that resolves ViewModels from the service provider.
/// </summary>
public sealed class NavigationService : INavigationService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<NavigationService> _logger;
    private readonly Stack<ViewModelBase> _preserved = new();
    private bool _disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="NavigationService"/> class.
    /// </summary>
    /// <param name="serviceProvider">The service provider for ViewModel resolution.</param>
    /// <param name="logger">The logger instance.</param>
    public NavigationService(IServiceProvider serviceProvider, ILogger<NavigationService> logger)
    {
        _serviceProvider = serviceProvider ?? throw new ArgumentNullException(nameof(serviceProvider));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <inheritdoc/>
    public event EventHandler? NavigationChanged;

    /// <inheritdoc/>
    public ViewModelBase? CurrentViewModel { get; private set; }

    /// <inheritdoc/>
    public void NavigateTo<TViewModel>()
        where TViewModel : ViewModelBase
    {
        if (_logger.IsEnabled(LogLevel.Debug))
        {
            _logger.LogDebug("Navigating to {ViewModelType}", typeof(TViewModel).Name);
        }

        TViewModel next = _serviceProvider.GetRequiredService<TViewModel>();
        DisposeOldScreens(next);
        CurrentViewModel = next;
        NavigationChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <inheritdoc/>
    public void NavigateToPreservingCurrent<TViewModel>()
        where TViewModel : ViewModelBase
    {
        if (_logger.IsEnabled(LogLevel.Debug))
        {
            _logger.LogDebug("Navigating to {ViewModelType} (preserving current)", typeof(TViewModel).Name);
        }

        TViewModel next = _serviceProvider.GetRequiredService<TViewModel>();
        if (CurrentViewModel is { } current && !ReferenceEquals(current, next))
        {
            _preserved.Push(current);
        }

        CurrentViewModel = next;
        NavigationChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <inheritdoc/>
    public bool GoBack()
    {
        if (!_preserved.TryPop(out ViewModelBase? previous))
        {
            return false;
        }

        if (_logger.IsEnabled(LogLevel.Debug))
        {
            _logger.LogDebug("Navigating back to {ViewModelType}", previous.GetType().Name);
        }

        if (CurrentViewModel is IDisposable disposable && !ReferenceEquals(CurrentViewModel, previous) && !_preserved.Contains(CurrentViewModel))
        {
            disposable.Dispose();
        }

        CurrentViewModel = previous;
        NavigationChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    /// <inheritdoc/>
    public async Task FlushForExitAsync()
    {
        var visited = new HashSet<ViewModelBase>(ReferenceEqualityComparer.Instance);
        foreach (ViewModelBase? screen in _preserved.Prepend(CurrentViewModel))
        {
            if (screen is IFlushesOnExit pending && visited.Add(screen))
            {
                await pending.FlushForExitAsync().ConfigureAwait(true);
            }
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (!_disposed)
        {
            _disposed = true;
            DisposeOldScreens(null);
            CurrentViewModel = null;
        }
    }

    private void DisposeOldScreens(ViewModelBase? keep)
    {
        var disposed = new HashSet<ViewModelBase>(ReferenceEqualityComparer.Instance);
        foreach (ViewModelBase? screen in _preserved.Prepend(CurrentViewModel))
        {
            if (screen is IDisposable resource && !ReferenceEquals(screen, keep) && disposed.Add(screen))
            {
                resource.Dispose();
            }
        }

        _preserved.Clear();
    }
}
