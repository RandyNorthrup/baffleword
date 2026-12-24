// <copyright file="RelayCommand.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using System.Windows.Input;

/// <summary>
/// A command implementation that delegates to <see cref="Action"/> and <see cref="Func{Boolean}"/>.
/// </summary>
public sealed class RelayCommand : ICommand
{
    private readonly Action<object?> _execute;
    private readonly Func<bool>? _canExecute;

    /// <summary>
    /// Initializes a new instance of the <see cref="RelayCommand"/> class.
    /// </summary>
    /// <param name="execute">The action to execute.</param>
    /// <param name="canExecute">An optional predicate that determines whether the command can execute.</param>
    public RelayCommand(Action execute, Func<bool>? canExecute = null)
    {
        ArgumentNullException.ThrowIfNull(execute);
        _execute = _ => execute();
        _canExecute = canExecute;
    }

    private RelayCommand(Action<string> execute)
    {
        ArgumentNullException.ThrowIfNull(execute);
        _execute = value =>
        {
            if (value is string text)
            {
                execute(text);
            }
        };
    }

    /// <inheritdoc/>
    public event EventHandler? CanExecuteChanged;

    /// <summary>Creates an action chosen by a control's text parameter.</summary>
    /// <param name="execute">The selected action.</param>
    /// <returns>A parameterized command.</returns>
    public static RelayCommand WithText(Action<string> execute) => new(execute);

    /// <summary>
    /// Raises the <see cref="CanExecuteChanged"/> event.
    /// </summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1030:Use events where appropriate", Justification = "Standard MVVM pattern for programmatically raising CanExecuteChanged.")]
    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);

    /// <inheritdoc/>
    public bool CanExecute(object? parameter) => _canExecute is null || _canExecute();

    /// <inheritdoc/>
    public void Execute(object? parameter) => _execute(parameter);
}
