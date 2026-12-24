// <copyright file="Fuzz.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Fuzzing;

using Baffleword.Core.Random;
using FsCheck;
using FsCheck.Fluent;

/// <summary>
/// Runs a check over random input. A failure names the smallest input found and the seed that repeats the run.
/// </summary>
internal static class Fuzz
{
    /// <summary>Gets every board seed, each equally likely.</summary>
    public static Gen<BoardSeed> Seeds { get; } = Gen.Choose(0, 255).ArrayOf(8).Select(bytes => new BoardSeed(BitConverter.ToUInt64([.. bytes.Select(b => (byte)b)])));

    /// <summary>Gets text of every kind: missing, empty, control characters, halves of characters, and so on.</summary>
    public static Gen<string?> AnyText { get; } = Gen.OneOf(
        ArbMap.Default.GeneratorFor<string?>(),
        Gen.Choose(char.MinValue, char.MaxValue).Select(c => (char)c).ArrayOf().Select(letters => (string?)new string(letters)));

    /// <summary>Checks many random inputs and throws for the first one that fails.</summary>
    /// <typeparam name="T">The kind of input.</typeparam>
    /// <param name="inputs">What to choose from.</param>
    /// <param name="check">Throws when an input is handled wrongly.</param>
    /// <param name="runs">How many inputs to try.</param>
    public static void Check<T>(Gen<T> inputs, Action<T> check, int runs = 1000) =>
        Prop.ForAll(inputs.ToArbitrary(), check).Check(Config.QuickThrowOnFailure.WithMaxTest(runs));

    /// <summary>Writes a code the way a player without the Shift key types it.</summary>
    /// <param name="code">The code.</param>
    /// <returns>The code in small letters.</returns>
    public static string ToLowerCase(this string code) => string.Concat(code.Select(char.ToLowerInvariant));
}
