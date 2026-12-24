// <copyright file="FakeLookAssetLoader.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.Looks;

using Avalonia.Media;
using Baffleword.App.Looks;
using Baffleword.Fx.Scenes;
using SkiaSharp;

/// <summary>
/// Loads a look's frames as fake pictures and its scenes without decoding anything, and records what it loaded; it
/// can be told that a look's art is unreadable.
/// </summary>
internal sealed class FakeLookAssetLoader : ILookAssetLoader
{
    public List<FakeImage> Images { get; } = [];

    public List<SceneAsset> Scenes { get; } = [];

    public List<TitleArt> Titles { get; } = [];

    public HashSet<string> Unreadable { get; } = new(StringComparer.Ordinal);

    public Dictionary<string, FakeImage> Thumbnails { get; } = new(StringComparer.Ordinal);

    public HashSet<string> UnreadableThumbnails { get; } = new(StringComparer.Ordinal);

    /// <summary>Gets or sets the fake celebration set every look shares; null makes the set unreadable.</summary>
    public CelebrationArt? Celebration { get; set; } = new(
        new FakeImage(),
        new FakeImage(),
        new Dictionary<CelebrationColourway, RibbonArt>
        {
            [CelebrationColourway.Crimson] = new RibbonArt(new FakeImage(), 154, 155, Colors.White),
            [CelebrationColourway.Gold] = new RibbonArt(new FakeImage(), 195, 195, Colors.Black),
        },
        new Dictionary<CelebrationColourway, IImage> { [CelebrationColourway.Crimson] = new FakeImage(), [CelebrationColourway.Gold] = new FakeImage() },
        [new FakeImage(), new FakeImage()]);

    public FrameSkin LoadFrame(LookFrameDefinition frame, LookVariant variant)
    {
        ArgumentNullException.ThrowIfNull(frame);
        var image = new FakeImage();
        Images.Add(image);
        return new FrameSkin(frame.Slot, new Dictionary<FrameArt, IImage> { [FrameArt.Normal] = image }, frame.ImageSize, frame.Insets, frame.Padding, frame.Scale, frame.Edges, frame.Center);
    }

    public SceneAsset CreateScene(LookDefinition look, LookImageSet image, LookImageSet? depth, LookVariant variant, string name)
    {
        ArgumentNullException.ThrowIfNull(look);
        if (Unreadable.Contains(look.Id))
        {
            throw new IOException($"The {look.Id} scene cannot be read.");
        }

        var scene = new SceneAsset(name, () => throw new InvalidOperationException("Scenes are not decoded in these tests."), SceneLayout.Default, SKColors.Transparent, look.AmbientPresetId);
        Scenes.Add(scene);
        return scene;
    }

    public TitleArt CreateTitle(LookDefinition look, LookTitleDefinition title, LookVariant variant)
    {
        ArgumentNullException.ThrowIfNull(look);
        var art = new TitleArt(title, variant, look.Scene.Layout, _ =>
        {
            var image = new FakeImage();
            Images.Add(image);
            return image;
        });
        Titles.Add(art);
        return art;
    }

    public CelebrationArt? LoadCelebration() => Celebration;

    public IImage LoadThumbnail(LookDefinition look)
    {
        ArgumentNullException.ThrowIfNull(look);
        if (look.Scene.Thumbnail is null || UnreadableThumbnails.Contains(look.Id))
        {
            throw new IOException($"The {look.Id} thumbnail cannot be read.");
        }

        var image = new FakeImage();
        Thumbnails[look.Id] = image;
        return image;
    }
}
