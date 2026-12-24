// <copyright file="LookProblemTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.Looks;

using System.Text.Json.Nodes;
using AwesomeAssertions;
using Baffleword.App.Looks;
using Xunit;

/// <summary>
/// What an artist reads when a look.json is wrong: every mistake is named with the look and the piece, whatever it is
/// (text where an object belongs, a number out of range, a path outside the look's folder), and none of them stops the
/// game with anything but the catalog's own message.
/// </summary>
public sealed class LookProblemTests : IDisposable
{
    private readonly LookFolders _folders = new();

    [Fact]
    public void ALookFolderWithoutAReadableLookJson_IsNamed()
    {
        _folders.Delete("tabletop", LookCatalogLoader.FileName);
        _folders.Write("casual-cafe", LookCatalogLoader.FileName, "{ \"schema\": 1,\n \"id\": }"u8.ToArray());
        _folders.Write("daily-terrace", LookCatalogLoader.FileName, "[1, 2, 3]"u8.ToArray());
        _folders.Edit("tournament-hall", look => look["schema"] = 2);

        Problems().Should().Contain("Look 'tabletop' has no look.json.")
            .And.Contain(p => p.StartsWith("Look 'casual-cafe' has a look.json that is not valid JSON (line 2): ", StringComparison.Ordinal))
            .And.Contain("Look 'daily-terrace' has a look.json whose root is not an object.")
            .And.Contain("Look 'tournament-hall' is look.json format 2; this game reads format 1.");
    }

    [Fact]
    public void AnUnusableIdNameOrKind_IsNamed()
    {
        _folders.Edit("tabletop", look => look["id"] = "Table Top");
        _folders.Edit("casual-cafe", look => look["id"] = "casual-bistro");
        _folders.Edit("daily-terrace", look => look["name"] = " ");
        _folders.Edit("tournament-hall", look => look["kind"] = "poster");

        Problems().Should().Contain("Look 'tabletop' has the id 'Table Top'; an id is lower-case letters and digits separated by hyphens.")
            .And.Contain("Look 'casual-cafe' has the id 'casual-bistro' but lives in the folder 'casual-cafe'; they must match.")
            .And.Contain("Look 'daily-terrace' needs 'name' as text.")
            .And.Contain("Look 'tournament-hall' has the kind 'poster'; it must be one of menu, world, scape.");
    }

    [Fact]
    public void WrongVariantsAndPlayStyles_AreNamed()
    {
        _folders.Edit("tabletop", look =>
        {
            look["variants"] = new JsonArray("light", "light", "dusk", 7);
            look["styles"] = new JsonArray("Casual");
        });
        _folders.Edit("casual-cafe", look =>
        {
            look["variants"] = "light";
            look["styles"] = new JsonArray();
            look["defaultFor"] = "Casual";
        });
        _folders.Edit("daily-terrace", look => look["styles"] = new JsonArray("Daily", "Daily", "Weekly", 3));

        Problems().Should().Contain("Look 'tabletop' lists the variant 'light' twice.")
            .And.Contain("Look 'tabletop' lists the variant 'dusk'; a variant is light, dark.")
            .And.Contain("Look 'tabletop' lists the variant '7'; a variant is light, dark.")
            .And.Contain("Look 'tabletop' is a menu look, so it cannot list play styles; only scapes are picked per style.")
            .And.Contain("Look 'casual-cafe' must list its theme variants: one or both of light, dark.")
            .And.Contain(p => p.StartsWith("Look 'casual-cafe' is a scape but lists no play styles that may pick it", StringComparison.Ordinal))
            .And.Contain("Look 'casual-cafe' has a 'defaultFor' that is not a list.")
            .And.Contain(p => p.StartsWith("Look 'daily-terrace' lists 'Weekly' in 'styles'", StringComparison.Ordinal))
            .And.Contain(p => p.StartsWith("Look 'daily-terrace' lists '3' in 'styles'", StringComparison.Ordinal));
    }

    [Fact]
    public void AWrongScene_IsNamed()
    {
        _folders.Edit("tabletop", look => look["scene"] = "scene.jpg");
        _folders.Edit("casual-cafe", look =>
        {
            look["scene"]!["image"] = "frames/panel-light.png";
            look["scene"]!["rooms"] = new JsonArray("trophy");
        });
        _folders.Edit("daily-terrace", look =>
        {
            look["scene"]!["depth"] = "frames/panel-light.png";
            look["scene"]!["rooms"]!["cellar"] = new JsonObject();
            look["scene"]!["rooms"]!["trophy"]!["depth"] = "frames/panel-light.png";
        });
        _folders.Edit("tournament-hall", look => look["scene"]!["rooms"]!["trophy"] = "scene/trophy-light.jpg");

        Problems().Should().Contain("Look 'tabletop' has no scene.")
            .And.Contain("Look 'casual-cafe' has a 256 x 256 scene; a scene master is 3:2.")
            .And.Contain("Look 'casual-cafe' has scene rooms that are not an object of room names.")
            .And.Contain("Look 'casual-cafe' is a scape look but has no trophy stage (a 'trophy' room scene).")
            .And.Contain("Look 'daily-terrace' has a 256 x 256 depth map for the scene, which is 1536 x 1024: the shapes must match.")
            .And.Contain("Look 'daily-terrace' has a 256 x 256 depth map for the trophy scene, which is 1536 x 1024: the shapes must match.")
            .And.Contain(p => p.StartsWith("Look 'daily-terrace' has a scene for the room 'cellar'; a room is one of ", StringComparison.Ordinal))
            .And.Contain("Look 'tournament-hall' has a trophy scene that is not an object.");
    }

    [Fact]
    public void ALayoutOutsideTheScene_IsNamed()
    {
        _folders.Edit("tabletop", look =>
        {
            look["scene"]!["safeArea"] = new JsonArray(0.5, 0.1, 0.8, 0.5);
            look["scene"]!["contentArea"] = new JsonArray(1.5, 0.5);
            look["scene"]!["parallax"] = 0.9;
            look["scene"]!["vignette"] = "soft";
        });
        _folders.Edit("casual-cafe", look =>
        {
            look["scene"]!["safeArea"] = new JsonArray(0.1, 0.1, 0, 0.5);
            look["scene"]!["contentArea"] = new JsonArray(0.5, 0);
        });
        _folders.Edit("daily-terrace", look =>
        {
            look["scene"]!["safeArea"] = new JsonArray(0.1, 0.6, 0.5, 0.5);
            look["scene"]!["contentArea"] = new JsonArray(0.5, "half");
        });
        _folders.Edit("tournament-hall", look => look["scene"]!["safeArea"] = new JsonArray(-0.1, 0.1, 0.5, 0.5));

        const string OutsideTheScene = "has a safe area that does not fit inside the scene.";
        Problems().Should().Contain($"Look 'tabletop' {OutsideTheScene}")
            .And.Contain($"Look 'casual-cafe' {OutsideTheScene}")
            .And.Contain($"Look 'daily-terrace' {OutsideTheScene}")
            .And.Contain($"Look 'tournament-hall' {OutsideTheScene}")
            .And.Contain("Look 'tabletop' has a content area outside the screen; its width and height are fractions of the screen.")
            .And.Contain("Look 'casual-cafe' has a content area outside the screen; its width and height are fractions of the screen.")
            .And.Contain("Look 'daily-terrace' needs 'contentArea' as 2 numbers: width and height as fractions of the screen.")
            .And.Contain("Look 'tabletop' has 'parallax' 0.9; it must be from 0 to 0.03.")
            .And.Contain("Look 'tabletop' needs 'vignette' as a number from 0 to 1.");
    }

    [Fact]
    public void AWrongTintOrColourTable_IsNamed_AndNoTintIsNoProblem()
    {
        _folders.Edit("tabletop", look =>
        {
            look["scene"]!["tint"]!.AsObject().Remove("dark");
            look["scene"]!["tint"]!["light"] = "sepia";
            look["colors"]!.AsObject().Remove("dark");
            look["colors"]!["dusk"] = new JsonObject();
        });
        _folders.Edit("casual-cafe", look => look["colors"] = "warm");
        _folders.Edit("daily-terrace", look => look["scene"]!.AsObject().Remove("tint"));

        IReadOnlyList<string> problems = Problems();

        problems.Should().Contain("Look 'tabletop' has no dark scene tint.")
            .And.Contain("Look 'tabletop' has the scene tint 'sepia'; a color is #RRGGBB or #AARRGGBB.")
            .And.Contain("Look 'tabletop' has a dark variant but no dark colors.")
            .And.Contain("Look 'tabletop' has colors for 'dusk', which is not a theme variant (light, dark).")
            .And.Contain("Look 'casual-cafe' has no colors.");
        problems.Should().NotContain(p => p.StartsWith("Look 'daily-terrace'", StringComparison.Ordinal), "a scene without a tint is shown as painted");
    }

    [Fact]
    public void AWrongFrame_IsNamed()
    {
        _folders.Edit("tabletop", look =>
        {
            JsonObject frames = look["frames"]!.AsObject();
            frames["banner"] = new JsonObject();
            frames["card"] = "frames/card-light.png";
            frames["panel"]!["scale"] = 9;
            frames["plaque"]!["edges"] = "mirror";
            frames["tray"]!["center"] = 4;
            frames["button"]!["states"] = new JsonArray("pressed");
            frames["buttonPrimary"]!["states"]!["sleeping"] = "frames/card-light.png";
            frames["buttonPrimary"]!["states"]!["pressed"] = "frames/panel-light.png";
            frames["listPanel"]!["insets"] = "wide";
        });
        _folders.Edit("casual-cafe", look => look["frames"] = "all of them");

        Problems().Should().Contain(p => p.StartsWith("Look 'tabletop' has a frame 'banner' that no screen uses; the frames are ", StringComparison.Ordinal))
            .And.Contain("Look 'tabletop' has a frame 'card' that is not an object.")
            .And.Contain("Look 'tabletop' has a frame 'panel' drawn at 9x; frames are drawn at 1x to 4x.")
            .And.Contain("Look 'tabletop' has a frame 'plaque' that fills its edges by 'mirror'; a fill is stretch, tile.")
            .And.Contain("Look 'tabletop' has a frame 'tray' that fills its center by '4'; a fill is stretch, tile.")
            .And.Contain("Look 'tabletop' has frame 'button' states that are not an object of state names.")
            .And.Contain(p => p.StartsWith("Look 'tabletop' has frame 'buttonPrimary' art for the state 'sleeping'; a state is one of ", StringComparison.Ordinal))
            .And.Contain(p => p.StartsWith("Look 'tabletop' has frame 'buttonPrimary' pressed art of ", StringComparison.Ordinal) && p.Contains("state art must match the frame's", StringComparison.Ordinal))
            .And.Contain("Look 'tabletop' needs 'insets' as 4 numbers: left, top, right and bottom in image pixels.")
            .And.Contain("Look 'casual-cafe' has no frames.");
    }

    [Fact]
    public void ImagesOutsideTheFolder_OfTwoSizes_OrForAnUnlistedVariant_AreNamed()
    {
        _folders.Edit("tabletop", look =>
        {
            JsonObject frames = look["frames"]!.AsObject();
            frames["card"]!["image"] = new JsonObject { ["light"] = "../casual-cafe/frames/card-light.png", ["dark"] = " " };
            frames["panel"]!["image"] = new JsonObject { ["light"] = Path.Combine(_folders.Root, "tabletop", "frames", "panel-light.png"), ["dark"] = 5 };
            frames["tray"]!["image"]!["dark"] = "frames/button-light.png";
            frames["plaque"]!.AsObject().Remove("image");
        });
        _folders.Edit("casual-cafe", look => look["frames"]!["card"]!["image"] = new JsonObject { ["light"] = "frames/card-light.png", ["dark"] = "frames/card-light.png" });

        Problems().Should().Contain("Look 'tabletop' points its frame 'card' at '../casual-cafe/frames/card-light.png'; images are paths inside the look's folder.")
            .And.Contain("Look 'tabletop' points its frame 'card' at ' '; images are paths inside the look's folder.")
            .And.Contain(p => p.StartsWith("Look 'tabletop' points its frame 'panel' at '", StringComparison.Ordinal))
            .And.Contain("Look 'tabletop' has no dark frame 'panel': a look with a dark variant needs every piece in it.")
            .And.Contain(p => p.StartsWith("Look 'tabletop' has frame 'tray' images of different sizes (", StringComparison.Ordinal))
            .And.Contain("Look 'tabletop' has no frame 'plaque'.")
            .And.Contain("Look 'casual-cafe' has frame 'card' art for 'dark', which is not one of the look's variants.");
    }

    [Fact]
    public void WrongParticlesOrCelebration_AreNamed()
    {
        _folders.Edit("casual-cafe", look =>
        {
            look["particles"] = "snow";
            look["celebration"] = "loud";
        });
        _folders.Edit("daily-terrace", look =>
        {
            look["particles"]!["columns"] = 40;
            look["particles"]!["emitters"] = new JsonArray();
            look["celebration"] = new JsonObject();
        });
        _folders.Edit("tournament-hall", look =>
        {
            JsonObject emitter = look["particles"]!["emitters"]![0]!.DeepClone().AsObject();
            JsonObject Variation(string key, JsonNode? value)
            {
                JsonObject copy = emitter.DeepClone().AsObject();
                copy[key] = value;
                return copy;
            }

            look["particles"]!["emitters"] = new JsonArray(
                "drifting",
                Variation("size", new JsonArray(0.05, 0.01)),
                Variation("size", new JsonArray(0.01, "big")),
                Variation("region", new JsonArray(0.5, 0, 0.8, 1)),
                Variation("region", new JsonArray(0, 0, 1)),
                Variation("angle", 720),
                Variation("angle", "down"),
                Variation("rate", "often"),
                Variation("frames", new JsonArray("first")));
        });

        const string Region = "region that doesn't fit inside the scene (x, y, width and height as fractions of it).";
        Problems().Should().Contain("Look 'casual-cafe' has particles that are not an object.")
            .And.Contain("Look 'casual-cafe' has celebration settings that are not an object.")
            .And.Contain("Look 'daily-terrace' needs its particle sheet's 'columns' and 'rows' as whole numbers from 1 to 16.")
            .And.Contain("Look 'daily-terrace' needs its particle 'emitters' as a list of at least one emitter.")
            .And.Contain("Look 'daily-terrace' has the celebration colourway ''; a colourway is crimson, gold.")
            .And.Contain("Look 'daily-terrace' has a celebration glow of ''; the glow's opacity is a number from 0 to 1.")
            .And.Contain("Look 'tournament-hall' has a particle emitter 1 that is not an object.")
            .And.Contain(p => p.StartsWith("Look 'tournament-hall' has a particle emitter 2 size that isn't two numbers", StringComparison.Ordinal))
            .And.Contain(p => p.StartsWith("Look 'tournament-hall' has a particle emitter 3 size that isn't two numbers", StringComparison.Ordinal))
            .And.Contain($"Look 'tournament-hall' has a particle emitter 4 {Region}")
            .And.Contain($"Look 'tournament-hall' has a particle emitter 5 {Region}")
            .And.Contain(p => p.StartsWith("Look 'tournament-hall' has a particle emitter 6 angle of '720'", StringComparison.Ordinal))
            .And.Contain(p => p.StartsWith("Look 'tournament-hall' has a particle emitter 7 angle of 'down'", StringComparison.Ordinal))
            .And.Contain(p => p.StartsWith("Look 'tournament-hall' has a particle emitter 8 rate of 'often'", StringComparison.Ordinal))
            .And.Contain(p => p.StartsWith("Look 'tournament-hall' has a particle emitter 9 frame 'first'", StringComparison.Ordinal));
    }

    [Fact]
    public void ReadingOneLook_ReturnsIt_OrNamesItsProblems()
    {
        LookCatalogLoader loader = new();

        loader.ReadLook(Path.Combine(_folders.Root, "casual-cafe")).Id.Should().Be("casual-cafe");

        _folders.Edit("casual-cafe", look => look["name"] = 12);
        Action act = () => loader.ReadLook(Path.Combine(_folders.Root, "casual-cafe"));
        act.Should().Throw<LookCatalogException>().Which.Problems.Should().Equal("Look 'casual-cafe' needs 'name' as text.");
    }

    [Fact]
    public void TwoDefaultsForOneStyle_ALostMenuLook_AndAStyleWithoutScapes_AreNamed()
    {
        _folders.Edit("casual-cabin", look => look["defaultFor"] = new JsonArray("Casual"));
        _folders.Edit("daily-terrace", look =>
        {
            look["styles"] = new JsonArray("Casual");
            look["defaultFor"] = new JsonArray();
        });

        Problems().Should().Contain("Casual rounds have 2 default scapes ('casual-cabin', 'casual-cafe'); there must be exactly one.")
            .And.Contain("No scape can be picked for Daily rounds.");
    }

    /// <inheritdoc/>
    public void Dispose() => _folders.Dispose();

    private IReadOnlyList<string> Problems()
    {
        Action act = () => _folders.Load();
        return act.Should().Throw<LookCatalogException>().Which.Problems;
    }
}
