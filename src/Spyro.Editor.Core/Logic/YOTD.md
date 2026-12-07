# Year of the Dragon's progression map (`Data/yotd.logic.json`)

Spyro: Year of the Dragon (USA Rev 1), in the format of [FORMAT.md](FORMAT.md). Every entry says where it comes from
(`evidence`); "guessed" marks what was not measured. Built from the disc (object lists of all 75 areas, the executable's
tables, the level overlays' code) and checked in a private emulator. `LogicSmoke` checks it (no problems, the original
game can be finished, every goal met, the gates below as the game asks them: `YotdFacts`).

## What opens what

- **Homeworld doorways** (25): the doorway marker (class 0x3DC; own data: level id, front-only, eggs, door flag, lock)
  compares the egg counter (0x8006C740) with its eggs. Egg doorways: Molten Crater 10, Seashell Shore 14, Mushroom
  Speedway 20, Spooky Swamp 25, Bamboo Terrace 30, Country Speedway 36, Fireworks Factory 50, Charmed Ridge 58, Honey
  Speedway 65, Haunted Tomb 70, Dino Mines 80, Harbor Speedway 90, Super Bonus Round 149. A doorway with a door flag also
  needs that flag: Molten Crater's and Seashell Shore's are set when the person standing at the doorway says the portal
  works again (Rocky; proved in the emulator), Enchanted Towers' when a spat rock hits the doodad above it, the friends'
  when Moneybags is paid.
- **Moneybags** (12 prices, table at exe 0x80066F84, 8,000 gems): Sheila 300, Sgt. Byrd 700, Bentley 1,000, Agent 9
  1,300 (their doorways), Cloud Spires' bellows 200 (its first egg), Molten Crater's thieves' gate 300, Icy Peak's rink
  500, Frozen Altars' cat hockey 800 (sub-areas), Spooky Swamp's door 500, Charmed Ridge's steps 600, Crystal Islands'
  bridge 1,000, Desert Ruins' tomb 800. Paying takes the gems in hand (0x8006C7FC), never the gems found per level. After
  the Sorceress the **Moneybags chase** in Midnight Mountain gives every payment back.
- **Vehicles to the bosses**: Sunrise Spring's balloon, Midday Garden's whirligig, Evening Lake's rocket need one person
  from each of the homeworld's four levels and its friend's level; each comes when that level's first egg (egg 0, its
  main task) is got. The first flight is ambushed: Buzz, Spike, Scorch. After the boss the flight goes on to the next
  homeworld.
- **The Sorceress**: Bianca opens a hidden portal in Midnight Mountain at 100 eggs.
- **Sparx's levels**: Zoe sends Sparx once the homeworld's boss is beaten (Bugbot Factory after the Sorceress).
- **Friends' sub-areas** in other levels (Sheila 4, Sgt. Byrd 2, Bentley 3, Agent 9 3): their signs open once the
  friend's own level's first egg is got.
- **Super Bonus Round**: 149 eggs and 15,000 gems in hand (Zoe and the doorway check both): every gem outside it, so every
  payment must have come back. The table counts 149 eggs including the Super Bonus Round's own, so the 149th before it is
  the chase's egg (Midnight Mountain bit 0x20): 150 eggs in all (guessed that the chase gives a counted egg; forced by the
  doorway's 149).

## Cutscenes

Story scenes are their own scenes on the disc (`0x8005854C(6, id 61-80)`), not the level's ground: the release scenes
(77-80) put Spyro back at the executable's return place for the friend's doorway; the ambush (63) loads the boss. What
the scenes rely on in a level is the objects that start them (the vehicle stack, the release trigger at the friend's
doorway, Bianca and her portal) and, for Rocky and the others, a person standing at the doorway. The inventory in the map
gives each a handling.

## Open (not measured)

What lies behind Spooky Swamp's door, Crystal Islands' bridge and Desert Ruins' tomb door; the Midday Garden and Evening
Lake vehicles' bosses (by analogy with the balloon, proved); the scenes 65 and 67; skill points (they gate nothing).
