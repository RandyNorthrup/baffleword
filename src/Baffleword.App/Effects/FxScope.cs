// <copyright file="FxScope.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Effects;

using Avalonia;
using Avalonia.Controls;

/// <summary>
/// Makes the app's <see cref="FxBroadcaster"/> available to every view below a window. The main window sets it;
/// views built from data templates (which have no constructor injection) read the inherited value when they load.
/// </summary>
public static class FxScope
{
    /// <summary>
    /// Identifies the inherited Broadcaster attached property.
    /// </summary>
    public static readonly AttachedProperty<FxBroadcaster?> BroadcasterProperty =
        AvaloniaProperty.RegisterAttached<Control, FxBroadcaster?>("Broadcaster", typeof(FxScope), inherits: true);

    /// <summary>
    /// Gets the broadcaster in scope for a control.
    /// </summary>
    /// <param name="control">The control.</param>
    /// <returns>The broadcaster, or <see langword="null"/> when no ancestor provides one.</returns>
    public static FxBroadcaster? GetBroadcaster(Control control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return control.GetValue(BroadcasterProperty);
    }

    /// <summary>
    /// Provides a broadcaster to a control and its descendants.
    /// </summary>
    /// <param name="control">The control, typically a window.</param>
    /// <param name="value">The broadcaster.</param>
    public static void SetBroadcaster(Control control, FxBroadcaster? value)
    {
        ArgumentNullException.ThrowIfNull(control);
        control.SetValue(BroadcasterProperty, value);
    }
}
