// <copyright file="PcgReferenceVectorTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Random;

using AwesomeAssertions;
using Baffleword.Core.Random;
using Xunit;

/// <summary>
/// Checks <see cref="SeededRandomSource"/> against the expected outputs published with the PCG reference library.
/// </summary>
/// <remarks>
/// Source: M. E. O'Neill's PCG C library test suite, copied verbatim from
/// https://github.com/imneme/pcg-c/blob/89b7dfbc5a50e5bf272cfac29dc435e81d2080d3/test-high/expected/check-pcg32.out
/// (pcg32_srandom_r with initstate 42 and initseq 54) and
/// https://github.com/imneme/pcg-c/blob/89b7dfbc5a50e5bf272cfac29dc435e81d2080d3/test-high/expected/check-pcg32s.out
/// (pcg32s_srandom_r with initstate 42, the default stream). test-high/check-base.c in the same repository prints
/// each round. A round has six raw 32-bit outputs, then 65 coin flips (boundedrand(2), H when non-zero), 33 die
/// rolls (boundedrand(6) + 1) and a 52-card deal (for i = 52 down to 2, swap cards[boundedrand(i)] with
/// cards[i - 1]; card c prints as "A23456789TJQK"[c / 4] followed by "hcds"[c % 4]). Its "Again" line re-reads
/// the same six outputs after stepping back, so it leaves the state where the first line did.
/// </remarks>
public sealed class PcgReferenceVectorTests
{
    private const string Numbers = "A23456789TJQK";
    private const string Suits = "hcds";
    private const int CoinFlips = 65;
    private const int DieRolls = 33;
    private const int DieFaces = 6;
    private const int DeckSize = 52;

    private static readonly ReferenceRound[] _pcg32Rounds =
    [
        new(
            [0xa15c02b7, 0x7b47f409, 0xba1d3330, 0x83d2f293, 0xbfa4784b, 0xcbed606e],
            "HHTTTHTHHHTHTTTHHHHHTTTHHHTHTHTHTTHTTTHHHHHHTTTTHHTTTTTHTTTTTTTHT",
            "3 4 1 1 2 2 3 2 4 3 2 4 3 3 5 2 3 1 3 1 5 1 4 1 5 6 4 6 6 2 6 3 3",
            "Qd Ks 6d 3s 3d 4c 3h Td Kc 5c Jh Kd Jd As 4s 4h Ad Th Ac Jc 7s Qs 2s 7h Kh 2d 6c Ah 4d Qh 9h 6s 5s 2c 9c Ts 8d 9s 3c 8c Js 5d 2h 6h 7d 8s 9d 5h 8h Qc 7c Tc"),
        new(
            [0x74ab93ad, 0x1c1da000, 0x494ff896, 0x34462f2f, 0xd308a3e5, 0x0fa83bab],
            "HHHHHHHHHHTHHHTHTHTHTHTTTTHHTTTHHTHHTHTTHHTTTHHHHHHTHTTHTHTTTTTTT",
            "5 1 1 3 3 2 4 5 3 2 2 6 4 3 2 4 2 4 3 2 3 6 3 2 3 4 2 4 1 1 5 4 4",
            "7d 2s 7h Td 8s 3c 3d Js 2d Tc 4h Qs 5c 9c Th 2c Jc Qd 9d Qc 7s 3s 5s 6h 4d Jh 4c Ac 4s 5h 5d Kc 8h 8d Jd 9s Ad 6s 6c Kd 2h 3h Kh Ts Qh 9h 6d As 7c Ks Ah 8c"),
        new(
            [0x39af5f9f, 0x04196b18, 0xc3c3eb28, 0xc076c60c, 0xc693e135, 0xf8f63932],
            "HTTHHTTTTTHTTHHHTHTTHHTTHTHHTHTHTTTTHHTTTHHTHHTTHTTHHHTHHHTHTTTHT",
            "5 1 5 3 2 2 4 5 3 3 1 3 4 6 3 2 3 4 2 2 3 1 5 2 4 6 6 4 2 4 3 3 6",
            "Kd Jh Kc Qh 4d Qc 4h 9d 3c Kh Qs 8h 5c Jd 7d 8d 3h 7c 8s 3s 2h Ks 9c 9h 2c 8c Ad 7s 4s 2s 5h 6s 4c Ah 7h 5s Ac 3d 5d Qd As Tc 6h 9s 2d 6c 6d Td Jc Ts Th Js"),
        new(
            [0x55ce6851, 0x97a7726d, 0x17e10815, 0x58007d43, 0x962fb148, 0xb9bb55bd],
            "HHTHHTTTTHTHHHHHTTHHHTTTHHTHTHTHTHHTTHTHHHHHHTHHTHHTHHTTTTHHTHHTT",
            "6 6 3 2 3 4 2 6 4 2 6 3 2 3 5 5 3 4 4 6 6 2 6 5 4 4 6 1 6 1 3 6 5",
            "Qd 8h 5d 8s 8d Ts 7h Th Qs Js 7s Kc 6h 5s 4d Ac Jd 7d 7c Td 2c 6s 5h 6d 3s Kd 9s Jh Kh As Ah 9h 3c Qh 9c 2d Tc 9d 2s 3d Ks 4h Qc Ad Jc 8c 2h 3h 4s 4c 5c 6c"),
        new(
            [0xfcef7cd6, 0x1b488b5a, 0xd0daf7ea, 0x1d9a70f7, 0x241a37cf, 0x9a3857b7],
            "HHHHTHHTTHTTHHHTTTHHTHTHTTTTHTTHTHTTTHHHTHTHTTHTTHTHHTHTHHHTHTHTT",
            "5 4 1 2 6 1 3 1 5 6 3 6 2 1 4 4 5 2 1 5 6 5 6 4 4 4 5 2 6 4 3 5 6",
            "4d 9s Qc 9h As Qs 7s 4c Kd 6h 6s 2c 8c 5d 7h 5h Jc 3s 7c Jh Js Ks Tc Jd Kc Th 3h Ts Qh Ad Td 3c Ah 2d 3d 5c Ac 8s 5s 9c 2h 6c 6d Kh Qd 8d 7d 2s 8h 4h 9d 4s"),
    ];

    private static readonly ReferenceRound[] _pcg32sRounds =
    [
        new(
            [0xc2f57bd6, 0x6b07c4a9, 0x72b7b29b, 0x44215383, 0xf5af5ead, 0x68beb632],
            "THTHHHTTHHTTHTTHTHHHTHTTTHTTHTTHTTTHHTTTTTHHTTTHTTHTHHTHHHTTHTTTH",
            "4 1 3 3 6 6 5 1 3 4 4 3 2 2 5 4 1 3 3 3 1 4 6 4 6 6 1 6 1 2 3 6 6",
            "2d 5c 3h 6d Js 9c 4h Ts Qs 5d Ks 5h Ad Ac Qh Th Jd Kc Tc 7s Ah Kd 7h 3c 4d 8s 2c 3d Kh 8h Jc 6h 4c 8d Qc 7c Td 2s 3s 4s 7d Qd Jh As 6c 8c 5s 2h 6s 9d 9s 9h"),
        new(
            [0x0573afcc, 0x2cab16db, 0x6af6f55a, 0xe916bec2, 0x1ca9b4a4, 0xbb2778eb],
            "THHHTHTTTHHHTTTTTTHTTHTHTHHHTHHHTHTHTTHTTTTTHTHHTHHTTHHHHHTTTHTTH",
            "1 5 3 3 5 1 5 6 5 6 6 3 5 5 6 6 2 6 4 1 5 6 3 6 5 5 1 3 2 4 5 1 1",
            "9c Ad 5d 7d Ah 8c Th Kd 5c Js 7c Kc Kh 6c Ks Tc Td 3d 7h 2d 5s 9s 3h As 9d 8h 4s 6h Ts 2c Jh 3c 8s 4h 5h 6s Jd 8d 3s 6d 7s 4d Ac Qc 4c 2h Qh 9h Qd 2s Qs Jc"),
        new(
            [0x114306f3, 0xb9bf0d91, 0x1aed8e5e, 0x587de8b7, 0x7477c8bd, 0xd853ec9d],
            "HTHHTHHHHTHTHTTHTHTHHTHTTHHHTTTTHHTTTTTTHTHTTTHTHTTTHTHHHHTTTTTTT",
            "1 5 4 2 1 4 6 3 2 1 6 3 6 4 3 1 4 4 2 5 5 3 3 2 6 1 6 3 2 6 5 6 3",
            "Ah 8d Ad Jd 2d 3h Jh 7c Kc Ks 3d As 4s 3s 8h Qc 7d Td 6c 8c 4d 5c 9d Qh Js Ac Kd 5s 6d Ts 9h 9s 9c 2c 5h 3c 5d Th 4c 6s 7s Qd 7h 2h Tc 6h 4h 8s Qs Jc Kh 2s"),
        new(
            [0xb982cd46, 0x01cc6f94, 0x0ad658ae, 0xf6c6c97e, 0xd1b772dd, 0x0098599e],
            "HTTHTTHHHHTHTHHHTTHTHTHTTTHTHTHHTHTHTTTTHHTTHHHTHTTHHTTTHHHTTHHHH",
            "4 4 5 4 2 1 4 2 2 5 2 5 6 6 2 1 6 6 2 6 6 3 6 2 1 4 1 1 1 1 5 1 5",
            "6s Td 3h Js 7h Jh Ac Kh Th 4h 3c 6d Qs Ah 8h Kc Tc 2h 8c 2c Jd 2s Qh 4d 3d Ks 7s 9d 5d 2d 5s 5h Jc 3s 9s Qd Qc 7d 6h As 8s 4s 4c 8d 9c 6c 5c Ad 7c 9h Kd Ts"),
        new(
            [0xef3c7322, 0xa1ff2188, 0x3f564b42, 0x91c90425, 0x17711b95, 0xf43aa1f7],
            "HTTHHHTTHTTTHTHHTHTHTHHTHHTTTHTTHTHHTHTTTTTHTHTTHHHHTHTHTHHTHHTHT",
            "4 1 6 3 3 2 5 6 3 2 6 5 3 1 5 5 4 6 4 4 2 5 5 4 1 5 2 4 5 5 5 3 5",
            "6c 8d 4d Jc 9d As 9s 3c 9c Th Ks Qs 4c Js Ah Qc Ac Kd Td Qd Kh Kc Tc Jd 6s 5h 8c 8s Ad 5s 4s Ts 3h 3s 7h 7d 8h 2c 2d 5c 6h 2h 3d 7c 9h 7s 4h 2s Jh 6d Qh 5d"),
    ];

    [Fact]
    public void Pcg32_Seed42Stream54_FirstOutputsMatchReference()
    {
        SeededRandomSource source = SeededRandomSource.FromSeedAndStream(42, 54);

        TakeOutputs(source, 6).Should().Equal(
            _pcg32Rounds[0].Outputs,
            "pcg32_srandom_r(42, 54) must reproduce the published check-pcg32.out outputs");
    }

    [Fact]
    public void Pcg32s_Seed42_FirstOutputsMatchReference()
    {
        SeededRandomSource source = SeededRandomSource.FromSeed(42);

        TakeOutputs(source, 6).Should().Equal(
            _pcg32sRounds[0].Outputs,
            "FromSeed is pcg32s_srandom_r and must reproduce the published check-pcg32s.out outputs");
    }

    [Fact]
    public void Pcg32_Seed42Stream54_AllRoundsOfOutputsCoinsRollsAndCardsMatchReference()
    {
        AssertRounds(SeededRandomSource.FromSeedAndStream(42, 54), _pcg32Rounds);
    }

    [Fact]
    public void Pcg32s_Seed42_AllRoundsOfOutputsCoinsRollsAndCardsMatchReference()
    {
        AssertRounds(SeededRandomSource.FromSeed(42), _pcg32sRounds);
    }

    private static uint[] TakeOutputs(SeededRandomSource source, int count)
    {
        uint[] outputs = new uint[count];
        for (int i = 0; i < count; i++)
        {
            outputs[i] = source.NextUInt32();
        }

        return outputs;
    }

    private static void AssertRounds(SeededRandomSource source, ReferenceRound[] rounds)
    {
        for (int round = 0; round < rounds.Length; round++)
        {
            ReferenceRound expected = rounds[round];

            TakeOutputs(source, expected.Outputs.Length).Should().Equal(expected.Outputs, "round {0} raw outputs", round + 1);

            string coins = string.Concat(Enumerable.Range(0, CoinFlips).Select(_ => source.NextInt(2) != 0 ? 'H' : 'T'));
            coins.Should().Be(expected.Coins, "round {0} coin flips use NextInt(2)", round + 1);

            string rolls = string.Join(' ', Enumerable.Range(0, DieRolls).Select(_ => source.NextInt(DieFaces) + 1));
            rolls.Should().Be(expected.Rolls, "round {0} die rolls use NextInt(6)", round + 1);

            int[] deck = Enumerable.Range(0, DeckSize).ToArray();
            source.Shuffle(deck.AsSpan());
            string deal = string.Join(' ', deck.Select(card => $"{Numbers[card / Suits.Length]}{Suits[card % Suits.Length]}"));
            deal.Should().Be(expected.Cards, "round {0} deal uses the Fisher-Yates Shuffle", round + 1);
        }
    }

    private sealed record ReferenceRound(uint[] Outputs, string Coins, string Rolls, string Cards);
}
