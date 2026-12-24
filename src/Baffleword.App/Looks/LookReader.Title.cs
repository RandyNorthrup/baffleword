// <copyright file="LookReader.Title.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Looks;

using System.Globalization;
using System.Text.Json;
using Avalonia;

/// <summary>
/// Reads and checks a menu look's <c>title</c>: the logo, the world spots (prop and stand-in), the creatures and the
/// contact shadow, naming the look and the piece in every problem.
/// </summary>
internal sealed partial class LookReader
{
    // A sprite's art must have its box's shape within 3% (the pipeline writes it at a whole-pixel size near 1.5x).
    private const double TitleShapeTolerance = 0.03;
    private const int MaxLetterLength = 2;
    private const double MaxLetterAngle = 45;
    private const int BoxCount = 4;
    private const int PointCount = 2;

    private static readonly Dictionary<string, TitleEdges> _edges = new(StringComparer.Ordinal)
    {
        ["left"] = TitleEdges.Left,
        ["top"] = TitleEdges.Top,
        ["right"] = TitleEdges.Right,
        ["bottom"] = TitleEdges.Bottom,
    };

    private LookTitleDefinition? Title(JsonElement root, LookKind kind)
    {
        if (!root.TryGetProperty("title", out JsonElement title))
        {
            return null;
        }

        if (kind != LookKind.Menu)
        {
            Problem($"has a title, but it is a {LookNames.Of(kind)} look; only the menu look dresses the title screen.");
            return null;
        }

        if (title.ValueKind != JsonValueKind.Object)
        {
            Problem("has a title that is not an object.");
            return null;
        }

        int before = _problems.Count;
        PixelSize size = TitleSize(title);
        LookTitleItem? logo = null;
        TitleEdges logoPin = TitleEdges.None;
        if (title.TryGetProperty("logo", out JsonElement logoElement) && logoElement.ValueKind == JsonValueKind.Object)
        {
            logo = TitleItem(logoElement, "title logo", standsOnTable: false);
            logoPin = Pin(logoElement, "title logo");
        }
        else
        {
            Problem("has a title without a logo.");
        }

        List<LookTitleSpot> spots = Spots(title);
        List<LookTitleCreature> creatures = Creatures(title);
        Dictionary<LookVariant, LookTitleShadow> shadows = Shadows(title);
        return _problems.Count == before && logo is not null
            ? new LookTitleDefinition(size, logo, logoPin, spots, creatures, shadows)
            : null;
    }

    private PixelSize TitleSize(JsonElement title)
    {
        if (!title.TryGetProperty("size", out JsonElement list) || list.ValueKind != JsonValueKind.Array || list.GetArrayLength() != PointCount
            || list.EnumerateArray().Any(item => item.ValueKind != JsonValueKind.Number || !item.TryGetInt32(out int value) || value <= 0))
        {
            Problem("needs the title's 'size' as two positive whole numbers: the title scene's width and height in pixels.");
            return new PixelSize(1, 1);
        }

        return new PixelSize(list[0].GetInt32(), list[1].GetInt32());
    }

    private List<LookTitleSpot> Spots(JsonElement title)
    {
        List<LookTitleSpot> spots = [];
        if (!title.TryGetProperty("spots", out JsonElement list) || list.ValueKind != JsonValueKind.Array)
        {
            Problem("needs the title's 'spots' as a list of world spots.");
            return spots;
        }

        HashSet<string> worlds = new(StringComparer.Ordinal);
        foreach (JsonElement spot in list.EnumerateArray())
        {
            if (spot.ValueKind != JsonValueKind.Object)
            {
                Problem("has a title spot that is not an object.");
                continue;
            }

            string world = spot.TryGetProperty("world", out JsonElement id) && id.ValueKind == JsonValueKind.String ? id.GetString()! : string.Empty;
            string what = $"title spot '{world}'";
            if (!IdPattern().IsMatch(world))
            {
                Problem($"has a title spot for the world '{world}'; a world id is lower-case letters and digits separated by hyphens.");
                continue;
            }

            if (!worlds.Add(world))
            {
                Problem($"has two title spots for the world '{world}'.");
                continue;
            }

            TitleEdges pin = Pin(spot, what);
            TitleMotion? motion = Motion(spot, what);
            string? effect = Effect(spot, what);
            LookTitleItem? prop = Item(spot, "prop", $"{what} prop");
            LookTitleItem? standIn = Item(spot, "standIn", $"{what} stand-in");
            if (motion is { } moves && effect is not null && prop is not null && standIn is not null)
            {
                spots.Add(new LookTitleSpot(world, pin, moves, effect, prop, standIn));
            }
        }

        return spots;
    }

    private List<LookTitleCreature> Creatures(JsonElement title)
    {
        List<LookTitleCreature> creatures = [];
        if (!title.TryGetProperty("creatures", out JsonElement list))
        {
            return creatures;
        }

        if (list.ValueKind != JsonValueKind.Array)
        {
            Problem("has title 'creatures' that are not a list.");
            return creatures;
        }

        HashSet<string> names = new(StringComparer.Ordinal);
        foreach (JsonElement creature in list.EnumerateArray())
        {
            string name = creature.ValueKind == JsonValueKind.Object && creature.TryGetProperty("name", out JsonElement id) && id.ValueKind == JsonValueKind.String
                ? id.GetString()!
                : string.Empty;
            string what = $"title creature '{name}'";
            if (!IdPattern().IsMatch(name) || !names.Add(name))
            {
                Problem($"has a title creature named '{name}'; each creature has its own name of lower-case letters and digits separated by hyphens.");
                continue;
            }

            TitleEdges pin = Pin(creature, what);
            LookTitleItem? item = TitleItem(creature, what, standsOnTable: true);
            LookTitleLetter? letter = creature.TryGetProperty("letter", out JsonElement letterElement) ? Letter(letterElement, what) : null;
            if (item is not null)
            {
                creatures.Add(new LookTitleCreature(name, pin, item, letter));
            }
        }

        return creatures;
    }

    private LookTitleItem? Item(JsonElement owner, string property, string what)
    {
        if (!owner.TryGetProperty(property, out JsonElement item) || item.ValueKind != JsonValueKind.Object)
        {
            Problem($"has no {what}.");
            return null;
        }

        return TitleItem(item, what, standsOnTable: true);
    }

    // One sprite: its art in every variant (a PNG whose shape matches its box), its box, and, for a sprite that stands on
    // the table, its base point, footprint and draw order.
    private LookTitleItem? TitleItem(JsonElement item, string what, bool standsOnTable)
    {
        int before = _problems.Count;
        LookImageSet? image = Images(item, "image", what, out PixelSize art);
        double[]? box = Numbers(item, "box", BoxCount, "x, y, width and height in the title's pixels");
        if (box is not null && (box[2] <= 0 || box[3] <= 0))
        {
            Problem($"has a {what} box with no area.");
        }
        else if (box is not null && image is not null)
        {
            double shape = ((double)art.Width / art.Height) / (box[2] / box[3]);
            if (Math.Abs(shape - 1) > TitleShapeTolerance)
            {
                Problem(string.Create(CultureInfo.InvariantCulture, $"has {what} art of {art.Width} x {art.Height}, which doesn't have its {box[2]:0.#} x {box[3]:0.#} box's shape."));
            }
        }

        Point basePoint = default;
        double footprint = 0;
        int z = 0;
        if (standsOnTable)
        {
            double[]? point = Numbers(item, "base", PointCount, "x and y of the point where it stands, in the title's pixels");
            basePoint = point is null ? default : new Point(point[0], point[1]);
            if (item.TryGetProperty("footprint", out JsonElement width) && width.ValueKind == JsonValueKind.Number && width.GetDouble() > 0)
            {
                footprint = width.GetDouble();
            }
            else
            {
                Problem($"needs the {what}'s 'footprint' (the width it stands on, in the title's pixels) as a positive number.");
            }

            z = Integer(item, "z") ?? Missing($"needs the {what}'s 'z' (its draw order) as a whole number.");
        }

        if (_problems.Count != before || image is null || box is null)
        {
            return null;
        }

        var rect = new Rect(box[0], box[1], box[2], box[3]);
        return new LookTitleItem(image, rect, standsOnTable ? basePoint : rect.BottomLeft.WithX(rect.Center.X), footprint, z);
    }

    private TitleEdges Pin(JsonElement owner, string what)
    {
        if (!owner.TryGetProperty("pin", out JsonElement list))
        {
            return TitleEdges.None;
        }

        if (list.ValueKind != JsonValueKind.Array)
        {
            Problem($"has a {what} pin that is not a list of edges.");
            return TitleEdges.None;
        }

        TitleEdges pin = TitleEdges.None;
        foreach (JsonElement item in list.EnumerateArray())
        {
            string text = item.ValueKind == JsonValueKind.String ? item.GetString()! : item.ToString();
            if (!_edges.TryGetValue(text, out TitleEdges edge))
            {
                Problem($"pins its {what} to '{text}'; an edge is left, top, right or bottom.");
            }
            else if (pin.HasFlag(edge))
            {
                Problem($"pins its {what} to '{text}' twice.");
            }
            else
            {
                pin |= edge;
            }
        }

        if ((pin.HasFlag(TitleEdges.Left) && pin.HasFlag(TitleEdges.Right)) || (pin.HasFlag(TitleEdges.Top) && pin.HasFlag(TitleEdges.Bottom)))
        {
            Problem($"pins its {what} to two opposite edges; it can follow only one edge on each axis.");
        }

        return pin;
    }

    private TitleMotion? Motion(JsonElement spot, string what)
    {
        string? text = spot.TryGetProperty("motion", out JsonElement value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
        if (text is not null && LookNames.TryParse(text, out TitleMotion motion))
        {
            return motion;
        }

        Problem($"has a {what} that moves by '{text}'; a motion is {LookNames.List<TitleMotion>()}.");
        return null;
    }

    private string? Effect(JsonElement spot, string what)
    {
        string? text = spot.TryGetProperty("effect", out JsonElement value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
        if (text is not null && _titleEffects.Contains(text))
        {
            return text;
        }

        Problem($"has a {what} that plays the effect '{text}', which does not exist (known: {string.Join(", ", _titleEffects.Order(StringComparer.Ordinal))}).");
        return null;
    }

    private LookTitleLetter? Letter(JsonElement letter, string what)
    {
        if (letter.ValueKind != JsonValueKind.Object)
        {
            Problem($"has a {what} letter that is not an object.");
            return null;
        }

        int before = _problems.Count;
        string text = letter.TryGetProperty("text", out JsonElement value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : string.Empty;
        if (string.IsNullOrWhiteSpace(text) || text.Length > MaxLetterLength)
        {
            Problem($"has a {what} letter '{text}'; a tile shows one or two characters.");
        }

        double[]? center = Numbers(letter, "center", PointCount, "x and y of the tile face's center in the title's pixels");
        double[]? size = Numbers(letter, "size", PointCount, "the tile face's width and height in the title's pixels");
        if (size is not null && (size[0] <= 0 || size[1] <= 0))
        {
            Problem($"has a {what} letter on a tile face with no area.");
        }

        double angle = Number(letter, "angle", -MaxLetterAngle, MaxLetterAngle);
        return _problems.Count == before && center is not null && size is not null
            ? new LookTitleLetter(text, new Point(center[0], center[1]), new Size(size[0], size[1]), angle)
            : null;
    }

    private Dictionary<LookVariant, LookTitleShadow> Shadows(JsonElement title)
    {
        Dictionary<LookVariant, LookTitleShadow> shadows = [];
        if (!title.TryGetProperty("shadow", out JsonElement shadow) || shadow.ValueKind != JsonValueKind.Object)
        {
            Problem("needs the title's 'shadow' with a contact shadow for each variant.");
            return shadows;
        }

        foreach (LookVariant variant in _variants)
        {
            string name = LookNames.Of(variant);
            if (!shadow.TryGetProperty(name, out JsonElement own) || own.ValueKind != JsonValueKind.Object)
            {
                Problem($"has no {name} title shadow.");
                continue;
            }

            int before = _problems.Count;
            double[]? offset = Numbers(own, "offset", PointCount, "the shadow's offset from the base point, as shares of the footprint");
            double[]? size = Numbers(own, "size", PointCount, "the shadow's width and height, as shares of the footprint");
            double opacity = Number(own, "opacity", 0, 1);
            if (size is not null && (size[0] <= 0 || size[1] <= 0))
            {
                Problem($"has a {name} title shadow with no area.");
            }

            if (_problems.Count == before && offset is not null && size is not null)
            {
                shadows[variant] = new LookTitleShadow(new Vector(offset[0], offset[1]), new Size(size[0], size[1]), opacity);
            }
        }

        return shadows;
    }

    private int Missing(string sentence)
    {
        Problem(sentence);
        return 0;
    }
}
