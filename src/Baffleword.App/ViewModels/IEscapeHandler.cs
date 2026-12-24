// <copyright file="IEscapeHandler.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

/// <summary>
/// A screen that answers Escape (a controller's B, once Steam Input maps it): Back on a sub-screen, Pause, Resume or
/// Cancel in a round. The window asks the screen showing only when nothing on top of it (a dialog, an overlay, a picker)
/// handled the key first, and Escape never ends a round or a run.
/// </summary>
public interface IEscapeHandler
{
    /// <summary>
    /// Answers Escape.
    /// </summary>
    /// <returns><see langword="true"/> when the screen did something with it.</returns>
    bool HandleEscape();

    /// <summary>
    /// Answers Escape with a screen's command (its Back), when the command can run.
    /// </summary>
    /// <param name="command">The command.</param>
    /// <returns><see langword="true"/> when the command ran.</returns>
    static bool Run(System.Windows.Input.ICommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (!command.CanExecute(null))
        {
            return false;
        }

        command.Execute(null);
        return true;
    }
}
