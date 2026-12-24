// <copyright file="RoamingCreature.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>A visitor's identity, telegraph, counterplay and keepsake.</summary>
/// <param name="Id">Stable encounter and journal key.</param>
/// <param name="Name">Display name.</param>
/// <param name="Family">Shared behavior for elemental dragons and other creatures.</param>
/// <param name="Does">The effect of the visit.</param>
/// <param name="Tip">How a player responds.</param>
/// <param name="Relic">Keepsake from a successful encounter.</param>
public sealed record RoamingCreature(string Id, string Name, string Family, string Does, string Tip, string? Relic)
{
    /// <summary>Gets the full roaming roster.</summary>
    public static IReadOnlyList<RoamingCreature> All { get; } =
    [
        new("dragon", "Ember Dragon", "dragon", "The dragon lands, inhales and breathes fire across a marked line. Burning tiles turn to ash.", "Words damage it. Seven letters interrupt a breath. WATER or DOUSE puts out the fire.", "Dragon scale"),
        new("frost-dragon", "Frost Dragon", "dragon", "A frost dragon sweeps the marked line with ice.", "Damage it with words. Seven letters interrupt its inhale.", "Dragon scale"),
        new("storm-drake", "Storm Drake", "dragon", "Forked lightning charges tiles along its breath line.", "Use the marked line early. Seven letters interrupt the breath.", "Dragon scale"),
        new("bone-wyrm", "Bone Wyrm", "dragon", "The wyrm curses letters in its breath line.", "Score a seven-letter word during the inhale to stagger it.", "Dragon scale"),
        new("void-dragon", "Void Dragon", "dragon", "Starlit breath leaves black holes across the marked line.", "A long word during the inhale interrupts it. Other words still deal damage.", "Dragon scale"),
        new("mole", "Burrowing Mole", "mole", "A dirt trail swaps letters. The mole surfaces and borrows a letter, leaving a hole.", "Use a neighbor of the mound to bonk the mole and return the letter.", "Buried treasure"),
        new("panther", "Prowling Panther", "panther", "Gleaming eyes mark its next pounce. A pounce shreds that space and drains the combo.", "Trace its marked tile before the pounce, or reveal it with LIGHT or a Torch.", "Panther fang"),
        new("spider", "Bridge Spider", "spider", "The spider webs nearby tiles and spins a silk bridge between two distant spaces.", "Follow the bridge in a word. Its two marked endpoints count as touching.", "Spider silk"),
        new("sloth", "Hanging Sloth", "sloth", "This visitor slows the clock and hazards while hanging from a top-row tile.", "Feed it LEAF, FIG, MANGO or BERRY to extend the visit and collect a golden leaf.", "Golden leaf"),
        new("monkey", "Capuchin Monkey", "monkey", "The monkey reaches for a letter and tosses it across the board.", "Use its marked tile before the toss to catch it and earn coins.", "Banana bunch"),
        new("toucan", "Fruit Toucan", "toucan", "The toucan drops fruit onto three spaces. Fruit gives points and time.", "Use a marked fruit space during the visit.", "Orchard fruit"),
        new("snake", "Jade Snake", "snake", "The snake coils around three tiles. Unused coils tighten into locks.", "Trace each coiled tile before it locks.", "Snakeskin"),
        new("ants", "Leafcutter Column", "ants", "Marching ants change a letter at each step along their path.", "Build a word through the next space in the march.", null),
        new("raccoon", "Thief Raccoon", "raccoon", "A thief steals Coin and Gem tiles along its route.", "Use the thief's current space to trip it and recover double the loot.", "Stolen purse"),
        new("yeti", "Snowball Yeti", "yeti", "The yeti winds up and freezes tiles with a snowball.", "Make a word of five letters or more before it throws.", "Snow crystal"),
        new("sandworm", "Sandworm", "sandworm", "The sandworm swallows the marked column before the letters fall back.", "Use the column before the strike, or spell QUAKE to drive it off.", "Scarab shell"),
        new("golem", "Clockwork Golem", "golem", "A stomp shifts a group of letters around the marked space.", "Keep scoring words to wear down its armor.", "Clockwork cog"),
        new("bats", "Eclipse Bats", "bats", "A fluttering swarm hides a cluster of letters.", "Spell LIGHT or use a Lantern to clear the darkness.", null),
        new("ufo", "Visiting UFO", "ufo", "A beam lifts a marked letter and returns it to another space.", "Use the beamed tile before it lifts.", "Star fragment"),
        new("phoenix", "Ash Phoenix", "phoenix", "The phoenix returns ash tiles to the board as Gold.", "Use a reborn tile for its doubled score.", "Phoenix feather"),
        new("fairy", "Wish Fairy", "fairy", "The fairy hovers over a lucky space and grants a free consumable.", "Trace its marked space before it flutters away.", "Wish seed"),
        new("owl", "Lantern Owl", "owl", "The owl reveals hidden letters while it watches the board.", "Trace a revealed space while the owl is visiting.", "Owl plume"),
    ];

    /// <summary>Finds a roster entry by id.</summary>
    /// <param name="id">Encounter identifier.</param>
    /// <returns>The matching visitor.</returns>
    public static RoamingCreature? Find(string? id) => All.FirstOrDefault(creature => creature.Id == id);
}
