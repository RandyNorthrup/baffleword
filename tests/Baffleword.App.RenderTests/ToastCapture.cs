// <copyright file="ToastCapture.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using System.Collections.ObjectModel;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using Baffleword.App.Effects;
using Baffleword.App.Services;
using Baffleword.App.Views;
using Baffleword.Audio;
using Baffleword.Core.Models;
using Baffleword.Fx;
using Baffleword.Fx.Avalonia;
using Moq;

/// <summary>
/// Shows the real <see cref="MainWindow"/> over the main menu and raises an achievement toast.
/// </summary>
internal static class ToastCapture
{
    /// <summary>
    /// Gets the achievement used for toast captures.
    /// </summary>
    public static Achievement SampleAchievement => new()
    {
        Id = 5,
        Name = "Double Century",
        Description = "Score 200+ points in a single round",
        IsUnlocked = true,
        UnlockedAt = new DateTime(2026, 10, 19, 18, 30, 0, DateTimeKind.Utc),
    };

    /// <summary>
    /// Shows the main window, raises a toast for <paramref name="achievement"/> and waits until its
    /// slide-in has finished.
    /// </summary>
    /// <param name="theme">The theme variant.</param>
    /// <param name="achievement">The achievement to announce.</param>
    /// <returns>The shown window (close it when done) and the toast border.</returns>
    public static (MainWindow Window, Border Toast) ShowToast(ThemeVariant theme, Achievement achievement)
    {
        (MainWindow window, ToastService toasts) = ShowWindow(theme, new FxService());
        toasts.Show(achievement);
        RenderHost.Pump();
        Border toast = RenderHost.Find<Border>(window, b => b.Classes.Contains("toast"));
        RenderHost.PumpUntil(
            () => toast.Opacity >= 0.999 && Math.Abs(toast.RenderTransform?.Value.M31 ?? 0) < 0.01,
            "the toast slide-in to finish");
        RenderHost.Pump();
        return (window, toast);
    }

    /// <summary>
    /// Shows the main window at a size over a screen (a round, in the look showing), lets the screen settle, raises the
    /// sample toast and waits until its slide-in has finished: the toast as the look gates judge it, settled like every
    /// screen they judge, so without the sparkle that bursts for a moment as it lands (its effects go nowhere). The toast
    /// stays until the window closes: at the 3840 x 2160 layout the frames are slow enough for its five seconds to run
    /// out while the gates read it.
    /// </summary>
    /// <param name="content">The screen under the toast.</param>
    /// <param name="theme">The theme variant.</param>
    /// <param name="width">The window's width.</param>
    /// <param name="height">The window's height.</param>
    /// <returns>The shown window (close it when done) and the toast border.</returns>
    public static (MainWindow Window, Border Toast) ShowToastOver(Control content, ThemeVariant theme, double width, double height)
    {
        var toasts = new HeldToasts();
        var window = new MainWindow(Screens.Navigation(), toasts, NullFxService.Instance, new FxBroadcaster(new FxService())) { Width = width, Height = height };
        window.FindControl<ContentControl>("ContentArea")!.Content = content;
        RenderHost.Show(window, theme);
        RenderHost.SettleUntilStill(window, Screens.SettleTime);
        toasts.Show(SampleAchievement);
        RenderHost.Pump();
        Border toast = RenderHost.Find<Border>(window, b => b.Classes.Contains("toast"));
        RenderHost.PumpUntil(
            () => toast.Opacity >= 0.999 && Math.Abs(toast.RenderTransform?.Value.M31 ?? 0) < 0.01,
            "the toast slide-in to finish");
        RenderHost.Pump();
        return (window, toast);
    }

    /// <summary>
    /// Shows the main window over the main menu, wired to an effects service, ready to raise toasts.
    /// </summary>
    /// <param name="theme">The theme variant.</param>
    /// <param name="effects">The effects service the window raises its toast sparkles on.</param>
    /// <param name="audio">The audio manager the toasts play their whoosh on; a loose mock by default.</param>
    /// <returns>The shown window (close it when done) and its toast service.</returns>
    public static (MainWindow Window, ToastService Toasts) ShowWindow(ThemeVariant theme, FxService effects, IAudioManager? audio = null)
    {
        var toasts = new ToastService(audio ?? new Mock<IAudioManager> { DefaultValue = DefaultValue.Mock }.Object);
        var window = new MainWindow(Screens.Navigation(), toasts, effects, new FxBroadcaster(effects));
        window.FindControl<ContentControl>("ContentArea")!.Content = new MainMenuView { DataContext = Screens.MainMenu() };
        RenderHost.Show(window, theme);

        // The title draws its painting on its first frames. A toast raised before that would slide in while the window
        // is still busy, and its motion would be sampled late.
        LivingScene scene = RenderHost.Find<LivingScene>(window);
        RenderHost.PumpUntil(() => scene.Diagnostics.HasTextures, "the title scene");
        RenderHost.Pump();
        return (window, toasts);
    }

    /// <summary>
    /// Captures the main window with a finished toast.
    /// </summary>
    /// <param name="theme">The theme variant.</param>
    /// <param name="fileName">The PNG file name.</param>
    /// <returns>The saved file path.</returns>
    public static string Save(ThemeVariant theme, string fileName)
    {
        (MainWindow window, _) = ShowToast(theme, SampleAchievement);
        try
        {
            return RenderHost.SaveCapture(window, fileName);
        }
        finally
        {
            window.Close();
            RenderHost.Pump(1);
        }
    }

    /// <summary>
    /// Gets the horizontal offset the toast's slide-in transform currently applies.
    /// </summary>
    /// <param name="toast">The toast border.</param>
    /// <returns>The X offset in pixels.</returns>
    public static double OffsetX(Border toast) => toast.RenderTransform is ITransform transform ? transform.Value.M31 : 0;

    // Toasts that stay: the window's timer removes a toast after five seconds, and here the removal is ignored.
    private sealed class HeldToasts : IToastService
    {
        public ObservableCollection<Achievement> Toasts { get; } = new Held();

        public void Show(Achievement achievement) => Toasts.Add(achievement);

        private sealed class Held : ObservableCollection<Achievement>
        {
            protected override void RemoveItem(int index)
            {
                // Held until the window closes.
            }
        }
    }
}
