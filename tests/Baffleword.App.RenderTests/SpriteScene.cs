// <copyright file="SpriteScene.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Baffleword.App.Effects;
using Baffleword.Fx;
using Baffleword.Fx.Avalonia;
using Baffleword.Fx.Engine;

/// <summary>
/// A small window for the arcade's sprites on a stepped clock: a row of plain tiles, a <see cref="SpriteSheetPlayer"/>
/// sized like the middle tile, and the arcade overlay layer above everything, drawing from the shipped sprite library.
/// The overlay hears the effects service the way the game's layers do: through a broadcaster it joins in its
/// <see cref="FxLayerRole.ArcadeOverlay"/> role, so only the effects that role takes reach it. Every step moves the
/// clock one effects step and renders that moment, so the sprites reach the same frames on any machine.
/// </summary>
internal sealed class SpriteScene : IDisposable
{
    /// <summary>The window's client width.</summary>
    public const double Width = 480;

    /// <summary>The window's client height.</summary>
    public const double Height = 320;

    /// <summary>A tile's edge.</summary>
    public const double TileSize = 96;

    // The longest a stepped frame may take to render before the scene gives up on it.
    private static readonly TimeSpan _stepTimeout = TimeSpan.FromSeconds(10);

    private readonly IDisposable _membership;

    /// <summary>
    /// Initializes a new instance of the <see cref="SpriteScene"/> class and shows it.
    /// </summary>
    /// <param name="theme">The theme.</param>
    /// <param name="sprites">The sprite library the player and the overlay draw from.</param>
    public SpriteScene(ThemeVariant theme, SpriteLibrary sprites)
    {
        Sprites = sprites;
        Effects = new FxService();
        Broadcaster = new FxBroadcaster(Effects);
        var canvas = new Canvas { Width = Width, Height = Height };
        for (int i = 0; i < 3; i++)
        {
            var tile = new Border
            {
                Width = TileSize,
                Height = TileSize,
                CornerRadius = new CornerRadius(14),
                Background = new SolidColorBrush(Color.FromRgb(0xE8, 0xD6, 0xB0)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x8A, 0x63, 0x35)),
                BorderThickness = new Thickness(3),
            };
            Canvas.SetLeft(tile, TileRect(i).X);
            Canvas.SetTop(tile, TileRect(i).Y);
            canvas.Children.Add(tile);
        }

        Player = new SpriteSheetPlayer { Width = TileSize, Height = TileSize };
        Canvas.SetLeft(Player, TileRect(1).X);
        Canvas.SetTop(Player, TileRect(1).Y);
        canvas.Children.Add(Player);
        Overlay = new FxLayer
        {
            Width = Width,
            Height = Height,
            EngineOptions = FxLayerRole.ArcadeOverlay.CreateEngineOptions(warmupOnFirstFrame: true, sprites),
        };
        canvas.Children.Add(Overlay);
        Canvas = canvas;
        Clock = new SteppedClock();
        Window = new Window { Width = Width, Height = Height, Content = canvas, RequestedThemeVariant = theme };
        FxLayer.SetTimeProvider(Window, Clock);
        Window.Bind(Avalonia.Controls.Primitives.TemplatedControl.BackgroundProperty, Window.GetResourceObservable("PageBackgroundGradient"));
        Window.Show();
        RenderHost.Pump();

        // Joined once the layer is in the tree, as the game screens join theirs, so it takes the quality and motion too.
        _membership = Broadcaster.Join(Overlay, FxLayerRole.ArcadeOverlay);
    }

    /// <summary>Gets the sprite library.</summary>
    public SpriteLibrary Sprites { get; }

    /// <summary>Gets the effects service the game raises its effects on; they reach the overlay through the broadcaster.</summary>
    public FxService Effects { get; }

    /// <summary>Gets the broadcaster that hands the overlay the effects its role takes.</summary>
    public FxBroadcaster Broadcaster { get; }

    /// <summary>Gets the sprite player over the middle tile.</summary>
    public SpriteSheetPlayer Player { get; }

    /// <summary>Gets the arcade overlay layer.</summary>
    public FxLayer Overlay { get; }

    /// <summary>Gets the canvas holding the tiles, the player and the overlay.</summary>
    public Canvas Canvas { get; }

    /// <summary>Gets the stepped clock.</summary>
    public SteppedClock Clock { get; }

    /// <summary>Gets the window.</summary>
    public Window Window { get; }

    /// <summary>
    /// Gets a tile's rectangle in window pixels.
    /// </summary>
    /// <param name="index">The tile, 0 to 2, left to right.</param>
    /// <returns>The rectangle.</returns>
    public static Rect TileRect(int index) => new(48 + (index * (TileSize + 48)), 140, TileSize, TileSize);

    /// <summary>
    /// Gets a tile's rectangle in effects-layer coordinates (the layer covers the window).
    /// </summary>
    /// <param name="index">The tile, 0 to 2.</param>
    /// <returns>The rectangle.</returns>
    public static FxRect EffectsTile(int index)
    {
        Rect rect = TileRect(index);
        return new FxRect((float)rect.X, (float)rect.Y, (float)rect.Width, (float)rect.Height);
    }

    /// <summary>
    /// Moves the clock one effects step per frame and renders each.
    /// </summary>
    /// <param name="frames">The number of frames.</param>
    public void Step(int frames)
    {
        for (int i = 0; i < frames; i++)
        {
            Clock.Advance(GameFxScene.SteppedFrame);
            RenderNow();
        }
    }

    /// <summary>
    /// Renders a frame at the clock's time without moving it (see <see cref="GameFxScene.RenderNow"/>).
    /// </summary>
    public void RenderNow()
    {
        bool animated = false;
        Window.RequestAnimationFrame(_ => animated = true);
        var waited = System.Diagnostics.Stopwatch.StartNew();
        var spinner = default(SpinWait);
        Dispatcher.UIThread.RunJobs();
        while (!animated)
        {
            if (waited.Elapsed > _stepTimeout)
            {
                throw new TimeoutException("Avalonia ran no animation frame for a stepped frame.");
            }

            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            spinner.SpinOnce();
            Dispatcher.UIThread.RunJobs();
        }

        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _membership.Dispose();
        Window.Close();
        RenderHost.Pump(1);
    }
}
