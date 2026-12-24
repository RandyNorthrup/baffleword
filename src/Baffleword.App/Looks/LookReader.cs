// <copyright file="LookReader.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Looks;

using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Media;
using Baffleword.Fx;
using Baffleword.Fx.Scenes;

/// <summary>
/// Reads one look.json and checks it against the look's folder, adding a clear sentence to the problem list for every
/// fault it finds instead of stopping at the first.
/// </summary>
internal sealed partial class LookReader
{
    // A 3:2 master within 1%, and a depth map whose shape matches its scene within 2%.
    private const double MasterAspect = 1.5;
    private const double MasterAspectTolerance = 0.015;
    private const double DepthAspectTolerance = 0.02;
    private const double FractionSlack = 1e-6;
    private const int MaxScale = 4;
    private const int InsetCount = 4;
    private const int SafeAreaCount = 4;
    private const int ContentAreaCount = 2;

    private static readonly JsonDocumentOptions _json = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
    private static readonly char[] _pathSeparators = ['/', '\\'];

    private readonly string _folder;
    private readonly IReadOnlySet<string> _ambientPresets;
    private readonly IReadOnlySet<string> _titleEffects;
    private readonly List<string> _problems;
    private readonly string _label;
    private List<LookVariant> _variants = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="LookReader"/> class.
    /// </summary>
    /// <param name="folder">The look's folder.</param>
    /// <param name="ambientPresets">The ambient presets a look may name.</param>
    /// <param name="titleEffects">The effects presets a title prop may name.</param>
    /// <param name="problems">Receives every problem found.</param>
    public LookReader(string folder, IReadOnlySet<string> ambientPresets, IReadOnlySet<string> titleEffects, List<string> problems)
    {
        _folder = Path.GetFullPath(folder);
        _ambientPresets = ambientPresets;
        _titleEffects = titleEffects;
        _problems = problems;
        _label = $"Look '{Path.GetFileName(_folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))}'";
    }

    /// <summary>
    /// Reads the look.
    /// </summary>
    /// <returns>The look, or <see langword="null"/> when it has a problem (each one is in the problem list).</returns>
    public LookDefinition? Read()
    {
        int before = _problems.Count;
        string file = Path.Combine(_folder, LookCatalogLoader.FileName);
        if (!File.Exists(file))
        {
            Problem($"has no {LookCatalogLoader.FileName}.");
            return null;
        }

        JsonDocument document;
        try
        {
            using FileStream stream = File.OpenRead(file);
            document = JsonDocument.Parse(stream, _json);
        }
        catch (JsonException ex)
        {
            Problem($"has a {LookCatalogLoader.FileName} that is not valid JSON (line {(ex.LineNumber ?? 0) + 1}): {ex.Message}");
            return null;
        }
        catch (IOException ex)
        {
            Problem($"has a {LookCatalogLoader.FileName} that cannot be read: {ex.Message}");
            return null;
        }

        using (document)
        {
            LookDefinition? look = Read(document.RootElement);
            return _problems.Count == before ? look : null;
        }
    }

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$", RegexOptions.CultureInvariant)]
    private static partial Regex IdPattern();

    [GeneratedRegex("^#([0-9A-Fa-f]{6}|[0-9A-Fa-f]{8})$", RegexOptions.CultureInvariant)]
    private static partial Regex ColorPattern();

    private static bool IsFraction(double value) => value >= -FractionSlack && value <= 1 + FractionSlack;

    private static int? Integer(JsonElement owner, string property) =>
        owner.TryGetProperty(property, out JsonElement value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int number) ? number : null;

    private static Color? ParseColor(string text) => ColorPattern().IsMatch(text) && Color.TryParse(text, out Color color) ? color : null;

    // A world or a scape dresses a whole round, its results and its trophy stage, so it has every piece of a look.
    private static bool IsCompleteLook(LookKind kind) => kind is LookKind.World or LookKind.Scape;

    private static bool IsMasterShape(PixelSize size) => size.Height > 0 && Math.Abs(((double)size.Width / size.Height) - MasterAspect) <= MasterAspectTolerance;

    // Whether look.json lists a room's scene at all (a listed room with a broken image is named by Rooms).
    private static bool ListsRoom(JsonElement scene, LookRoom room) =>
        scene.TryGetProperty("rooms", out JsonElement rooms) && rooms.ValueKind == JsonValueKind.Object && rooms.TryGetProperty(LookNames.Of(room), out _);

    private LookDefinition? Read(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            Problem($"has a {LookCatalogLoader.FileName} whose root is not an object.");
            return null;
        }

        int schema = Integer(root, "schema") ?? 0;
        if (schema != LookCatalogLoader.SchemaVersion)
        {
            Problem($"is look.json format {schema}; this game reads format {LookCatalogLoader.SchemaVersion}.");
            return null;
        }

        string id = Text(root, "id") ?? string.Empty;
        string folderName = Path.GetFileName(_folder);
        if (!IdPattern().IsMatch(id))
        {
            Problem($"has the id '{id}'; an id is lower-case letters and digits separated by hyphens.");
        }
        else if (!string.Equals(id, folderName, StringComparison.Ordinal))
        {
            Problem($"has the id '{id}' but lives in the folder '{folderName}'; they must match.");
        }

        string name = Text(root, "name") ?? string.Empty;
        LookKind kind = Kind(root);
        _variants = Variants(root);
        (IReadOnlyList<ScapeFamily> styles, IReadOnlyList<ScapeFamily> defaults) = Styles(root, kind);
        bool hasParticles = root.TryGetProperty("particles", out _);
        LookParticles? particles = Particles(root);
        string? ambient = Ambient(root, hasParticles);
        LookSceneDefinition? scene = Scene(root, kind);
        Dictionary<LookFrameSlot, LookFrameDefinition> frames = Frames(root);
        Dictionary<LookVariant, IReadOnlyDictionary<string, Color>> colors = Colors(root);
        LookTitleDefinition? title = Title(root, kind);
        LookCelebration? celebration = Celebration(root, kind);
        LookSeason? season = Season(root, kind, defaults);
        bool placeholder = root.TryGetProperty("placeholder", out JsonElement flag) && flag.ValueKind == JsonValueKind.True;
        if (scene is null || _variants.Count == 0 || string.IsNullOrWhiteSpace(name) || (string.IsNullOrWhiteSpace(ambient) && particles is null))
        {
            return null;
        }

        return new LookDefinition(id, name, kind, placeholder, styles, defaults, _variants, ambient, scene, frames, colors, _folder, title, particles, celebration, season);
    }

    private LookKind Kind(JsonElement root)
    {
        string? kind = Text(root, "kind");
        if (kind is not null && LookNames.TryParse(kind, out LookKind parsed))
        {
            return parsed;
        }

        if (kind is not null)
        {
            Problem($"has the kind '{kind}'; it must be one of {LookNames.List<LookKind>()}.");
        }

        return LookKind.Scape;
    }

    private List<LookVariant> Variants(JsonElement root)
    {
        List<LookVariant> variants = [];
        if (!root.TryGetProperty("variants", out JsonElement list) || list.ValueKind != JsonValueKind.Array || list.GetArrayLength() == 0)
        {
            Problem($"must list its theme variants: one or both of {LookNames.List<LookVariant>()}.");
            return variants;
        }

        foreach (JsonElement item in list.EnumerateArray())
        {
            string text = item.ValueKind == JsonValueKind.String ? item.GetString()! : item.ToString();
            if (!LookNames.TryParse(text, out LookVariant variant))
            {
                Problem($"lists the variant '{text}'; a variant is {LookNames.List<LookVariant>()}.");
            }
            else if (variants.Contains(variant))
            {
                Problem($"lists the variant '{text}' twice.");
            }
            else
            {
                variants.Add(variant);
            }
        }

        variants.Sort();
        return variants;
    }

    private (IReadOnlyList<ScapeFamily> Styles, IReadOnlyList<ScapeFamily> Defaults) Styles(JsonElement root, LookKind kind)
    {
        List<ScapeFamily> styles = Families(root, "styles");
        List<ScapeFamily> defaults = Families(root, "defaultFor");
        if (kind == LookKind.Scape && styles.Count == 0)
        {
            Problem($"is a scape but lists no play styles that may pick it ({LookNames.List<ScapeFamily>()}).");
        }
        else if (kind != LookKind.Scape && (styles.Count > 0 || defaults.Count > 0))
        {
            Problem($"is a {LookNames.Of(kind)} look, so it cannot list play styles; only scapes are picked per style.");
        }

        foreach (ScapeFamily family in defaults.Where(family => !styles.Contains(family)))
        {
            Problem($"is the default {LookNames.Of(family)} scape but does not list {LookNames.Of(family)} among its styles.");
        }

        return (styles, defaults);
    }

    // A seasonal scape names its season; the game knows the season's window. Its season, not 'defaultFor', makes it a
    // default, and only scapes are seasonal.
    private LookSeason? Season(JsonElement root, LookKind kind, IReadOnlyList<ScapeFamily> defaults)
    {
        if (!root.TryGetProperty("season", out JsonElement value))
        {
            return null;
        }

        string text = value.ValueKind == JsonValueKind.String ? value.GetString()! : value.ToString();
        if (kind != LookKind.Scape)
        {
            Problem($"is a {LookNames.Of(kind)} look, so it cannot have a season; only scapes are seasonal.");
            return null;
        }

        if (!LookNames.TryParse(text, out LookSeason season))
        {
            Problem($"has the season '{text}'; a season is {LookNames.List<LookSeason>()}.");
            return null;
        }

        if (defaults.Count > 0)
        {
            Problem("is a seasonal scape, so it is no play style's default; its season decides when it is.");
        }

        return season;
    }

    private List<ScapeFamily> Families(JsonElement root, string property)
    {
        List<ScapeFamily> families = [];
        if (!root.TryGetProperty(property, out JsonElement list))
        {
            return families;
        }

        if (list.ValueKind != JsonValueKind.Array)
        {
            Problem($"has a '{property}' that is not a list.");
            return families;
        }

        foreach (JsonElement item in list.EnumerateArray())
        {
            string text = item.ValueKind == JsonValueKind.String ? item.GetString()! : item.ToString();
            if (!LookNames.TryParse(text, out ScapeFamily family))
            {
                Problem($"lists '{text}' in '{property}'; a play style with a scape is one of {LookNames.List<ScapeFamily>()}.");
            }
            else if (!families.Contains(family))
            {
                families.Add(family);
            }
        }

        return families;
    }

    // A look names an ambient preset, or brings particles of its own; never both, never neither.
    private string? Ambient(JsonElement root, bool hasParticles)
    {
        bool named = root.TryGetProperty("ambient", out _);
        if (hasParticles)
        {
            if (named)
            {
                Problem("names an ambient preset and has particles of its own; a look has one or the other.");
            }

            return null;
        }

        if (!named)
        {
            Problem("needs 'ambient' (an ambient preset) or 'particles' (a particle sheet of its own).");
            return null;
        }

        string? ambient = Text(root, "ambient");
        if (ambient is not null && !_ambientPresets.Contains(ambient))
        {
            Problem($"names the ambient preset '{ambient}', which does not exist (known: {string.Join(", ", _ambientPresets.Order(StringComparer.Ordinal))}).");
        }

        return ambient;
    }

    private LookSceneDefinition? Scene(JsonElement root, LookKind kind)
    {
        if (!root.TryGetProperty("scene", out JsonElement scene) || scene.ValueKind != JsonValueKind.Object)
        {
            Problem("has no scene.");
            return null;
        }

        LookImageSet? image = Images(scene, "image", "scene image", out PixelSize imageSize, allowJpeg: true);
        if (image is not null && !IsMasterShape(imageSize))
        {
            Problem(string.Create(CultureInfo.InvariantCulture, $"has a {imageSize.Width} x {imageSize.Height} scene; a scene master is 3:2."));
        }

        LookImageSet? depth = null;
        if (scene.TryGetProperty("depth", out _))
        {
            depth = Images(scene, "depth", "depth map", out PixelSize depthSize);
            CheckDepthShape(depth, depthSize, imageSize, "the scene");
        }

        Dictionary<LookRoom, (LookImageSet Image, LookImageSet? Depth)> rooms = Rooms(scene);
        if (IsCompleteLook(kind) && !ListsRoom(scene, LookRoom.Trophy))
        {
            Problem($"is a {LookNames.Of(kind)} look but has no trophy stage (a '{LookNames.Of(LookRoom.Trophy)}' room scene).");
        }

        LookImageSet? thumbnail = Thumbnail(scene, kind);
        SceneLayout? layout = Layout(scene);
        Dictionary<LookVariant, Color> tint = Tint(scene);
        return image is null || layout is null ? null : new LookSceneDefinition(image, depth, rooms, layout, tint, thumbnail);
    }

    // The scape picker's small copy of the scene: the scene's 3:2 shape, PNG or JPEG. Worlds and scapes need one.
    private LookImageSet? Thumbnail(JsonElement scene, LookKind kind)
    {
        if (!scene.TryGetProperty("thumbnail", out _))
        {
            if (IsCompleteLook(kind))
            {
                Problem($"is a {LookNames.Of(kind)} look but has no thumbnail for the scape picker.");
            }

            return null;
        }

        LookImageSet? thumbnail = Images(scene, "thumbnail", "thumbnail", out PixelSize size, allowJpeg: true);
        if (thumbnail is not null && !IsMasterShape(size))
        {
            Problem(string.Create(CultureInfo.InvariantCulture, $"has a {size.Width} x {size.Height} thumbnail; a thumbnail has its scene's 3:2 shape."));
        }

        return thumbnail;
    }

    // How the look shows the celebration set: { "colourway": "crimson" | "gold", "glow": 0 to 1 }. Worlds and scapes
    // need it; the menu look has no results of its own.
    private LookCelebration? Celebration(JsonElement root, LookKind kind)
    {
        if (!root.TryGetProperty("celebration", out JsonElement value))
        {
            if (IsCompleteLook(kind))
            {
                Problem($"is a {LookNames.Of(kind)} look but has no celebration settings.");
            }

            return null;
        }

        if (value.ValueKind != JsonValueKind.Object)
        {
            Problem("has celebration settings that are not an object.");
            return null;
        }

        string colourwayText = value.TryGetProperty("colourway", out JsonElement colourwayValue) ? colourwayValue.ToString() : string.Empty;
        bool known = LookNames.TryParse(colourwayText, out CelebrationColourway colourway);
        if (!known)
        {
            Problem($"has the celebration colourway '{colourwayText}'; a colourway is {LookNames.List<CelebrationColourway>()}.");
        }

        string glowText = value.TryGetProperty("glow", out JsonElement glowValue) ? glowValue.ToString() : string.Empty;
        double opacity = glowValue.ValueKind == JsonValueKind.Number ? glowValue.GetDouble() : double.NaN;
        if (double.IsNaN(opacity) || opacity < 0 || opacity > 1)
        {
            Problem($"has a celebration glow of '{glowText}'; the glow's opacity is a number from 0 to 1.");
            return null;
        }

        return known ? new LookCelebration(colourway, opacity) : null;
    }

    private void CheckDepthShape(LookImageSet? depth, PixelSize depthSize, PixelSize imageSize, string what)
    {
        if (depth is null || imageSize.Width == 0 || depthSize.Width == 0)
        {
            return;
        }

        double imageAspect = (double)imageSize.Width / imageSize.Height;
        double depthAspect = (double)depthSize.Width / depthSize.Height;
        if (Math.Abs(depthAspect - imageAspect) > DepthAspectTolerance * imageAspect)
        {
            Problem(string.Create(CultureInfo.InvariantCulture, $"has a {depthSize.Width} x {depthSize.Height} depth map for {what}, which is {imageSize.Width} x {imageSize.Height}: the shapes must match."));
        }
    }

    private Dictionary<LookRoom, (LookImageSet Image, LookImageSet? Depth)> Rooms(JsonElement scene)
    {
        Dictionary<LookRoom, (LookImageSet Image, LookImageSet? Depth)> rooms = [];
        if (!scene.TryGetProperty("rooms", out JsonElement list))
        {
            return rooms;
        }

        if (list.ValueKind != JsonValueKind.Object)
        {
            Problem("has scene rooms that are not an object of room names.");
            return rooms;
        }

        foreach (JsonProperty entry in list.EnumerateObject())
        {
            if (!LookNames.TryParse(entry.Name, out LookRoom room))
            {
                Problem($"has a scene for the room '{entry.Name}'; a room is one of {LookNames.List<LookRoom>()}.");
                continue;
            }

            LookImageSet? image = Images(entry.Value, "image", $"{entry.Name} scene", out PixelSize size, allowJpeg: true);
            bool widescreenTitle = room == LookRoom.Title && size.Height > 0 && Math.Abs((size.Width / (double)size.Height) - (16d / 9)) < 0.02;
            if (image is not null && !IsMasterShape(size) && !widescreenTitle)
            {
                Problem(string.Create(CultureInfo.InvariantCulture, $"has a {size.Width} x {size.Height} {entry.Name} scene; a scene master is 3:2."));
            }

            LookImageSet? depth = null;
            if (entry.Value.TryGetProperty("depth", out _))
            {
                depth = Images(entry.Value, "depth", $"{entry.Name} depth map", out PixelSize depthSize);
                CheckDepthShape(depth, depthSize, size, $"the {entry.Name} scene");
            }

            if (image is not null)
            {
                rooms[room] = (image, depth);
            }
        }

        return rooms;
    }

    private SceneLayout? Layout(JsonElement scene)
    {
        double[]? safe = Numbers(scene, "safeArea", SafeAreaCount, "x, y, width and height as fractions of the scene");
        double[]? content = Numbers(scene, "contentArea", ContentAreaCount, "width and height as fractions of the screen");
        double parallax = Number(scene, "parallax", 0, SceneLayout.MaxParallax);
        double depthOfField = Number(scene, "depthOfField", 0, 1);
        double vignette = Number(scene, "vignette", 0, 1);
        bool ok = true;
        if (safe is not null && (!safe.All(IsFraction) || safe[2] <= 0 || safe[3] <= 0 || safe[0] + safe[2] > 1 + FractionSlack || safe[1] + safe[3] > 1 + FractionSlack))
        {
            Problem("has a safe area that does not fit inside the scene.");
            ok = false;
        }

        if (content is not null && !content.All(value => value > 0 && value <= 1 + FractionSlack))
        {
            Problem("has a content area outside the screen; its width and height are fractions of the screen.");
            ok = false;
        }

        if (safe is null || content is null || !ok)
        {
            return null;
        }

        return new SceneLayout(
            new FxRect((float)safe[0], (float)safe[1], (float)safe[2], (float)safe[3]),
            (float)content[0],
            (float)content[1],
            (float)parallax,
            (float)depthOfField,
            (float)vignette);
    }

    private Dictionary<LookVariant, Color> Tint(JsonElement scene)
    {
        Dictionary<LookVariant, Color> tint = [];
        if (!scene.TryGetProperty("tint", out JsonElement value))
        {
            foreach (LookVariant variant in _variants)
            {
                tint[variant] = Avalonia.Media.Colors.Transparent;
            }

            return tint;
        }

        foreach (LookVariant variant in _variants)
        {
            string? text = value.ValueKind switch
            {
                JsonValueKind.String => value.GetString(),
                JsonValueKind.Object when value.TryGetProperty(LookNames.Of(variant), out JsonElement own) && own.ValueKind == JsonValueKind.String => own.GetString(),
                _ => null,
            };
            if (text is null)
            {
                Problem($"has no {LookNames.Of(variant)} scene tint.");
            }
            else if (ParseColor(text) is { } color)
            {
                tint[variant] = color;
            }
            else
            {
                Problem($"has the scene tint '{text}'; a color is #RRGGBB or #AARRGGBB.");
            }
        }

        return tint;
    }

    private Dictionary<LookFrameSlot, LookFrameDefinition> Frames(JsonElement root)
    {
        Dictionary<LookFrameSlot, LookFrameDefinition> frames = [];
        if (!root.TryGetProperty("frames", out JsonElement list) || list.ValueKind != JsonValueKind.Object)
        {
            Problem("has no frames.");
            return frames;
        }

        foreach (JsonProperty entry in list.EnumerateObject())
        {
            if (!LookNames.TryParse(entry.Name, out LookFrameSlot slot))
            {
                Problem($"has a frame '{entry.Name}' that no screen uses; the frames are {LookNames.List<LookFrameSlot>()}.");
                continue;
            }

            if (Frame(slot, entry.Value) is { } frame)
            {
                frames[slot] = frame;
            }
        }

        foreach (LookFrameSlot slot in Enum.GetValues<LookFrameSlot>().Where(slot => !list.TryGetProperty(LookNames.Of(slot), out _)))
        {
            Problem($"is missing the frame '{LookNames.Of(slot)}'.");
        }

        return frames;
    }

    private LookFrameDefinition? Frame(LookFrameSlot slot, JsonElement frame)
    {
        string what = $"frame '{LookNames.Of(slot)}'";
        if (frame.ValueKind != JsonValueKind.Object)
        {
            Problem($"has a {what} that is not an object.");
            return null;
        }

        LookImageSet? image = Images(frame, "image", what, out PixelSize size);
        int scale = Integer(frame, "scale") ?? 1;
        if (scale < 1 || scale > MaxScale)
        {
            Problem($"has a {what} drawn at {scale}x; frames are drawn at 1x to {MaxScale}x.");
        }

        double[]? insets = Numbers(frame, "insets", InsetCount, "left, top, right and bottom in image pixels");
        Thickness thickness = default;
        if (insets is not null)
        {
            if (insets.Any(value => value < 0 || Math.Abs(value - Math.Round(value)) > FractionSlack))
            {
                Problem($"has {what} insets that are not whole, non-negative pixel counts.");
            }
            else if (image is not null && (insets[0] + insets[2] >= size.Width || insets[1] + insets[3] >= size.Height))
            {
                Problem(string.Create(CultureInfo.InvariantCulture, $"has {what} insets ({insets[0]}, {insets[1]}, {insets[2]}, {insets[3]}) that leave no center in its {size.Width} x {size.Height} image."));
            }

            thickness = new Thickness(insets[0], insets[1], insets[2], insets[3]);
        }

        Thickness padding = insets is null ? default : Padding(frame, what, insets, "padding", default);
        Thickness narrowPadding = insets is null ? default : Padding(frame, what, insets, "narrowPadding", padding);
        FrameFill edges = Fill(frame, "edges", what);
        FrameFill center = Fill(frame, "center", what);
        Dictionary<FrameStateImage, LookImageSet> states = States(frame, what, size);
        return image is null || insets is null ? null : new LookFrameDefinition(slot, image, states, size, thickness, new LookFramePadding(padding, narrowPadding), scale, edges, center);
    }

    // A frame's optional padding ("padding", or "narrowPadding" for a frame drawn narrow): how far its rim and corner
    // ornaments reach in, as whole image pixels, each within its inset (the rim is part of the 9-slice's corners and
    // edges). A frame without it has the fallback.
    private Thickness Padding(JsonElement frame, string what, double[] insets, string property, Thickness fallback)
    {
        if (!frame.TryGetProperty(property, out _))
        {
            return fallback;
        }

        string name = property == "narrowPadding" ? "narrow padding" : "padding";
        double[]? padding = Numbers(frame, property, InsetCount, "left, top, right and bottom in image pixels");
        if (padding is null)
        {
            return fallback;
        }

        if (padding.Any(value => value < 0 || Math.Abs(value - Math.Round(value)) > FractionSlack))
        {
            Problem($"has {what} {name} that is not whole, non-negative pixel counts.");
            return fallback;
        }

        if (Enumerable.Range(0, InsetCount).Any(side => padding[side] > insets[side]))
        {
            Problem(string.Create(CultureInfo.InvariantCulture, $"has {what} {name} ({padding[0]}, {padding[1]}, {padding[2]}, {padding[3]}) beyond its insets ({insets[0]}, {insets[1]}, {insets[2]}, {insets[3]}); a rim lies within the corners and edges."));
            return fallback;
        }

        return new Thickness(padding[0], padding[1], padding[2], padding[3]);
    }

    private FrameFill Fill(JsonElement frame, string property, string what)
    {
        string? text = frame.TryGetProperty(property, out JsonElement value) ? value.GetString() : null;
        if (text is null)
        {
            return FrameFill.Stretch;
        }

        if (LookNames.TryParse(text, out FrameFill fill))
        {
            return fill;
        }

        Problem($"has a {what} that fills its {property} by '{text}'; a fill is {LookNames.List<FrameFill>()}.");
        return FrameFill.Stretch;
    }

    private Dictionary<FrameStateImage, LookImageSet> States(JsonElement frame, string what, PixelSize size)
    {
        Dictionary<FrameStateImage, LookImageSet> states = [];
        if (!frame.TryGetProperty("states", out JsonElement list))
        {
            return states;
        }

        if (list.ValueKind != JsonValueKind.Object)
        {
            Problem($"has {what} states that are not an object of state names.");
            return states;
        }

        foreach (JsonProperty entry in list.EnumerateObject())
        {
            if (!LookNames.TryParse(entry.Name, out FrameStateImage state))
            {
                Problem($"has {what} art for the state '{entry.Name}'; a state is one of {LookNames.List<FrameStateImage>()}.");
                continue;
            }

            LookImageSet? image = ImageSet(entry.Value, $"{what} {entry.Name} art", out PixelSize stateSize);
            if (image is null)
            {
                continue;
            }

            if (size.Width > 0 && stateSize != size)
            {
                Problem(string.Create(CultureInfo.InvariantCulture, $"has {what} {entry.Name} art of {stateSize.Width} x {stateSize.Height}; state art must match the frame's {size.Width} x {size.Height}."));
            }

            states[state] = image;
        }

        return states;
    }

    private Dictionary<LookVariant, IReadOnlyDictionary<string, Color>> Colors(JsonElement root)
    {
        Dictionary<LookVariant, IReadOnlyDictionary<string, Color>> colors = [];
        if (!root.TryGetProperty("colors", out JsonElement list) || list.ValueKind != JsonValueKind.Object)
        {
            Problem("has no colors.");
            return colors;
        }

        foreach (JsonProperty entry in list.EnumerateObject().Where(entry => !LookNames.TryParse(entry.Name, out LookVariant _)))
        {
            Problem($"has colors for '{entry.Name}', which is not a theme variant ({LookNames.List<LookVariant>()}).");
        }

        foreach (LookVariant variant in _variants)
        {
            string variantName = LookNames.Of(variant);
            if (!list.TryGetProperty(variantName, out JsonElement tokens) || tokens.ValueKind != JsonValueKind.Object)
            {
                Problem($"has a {variantName} variant but no {variantName} colors.");
                continue;
            }

            Dictionary<string, Color> values = new(StringComparer.Ordinal);
            foreach (JsonProperty token in tokens.EnumerateObject())
            {
                string? text = token.Value.ValueKind == JsonValueKind.String ? token.Value.GetString() : null;
                if (!LookColorTokens.Known.Contains(token.Name))
                {
                    Problem($"sets the unknown color token '{token.Name}' ({variantName}).");
                }
                else if (text is null || ParseColor(text) is not { } color)
                {
                    Problem($"sets the color token '{token.Name}' ({variantName}) to '{token.Value}'; a color is #RRGGBB or #AARRGGBB.");
                }
                else
                {
                    values[token.Name] = color;
                }
            }

            foreach (string missing in LookColorTokens.Required.Where(token => !tokens.TryGetProperty(token, out _)))
            {
                Problem($"is missing the color token '{missing}' from its {variantName} colors.");
            }

            int trail = LookColorTokens.Trail.Count(token => tokens.TryGetProperty(token, out _));
            if (trail > 0 && trail < LookColorTokens.Trail.Count)
            {
                Problem($"sets only some of the trail colors in its {variantName} colors; a look sets all of {string.Join(", ", LookColorTokens.Trail)} or none.");
            }

            colors[variant] = values;
        }

        return colors;
    }

    private LookImageSet? Images(JsonElement owner, string property, string what, out PixelSize size, bool allowJpeg = false)
    {
        size = default;
        if (!owner.TryGetProperty(property, out JsonElement value))
        {
            Problem($"has no {what}.");
            return null;
        }

        return ImageSet(value, what, out size, allowJpeg);
    }

    // A piece of art in every variant, each a PNG (or a JPEG where allowed: scene paintings are opaque) of one size.
    private LookImageSet? ImageSet(JsonElement value, string what, out PixelSize size, bool allowJpeg = false)
    {
        size = default;
        Dictionary<LookVariant, string> paths = [];
        bool ok = true;
        foreach (LookVariant variant in _variants)
        {
            string? relative = value.ValueKind switch
            {
                JsonValueKind.String => value.GetString(),
                JsonValueKind.Object when value.TryGetProperty(LookNames.Of(variant), out JsonElement own) && own.ValueKind == JsonValueKind.String => own.GetString(),
                _ => null,
            };
            if (relative is null)
            {
                Problem($"has no {LookNames.Of(variant)} {what}: a look with a {LookNames.Of(variant)} variant needs every piece in it.");
                ok = false;
                continue;
            }

            if (Resolve(relative, what) is not { } path || !TryImageSize(path, relative, what, allowJpeg, out PixelSize found))
            {
                ok = false;
                continue;
            }

            if (size != default && found != size)
            {
                Problem(string.Create(CultureInfo.InvariantCulture, $"has {what} images of different sizes ({size.Width} x {size.Height} and {found.Width} x {found.Height}); every variant of a piece is the same size."));
                ok = false;
            }

            size = found;
            paths[variant] = path;
        }

        if (value.ValueKind == JsonValueKind.Object)
        {
            foreach (JsonProperty extra in value.EnumerateObject().Where(entry => !LookNames.TryParse(entry.Name, out LookVariant variant) || !_variants.Contains(variant)))
            {
                Problem($"has {what} art for '{extra.Name}', which is not one of the look's variants.");
                ok = false;
            }
        }

        return ok && paths.Count > 0 ? new LookImageSet(paths) : null;
    }

    private string? Resolve(string relative, string what)
    {
        if (string.IsNullOrWhiteSpace(relative) || Path.IsPathRooted(relative)
            || relative.Split(_pathSeparators).Any(part => part is ".." or "."))
        {
            Problem($"points its {what} at '{relative}'; images are paths inside the look's folder.");
            return null;
        }

        string path = Path.GetFullPath(Path.Combine(_folder, relative));
        if (!File.Exists(path))
        {
            Problem($"is missing the file '{relative}' for its {what}.");
            return null;
        }

        return path;
    }

    private bool TryImageSize(string path, string relative, string what, bool allowJpeg, out PixelSize size)
    {
        try
        {
            if (PngHeader.TryRead(path, out size) || (allowJpeg && JpegHeader.TryRead(path, out size)))
            {
                return true;
            }
        }
        catch (IOException ex)
        {
            Problem($"cannot read '{relative}' ({what}): {ex.Message}");
            size = default;
            return false;
        }

        Problem($"has '{relative}' as its {what}, which is not a {(allowJpeg ? "PNG or JPEG" : "PNG")} image.");
        return false;
    }

    private double[]? Numbers(JsonElement owner, string property, int count, string meaning)
    {
        if (!owner.TryGetProperty(property, out JsonElement list) || list.ValueKind != JsonValueKind.Array || list.GetArrayLength() != count
            || list.EnumerateArray().Any(item => item.ValueKind != JsonValueKind.Number))
        {
            Problem($"needs '{property}' as {count} numbers: {meaning}.");
            return null;
        }

        return [.. list.EnumerateArray().Select(item => item.GetDouble())];
    }

    private double Number(JsonElement owner, string property, double minimum, double maximum)
    {
        if (!owner.TryGetProperty(property, out JsonElement value) || value.ValueKind != JsonValueKind.Number)
        {
            Problem(string.Create(CultureInfo.InvariantCulture, $"needs '{property}' as a number from {minimum} to {maximum}."));
            return minimum;
        }

        double number = value.GetDouble();
        if (number < minimum || number > maximum)
        {
            Problem(string.Create(CultureInfo.InvariantCulture, $"has '{property}' {number}; it must be from {minimum} to {maximum}."));
            return Math.Clamp(number, minimum, maximum);
        }

        return number;
    }

    private string? Text(JsonElement owner, string property)
    {
        if (owner.TryGetProperty(property, out JsonElement value) && value.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(value.GetString()))
        {
            return value.GetString();
        }

        Problem($"needs '{property}' as text.");
        return null;
    }

    private void Problem(string sentence) => _problems.Add($"{_label} {sentence}");
}
