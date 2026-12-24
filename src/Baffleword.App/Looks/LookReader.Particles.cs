// <copyright file="LookReader.Particles.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Looks;

using System.Globalization;
using System.Text.Json;
using Avalonia;
using Baffleword.Fx;
using Baffleword.Fx.Engine;

/// <summary>
/// Reads and checks a look's own <c>particles</c>: its sheet (a PNG in every variant that divides into its grid) and
/// its emitters (frames on the sheet, a motion, a rate, a size, and optionally a region and an angle), naming the look
/// and the piece in every problem.
/// </summary>
internal sealed partial class LookReader
{
    private const int MaxSheetGrid = 16;
    private const int SizeCount = 2;
    private const int RegionCount = 4;
    private const int PairCount = 2;
    private const double MaxAngle = 360;

    private static double[]? EmitterNumbers(JsonElement owner, string property, int count) =>
        owner.TryGetProperty(property, out JsonElement list) && list.ValueKind == JsonValueKind.Array && list.GetArrayLength() == count
            && list.EnumerateArray().All(value => value.ValueKind == JsonValueKind.Number)
            ? [.. list.EnumerateArray().Select(value => value.GetDouble())]
            : null;

    private LookParticles? Particles(JsonElement root)
    {
        if (!root.TryGetProperty("particles", out JsonElement particles))
        {
            return null;
        }

        if (particles.ValueKind != JsonValueKind.Object)
        {
            Problem("has particles that are not an object.");
            return null;
        }

        int before = _problems.Count;
        LookImageSet? image = Images(particles, "image", "particle sheet", out PixelSize size);
        int columns = Integer(particles, "columns") ?? 0;
        int rows = Integer(particles, "rows") ?? 0;
        if (columns < 1 || rows < 1 || columns > MaxSheetGrid || rows > MaxSheetGrid)
        {
            Problem($"needs its particle sheet's 'columns' and 'rows' as whole numbers from 1 to {MaxSheetGrid}.");
        }
        else if (image is not null && (size.Width % columns != 0 || size.Height % rows != 0))
        {
            Problem(string.Create(CultureInfo.InvariantCulture, $"has a {size.Width} x {size.Height} particle sheet, which doesn't divide into its {columns} x {rows} frames."));
        }

        List<LookParticleEmitter> emitters = Emitters(particles, Math.Max(0, columns) * Math.Max(0, rows));
        return image is null || _problems.Count != before ? null : new LookParticles(image, columns, rows, emitters);
    }

    private List<LookParticleEmitter> Emitters(JsonElement particles, int frameCount)
    {
        List<LookParticleEmitter> emitters = [];
        if (!particles.TryGetProperty("emitters", out JsonElement list) || list.ValueKind != JsonValueKind.Array || list.GetArrayLength() == 0)
        {
            Problem("needs its particle 'emitters' as a list of at least one emitter.");
            return emitters;
        }

        int index = 0;
        foreach (JsonElement item in list.EnumerateArray())
        {
            index++;
            if (Emitter(item, string.Create(CultureInfo.InvariantCulture, $"particle emitter {index}"), frameCount) is { } emitter)
            {
                emitters.Add(emitter);
            }
        }

        return emitters;
    }

    private LookParticleEmitter? Emitter(JsonElement item, string what, int frameCount)
    {
        if (item.ValueKind != JsonValueKind.Object)
        {
            Problem($"has a {what} that is not an object.");
            return null;
        }

        int before = _problems.Count;
        List<LookParticleFrame> frames = SheetFrames(item, what, frameCount);
        string motionText = item.TryGetProperty("motion", out JsonElement motionValue) ? motionValue.ToString() : string.Empty;
        if (!LookNames.TryParse(motionText, out FxParticleMotion motion))
        {
            Problem($"has a {what} that moves by '{motionText}'; a motion is {LookNames.List<FxParticleMotion>()}.");
        }

        double rate = item.TryGetProperty("rate", out JsonElement rateValue) && rateValue.ValueKind == JsonValueKind.Number ? rateValue.GetDouble() : double.NaN;
        if (double.IsNaN(rate) || rate <= 0 || rate > SheetAmbient.MaxRate)
        {
            Problem(string.Create(CultureInfo.InvariantCulture, $"has a {what} rate of '{(item.TryGetProperty("rate", out JsonElement shown) ? shown.ToString() : string.Empty)}'; a rate is a number of particles a second per megapixel, above 0 and at most {SheetAmbient.MaxRate}."));
        }

        double[]? size = EmitterNumbers(item, "size", SizeCount);
        if (size is null || size[0] <= 0 || size[1] < size[0] || size[1] > SheetAmbient.MaxSize)
        {
            Problem(string.Create(CultureInfo.InvariantCulture, $"has a {what} size that isn't two numbers from above 0 to {SheetAmbient.MaxSize}, the smaller first (shares of its region's shorter edge)."));
        }

        FxRect region = new(0f, 0f, 1f, 1f);
        if (item.TryGetProperty("region", out _))
        {
            double[]? box = EmitterNumbers(item, "region", RegionCount);
            if (box is null || !box.All(IsFraction) || box[2] <= 0 || box[3] <= 0 || box[0] + box[2] > 1 + FractionSlack || box[1] + box[3] > 1 + FractionSlack)
            {
                Problem($"has a {what} region that doesn't fit inside the scene (x, y, width and height as fractions of it).");
            }
            else
            {
                region = new FxRect((float)box[0], (float)box[1], (float)box[2], (float)box[3]);
            }
        }

        float? angle = null;
        if (item.TryGetProperty("angle", out JsonElement angleValue))
        {
            if (angleValue.ValueKind != JsonValueKind.Number || Math.Abs(angleValue.GetDouble()) > MaxAngle)
            {
                Problem(string.Create(CultureInfo.InvariantCulture, $"has a {what} angle of '{angleValue}'; an angle is degrees from -{MaxAngle} to {MaxAngle} (0 is right, 90 is down)."));
            }
            else
            {
                angle = (float)angleValue.GetDouble();
            }
        }

        return _problems.Count != before || size is null
            ? null
            : new LookParticleEmitter(frames, motion, (float)rate, new FxRange((float)size[0], (float)size[1]), region, angle);
    }

    // An emitter's frames, counted from 1: each a frame, or a pair [a, b] of frames that alternate (a flap or a tumble).
    private List<LookParticleFrame> SheetFrames(JsonElement item, string what, int frameCount)
    {
        List<LookParticleFrame> frames = [];
        if (!item.TryGetProperty("frames", out JsonElement list) || list.ValueKind != JsonValueKind.Array || list.GetArrayLength() == 0)
        {
            Problem($"has a {what} with no frames.");
            return frames;
        }

        foreach (JsonElement entry in list.EnumerateArray())
        {
            if (entry.ValueKind == JsonValueKind.Array)
            {
                if (entry.GetArrayLength() != PairCount)
                {
                    Problem(string.Create(CultureInfo.InvariantCulture, $"has a {what} frame pair of {entry.GetArrayLength()} frames; a pair is two frames that alternate."));
                    continue;
                }

                int? first = SheetFrame(entry[0], what, frameCount);
                int? second = SheetFrame(entry[1], what, frameCount);
                if (first is { } a && second is { } b)
                {
                    frames.Add(new LookParticleFrame(a, b));
                }
            }
            else if (SheetFrame(entry, what, frameCount) is { } frame)
            {
                frames.Add(new LookParticleFrame(frame, null));
            }
        }

        return frames;
    }

    private int? SheetFrame(JsonElement value, string what, int frameCount)
    {
        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int frame) && frame >= 1 && frame <= frameCount)
        {
            return frame;
        }

        Problem(string.Create(CultureInfo.InvariantCulture, $"has a {what} frame '{value}', outside its sheet's {frameCount} frames (counted from 1)."));
        return null;
    }
}
