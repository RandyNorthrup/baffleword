// <copyright file="GameSetupFuzzTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Fuzzing;

using AwesomeAssertions;
using Baffleword.Core.Models;
using Baffleword.Core.Setup;
using FsCheck;
using FsCheck.Fluent;
using Xunit;

/// <summary>The saved setup of the last round, read when the game starts, whatever happened to it on the disk.</summary>
public sealed class GameSetupFuzzTests
{
    private static readonly string[] _values =
    [
        "null", "true", "false", "0", "1", "2", "3", "4", "-1", "2.5", "180", "240", "300", "1e308", "1e400", "99999999999999999999", "[]", "{}",
        "\"\"", "\"Standard\"", "\"BigBoard\"", "\"SuperBoard\"", "\"0\"", "\"tournament\"", "\"casual\"", "\"custom\"", "\"daily\"", "\"practice\"",
        "\"none\"", "\"seeded\"", "\"numbers\"", "\"cipher\"", "\"0000000000000\"", "\"2026-12-24\"", "\"9999-12-31\"", "\"\\uD800\"", "\"\\u0000\"",
    ];

    private static readonly Gen<string?> _documents =
        from version in Gen.Frequency((8, Gen.Choose(1, 3).Select(v => v.ToString(System.Globalization.CultureInfo.InvariantCulture))), (1, Gen.Elements(_values)))
        from board in Usually("\"Standard\"", "\"BigBoard\"", "\"SuperBoard\"")
        from style in Usually([.. Enum.GetValues<PlayStyle>().Select(s => $"\"{GameSetup.FormatPlayStyleKey(s)}\"")])
        from variants in Usually([.. new[] { GameVariants.None, GameVariants.Seeded, GameVariants.Numbers, GameVariants.Cipher }.Select(v => $"\"{GameSetup.FormatVariantsKey(v)}\"")])
        from seed in Usually("null", "\"0000000000000\"")
        from timer in Usually("null", "180", "240")
        from length in Usually("3", "4")
        from hints in Usually("true", "false")
        from date in Usually("null", "\"2026-12-24\"")
        select (string?)$$"""{"version":{{version}},"board":{{board}},"style":{{style}},"variants":{{variants}},"seed":{{seed}},"timerSeconds":{{timer}},"minimumWordLength":{{length}},"hints":{{hints}},"date":{{date}}}""";

    [Fact]
    public void AnySavedText_IsRefusedOrReadsBackTheSame()
    {
        int accepted = 0;
        Gen<string?> saved = Gen.OneOf(Fuzz.AnyText, _documents, _documents);
        Fuzz.Check(
            saved,
            text =>
            {
                if (GameSetupJson.TryParse(text, out GameSetup? setup))
                {
                    accepted++;
                    GameSetupJson.TryParse(GameSetupJson.ToJson(setup), out GameSetup? again).Should().BeTrue();
                    again.Should().Be(setup);
                }
            },
            runs: 5000);
        accepted.Should().BePositive("a check that never sees a good setup proves little");
    }

    [Fact]
    public void ASavedSetupWithHalfACharacterInIt_IsRefused() =>
        GameSetupJson.TryParse(GameSetupJson.ToJson(GameSetup.Casual(GameMode.Standard)).Replace("Standard", "\\uD800", StringComparison.Ordinal), out _).Should().BeFalse();

    private static Gen<string> Usually(params string[] good) => Gen.Frequency((8, Gen.Elements(good)), (1, Gen.Elements(_values)));
}
