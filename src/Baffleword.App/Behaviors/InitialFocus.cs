// <copyright file="InitialFocus.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Behaviors;

using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;

/// <summary>
/// Gives a screen's or a dialog's primary control the keyboard focus when it appears, so Enter (a controller's A, once
/// Steam Input maps it) acts on it straight away: Play on the title, Resume on the pause, Keep Playing on the Finish
/// prompt. The focus ring shows only while the player is using the keyboard (<see cref="UsesKeyboardProperty"/>, set on
/// the window); after a pointer the control has the focus without the ring.
/// </summary>
public static class InitialFocus
{
    /// <summary>
    /// Identifies the IsPrimary attached property: the control takes the focus each time it appears.
    /// </summary>
    public static readonly AttachedProperty<bool> IsPrimaryProperty =
        AvaloniaProperty.RegisterAttached<Control, bool>("IsPrimary", typeof(InitialFocus));

    /// <summary>
    /// Identifies the UsesKeyboard attached property, inherited from the window: whether the player's last input was a
    /// key, so focus moves show the focus ring.
    /// </summary>
    public static readonly AttachedProperty<bool> UsesKeyboardProperty =
        AvaloniaProperty.RegisterAttached<Control, bool>("UsesKeyboard", typeof(InitialFocus), inherits: true);

    private static readonly ConditionalWeakTable<Control, VisibilityWatch> _watches = [];

    static InitialFocus()
    {
        IsPrimaryProperty.Changed.AddClassHandler<Control>(OnIsPrimaryChanged);
    }

    /// <summary>
    /// Gets whether <paramref name="control"/> takes the focus when it appears.
    /// </summary>
    /// <param name="control">The control.</param>
    /// <returns>The value.</returns>
    public static bool GetIsPrimary(Control control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return control.GetValue(IsPrimaryProperty);
    }

    /// <summary>
    /// Sets whether <paramref name="control"/> takes the focus when it appears.
    /// </summary>
    /// <param name="control">The control.</param>
    /// <param name="value">The value.</param>
    public static void SetIsPrimary(Control control, bool value)
    {
        ArgumentNullException.ThrowIfNull(control);
        control.SetValue(IsPrimaryProperty, value);
    }

    /// <summary>
    /// Gets whether the player's last input, as the window under <paramref name="control"/> saw it, was a key.
    /// </summary>
    /// <param name="control">The control.</param>
    /// <returns>The value.</returns>
    public static bool GetUsesKeyboard(Control control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return control.GetValue(UsesKeyboardProperty);
    }

    /// <summary>
    /// Sets whether the player's last input was a key; the window sets it on itself for everything in it.
    /// </summary>
    /// <param name="control">The control (the window).</param>
    /// <param name="value">The value.</param>
    public static void SetUsesKeyboard(Control control, bool value)
    {
        ArgumentNullException.ThrowIfNull(control);
        control.SetValue(UsesKeyboardProperty, value);
    }

    /// <summary>
    /// Focuses <paramref name="control"/> as the player would expect: with the focus ring after a key, without it after
    /// the pointer.
    /// </summary>
    /// <param name="control">The control.</param>
    /// <returns><see langword="true"/> when it took the focus.</returns>
    public static bool FocusAsPrimary(Control control)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (!control.IsAttachedToVisualTree() || !control.IsEffectivelyVisible || !control.IsEffectivelyEnabled)
        {
            return false;
        }

        // The screen stays where it opens (its top, with the heading and the score): a scroller brings a newly focused
        // control into view, so each scroller around this one is put back where it was. The arrow keys scroll as the
        // focus moves on.
        List<(ScrollViewer Viewer, Vector Offset)> scrollers = [.. control.GetVisualAncestors().OfType<ScrollViewer>().Select(viewer => (viewer, viewer.Offset))];
        bool focused = control.Focus(GetUsesKeyboard(control) ? NavigationMethod.Directional : NavigationMethod.Unspecified);
        foreach ((ScrollViewer viewer, Vector offset) in scrollers)
        {
            viewer.Offset = offset;
        }

        return focused;
    }

    private static void OnIsPrimaryChanged(Control control, AvaloniaPropertyChangedEventArgs args)
    {
        if (args.GetNewValue<bool>())
        {
            control.AttachedToVisualTree += OnAttached;
            control.DetachedFromVisualTree += OnDetached;
            if (control.IsAttachedToVisualTree())
            {
                Watch(control);
                Request(control);
            }
        }
        else
        {
            control.AttachedToVisualTree -= OnAttached;
            control.DetachedFromVisualTree -= OnDetached;
            Unwatch(control);
        }
    }

    private static void OnAttached(object? sender, VisualTreeAttachmentEventArgs e)
    {
        if (sender is Control control)
        {
            Watch(control);
            Request(control);
        }
    }

    private static void OnDetached(object? sender, VisualTreeAttachmentEventArgs e)
    {
        if (sender is Control control)
        {
            Unwatch(control);
        }
    }

    // A dialog shows by its overlay turning visible, not the control itself: the control and every ancestor are watched
    // while attached, and the control asks for the focus each time it turns visible.
    private static void Watch(Control control)
    {
        Unwatch(control);
        var watch = new VisibilityWatch(control);
        _watches.Add(control, watch);
        watch.Start();
    }

    private static void Unwatch(Control control)
    {
        if (_watches.TryGetValue(control, out VisibilityWatch? watch))
        {
            watch.Stop();
            _watches.Remove(control);
        }
    }

    // The control and its screen are laid out first. Where a list repeats its primary control (each Daily's Play), the
    // first that appears keeps the focus.
    private static void Request(Control control) =>
        Dispatcher.UIThread.Post(
            () =>
            {
                if (GetIsPrimary(control) && !AnotherPrimaryHasFocus(control))
                {
                    FocusAsPrimary(control);
                }
            },
            DispatcherPriority.Loaded);

    private static bool AnotherPrimaryHasFocus(Control control) =>
        TopLevel.GetTopLevel(control)?.FocusManager?.GetFocusedElement() is Control focused
        && !ReferenceEquals(focused, control)
        && GetIsPrimary(focused)
        && focused.IsEffectivelyVisible
        && focused.IsAttachedToVisualTree();

    // Follows a primary control's visibility through its ancestors' IsVisible.
    private sealed class VisibilityWatch(Control control)
    {
        private readonly List<Visual> _watched = [];
        private bool _wasVisible;

        public void Start()
        {
            _wasVisible = control.IsEffectivelyVisible;
            for (Visual? visual = control; visual is not null; visual = visual.GetVisualParent())
            {
                visual.PropertyChanged += OnPropertyChanged;
                _watched.Add(visual);
            }
        }

        public void Stop()
        {
            foreach (Visual visual in _watched)
            {
                visual.PropertyChanged -= OnPropertyChanged;
            }

            _watched.Clear();
        }

        private void OnPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
        {
            if (e.Property != Visual.IsVisibleProperty)
            {
                return;
            }

            // The effective visibility settles once the change has reached the control, so it is read just after.
            Dispatcher.UIThread.Post(Check, DispatcherPriority.Render);
        }

        private void Check()
        {
            bool visible = control.IsEffectivelyVisible;
            if (visible && !_wasVisible)
            {
                Request(control);
            }

            _wasVisible = visible;
        }
    }
}
