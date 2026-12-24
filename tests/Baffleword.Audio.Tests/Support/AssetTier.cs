// <copyright file="AssetTier.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Audio.Tests.Support;

/// <summary>
/// Loudness and duration tiers of the shipped audio (SOUND_PLAN section 6, MUSIC_PLAN section 6).
/// </summary>
/// <param name="Name">The tier name.</param>
/// <param name="TargetLufs">Target loudness: max 100 ms loudness for effects, integrated for music.</param>
/// <param name="IsMusic">Whether loudness is integrated (music) rather than max 100 ms (effects).</param>
/// <param name="MinDuration">The shortest allowed duration.</param>
/// <param name="MaxDuration">The longest allowed duration.</param>
internal sealed record AssetTier(string Name, double TargetLufs, bool IsMusic, TimeSpan MinDuration, TimeSpan MaxDuration)
{
    public const double LoudnessToleranceLu = 1.0;

    public const double PeakCeilingDbfs = -1.0;

    public static AssetTier Subtle { get; } = new("subtle", -23, false, TimeSpan.FromMilliseconds(10), TimeSpan.FromMilliseconds(200));

    public static AssetTier Ui { get; } = new("ui", -18, false, TimeSpan.FromMilliseconds(20), TimeSpan.FromMilliseconds(500));

    public static AssetTier Feedback { get; } = new("feedback", -15, false, TimeSpan.FromMilliseconds(40), TimeSpan.FromMilliseconds(800));

    public static AssetTier Stinger { get; } = new("stinger", -12, false, TimeSpan.FromMilliseconds(400), TimeSpan.FromMilliseconds(2000));

    public static AssetTier MusicLoop { get; } = new("music loop", -20, true, TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(300));

    public static AssetTier MusicStinger { get; } = new("music stinger", -18, true, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(15));

    public static AssetTier ArcadeFeedback { get; } = Feedback with { MaxDuration = TimeSpan.FromSeconds(4) };

    public static AssetTier ArcadeSubtle { get; } = Subtle with { MaxDuration = TimeSpan.FromSeconds(8) };

    public static AssetTier ArcadeStinger { get; } = Stinger with { MaxDuration = TimeSpan.FromSeconds(3) };
}
