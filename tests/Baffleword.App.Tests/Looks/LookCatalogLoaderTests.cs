// <copyright file="LookCatalogLoaderTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.Looks;

using System.Text.Json.Nodes;
using Avalonia;
using AwesomeAssertions;
using AwesomeAssertions.Specialized;
using Baffleword.App.Looks;
using Xunit;

/// <summary>
/// The look catalog: the shipped looks load complete, and a broken look fails with a message that names the look and
/// the piece (a missing frame, file, variant or color, insets that do not fit or padding beyond them, an unknown ambient preset, a family
/// without a default scape), every problem at once. The menu look is the production art,
/// with JPEG scenes, the title and seven room scenes, and the title's additions are checked piece by piece.
/// Every Arcade world and every scape is a complete production look, and the look format's
/// additions (the trophy stage, the particle sheet and its emitters, the thumbnail, the celebration settings, the trail
/// colors and the seasons) are checked piece by piece. Every world and scape sets its scrim, the color
/// behind its dialogs.
/// </summary>
public sealed class LookCatalogLoaderTests : IDisposable
{
    private static readonly string[] _worlds =
    [
        "verdant-meadow", "glacier-peaks", "ember-caldera", "storm-coast", "shifting-sands", "clockwork-foundry", "arcane-library", "starfall-void", "neon-arcade",
        "emerald-jungle", "undersea-atlantis", "amusement-park",
    ];

    private static readonly string[] _scapes =
    [
        "tournament-hall", "tournament-study", "tournament-reading-room", "tournament-arena", "casual-cafe", "casual-cabin", "casual-library", "casual-galaxy",
        "casual-beach", "daily-terrace", "seasonal-carnival-lights", "seasonal-marigold-night",
    ];

    // The looks whose own palette is red, where a crimson ribbon would clash (the UI-6 README).
    private static readonly string[] _redPalette = ["tournament-study", "casual-cabin", "casual-library", "ember-caldera", "amusement-park"];

    // The frames text is drawn on (the icon button holds an icon, centered).
    private static readonly LookFrameSlot[] _textFrames =
    [
        LookFrameSlot.Card, LookFrameSlot.ListPanel, LookFrameSlot.Panel, LookFrameSlot.Plaque, LookFrameSlot.Button, LookFrameSlot.ButtonPrimary, LookFrameSlot.ButtonDanger,
    ];

    private static readonly Lazy<LookCatalog> _shipped = new(() => new LookCatalogLoader().Load(LookCatalogLoader.ShippedFolder));

    private readonly LookFolders _folders = new();

    [Fact]
    public void TheShippedCatalog_HasTheMenuLook_EveryArcadeWorld_AndEveryScape()
    {
        LookCatalog catalog = _shipped.Value;

        catalog.MenuLook.Id.Should().Be("tabletop");
        catalog.MenuLook.Kind.Should().Be(LookKind.Menu);
        catalog.Looks.Where(look => look.Kind == LookKind.World).Select(look => look.Id).Should().BeEquivalentTo(_worlds);
        catalog.Looks.Where(look => look.Kind == LookKind.Scape).Select(look => look.Id).Should().BeEquivalentTo(_scapes);
        catalog.Looks.Should().HaveCount(1 + _worlds.Length + _scapes.Length);
    }

    [Fact]
    public void EveryArcadeWorld_FindsItsWorldLook()
    {
        foreach (Baffleword.Core.Arcade.ArcadeWorld world in Baffleword.Core.Arcade.ArcadeCatalog.Default.Worlds)
        {
            _shipped.Value.TryGet(world.LookId, out LookDefinition? look).Should().BeTrue($"{world.Name} has its look, '{world.LookId}'");
            look!.Kind.Should().Be(LookKind.World);
            look.Name.Should().Be(world.Name, "the look is named as its world");
        }
    }

    [Fact]
    public void EveryWorldAndScape_IsACompleteProductionLook()
    {
        foreach (LookDefinition look in _shipped.Value.Looks.Where(look => look.Kind != LookKind.Menu))
        {
            string why = $"{look.Id} is a complete look";
            look.IsPlaceholder.Should().BeFalse(why);
            look.Name.Should().NotContainEquivalentOf("placeholder", why);
            look.Variants.Should().ContainSingle("each concept fixes its lighting, and one variant shows in both themes");
            LookVariant variant = look.Variants[0];

            look.Frames.Keys.Should().BeEquivalentTo(Enum.GetValues<LookFrameSlot>(), why);
            look.Frames[LookFrameSlot.ButtonPrimary].States.Keys.Should().Contain([FrameStateImage.Pressed, FrameStateImage.Focus], why);
            foreach (LookFrameSlot slot in _textFrames)
            {
                look.Frames[slot].Padding.Standard.Should().NotBe(default(Thickness), $"{look.Id}'s {slot} keeps its text off its rim, as the art pipeline measured it");
                look.Frames[slot].Padding.Narrow.Should().NotBe(default(Thickness), $"{look.Id}'s {slot} drawn narrow keeps its text off its rim too");
            }

            look.Scene.Depth.Should().NotBeNull(why);
            AJpegOf(look.Scene.Image.For(variant)).Should().Be(new PixelSize(1536, 1024), why);
            look.Scene.Rooms.Should().ContainKey(LookRoom.Trophy, $"{look.Id} has a trophy stage");
            AJpegOf(look.Scene.Rooms[LookRoom.Trophy].Image.For(variant)).Should().Be(new PixelSize(1536, 1024), why);
            look.Scene.Rooms[LookRoom.Trophy].Depth.Should().NotBeNull($"{look.Id}'s trophy stage drifts by its depth map");
            look.Scene.Thumbnail.Should().NotBeNull($"{look.Id} has a thumbnail for the scape picker");
            AJpegOf(look.Scene.Thumbnail!.For(variant)).Should().Be(new PixelSize(384, 256), why);

            look.AmbientPresetId.Should().BeNull($"{look.Id} brings its own particles");
            look.Particles.Should().NotBeNull(why);
            look.Particles!.FrameCount.Should().Be(8, "each sheet is four by two frames");
            look.Particles.Emitters.Should().NotBeEmpty(why);

            look.Colors[variant].Keys.Should().Contain(LookColorTokens.Required, why).And.Contain(LookColorTokens.Trail, $"{look.Id} colors the trail");
            look.Colors[variant].Should().ContainKey("Scrim", $"{look.Id} sets the scrim behind its dialogs");
            look.Colors[variant]["Scrim"].A.Should().BeInRange((byte)0x80, (byte)0xC0, $"{look.Id}'s scrim dims the screen behind a dialog and still shows it");
            look.Celebration.Should().NotBeNull(why);
            look.Celebration!.Colourway.Should().Be(_redPalette.Contains(look.Id) ? CelebrationColourway.Gold : CelebrationColourway.Crimson, $"{look.Id}'s ribbon reads over its palette");
            look.Celebration.GlowOpacity.Should().BeInRange(0.6, 0.8, why);
        }
    }

    [Fact]
    public void EveryPlayStyle_HasItsOwnScapes_WithItsOwnDefault_AndTheSeasonalScapesAreCasuals()
    {
        LookCatalog catalog = _shipped.Value;

        catalog.DefaultScape(ScapeFamily.Tournament).Id.Should().Be("tournament-hall", "the first id is kept, so a stored choice still resolves");
        catalog.DefaultScape(ScapeFamily.Casual).Id.Should().Be("casual-cafe", "the first id is kept, so a stored choice still resolves");
        catalog.DefaultScape(ScapeFamily.Daily).Id.Should().Be("daily-terrace");
        catalog.ScapesFor(ScapeFamily.Tournament).Select(look => look.Id).Should().BeEquivalentTo("tournament-hall", "tournament-study", "tournament-reading-room", "tournament-arena");
        catalog.ScapesFor(ScapeFamily.Casual).Select(look => look.Id).Should().Equal(
            ["casual-beach", "casual-galaxy", "casual-cafe", "casual-cabin", "casual-library", "seasonal-carnival-lights", "seasonal-marigold-night"],
            "the year-round scapes come by name, then the seasonal ones");
        catalog.ScapesFor(ScapeFamily.Daily).Select(look => look.Id).Should().Equal("daily-terrace");

        catalog.TryGet("seasonal-carnival-lights", out LookDefinition? carnival).Should().BeTrue();
        carnival!.Season.Should().Be(LookSeason.Carnival);
        catalog.TryGet("seasonal-marigold-night", out LookDefinition? marigold).Should().BeTrue();
        marigold!.Season.Should().Be(LookSeason.MarigoldNight);
        foreach (LookDefinition seasonal in new[] { carnival, marigold })
        {
            LookCatalog.IsScapeFor(ScapeFamily.Casual, seasonal).Should().BeTrue("a seasonal scape is one of Casual's, offered in its window");
            LookCatalog.IsYearRoundScapeFor(ScapeFamily.Casual, seasonal).Should().BeFalse("its season decides when it is offered");
            LookCatalog.IsScapeFor(ScapeFamily.Tournament, seasonal).Should().BeFalse("seasonal scapes join Casual and Custom only");
            LookCatalog.IsScapeFor(ScapeFamily.Daily, seasonal).Should().BeFalse("seasonal scapes join Casual and Custom only");
        }
    }

    [Fact]
    public void TheShippedMenuLook_IsTheProductionArt_WithTheTitleAndSevenRoomsInJpeg()
    {
        LookDefinition menu = _shipped.Value.MenuLook;
        LookRoom[] rooms = [LookRoom.Title, LookRoom.Statistics, LookRoom.Settings, LookRoom.Achievements, LookRoom.HighScores, LookRoom.HowToPlay, LookRoom.About, LookRoom.Custom];

        menu.IsPlaceholder.Should().BeFalse();
        menu.Scene.Rooms.Keys.Should().BeEquivalentTo(rooms, "the title and every sub-screen but the Play hub have a room of their own");
        foreach (LookVariant variant in menu.Variants)
        {
            List<string> scenes = [menu.Scene.Image.For(variant), .. rooms.Select(room => menu.Scene.Rooms[room].Image.For(variant))];
            scenes.Should().OnlyHaveUniqueItems().And.OnlyContain(path => path.EndsWith(".jpg", StringComparison.Ordinal));
            foreach (string scene in scenes)
            {
                PixelSize expected = scene == menu.Scene.Rooms[LookRoom.Title].Image.For(variant) ? new PixelSize(1672, 941) : new PixelSize(1536, 1024);
                AJpegOf(scene).Should().Be(expected, "the lodge and each room ship at their authored dimensions");
            }
        }

        menu.Scene.Depth.Should().NotBeNull();
        menu.Scene.Rooms[LookRoom.Title].Depth.Should().BeNull("the title stays still, so the props stand firmly on the table");
        rooms.Skip(1).Select(room => menu.Scene.Rooms[room].Depth).Should().NotContainNulls("every room drifts gently by its depth map");

        LookTitleDefinition title = menu.Title!;
        title.Should().NotBeNull();
        title.Size.Should().Be(new PixelSize(1536, 1024));
        title.Spots.Select(spot => spot.WorldId).Should().Equal(
            "verdant-meadow", "glacier-peaks", "ember-caldera", "storm-coast", "shifting-sands", "clockwork-foundry", "arcane-library", "starfall-void", "neon-arcade", "emerald-jungle", "undersea-atlantis", "amusement-park");
        title.Creatures.Select(creature => creature.Name).Should().Equal("dragon", "sloth", "spider");
        title.Creatures.Single(creature => creature.Name == "sloth").Letter!.Text.Should().Be("B");
        title.Shadows.Keys.Should().BeEquivalentTo([LookVariant.Light, LookVariant.Dark]);
    }

    [Fact]
    public void AMissingFrame_IsNamed()
    {
        _folders.Edit("tabletop", look => look["frames"]!.AsObject().Remove("card"));

        Problems().Should().Contain("Look 'tabletop' is missing the frame 'card'.");
    }

    [Fact]
    public void AMissingImageFile_IsNamed()
    {
        _folders.Delete("casual-cafe", "frames/plaque-light.png");

        Problems().Should().Contain("Look 'casual-cafe' is missing the file 'frames/plaque-light.png' for its frame 'plaque'.");
    }

    [Fact]
    public void AFrameThatIsNotAPng_IsNamed_EvenAJpeg()
    {
        _folders.Write("tabletop", "frames/card-light.png", "<html>not a picture</html>"u8.ToArray());
        _folders.Write("tabletop", "frames/panel-light.png", File.ReadAllBytes(Path.Combine(_folders.Root, "tabletop", "scene", "scene-light.jpg")));

        Problems().Should().Contain("Look 'tabletop' has 'frames/card-light.png' as its frame 'card', which is not a PNG image.")
            .And.Contain("Look 'tabletop' has 'frames/panel-light.png' as its frame 'panel', which is not a PNG image.", "a frame needs alpha, so only scenes may be JPEG");
    }

    [Fact]
    public void ASceneThatIsNeitherAPngNorAJpeg_IsNamed()
    {
        _folders.Write("tabletop", "scene/statistics-light.jpg", "<html>not a picture</html>"u8.ToArray());

        Problems().Should().Contain("Look 'tabletop' has 'scene/statistics-light.jpg' as its statistics scene, which is not a PNG or JPEG image.");
    }

    [Fact]
    public void ATitleOnAScape_IsRefused()
    {
        _folders.Edit("casual-cafe", look => look["title"] = JsonNode.Parse(File.ReadAllText(Path.Combine(_folders.Root, "tabletop", "look.json")))!["title"]!.DeepClone());

        Problems().Should().Contain("Look 'casual-cafe' has a title, but it is a scape look; only the menu look dresses the title screen.");
    }

    [Fact]
    public void TheTitlesProblems_AreNamed_PieceByPiece_AllAtOnce()
    {
        _folders.Delete("tabletop", "title/storm-coast-prop-dark.png");
        _folders.Edit("tabletop", look =>
        {
            JsonArray spots = look["title"]!["spots"]!.AsArray();
            spots[1]!["prop"]!["box"] = new JsonArray(75, 627, 260, 260);
            spots[2]!["pin"] = new JsonArray("left", "right");
            spots[4]!["pin"] = new JsonArray("up");
            spots[5]!["motion"] = "spin";
            spots[6]!["effect"] = "title.fireworks";
            spots[7]!["world"] = "Starfall Void";
            spots[9]!["world"] = "verdant-meadow";
            look["title"]!["creatures"]![1]!["letter"]!["text"] = "BAF";
        });

        IReadOnlyList<string> problems = Problems();

        problems.Should().Contain("Look 'tabletop' is missing the file 'title/storm-coast-prop-dark.png' for its title spot 'storm-coast' prop.")
            .And.Contain(p => p.StartsWith("Look 'tabletop' has title spot 'glacier-peaks' prop art of ", StringComparison.Ordinal) && p.EndsWith(", which doesn't have its 260 x 260 box's shape.", StringComparison.Ordinal))
            .And.Contain("Look 'tabletop' pins its title spot 'ember-caldera' to two opposite edges; it can follow only one edge on each axis.")
            .And.Contain("Look 'tabletop' pins its title spot 'shifting-sands' to 'up'; an edge is left, top, right or bottom.")
            .And.Contain(p => p.StartsWith("Look 'tabletop' has a title spot 'clockwork-foundry' that moves by 'spin'; a motion is sway, shake", StringComparison.Ordinal))
            .And.Contain(p => p.StartsWith("Look 'tabletop' has a title spot 'arcane-library' that plays the effect 'title.fireworks', which does not exist", StringComparison.Ordinal))
            .And.Contain("Look 'tabletop' has a title spot for the world 'Starfall Void'; a world id is lower-case letters and digits separated by hyphens.")
            .And.Contain("Look 'tabletop' has two title spots for the world 'verdant-meadow'.")
            .And.Contain("Look 'tabletop' has a title creature 'sloth' letter 'BAF'; a tile shows one or two characters.");
    }

    [Fact]
    public void InsetsThatLeaveNoCentre_AreNamed()
    {
        _folders.Edit("tabletop", look => look["frames"]!["card"]!["insets"] = new JsonArray(400, 34, 34, 34));

        Problems().Should().ContainSingle(p => p.StartsWith("Look 'tabletop' has frame 'card' insets (400, 34, 34, 34) that leave no center in its ", StringComparison.Ordinal));
    }

    [Fact]
    public void NegativeOrFractionalInsets_AreNamed()
    {
        _folders.Edit("tabletop", look => look["frames"]!["button"]!["insets"] = new JsonArray(28, -2, 28.5, 28));

        Problems().Should().Contain("Look 'tabletop' has frame 'button' insets that are not whole, non-negative pixel counts.");
    }

    [Fact]
    public void AFramesPaddings_AreReadInImagePixels_TheNarrowOneFallingBackToTheStandard_AndAFrameWithoutHasNone()
    {
        _folders.Edit(
            "tabletop",
            look =>
            {
                look["frames"]!["card"]!["padding"] = new JsonArray(20, 24, 22, 26);
                look["frames"]!["card"]!["narrowPadding"] = new JsonArray(12, 30, 12, 30);
                look["frames"]!["panel"]!["padding"] = new JsonArray(18, 18, 18, 18);
                look["frames"]!["panel"]!.AsObject().Remove("narrowPadding");
            });

        LookDefinition menu = _folders.Load().MenuLook;

        menu.Frames[LookFrameSlot.Card].Padding.Should().Be(new LookFramePadding(new Thickness(20, 24, 22, 26), new Thickness(12, 30, 12, 30)));
        menu.Frames[LookFrameSlot.Panel].Padding.Narrow.Should().Be(new Thickness(18), "a frame without a narrow padding clears its corners the standard way");
        menu.Frames[LookFrameSlot.Button].Padding.Should().Be(default(LookFramePadding), "the tabletop's button gives no padding");
    }

    [Fact]
    public void PaddingBeyondTheInsets_OrNotInWholePixels_OrNotFourNumbers_IsNamed()
    {
        _folders.Edit(
            "tabletop",
            look =>
            {
                look["frames"]!["card"]!["padding"] = new JsonArray(20, 35, 20, 20);
                look["frames"]!["button"]!["padding"] = new JsonArray(6, -1, 6.5, 6);
                look["frames"]!["panel"]!["padding"] = new JsonArray(6, 6);
                look["frames"]!["plaque"]!["narrowPadding"] = new JsonArray(90, 6, 6, 6);
            });

        Problems().Should().Contain("Look 'tabletop' has frame 'card' padding (20, 35, 20, 20) beyond its insets (34, 34, 34, 34); a rim lies within the corners and edges.")
            .And.Contain("Look 'tabletop' has frame 'button' padding that is not whole, non-negative pixel counts.")
            .And.Contain("Look 'tabletop' needs 'padding' as 4 numbers: left, top, right and bottom in image pixels.")
            .And.Contain(p => p.StartsWith("Look 'tabletop' has frame 'plaque' narrow padding (90, 6, 6, 6) beyond its insets (", StringComparison.Ordinal));
    }

    [Fact]
    public void AMissingVariant_IsNamed()
    {
        _folders.Edit("tabletop", look => look["frames"]!["tray"]!["image"]!.AsObject().Remove("dark"));

        Problems().Should().Contain("Look 'tabletop' has no dark frame 'tray': a look with a dark variant needs every piece in it.");
    }

    [Fact]
    public void AMissingOrUnknownColourToken_IsNamed()
    {
        _folders.Edit("casual-cafe", look =>
        {
            JsonObject light = look["colors"]!["light"]!.AsObject();
            light.Remove("TextBody");
            light["TextBodyy"] = "#112233";
        });

        Problems().Should().Contain("Look 'casual-cafe' is missing the color token 'TextBody' from its light colors.")
            .And.Contain("Look 'casual-cafe' sets the unknown color token 'TextBodyy' (light).");
    }

    [Fact]
    public void ATrailColourThatIsNotAColour_OrOnlySomeOfThem_IsNamed()
    {
        _folders.Edit("casual-cafe", look => look["colors"]!["light"]!["TrailBody"] = "icy cyan");
        _folders.Edit("verdant-meadow", look => look["colors"]!["light"]!.AsObject().Remove("TrailCore"));

        Problems().Should().Contain("Look 'casual-cafe' sets the color token 'TrailBody' (light) to 'icy cyan'; a color is #RRGGBB or #AARRGGBB.")
            .And.Contain("Look 'verdant-meadow' sets only some of the trail colors in its light colors; a look sets all of TrailOutline, TrailGlow, TrailBody, TrailCore or none.");
    }

    [Fact]
    public void AnUnknownAmbientPreset_IsNamed()
    {
        _folders.Edit("tabletop", look => look["ambient"] = "ambient.fireworks");

        Problems().Should().ContainSingle(p => p.StartsWith("Look 'tabletop' names the ambient preset 'ambient.fireworks', which does not exist", StringComparison.Ordinal));
    }

    [Fact]
    public void ALookWithBothAnAmbientPresetAndParticles_OrWithNeither_IsNamed()
    {
        _folders.Edit("verdant-meadow", look => look["ambient"] = "ambient.dust-motes");
        _folders.Edit("glacier-peaks", look => look.Remove("particles"));

        Problems().Should().Contain("Look 'verdant-meadow' names an ambient preset and has particles of its own; a look has one or the other.")
            .And.Contain("Look 'glacier-peaks' needs 'ambient' (an ambient preset) or 'particles' (a particle sheet of its own).");
    }

    [Fact]
    public void AParticleSheet_ThatDoesNotDivideIntoItsGrid_IsNamed()
    {
        _folders.Edit("verdant-meadow", look => look["particles"]!["columns"] = 3);

        Problems().Should().Contain("Look 'verdant-meadow' has a 512 x 256 particle sheet, which doesn't divide into its 3 x 2 frames.");
    }

    [Fact]
    public void AParticleEmitters_ProblemsAreNamed_EmitterByEmitter()
    {
        _folders.Edit("verdant-meadow", look =>
        {
            JsonArray emitters = look["particles"]!["emitters"]!.AsArray();
            emitters[0]!["frames"] = new JsonArray();
            emitters[1]!["frames"] = new JsonArray(9, new JsonArray(1, 2, 3));
            emitters[2]!["motion"] = "spin";
            emitters[3]!["rate"] = 0;
        });

        Problems().Should().Contain("Look 'verdant-meadow' has a particle emitter 1 with no frames.")
            .And.Contain("Look 'verdant-meadow' has a particle emitter 2 frame '9', outside its sheet's 8 frames (counted from 1).")
            .And.Contain("Look 'verdant-meadow' has a particle emitter 2 frame pair of 3 frames; a pair is two frames that alternate.")
            .And.Contain("Look 'verdant-meadow' has a particle emitter 3 that moves by 'spin'; a motion is fall, rise, drift, flutter, twinkle, rain, shoot.")
            .And.Contain(p => p.StartsWith("Look 'verdant-meadow' has a particle emitter 4 rate of '0'; a rate is", StringComparison.Ordinal));
    }

    [Fact]
    public void AMissingOrMisshapenTrophyStage_IsNamed()
    {
        _folders.Edit("verdant-meadow", look => look["scene"]!["rooms"]!.AsObject().Remove("trophy"));
        _folders.Edit("casual-cafe", look => look["scene"]!["rooms"]!["trophy"]!["image"] = "frames/panel-light.png");

        Problems().Should().Contain("Look 'verdant-meadow' is a world look but has no trophy stage (a 'trophy' room scene).")
            .And.Contain("Look 'casual-cafe' has a 256 x 256 trophy scene; a scene master is 3:2.");
    }

    [Fact]
    public void AMissingOrMisshapenThumbnail_IsNamed()
    {
        _folders.Edit("verdant-meadow", look => look["scene"]!.AsObject().Remove("thumbnail"));
        _folders.Edit("casual-cafe", look => look["scene"]!["thumbnail"] = "frames/panel-light.png");

        Problems().Should().Contain("Look 'verdant-meadow' is a world look but has no thumbnail for the scape picker.")
            .And.Contain("Look 'casual-cafe' has a 256 x 256 thumbnail; a thumbnail has its scene's 3:2 shape.");
    }

    [Fact]
    public void MissingOrWrongCelebrationSettings_AreNamed()
    {
        _folders.Edit("verdant-meadow", look => look.Remove("celebration"));
        _folders.Edit("casual-cafe", look => look["celebration"] = new JsonObject { ["colourway"] = "silver", ["glow"] = 0.7 });
        _folders.Edit("glacier-peaks", look => look["celebration"]!["glow"] = 1.5);

        Problems().Should().Contain("Look 'verdant-meadow' is a world look but has no celebration settings.")
            .And.Contain("Look 'casual-cafe' has the celebration colourway 'silver'; a colourway is crimson, gold.")
            .And.Contain("Look 'glacier-peaks' has a celebration glow of '1.5'; the glow's opacity is a number from 0 to 1.");
    }

    [Fact]
    public void AnUnknownSeason_ASeasonOnAWorld_OrASeasonalDefault_IsNamed()
    {
        _folders.Edit("seasonal-carnival-lights", look => look["season"] = "halloween");
        _folders.Edit("verdant-meadow", look => look["season"] = "carnival");
        _folders.Edit("seasonal-marigold-night", look => look["defaultFor"] = new JsonArray("Casual"));

        Problems().Should().Contain("Look 'seasonal-carnival-lights' has the season 'halloween'; a season is carnival, marigoldNight.")
            .And.Contain("Look 'verdant-meadow' is a world look, so it cannot have a season; only scapes are seasonal.")
            .And.Contain("Look 'seasonal-marigold-night' is a seasonal scape, so it is no play style's default; its season decides when it is.");
    }

    [Fact]
    public void AFamilyWithoutADefaultScape_IsNamed()
    {
        _folders.Edit("daily-terrace", look => look["defaultFor"] = new JsonArray());

        Problems().Should().Contain("No scape is the default for Daily rounds.");
    }

    [Fact]
    public void ADefaultForAStyleTheScapeCannotDress_IsNamed()
    {
        _folders.Edit("casual-cafe", look => look["defaultFor"] = new JsonArray("Casual", "Tournament"));

        Problems().Should().Contain("Look 'casual-cafe' is the default Tournament scape but does not list Tournament among its styles.");
    }

    [Fact]
    public void EveryProblem_IsReportedAtOnce_InOneReadableMessage()
    {
        _folders.Edit("tabletop", look => look["frames"]!.AsObject().Remove("panel"));
        _folders.Delete("casual-cafe", "scene/depth-light.png");

        ExceptionAssertions<LookCatalogException> thrown = Load();

        // Both broken looks are named, and so is what their loss leaves the catalog without.
        IReadOnlyList<string> problems = thrown.Which.Problems;
        problems.Should().Contain("Look 'tabletop' is missing the frame 'panel'.")
            .And.Contain("Look 'casual-cafe' is missing the file 'scene/depth-light.png' for its depth map.")
            .And.Contain("The catalog has no menu look: the menus need the 'tabletop' look.");
        thrown.Which.Message.Should().StartWith($"The look catalog has {problems.Count} problems:");
        foreach (string problem in problems)
        {
            thrown.Which.Message.Should().Contain(Environment.NewLine + "- " + problem, "each problem has a line of its own");
        }
    }

    [Fact]
    public void AMissingLooksFolder_Fails()
    {
        Action act = () => new LookCatalogLoader().Load(Path.Combine(_folders.Root, "nowhere"));

        act.Should().Throw<LookCatalogException>().WithMessage("*does not exist*");
    }

    /// <inheritdoc/>
    public void Dispose() => _folders.Dispose();

    private static PixelSize AJpegOf(string path)
    {
        JpegHeader.TryRead(path, out PixelSize size).Should().BeTrue($"{path} is a JPEG");
        return size;
    }

    private ExceptionAssertions<LookCatalogException> Load()
    {
        Action act = () => _folders.Load();
        return act.Should().Throw<LookCatalogException>();
    }

    private IReadOnlyList<string> Problems() => Load().Which.Problems;
}
