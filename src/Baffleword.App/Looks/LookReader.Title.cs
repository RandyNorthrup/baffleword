// <copyright file="LookReader.Title.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Looks;

using System.Text.Json;

/// <content>
/// Reads and checks a menu look's <c>title</c>: the illustrated wordmark in each theme variant.
/// </content>
internal sealed partial class LookReader
{
    private LookImageSet? TitleLogo(JsonElement root, LookKind kind)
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

        return Images(title, "logo", "title logo", out _);
    }
}
