// <copyright file="TitleWordmark.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Controls;

using Avalonia;
using Avalonia.Controls;
using Baffleword.App.Looks;

/// <summary>Draws one illustrated wordmark in the active theme, decoding it only when the title needs it.</summary>
public sealed class TitleWordmark : Image
{
    /// <summary>Defines the current title artwork.</summary>
    public static readonly StyledProperty<TitleArt?> ArtProperty = AvaloniaProperty.Register<TitleWordmark, TitleArt?>(nameof(Art));

    /// <summary>Gets or sets the current theme's title artwork.</summary>
    public TitleArt? Art { get => GetValue(ArtProperty); set => SetValue(ArtProperty, value); }

    /// <inheritdoc/>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        ArgumentNullException.ThrowIfNull(change);
        base.OnPropertyChanged(change);
        if (change.Property == ArtProperty)
        {
            Source = Art?.Wordmark;
        }
    }
}
