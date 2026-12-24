// <copyright file="SettingsView.axaml.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Views;

using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Baffleword.App.ViewModels;

/// <summary>
/// Settings view. A volume slider is heard as it moves and saved once, when it is let go or stepped with a key: the view
/// tells the view model where a change ends (<see cref="SettingsViewModel.CommitSfxVolume"/>,
/// <see cref="SettingsViewModel.CommitMusicVolume"/>).
/// </summary>
public sealed partial class SettingsView : UserControl
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SettingsView"/> class.
    /// </summary>
    public SettingsView()
    {
        InitializeComponent();

        // The slider (or its thumb) takes the pointer for a drag and handles its own events, so the view listens on the
        // way in, to handled ones too: once per release.
        foreach (Slider slider in new[] { SfxSlider, MusicSlider })
        {
            slider.AddHandler(PointerReleasedEvent, OnSliderReleased, RoutingStrategies.Tunnel, handledEventsToo: true);
            slider.AddHandler(KeyUpEvent, OnSliderKeyUp, RoutingStrategies.Bubble, handledEventsToo: true);
        }
    }

    private static bool IsStepKey(Key key) => key is Key.Left or Key.Right or Key.Up or Key.Down or Key.Home or Key.End or Key.PageUp or Key.PageDown;

    private void OnSliderKeyUp(object? sender, KeyEventArgs e)
    {
        if (IsStepKey(e.Key))
        {
            OnSliderReleased(sender, e);
        }
    }

    private void OnSliderReleased(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not SettingsViewModel settings)
        {
            return;
        }

        if (ReferenceEquals(sender, SfxSlider))
        {
            settings.CommitSfxVolume();
        }
        else if (ReferenceEquals(sender, MusicSlider))
        {
            settings.CommitMusicVolume();
        }
    }
}
