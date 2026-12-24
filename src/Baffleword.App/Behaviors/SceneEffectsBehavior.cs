// <copyright file="SceneEffectsBehavior.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Behaviors;

using Avalonia;
using Avalonia.Controls;
using Baffleword.App.Effects;
using Baffleword.Fx;
using Baffleword.Fx.Avalonia;

/// <summary>
/// Lets a <see cref="LivingScene"/> follow the player's effects preferences: while the scene is on screen it joins the
/// app's <see cref="FxBroadcaster"/> (found through <see cref="FxScope"/>), which hands it the quality and
/// reduced-motion settings now and on every change. The app styles turn it on for every living scene.
/// </summary>
public static class SceneEffectsBehavior
{
    /// <summary>
    /// Identifies the FollowsEffects attached property.
    /// </summary>
    public static readonly AttachedProperty<bool> FollowsEffectsProperty =
        AvaloniaProperty.RegisterAttached<LivingScene, bool>("FollowsEffects", typeof(SceneEffectsBehavior));

    private static readonly AttachedProperty<IDisposable?> _membershipProperty =
        AvaloniaProperty.RegisterAttached<LivingScene, IDisposable?>("Membership", typeof(SceneEffectsBehavior));

    // A scene follows the preferences only; it draws no effect events.
    private static readonly HashSet<FxCommandKind> _noEffects = [];

    static SceneEffectsBehavior()
    {
        FollowsEffectsProperty.Changed.AddClassHandler<LivingScene>(OnFollowsEffectsChanged);
    }

    /// <summary>
    /// Gets whether a scene follows the effects preferences.
    /// </summary>
    /// <param name="scene">The scene.</param>
    /// <returns><see langword="true"/> when it follows them.</returns>
    public static bool GetFollowsEffects(LivingScene scene)
    {
        ArgumentNullException.ThrowIfNull(scene);
        return scene.GetValue(FollowsEffectsProperty);
    }

    /// <summary>
    /// Sets whether a scene follows the effects preferences.
    /// </summary>
    /// <param name="scene">The scene.</param>
    /// <param name="value">Whether it follows them.</param>
    public static void SetFollowsEffects(LivingScene scene, bool value)
    {
        ArgumentNullException.ThrowIfNull(scene);
        scene.SetValue(FollowsEffectsProperty, value);
    }

    private static void OnFollowsEffectsChanged(LivingScene scene, AvaloniaPropertyChangedEventArgs change)
    {
        scene.AttachedToVisualTree -= OnAttached;
        scene.DetachedFromVisualTree -= OnDetached;
        Leave(scene);
        if (change.NewValue is true)
        {
            scene.AttachedToVisualTree += OnAttached;
            scene.DetachedFromVisualTree += OnDetached;
            if (TopLevel.GetTopLevel(scene) is not null)
            {
                Join(scene);
            }
        }
    }

    private static void OnAttached(object? sender, VisualTreeAttachmentEventArgs e)
    {
        if (sender is LivingScene scene)
        {
            Join(scene);
        }
    }

    private static void OnDetached(object? sender, VisualTreeAttachmentEventArgs e)
    {
        if (sender is LivingScene scene)
        {
            Leave(scene);
        }
    }

    private static void Join(LivingScene scene)
    {
        if (scene.GetValue(_membershipProperty) is null && FxScope.GetBroadcaster(scene) is { } broadcaster)
        {
            scene.SetValue(_membershipProperty, broadcaster.Join(scene, _noEffects));
        }
    }

    private static void Leave(LivingScene scene)
    {
        scene.GetValue(_membershipProperty)?.Dispose();
        scene.SetValue(_membershipProperty, null);
    }
}
