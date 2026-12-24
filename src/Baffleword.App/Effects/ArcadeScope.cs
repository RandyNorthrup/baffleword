// <copyright file="ArcadeScope.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Effects;

using Avalonia;
using Avalonia.Controls;
using Baffleword.Fx.Engine;

/// <summary>
/// Hands the Arcade's shared sprite library down the visual tree: the main window sets it once, and the Arcade screens
/// (their tile skins and their overlay layer) read it, the way <see cref="FxScope"/> hands down the effects broadcaster.
/// </summary>
public static class ArcadeScope
{
    /// <summary>Defines the inherited <c>Sprites</c> attached property.</summary>
    public static readonly AttachedProperty<SpriteLibrary?> SpritesProperty =
        AvaloniaProperty.RegisterAttached<Control, SpriteLibrary?>("Sprites", typeof(ArcadeScope), inherits: true);

    /// <summary>
    /// Gets the sprite library a control sees.
    /// </summary>
    /// <param name="control">The control.</param>
    /// <returns>The library, or <see langword="null"/>.</returns>
    public static SpriteLibrary? GetSprites(Control control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return control.GetValue(SpritesProperty);
    }

    /// <summary>
    /// Sets the sprite library for a control and everything below it.
    /// </summary>
    /// <param name="control">The control, typically the main window.</param>
    /// <param name="value">The library.</param>
    public static void SetSprites(Control control, SpriteLibrary? value)
    {
        ArgumentNullException.ThrowIfNull(control);
        control.SetValue(SpritesProperty, value);
    }
}
