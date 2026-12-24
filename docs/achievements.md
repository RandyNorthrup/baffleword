# Achievement catalog

This is the canonical list behind the badges and
`src/Baffleword.Core/Achievements/achievements.json`; a test keeps the two in
step. IDs never change once they ship.

## How badges are drawn

- **Frame:** the existing medallion style (silver rim, enamel field, white
  emblem, baked drop shadow, transparent background).
- **Tier frames:** single achievements use the standard silver-rim frame.
  Tiered sets get Bronze, Silver, Gold and Platinum frames that grow more
  ornate with each tier:
  - Bronze: plain bronze rim
  - Silver: silver rim with 2 gems
  - Gold: gold rim, 4 gems and laurel
  - Platinum: platinum rim, wings, crown and a prismatic glow
  The emblem stays identical across a set's tiers and only the frame changes.
- **Enamel color** by category: see the "Enamel" line under each heading.
- **Secret achievements** show a locked "?" badge until they're unlocked.
- **Art slug:** `ach_<id>`, plus `_b`, `_s`, `_g` or `_p` for tiers. Example:
  `ach_ice.icebreaker_g.png`.

## Modes (confirmed features)

Enamel: indigo (#4B5BD6).

| ID | Name | Unlock condition | Tier | Emblem idea |
|---|---|---|---|---|
| casual.take-your-time | Take Your Time | Finish an untimed Casual board | — | Hammock between two tiles |
| casual.full-sweep | Full Sweep | Find every word on a Casual board | — | Broom sweeping letter tiles |
| casual.unassisted | Unassisted | Finish a Casual board without hints | — | Crossed-out lightbulb |
| custom.architect | Architect | Play a Custom game | — | Blueprint with a compass |
| custom.long-haul | Long Haul | Finish a Custom round with a 10-minute timer | — | Long hourglass |
| custom.purist | Purist | Finish a 6x6 Custom round with minimum word length 5 | — | Diamond on a pedestal |
| daily.first | Daily Bread | Complete your first Daily | — | Calendar page with a sunrise |
| daily.streak | On a Roll | Daily streak of 3 / 7 / 30 / 100 days | B/S/G/P | Flame calendar |
| daily.half-board | Daily Devotion | Find 50% of the words on a Daily board | — | Calendar with a check mark |
| seeded.shared | Sharing Is Caring | Play a board from a shared code | — | Two hands passing a tile |
| numbers.first | By the Numbers | Finish a Numbers round | — | Tile showing "1·26" |
| numbers.cruncher | Number Cruncher | A 7+ letter word in Numbers mode | — | Gear crushing digits |
| cipher.codebreaker | Codebreaker | Reveal the full cipher mapping in a round | — | Open padlock with a key |
| cipher.enigma | Enigma | A 7+ letter word before 10 letters are revealed | — | Rotor cipher wheel |
| board.fresh-perspective | Fresh Perspective | Rotate the board 10 times in one round | — | Circular arrows around a grid |

## Arcade progression

Enamel: crimson (#C8323C).

| ID | Name | Unlock condition | Tier | Emblem idea |
|---|---|---|---|---|
| arcade.debut | Arcade Debut | Clear your first arcade level | — | Joystick |
| arcade.climber | Climber | Reach level 10 / 25 / 50 / 100 | B/S/G/P | Mountain flag |
| arcade.boss-rush | Gauntlet Runner | Clear Boss Rush | — | Stacked skulls with a crown |
| arcade.weekly | Weekly Warrior | Finish a Weekly Gauntlet | — | Shield with "7" |
| endless.survivor | Survivor | Endless for 3 / 5 / 10 / 20 minutes | B/S/G/P | Infinity hourglass |
| endless.high-score | Score Attack | Endless score 100k / 250k / 500k / 1M | B/S/G/P | Rocket |
| arcade.continue | Second Wind | Use a continue and then clear the level | — | Phoenix feather |

## Worlds and bosses

Enamel: the world's color.

| World (enamel) | Boss defeat | Boss, no consumables | World mastery (3★ on all levels) |
|---|---|---|---|
| Verdant Meadow (#3FAE5A) | meadow.boss: Royal Bonk | meadow.boss-pure: Barehanded Gardener | meadow.mastery: Meadow Master |
| Glacier Peaks (#5EC8E8) | glacier.boss: Dragon Thaw | glacier.boss-pure: Cold Blooded | glacier.mastery: Glacier Master |
| Ember Caldera (#E8622A) | caldera.boss: Flame Tamer | caldera.boss-pure: Fire Walker | caldera.mastery: Caldera Master |
| Storm Coast (#2E5FA8) | storm.boss: Thunderbird Down | storm.boss-pure: Eye of the Storm | storm.mastery: Storm Master |
| Shifting Sands (#D9A441) | sands.boss: Riddle Solved | sands.boss-pure: Mirage Breaker | sands.mastery: Sands Master |
| Clockwork Foundry (#9A6B3C) | foundry.boss: Gears Grind Down | foundry.boss-pure: Spanner Free | foundry.mastery: Foundry Master |
| Arcane Library (#7A4FC9) | library.boss: Spellbreaker | library.boss-pure: Unbound | library.mastery: Library Master |
| Starfall Void (#2A1B4A) | void.boss: Close Encounter | void.boss-pure: Event Horizon | void.mastery: Void Master |
| Emerald Jungle (#0F7A4A) | jungle.boss: Shadow Tamed | jungle.boss-pure: Born Wild | jungle.mastery: Jungle Master |
| Neon Arcade (#FF2BD6) | neon.boss: System Shutdown | neon.boss-pure: Hacker | neon.mastery: Neon Master |
| Undersea / Atlantis (#1FA3B8) | atlantis.boss: Ink Spilled | atlantis.boss-pure: Deep Breath | atlantis.mastery: Atlantis Master |
| Amusement Park (#E2483D) | amusement.boss: Last Laugh | amusement.boss-pure: No Tricks | amusement.mastery: Park Master |

Emblem ideas: each boss's silhouette for the defeat badge; the same
silhouette in a laurel cage for the pure variant; the world landmark for
mastery.

## Mechanics

Enamel: the element's color.

| ID | Name | Unlock condition | Tier | Enamel | Emblem idea |
|---|---|---|---|---|---|
| ice.icebreaker | Icebreaker | Thaw 25 / 100 / 500 / 2000 ice layers | B/S/G/P | cyan | Pickaxe in an ice block |
| ice.avalanche | Avalanche | Shatter 5 ice tiles with one word | — | cyan | Collapsing ice shards |
| vines.gardener | Gardener | Cut 25 / 100 / 500 / 2000 vines | B/S/G/P | leaf green | Pruning shears |
| vines.escape | Jungle Escape | Clear a level while at least 60% of the board is overgrown | — | leaf green | Machete through vines |
| bombs.squad | Bomb Squad | Defuse 10 / 50 / 250 / 1000 bombs | B/S/G/P | red-orange | Bomb with cut wire |
| bombs.close-call | Close Call | Defuse a bomb with under 1 s left | — | red-orange | Fuse spark at the last moment |
| bombs.chain | Chain Reaction | 3 bombs exploding at once | — | red-orange | Three linked blasts |
| lightning.chaser | Storm Chaser | Chain 5+ tiles in one strike | — | electric yellow | Branching bolt |
| lightning.conductor | Conductor | 25 / 100 / 500 / 2000 lightning chains | B/S/G/P | electric yellow | Lightning rod |
| water.high-dry | High and Dry | Drain the flood from its highest row | — | aqua | Drain whirlpool |
| water.deep-diver | Deep Diver | Clear a level with the flood at its highest | — | aqua | Diving helmet |
| wind.gone | Gone with the Wind | Score a word using 3 freshly flipped tiles | — | silver | Swirling gust with a tile |
| lava.firewalker | Lava Hopper | Clear a level with 6+ ash tiles on the board | — | magma | Boot over lava |
| glitch.debugger | Debugger | Debug 25 / 100 / 500 glitch tiles | B/S/G | neon magenta | Bug with a wrench |
| tv.channel-surfer | Channel Surfer | Use 25 / 100 / 500 Retro TV tiles | B/S/G | retro orange | Wood-cased TV with rabbit ears |
| tv.prime-time | Prime Time | Use a TV on a LIVE channel 10 times | — | retro orange | TV with a red LIVE dot |
| tv.tuned-in | Tuned In | Tune 10 TVs by tracing through them | — | retro orange | Antenna with signal waves |
| weather.all | Weatherproof | Survive every weather type | — | storm gray | Cloud, sun and snowflake |

## Combo, fever and scoring

Enamel: hot pink (#E83E8C).

| ID | Name | Unlock condition | Tier | Emblem idea |
|---|---|---|---|---|
| combo.multiplier | Combo King | Reach a combo of ×2 / ×2.5 / ×3 | B/S/G | Ascending chevrons |
| fever.pitch | Fever Pitch | 5 Fevers in one run | — | Thermometer bursting |
| golden.word | Golden Word | Find 1 / 10 / 50 golden words | B/S/G | Glowing scroll |
| board.lights-out | Lights Out | Light the board 1 / 10 / 50 / 250 times | B/S/G/P | Grid of glowing bulbs |
| board.perfect-cascade | Perfect Cascade | 10 words in a row with no hazard triggered | — | Waterfall of tiles |
| score.rare-letters | Rare Collector | Use Q, Z, X and J in one run | — | Four rare tiles fanned out |

## Spells

Enamel: arcane purple (#8A3FD1).

| ID | Name | Unlock condition | Tier | Emblem idea |
|---|---|---|---|---|
| spells.scholar | Apprentice / Adept / Archmage | Discover 5 / 15 / all spell-words | B/S/G | Spellbook with a rune |
| spells.elementalist | Elementalist | Cast fire, water, nature and air spells in one run | — | Four-element rune circle |
| spells.counter | Counterspell | Stop a weather event or creature with a spell | — | Shield rune |

## Creatures

Enamel: the creature's color.

| ID | Name | Unlock condition | Tier | Enamel | Emblem idea |
|---|---|---|---|---|---|
| dragon.slayer | Dragonslayer | Drive off 1 / 10 / 50 / 250 dragons | B/S/G/P | flame red | Dragon head with a crossed sword |
| dragon.fireproof | Fireproof | Survive a dragon with no tiles burned | — | flame red | Shield with flames deflecting |
| dragon.bane | Dragon's Bane | Interrupt a breath with a 7+ letter word | — | flame red | Broken flame jet |
| dragon.scales | Scale Collector | Collect 10 / 50 / 250 dragon scales | B/S/G | jade | Iridescent scale |
| panther.eagle-eye | Eagle Eye | Spot the panther before it pounces 10 times | — | midnight violet | Glowing cat eyes in the dark |
| panther.tamer | Big Cat Tamer | Drive off 1 / 10 / 50 panthers | B/S/G | midnight violet | Panther head in profile |
| monkey.business | Monkey Business | Catch 10 monkeys | — | banana yellow | Monkey swinging on a liana |
| toucan.fruit | Fruit Salad | Use 25 fruit tiles from toucans | — | tropical orange | Toucan with fruit |
| snake.charmer | Snake Charmer | Free 20 tiles from a snake's coils | — | jungle green | Coiled snake |
| ants.blockade | Ant Blockade | Stop an army-ant march | — | earth red | Ant column hitting a wall |
| jungle.idol | Idol Hands | Take a Golden Idol and outrun the boulder | — | gold | Idol with a boulder behind it |
| jungle.glyphs | Glyph Reader | Open 5 temple vaults | — | mossy stone | Carved glyph tablet |
| kraken.wrangler | Tentacle Wrangler | Free 20 tiles from the Giant Octopus's tentacles | — | deep teal | Tentacle tied in a knot |
| thief.catcher | Thief Catcher | Trip the thief 10 times | — | brown | Raccoon mask with a net |
| mole.whack | Whack-a-Mole | Bonk 10 / 50 / 250 moles | B/S/G | earth brown | Mallet over a molehill |
| spider.web-walker | Web Walker | Use 25 web bridges | — | silk gray | Web with a bridge strand |
| sloth.chill | Chill Out | 60 s total with a sloth on the board | — | moss green | Sleepy sloth on a branch |
| sloth.snack | Snack Time | Feed sloths 10 / 50 times | B/S | moss green | Sloth holding a mango |
| sloth.friend | Sloth's Best Friend | Keep one sloth for 60 s straight | — | moss green | Sloth hugging a letter tile |
| creatures.hunter | Monster Hunter | Meet every creature | — | bronze | Bestiary book with a claw mark |
| phoenix.rebirth | Rebirth | A phoenix turns 5+ ash tiles to gold | — | gold-orange | Phoenix wings |
| fairy.wish | Wish Granted | Catch a fairy | — | pink | Fairy with sparkles |

## Economy and collection

Enamel: gold (#F0C040).

| ID | Name | Unlock condition | Tier | Emblem idea |
|---|---|---|---|---|
| economy.coins | Coin Collector | Earn 1k / 10k / 100k / 1M coins | B/S/G/P | Stack of coins |
| economy.spender | Big Spender | Spend 5,000 coins in the shop | — | Shopping bag |
| economy.hoarder | Hoarder | Fill every consumable bank slot to its cap | — | Overflowing chest |
| tileopedia.collector | Collector | Discover 25% / 50% / 75% / 100% of the Tileopedia | B/S/G/P | Open book with tile pages |
| cosmetics.stylist | Stylist | Unlock 10 cosmetics | — | Paint palette with a tile |

## Secret

Enamel: onyx (#1E1E24). Hidden until unlocked.

| ID | Name | Unlock condition | Emblem idea |
|---|---|---|---|
| secret.nine-lives | Nine Lives | Survive 9 bomb explosions in one run | Cat silhouette |
| secret.pacifist | Pacifist | Beat a boss using only 3-letter words | Dove |
| secret.night-owl | Night Owl | Play a Daily between midnight and 4 AM | Owl with a moon |
| secret.dragon-word | Speak of the Devil | Spell DRAGON while a dragon is on the board | Dragon eye |
| secret.slowpoke | Slow and Steady | Spell SLOTH while a sloth is on the board | Snail-paced sloth |
| secret.couch-potato | Couch Potato | Watch a Retro TV flip 20 channels without using it | Potato on a sofa facing a TV |

## Math

| ID | Name | Unlock condition | Tier | Emblem |
|---|---|---|---|---|
| math.sum-hunter | Sum Hunter | Clear all targets on 1 / 10 / 50 Sum Hunt boards | B/S/G | Abacus |
| math.long-haul | Long Haul | Match a sum with at least six tiles | — | Winding path |
| math.equation-ace | Equation Ace | Find 20 / 100 / 500 true equations | B/S/G | Balance scales |
| math.precedence | Order of Operations | Find an equation that needs precedence to be true | — | Operators |
| math.daily-streak | Daily Math Streak | Complete 3 / 7 / 30 consecutive ranked Daily Math puzzles | B/S/G | Calendar flame |
| math.bullseye | Bullseye | Make an exact hit in ranked Daily Math | — | Arrow and target |
| math.word-worth | Word Worth | Match 10 / 50 / 250 fresh Word Sums targets | B/S/G | Book and counting beads |
| math.perfect-match | Perfect Match | Clear every Word Sums target on a 6 × 6 board | — | Grid and checkmark |

## Totals

| Category | Achievements | Badge images |
|---|---|---|
| Modes | 15 | 18 |
| Arcade progression | 7 | 16 |
| Worlds and bosses | 36 | 36 |
| Mechanics | 18 | 34 |
| Combo, fever and scoring | 6 | 13 |
| Spells | 3 | 5 |
| Creatures | 22 | 32 |
| Economy and collection | 5 | 11 |
| Secret | 6 | 6 |
| Math | 8 | 16 |
| **New total** | **126** | **187** |

Together with the existing 26 that makes 152 achievements. Each tier frame is
its own image, which is why images outnumber achievements.
