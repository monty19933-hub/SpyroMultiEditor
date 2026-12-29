# Spyro Multi-Editor 2.1.2 — supported scope and limitations

- The route checker uses collision and collectible data to estimate what Spyro can reach. Test scripted missions,
  enemy encounters, save and reload, and optional areas in the game before sharing a randomized campaign.
- Spyro Multi-Editor 2.1.2 is made from Spyro Editor's code: it has everything of Spyro Editor 2.6, and what
  it adds (the Spyro 2 and Year of the Dragon tabs, crossovers between the three games,
  Random Game on every tab, swimming, Spyro 2's Spyro, the games' own buildings, trees and
  rocks) is newer and less played than the rest. Keep copies of work you care about.
- It keeps its own projects (`Documents/Spyro Multi-Editor/Projects`) and settings, and never
  opens a project in Spyro Editor's folders. **☰ → Copy a Spyro Editor Project In…** copies one
  in; the copy leaves out Spyro Editor's own files in the project, the compiled stages Create
  BIN rebuilds and (unless asked) the games it made, and it is refused while the Spyro Editor
  project changes under it (close Spyro Editor first). A project copied in and changed here is
  not meant to go back to Spyro Editor.
- Its updates come only from `github.com/monty19933-hub/SpyroMultiEditor`. Automatic
  replacement of the app is not offered (as in Spyro Editor): a downloaded update is installed
  by hand.
- The notes below are Spyro Editor's and hold for the Multi-Editor too; the version numbers in
  them are Spyro Editor's.

- Version 2.5 moves the editor's commands and cards to new places: Your game on
  the left, Find any command, Create ▾ and ☰ in the top bar, the Selected box,
  and the Ground, Objects, Look, Links and Game tabs. What each one does is
  unchanged, so the notes below still hold; they name the 2.5 places. (2.3 and
  2.4 were built but never released; what they brought is in 2.5 and is marked
  2.5 below.)
- Version 2.5 makes Emulator (8 MB RAM) the memory setting a project has until
  it chooses. A game made that way was played in an emulator with 2 MB as well
  (it falls back to the game's own layout there), but a level that has outgrown
  2 MB needs DuckStation with Enable 8MB RAM; Create BIN names such levels.
  Hover's wing flap and added models still live in the memory below the game's
  draw buffers, which 8 MB does not enlarge: only each level's placed objects
  move to the extra memory. With a game open that is not the unchanged USA
  original, the 8 MB setting cannot go in and games are made for 2 MB.
- Levels the Spyro the Dragon tab's Random Game makes always fit 2 MB (Multi-Editor 1.0). A Game-tab setting
  that adds to every level as Create BIN makes the game (another game's look for
  Spyro) is not counted when the level is made: if it takes a Random Game level
  past 2 MB, Create BIN stops and Fix It For Me gives that place the game's own
  level.
- This level's colours (2.5): chests, animals and things without a colour of
  their own are recoloured the way enemies are. Seen in the emulator: a level's
  dragon statues in a chosen crystal colour, a recoloured chest and the fairy
  at a freed dragon's pedestal. The dragon who steps out of a statue keeps his
  own colours (he is drawn from the rescue's own data). The Green Wizard in
  three levels and Haunted Towers' Summoning Wizard cannot be recoloured.
- Egg thieves (2.5) were played in the emulator added to Dark Hollow, Artisans and
  Terrace Village (run, caught, egg counted, inventory 13 places), and with
  Stone Hill's own run edited (your earlier drag, and six points moved). The
  game's own save and load routines keep the eggs (checked in memory); loading
  a save back from a memory card could not be tried (the test set-up cannot,
  even for the original game). Not played: a thief in a level you built or in
  a new world. A thief's step limit (150 units up or down) was measured from
  the game's own thieves, not read from its code. The run check at Create BIN
  uses the game's original ground: a run over ground you reshaped is judged in
  the editor, as you drag. At most 60 eggs in a game; if every one of the first
  18 levels has a thief, thieves in later levels can't be counted.
- Spring chests with a teal or rainbow gem (2.5) were played in the emulator in
  Stone Hill, Town Square (beside the level's own spring chest, which still
  works) and a level built in the editor: the gem springs up, is collected,
  adds 50 or 100, and the chest stays gone when the level is entered again.
  Loading the game back from a memory card could not be tried: the test set-up
  cannot load a save back even for the original game. The sparkle burst as the
  lid opens is gold rather than teal or rainbow. Baskets, strong chests and
  flame or firework chests cannot hold these gems.
- Fix It For Me (2.5) narrows a level's objects down to kinds of object you
  added, not to single objects: every copy of a kind goes or stays together.
  Changes to the level's own objects are still left out as one. The search is
  capped at ten extra runs of Create BIN; past that it leaves out what it has
  not cleared.
- Random levels (2.5) still rise and fall only about half as much as the game's
  own levels (a typical generated level spans about 420 units of height, the
  game's about 770). Wall lamps go up only where a wall rises well above head
  height (castles, cliffs), so valley levels get none. Random objects' loose
  gems are a little more often red, and gems stand further from walls than in
  the game. Levels were played in the emulator: every join of four layouts (a
  hill of terraces, a web of rooms, an arena, a gorge), a level with teal and
  rainbow gems, and two generated homeworlds in Artisans' place with all five
  doorways entered and left. The same seed makes a different level than in 2.2.
- Random levels (2.5): the game leaves hairline gaps between finely cut and whole
  floor tiles close to the camera (its own levels hide them with bigger tiles). A
  random level paints its sky the ground's colour below the horizon so they do not
  show; sky islands keep their own sky, and on a path or in ooze a gap can still
  show as a faint speck of the grass colour.
- Random levels in Spyro 2's looks (Multi-Editor): a Spyro 2 level's look is measured from
  how much of the level each texture covers, so a job the level does with many small
  textures can come out as its second-best (a path of a level's stone instead of its
  sand); Spyro 2's see-through water is drawn solid in a random level made without
  Swimming, over a bed of its own colour (with Swimming the water Spyro swims in is
  drawn clear). A
  look's textures need spare texture slots of the original disc; those that find
  none take Spyro the Dragon's nearest in colour (a liquid the nearest liquid of its
  kind; the summary says which). Made
  trees, music and name words come from the Spyro the Dragon look nearest it.
- Swimming in Spyro the Dragon (Multi-Editor 1.0): Spyro 2's own swims are moved onto Spyro the
  Dragon's Spyro only when your Spyro 2 disc is chosen (without it his own moves stand in: his
  charge for the stroke, his fall for treading water); a level with too little memory gets every
  second frame of them, or none. With the Spyro 2 disc attached, the splash, surface paddle
  and underwater dash use its recordings when they fit. Tight levels keep as many of the five
  recordings as their memory and sound bank can hold. Create BIN reports how many fit and when
  a dive uses the waterline splash. Spyro the Dragon's own sounds fill gaps. In a shallow lake the camera
  under the water stays nearer the surface than Spyro 2's in its deep pools (it can look down on
  him only as far as the water's depth lets it). Spyro exhales occasional bubbles while
  treading underwater. Bubbles are drawn with nearby objects at the depth of their center. Far away,
  where a level shows its simpler distant scenery, the water is solid. The liquids' light keeps up to 256 of a level's liquid colours:
  in a level with very much lava some of it stays still. A random level in the new level slot
  keeps still lava and ooze.
- Spyro facing a freed dragon or a hatching egg (Multi-Editor 1.0): he turns once he stands
  still, where he stopped (the games' own scenes walk him back to a mark first; a crossover
  scene leaves him in your hands). In a Spyro 2 level too full for the turn's 180 bytes the
  scene keeps its camera, words and sounds and he turns only while its camera holds the
  view; a Year of the Dragon rescue with no room even for its camera (the pickup alone) does
  not turn him.
- Liquids in random levels (Multi-Editor 1.0): water, lava and ooze take only a
  liquid of their own kind. On the Year of the Dragon tab a level with no water, lava or ooze
  of its own (Cloud Spires, Icy Peak, Spider Town, Frozen Altars and others) is given one from
  another level (Sunny Villa's water, Molten Crater's lava, Charmed Ridge's ooze); where its
  texture memory is nearly full only that liquid's distant picture comes (blurrier close up),
  and with no room at all the liquid takes the level's texture nearest in colour (the report
  says so). Where the level has a liquid of another kind only, water that is not Spyro the
  Dragon's takes that (Charmed Ridge's water is its ooze). Spyro 2's tab brings the look's own
  liquid pictures in first. See-through water is drawn see-through, as the level draws it:
  under a pond with no bed there is the sky.
- Texture jobs in random levels (Multi-Editor 1.0): what each texture is for was measured
  and checked by eye on the USA discs; a level of another release keeps the old choice by
  amount and colour. The other games' buildings and trees keep their own textures; on the
  Year of the Dragon tab, which can only use the level's own textures, their faces still
  take the level's texture nearest in colour (never a liquid). A level with no natural
  rock of its own (Sunny Villa, Spider Town) gives a random level's cliffs its grass.
- Random objects from the other games (Multi-Editor): Hunter, Elora and Moneybags (figures only)
  are not placed, and on the Spyro 2 tab Spyro the Dragon's scenery and dragon
  statue are not (only its gems, chests, enemies and animals). Spyro 2 levels with
  255 objects or more take no gems or chests from Spyro the Dragon (the game
  remembers only the first 255); small levels (Colossus, Aquaria Towers, Mystic
  Marsh) have room for few of its kinds.
- Extra homeworld (Multi-Editor 1.0), Spyro 2: the new homeworld and its two levels are made from a
  homeworld and two of its levels (their people, gates, Moneybags and code, the people still acting on
  that homeworld's progress), each on a new ground of its own; at most two levels (the game's spare
  places). The entrance is a doorway of the homeworld it is made from (Dragon Shores' by default, which
  the game opens only near the end), so the new world is post-game content: its orbs count on top of the
  game's 64. Its levels hold no dragons, eggs, placed talismans or power-ups (the game saves those for
  its own 29 levels; a talisman whose task needed the old ground is not placed there) and play Spyro 2's
  own songs. Doorways of the new homeworld to the template's other levels (Winter Tundra's: Canyon
  Speedway, Metropolis, Dragon Shores) lead to those levels, and leaving them takes Spyro home to the
  template homeworld. The Guidebook's fourth world page lists the new world and its levels but shows no
  picture or world number, and opening the Guidebook inside the new world opens on an empty page (turn
  the page). Played: Winter Tundra's way in, both levels with their fly-ins and Exit Level back, Save
  Game and Load Game in the new homeworld; not played: its gems all picked up, Canyon Speedway and
  Metropolis entered from it.
- Extra homeworld, Year of the Dragon. Create BIN copies a homeworld and up to two of its
  levels from the disc build. The progression route follows the entrance, the copied levels,
  the way back and the original levels reached through it. Completion checks use the original
  game's collectibles. The Atlas lists the original level names and has no separate world page
  for the copied levels.
- Spyro 2's orb counter in the other games (Multi-Editor 1.0). Spyro the Dragon shows the count in
  its own HUD letters, the size of the word "ORBS" (Spyro 2's digits are twice as high), and its orb
  is drawn in colours without Spyro 2's cage pictures. In Year of the Dragon the counter needs 4 KB
  of the level's memory: a level that also holds a dragon to free often lacks it (8 of 16 levels
  tried), and then an orb is collected without the counter.
- Spyro the Dragon's water, ooze and lava in Spyro 2 and Year of the Dragon levels (Multi-Editor
  0.2): Spyro drowns in them in every level, with the games' own sinking (Mystic Marsh's,
  Charmed Ridge's), which Create BIN gives a level without it. Its sinking animation (wings up,
  flailing) comes with the level only where the level has about 8 KB of memory to spare; without
  it he falls over as he sinks. The splash is the game's spark particles drawn with the water's
  spray; in a level with no room in its texture memory even for that 1 KB sprite he goes in
  without one (the levels that sink Spyro with their own code keep their own way). The sinking
  sound plays only where the level has it. Its liquids look like the level's own of their kind
  (brought from another level where it has none), so Spyro the Dragon's own pictures of its
  water are not used; see-through water over no bed (Artisans' sea, Lofty Castle's moat) shows
  the sky through it. A ground made before the drowning fix is upgraded by Create BIN unless the
  upgrade does not fit the level's memory (then it keeps its holes and falls him through).
  About 1 in 100 of Spyro the Dragon's liquid faces lie over other ground (Dark Passage, Dream
  Weavers, Lofty Castle, Haunted Towers, Gnorc Cove) and stay ground Spyro walks on. Lava burns
  only where the level has burning ground; elsewhere Spyro sinks in it the same way. So he does
  in the ponds and seas of a random level (Easy and Medium too) whose place has neither
  swimming water nor sinking ground of its own.
  Played in the emulator: Dark Hollow in Glimmer and Shady Oasis, Artisans in Seashell Shore and
  Toasty (its ooze) in Sunny Villa (each sinks, a life goes, he starts again).
- Skies of the other games in Spyro 2 and Year of the Dragon levels (Multi-Editor 1.0): looking
  into a homeworld's doorway still shows the level's own sky through it (the homeworld keeps a
  cut-down copy of each doorway's sky, which a sky from Look › Sky or a look does not change);
  in the level itself the new sky is whole. Spyro the Dragon's skies are drawn in the order their
  triangles overlap and every corner keeps its place; the four largest (Night Flight's, Tree
  Tops', Lofty Castle's, Dark Passage's, about 30 KB) do not fit the fullest levels, and
  Aquaria Towers and Mystic Marsh have room only for the smallest (Beast Makers', Misty Bog's,
  Peace Keepers', Icy Flight's): those are refused in words. A Year of the Dragon level's
  sub-areas draw every part of its sky (their own lists of parts are empty in all 38); played
  in the emulator in the main areas.
- Year of the Dragon sub-area doorways (Multi-Editor 1.0): a Spyro the Dragon level put in a Year
  of the Dragon level's place needs floor Spyro reaches for three of them; Twilight Harbor, Dark
  Passage, Gnasty's World and the five flight levels have too little, and are refused in words.
- Random homeworlds on the Spyro 2 tab (Multi-Editor 1.0): Moneybags who sell a move (swimming,
  climbing, the headbash) or open a portal (Zephyr, the speedways) and the star pads to the other
  homeworlds stand on the new ground near their old places; a Moneybags who sold a piece of the
  old ground is left out, since the new ground has no such piece. A boss's door stands where the
  random level kept a place for it, not at the end of a way only it closes. Not played in the
  emulator: the star pads (the game shows them only after the boss). Dragon Shores keeps its own
  ground.
- Random homeworlds on the Year of the Dragon tab (Multi-Editor 1.0): coming back out of a boss's
  or a Sparx level and saving in a new homeworld were not played in the emulator.
- Places that keep their own ground (Multi-Editor 1.0): on the Spyro 2 tab the speedways, the boss
  arenas and Dragon Shores; on the Year of the Dragon tab the speedways, the bosses' arenas, Sparx's
  levels, the Super Bonus Round, every level's sub-areas and Agent 9's Lab (in the test emulator
  even its own unchanged level stops as it loads from a New Game sent there, so a new ground there
  could not be played). Random Level Here says why and offers the nearest level that can take one.
- The Year of the Dragon tab (Multi-Editor 1.0) cannot reshape or paint a level's ground by hand:
  a level's main area can be given a whole new ground (Random Level Here, Start Blank, New Level
  from Spyro the Dragon), and its objects changed.
- Swimming in random levels on the Spyro 2 and Year of the Dragon tabs (Multi-Editor 1.0): those
  games keep Spyro's swimming moves with the levels made with swimming water, so a random level
  swims only in the place of one of them (Spyro 2: Idol Springs, Aquaria Towers, Sunny Beach and
  Mystic Marsh; Year of the Dragon: Sunny Villa, Seashell Shore, Bamboo Terrace, Lost Fleet,
  Crystal Islands and Dino Mines). Elsewhere Swimming is greyed out, saying why, and the level's
  liquids are its own sinking, deadly or burning ground. On the Spyro the Dragon tab Swimming is
  greyed out in the new level slot and a flight level's place.
- Objects not offered across the games (Multi-Editor 1.0): on the Year of the Dragon tab Spyro the
  Dragon's wavy-shield gnorc, green wizard and Beast Makers' torch (their models change their faces
  from frame to frame) and its life chest; on the other tabs Year of the Dragon's ninjas, spiders,
  dinosaurs and crawdads (their moves are not matched to a creature's yet). The Add Object window
  says why.
- Spyro 2 Random Game with power-ups, fly-ins, dragons and eggs (Multi-Editor 1.0): every level is
  measured as Create BIN measures it, so a level short of memory or texture room for something gets
  less of it: no power-up or fly-in there, or the other games' dragons and eggs passed on to later
  levels (the window says so; with every option ticked and four of each asked, six of ten games
  held all eight, the others six or seven). Where a level's texture memory is full, Spyro the Dragon's
  creatures and the other games' dragons and eggs wear smaller pictures (or their own colours), and in a
  level short of memory the dragons and eggs are simpler, in their own colours (Multi-Editor 1.0).
- Spyro 2 remembers collected gems and defeated creatures only for a level's first 256 objects, and
  Summer Forest numbers 272 of its own: nothing that holds gems, is collected or can be defeated (gems,
  chests, baskets, animals, enemies, people) can be added to its own ground. Add Object's lists say so
  in plain words when they open; dragons, eggs, placed rewards and power-ups can.
- People's lines on a Spyro 2 new ground (Multi-Editor 1.0): a rewritten line is shown without a
  recorded voice; a task whose reward was not placed (a single Random Level Here) keeps its giver's
  own words about it.
- Power-ups in Spyro the Dragon and Year of the Dragon (Multi-Editor 1.0): Spyro the Dragon has only
  superflame (no superfly or invincibility of its own); Year of the Dragon's superfly works only
  in Sunrise Spring (Spyro's model has no flying pose elsewhere) and is not given for good; ice
  breath is in neither game. Year of the Dragon's superflame (power-up and for good) works only
  where the area has the game's fireball: the main areas of Midday Garden, Charmed Ridge,
  Scorch's Pit and the Super Bonus Round (and Bamboo Terrace's and Fireworks Factory's
  superflame sub-areas). Elsewhere the fireball has no model and the game stops drawing it (also
  with Midday Garden's fireball code brought in), so the editor refuses a superflame power-up
  there and the shrine's superflame for good rests there. A Year of the Dragon power-up counts only the
  creatures the editor knows by name; in a level with none (Bamboo Terrace, for one) it can only
  be lit from the start. Midnight Mountain's own ground has about 5 KB free, less than the
  power-ups' code and a shrine's model, so a Year of the Dragon Random Game puts its shrines in
  Evening Lake (or the homeworld before) and says so. A Year of the Dragon power-up counts the enemies and animals defeated since Spyro came
  into the level (a level keeps some of its creatures waiting, defeated-looking, from the
  start); a Spyro the Dragon one counts those defeated before too. A Spyro the Dragon power-up
  counts the level's enemy and animal kinds as named when it was placed (and as they are when
  the open level goes to Create BIN). The game shows no shrine's needs in words; the Objects
  list and the Add Object window say them. Spyro the Dragon's shrine goes in a Random Game only
  when the project has a new world (the sixth homeworld).
- Marshes rarely fit on islands in the sea or in the sky: the bridges and steps
  that cross their rooms leave no free side for one.
- Random levels still see less far than the games' own (Multi-Editor 1.0): from
  inside the kinds with banks round them Spyro sees about 1,600 units (the games'
  levels 2,160), but canyons, caves, castles, temple towns and ruins keep their
  walls (a cliff's top cut down between parts left notches that looked wrong), so
  over all kinds the middle level still sees about 820. Rooms grow only where a
  level has faces to spare (the game must hold and draw it), and a level of
  terraces or one climbing a hill keeps its edge high near its high places (so no
  glide carries Spyro out). Spyro 2's and Year of the Dragon's new grounds keep
  their edge high (their Spyro climbs ledges). A level's walk is still shorter
  than the games'.
- Random levels' buildings of the games' own (Multi-Editor): about 240 buildings
  were looked at one by one and are the only ones used; Spyro the Dragon's levels
  give few whole buildings (their houses and keeps are welded into the land), so
  most houses come from Spyro 2 and Year of the Dragon. A level stands one or two
  house models (a village of them, as the games do) and a tower and a landmark of
  its look; where none of them fits anywhere in the level its houses are made ones,
  and a tower on a bank too steep for the look's own is a made one (the summary
  says how many and why). Four of the games' bridges were found whole by the
  bridge cut (Cliff Town's hump bridge, Misty Bog's boardwalk, two of Spooky
  Swamp's): a bridge stands only over a gap one of them can be stretched to (a
  little over a fifth of the bridges in the study), else the bridge stays a made one
  (counted). Spyro 2's bridges are welded into its land or are objects, and the
  games have no windmill in their land (Hurricos' windmills are objects with
  turning sails), so none is used. A Spyro the Dragon homeworld's doorways stand in one of the games' own
  arches (15 of the 34 arches read hold a doorway); a Spyro 2 or Year of the
  Dragon homeworld's doorways keep their made frames, and moving or reshaping a
  doorway afterwards leaves its arch where it stood. A building with more
  pictures than the level has room for is painted with fewer of its own (the few
  it has most of). The editor makes a level again with fewer textures while they
  do not fit its texture memory, and the buildings' pictures go first.
- Random levels' natural hills (Multi-Editor): which of the three games' look
  textures are natural (rock, earth, grass, sand, ice) and which are built (bricks,
  tiles, paving, planks, metal, carved or gilded ornament) was decided by eye, once,
  for the USA discs' looks; a texture that is a little of both (Stone Hill's dry
  stone wall, Breeze Harbor's crazy paving) counts as built. Where a look has no
  natural rock of its own, its hills take the natural rock of the Spyro the Dragon
  level nearest it in colour, so such a level has one more texture. The ramp up a
  hill keeps the look's path or paving, as its other ways do.
- Year of the Dragon's kinds of level (Multi-Editor) are built from Spyro the
  Dragon's (a mountain like a canyon, a swamp like a valley with water along one
  side, ruins like a castle) with rules measured from Year of the Dragon's levels;
  they are not copies of those levels. A random swamp is a quarter to a half water
  (Spooky Swamp 39%), a mountain climbs about twice as high as a canyon.
- Songs from the other games (Multi-Editor) come in only while the host has room:
  Spyro the Dragon keeps eight free song places for them; Spyro 2 and Year of the
  Dragon copy them onto the end of the disc while a 74-minute CD-R holds them (Year
  of the Dragon is 62:48 long: about eight songs, more only when short ones share,
  and only while its song list has a place, since the friends' themes, three jingles
  and the Sparx levels' shared song keep theirs). In a Random Game the levels after
  that play their look's own songs.
- Random levels' side branches (Multi-Editor): measured with the same walk as the
  game's levels, Spyro the Dragon's tab now has about 16 dead ends off the way
  (the game's levels 22) and the Spyro 2 tab 7 or 8 (Spyro 2's 15): the
  branches go only where the floor round the rooms is still free once the rooms'
  own pieces are laid (houses, ledges, pools, the sea's side), and the random
  levels stay smaller than the game's (their faces: the game draws a built level
  whole). Lagoons and caves ask for as many as before.
- Random levels' matching textures (Multi-Editor) judge a piece by its pictures'
  colours as drawn, not by what the pictures show: a piece of another level drawn
  in the look's colours is taken even when its pictures' detail differs, and a
  piece painted with the level's own textures takes them by colour and by where
  each face looks (walls, roofs, floors), so a few faces may take a surface other
  than the one they were in their own level. Objects placed by Random objects
  (other games' among them) keep their own models' textures: they are not tinted
  to the level. On the Year of the Dragon tab the new ground's faces still take the
  level's own textures nearest in colour, as before. A level without paths keeps
  the clear lane where its path would have run, its gems in lines along it; the
  measure of the games' paths counts strips of floor of another colour than the
  ground, so a level whose paths are the ground's own texture counts as having
  none.
- Supercharge tracks and metal chests on the Spyro 2 and Year of the Dragon tabs
  (Multi-Editor 1.0) are made by Random Level Here… (and Random Game); a track can't be drawn by
  hand there (the Spyro 2 tab's supercharge power-up gate can be placed anywhere instead). A level
  given the supercharge carries its code (2 to 4 KB) and Spyro's two supercharge animations (about
  10 KB): a level short of memory is made without tracks. A track's metal chest is left out when
  the level is already full (its objects, memory or texture memory), and Random Game… says which
  level. Year of the Dragon's metal chest is Spyro the Dragon's, so it needs that disc open, and it
  goes only into a main area with supercharge ground; Spyro 2's metal box holds what Sunny Beach's
  does (it does not count toward the level's gems). The tracks' length is measured on one ramp (Haunted
  Towers) and made longer by a fifth to be safe; a gentler slope than 12 degrees may never
  supercharge Spyro, so the editor never makes one.
- Fly-ins (Multi-Editor 1.0): Spyro the Dragon's own fly-in does not show other
  games' gems by their own models yet. Year of the Dragon's: ✕ does not skip it (a talk or the pause menu ends
  it); it plays only in a level's main area, and the gems shown are the ones the main area
  remembers (its placed gems and baskets), not a sub-area's or an enemy's drops. A level whose main
  area already numbers its objects past 247 has no room for its basket and gem slots.
- Random levels' made houses (2.5) are solid blocks with a roof: they cannot be
  entered, and their doors and windows are painted on. A river keeps a room's
  middle dry and crosses a way into the room only under a bridge laid along that
  way, so a level of small or crowded rooms may get none even with Rivers ticked;
  houses likewise need floor to spare near a room's edge. The tops of castle walls are reached only by gliding
  from somewhere higher. Islands in the sea keep their look's own water.
- Shaped doorways (2.5): Spyro now flies in through the lower part of the
  opening (at most 60% of its height), so the flight differs a little from the
  game's own doorway it is copied from. Played in the emulator on Artisans'
  doorways, at the size a generated homeworld chose and with every doorway at
  the smallest size of the lowest shapes; other homeworlds' doorways are
  checked by the tests, not played.

- Version 2.2 put Fix It For Me on every Create BIN stop that comes from the
  project. Where the editor has no repair, the fix is to make the game without
  the part that stops it: the game is then made, but that part (a level you
  built, your world, your changes to one level, a setting) is not in it until
  the cause is put right and the part put back (☰ › Left Out of the Game…).
  A level you built and a new world are left out whole; only the game's own
  levels can lose one kind of change. Each try is a whole Create BIN, so a stop
  that names nothing can take several minutes in a large project. A failure of
  the computer's (disc image, disk space, permissions) is not something it can
  fix. Tried through the editor with stops made on purpose and on a copy of a
  real project that stopped three ways; the games it made were played in the
  emulator only as far as the levels named in the release notes.
- Version 2.2 adds Clear Entire Project to Base Game… (in ☰ since 2.5). There is no
  command yet that brings cleared work back: the dated folder in "Old projects"
  holds it, with a note that gives the steps (they are done by hand, with the
  editor closed). The folder is on the same disk as the project and is never
  removed by the editor, so clearing does not free the space your work took;
  only the compiled copies Create BIN keeps for speed (hundreds of MB in a
  project with built levels) are deleted. Games already created are not
  touched. Tried through the editor on the Mac with and without a game open,
  with a clear made to fail on purpose, and by making a game before and after;
  not tried on Windows, where a file another program holds open makes the
  clear stop with nothing changed.
- A game with a new level (the unused 65 slot) and no doorway to it froze on
  the way into Town Square in every earlier version; 2.2 keeps the two apart.
  Played in the emulator before and after (Town Square, the new level, the new
  world's homeworld and first level, Artisans). A level built in Town Square's
  place still cannot share a game with the new level: Fix It For Me leaves the
  built Town Square out.

- Your new world is reached by balloon only unless you choose a doorway as
  well. Played in the emulator on a copy of a real project (the world after
  Artisans, Artisans' balloonist asking 50 treasure: he waits at 49, flies Spyro
  there at 50, and the world's balloonist's menu flies him back to Artisans; no
  doorway in Artisans) and on a new project whose generated homeworld got its
  balloonist from Fix It For Me. Where Fix It For Me stands the balloonist is the
  editor's own choice of open, level floor Spyro can walk to near where he
  arrives, clear of objects, doorways, water and roofs; if a level has no such
  place it says so and you place him. A world's name can be at most 15 capital
  letters, spaces and apostrophes (the game's font for world names). Since 2.5
  made-up names of random levels and homeworlds keep to 15 letters; a homeworld
  you give a longer name does not rename the world, and Create BIN asks for a
  shorter homeworld name.
- Version 2.1 added Fix It For Me with two repairs (a new world with no way in;
  a world's homeworld with more than its 82 objects). The place
  it chooses for the doorway was played in the emulator in Artisans, Peace
  Keepers, Magic Crafters, Beast Makers and Dream Weavers (in, the world loads,
  back out in front of it, on the floor). Gnasty's World has no free place, so
  there it says so.
- Version 2.1 colours creatures level by level (now Look › This level's
  colours) and gives Spyro a look for one level (Game › Spyro's colours). Played in the emulator: red
  gnorcs and an Ember Spyro in Artisans, blue gnorcs and an Ice Spyro in Dark
  Hollow, Stone Hill as it was; and checked in the files of a game with a level
  built in the editor. A creature's colour is the hue most of it has: that part
  changes, the rest stays, so a creature of two strong colours keeps one of
  them. Kinds that share a texture share its colour. In 2.1 the card listed
  enemies only; since 2.5 it lists chests, dragons and animals too (see above),
  while creatures from other games are not listed. The title screen and cutscenes always show the whole game's look.

- Version 2.0 puts your own world on the balloonists' route (Links › World's
  Balloon Route…). Played in the emulator with the world after Artisans (both
  balloonists asking something new), after Dream Weavers and before Gnasty's
  World (Dream Weavers' balloonist asking what he asks in the game), and last
  on the route: the talks, the menus in every homeworld visited, each flight
  and each landing. The other three places are checked by running the changed
  game code instruction by instruction in the editor's tests. Not tried on a
  PlayStation. A balloonist can ask for dragons, treasure or the game's twelve
  dragon eggs, counted over the whole game; not for dragonfly eggs. After
  Gnasty's World nothing can be asked (his balloonist has no room for it).
  When Magic Crafters' balloonist asks something new he no longer hints where
  egg thieves hide. With the world on the route, a saved game from before may
  find one more world open.
- A homeworld you rebuild (and a generated one) can stand in any of the six
  homeworlds' places with all its doorways; each was played in the emulator in
  2.0 (every doorway in, the level, and back out in front of it). The balloon
  sets Spyro down where the rebuilt homeworld starts, behind his start heading:
  keep that spot open.
- What an enemy gives can be changed only when it gives a gem in the game; a
  creature that gives butterflies or nothing keeps that. Played in the emulator
  in Stone Hill and in a built level with Misty Bog's creatures.
- Version 2.0 recolours Spyro (Game › Spyro's colours) in every level,
  on the title screen, the loading screens and in the cutscenes, and the
  stand-in Spyro that Gnasty Gnorc's level swaps in for him. His mouth keeps its
  colours, the gold Spyro head beside the lives count stays gold, and other
  things that share one of his colours (life chests, some dragons) keep theirs.
  Checked in the emulator in Artisans, a level of a new world, the opening, the
  title screen, a loading screen, a dragon rescue and with the stand-in; not
  tried on a PlayStation.
- Hover (Game tab) uses the flight levels' wing flap, which Create BIN adds
  to each level that has room for it on a PlayStation's 2 MB. Tree Tops, Haunted
  Towers and Twilight Harbor have none, so there Spyro hovers without flapping
  (the flap is never what makes a game need 8 MB; a level that already needs
  8 MB takes it). There is no hover in levels where Fly Anywhere is on: Spyro
  flies there instead of gliding. Checked in the emulator in Artisans, Tree Tops
  and Gnasty's Loot; not tried on a PlayStation.
- Version 1.4 builds a world of your own into the game (Create → New World…):
  a homeworld and up to four levels, entered through a doorway in one of the
  game's six homeworlds (its sixth doorway; Gnasty's World has room for two;
  now reached by balloon, with that doorway as your own choice).
  Played in the emulator from Artisans: in through the entrance, the doorways
  to two levels and back out of them with Exit Level, gems, a chest and an
  enemy, the way back, a save, and Load Game after switching off. The entrance
  alone was also played in Peace Keepers, Beast Makers and Dream Weavers (in 2.0
  the way back sets Spyro down in front of it in each); in Magic Crafters and
  Gnasty's World it is checked by the editor's tests only.
  Not tried on a PlayStation. The world's levels can't have songs from other
  games yet. Since 2.6 they can have dragons: one level of the game's dragons a
  level, six at most (see "Dragons in your world" in the guide); rescues were
  played in the emulator in the world's homeworld and levels, heard by nobody
  (the test emulator is silent: the scene's voice is loaded the way the game's
  own levels load it). A level rebuilt in a place of the game keeps to that
  place's own dragons; another level's there is refused by Create BIN. The
  game's own code could stop a game one frame after a rescue when an enemy had
  just taken hold of the camera as the rescue began (Stone Hill's ram butting
  Spyro as he touches the statue); the game's levels keep rams away from their
  dragons, yours need not, so a game with a dragon in a level you changed or
  added passes over that (seen and fixed in the emulator). Peace
  Keepers, Magic Crafters, Beast Makers and Dream Weavers have little spare
  memory, so their entrance shows only part of your world's sky (whole with
  Game › Memory › Emulator only).
- Doorways (Links tab) work in a homeworld you rebuild with Start Blank and
  in your world's homeworld; the game keeps its doorway code in the homeworlds
  only. An opening has at most ten corners and never bends inwards.
- An imported sky is made of the game's coloured triangles, not a picture:
  small details such as single stars or writing soften.
- Version 1.3 built levels from other games (Create → New Level from Spyro:
  Year of the Dragon…; New Level from Crash Bandicoot: Warped… left the menu in
  1.4) and fills a
  built level with what it needs (☰ → Fill In What the Level Needs…). Both need
  your own disc of that game; nothing from it ships with the editor. Only a
  level's main area is rebuilt: its ground, walls, textures, water and lava,
  and its distant scenery. Year of the Dragon's sky shapes, its characters and
  sub-areas, and Crash's see-through decorations (bunting, grass tufts) and
  crates are not brought over; a new level has a plain sky colour unless it
  borrows a Spyro sky. Long Crash levels (Gee Wiz, Double Header) come in
  halves. Played in the emulator as Sunny Villa (Dry Canyon's place), Seashell
  Shore (Cliff Town's) and Toad Village (Wizard Peak's) only.
- A level holds at most 256 save rows, so a built level may have fewer gems
  than its source game had; Fill In then makes fewer gems carry the whole
  treasure (teal and rainbow values included).
- Create BIN keeps a built level within the game's drawing budget by drawing
  busy distant scenery more simply and, when needed, starting textures a little
  closer. A level still too heavy is refused with the place named. The in-game
  guard that drops the farthest scenery instead of crashing is only in levels
  the editor built.

- Version 1.2 makes terrain editing refuse, at the moment of the change and in
  plain words, what Create BIN would refuse later (scenery without collision,
  the 255-unit step inside one piece of collision, folded ground, a surface
  within 64 above, the 256-unit collision lookup cells, the sector height and
  width bands); Raise, Lower and drags move shared corners together; Lower
  works down to the floor of a sector, which the game's stored origin used to
  forbid. **Tile Type…** changes what Spyro finds on a tile. **Fly Anywhere**
  can be limited to chosen levels. **Find space for this object…** shows its
  progress, lists results as it finds them and can be stopped.
- Levels you build or clear with Start Blank (sixth rebuild, 7 October 2026):
  walls now stop Spyro from the side you can see them; such levels keep the
  game's 91 spare object slots for drops (they had 16, and many drops at once
  could crash the game); Crash crates and enemies export in them; they hold up to
  4,096 terrain tiles. Played in the emulator in Wumpa Village (Dark Hollow's
  slot) and Cloudspire Isles (Town Square's) only.
- Objects added to an original level no longer use up its spare object slots
  (seventh rebuild, 8 October 2026): Create BIN gives the level back its
  91 (182 or 272 in a few of the last levels) as far as the level's game memory
  allows; Dark Hollow with 49 added objects keeps 91 instead of 52. Where memory
  is short it keeps as many as fit and refuses, naming the level, when fewer
  would remain than the level's enemies and crates that drop something plus 16.
  Levels with little memory to spare and many enemies and crates (Tree Tops,
  Misty Bog, Peace Keepers) therefore take fewer added objects than before.
  Played in the emulator in Dark Hollow (with 49 and with 71 dropping objects)
  and Stone Hill (64) only.
- A built level's terrain can carry your own PNG pictures, but only through the
  level's scene file; the editor window has no picture chooser for built levels
  yet, and its 3D view shows the underlying texture's colours.
- A level you build or clear with Start Blank can have the dragons of the level
  whose place it takes (Fill In puts them in), but not other levels' dragons: a
  dragon's rescue (cutscene, speech, camera) belongs to the level that owns it.
- Version 1.1 reorganizes the interface (first-run welcome, carded Objects and
  Terrain tabs, plain wording, one Export Check), adds **Fly Anywhere**, a red
  bar that explains and undoes terrain the game cannot stand on, **Show Game
  File**, Delete / Undo keys in the view, and a confirmation with a backup
  before New Level replaces a level you made. It fixes Create BIN leaving large
  working copies in the project, and two export failures in projects that
  combine a moved portal or changed gem totals with added or removed terrain.
- Version 1.0.10 turns terrain brushes off outside the Terrain tab (the Ground
  tab since 2.5).
- Version 1.0.9 aligns the in-game inventory (one text size, a spinning gold
  dragonfly egg column header) and adds multi-tile terrain removal, a whole-tile
  terrain brush and fixes for "independent HP vertex slots" Create BIN errors.
  The gold egg header needs the Japanese disc at Create BIN (as dragonfly eggs
  do); it is skipped in a level that already uses its class slot. Tiles that
  would only hide ground Spyro can still stand on are still kept, and corner
  drags that would fold the ground are refused.
- Version 1.0.8 adds navigation and removal to the removal-plan inspector and
  retains the object-picker responsiveness fix. It also retains the guarded
  enemy groups and dragon statue colours from 1.0.6.
  The Magic Crafters druid pair in Artisans has fresh combat, Nestor rescue,
  2+5 gem collection, normal card save and cold-load verification. The reloaded
  inventory retains 7/94 gems and 1/4 dragons. A second defeat after reload is
  not yet verified. The unfinished Alpine group-one renderer stays disabled.
  Mac notarization, Windows gameplay and a whole-campaign playthrough remain open.

- Teal 50 and rainbow 100 gems are available in every level's object browser,
  with brighter, double-size models, idle sparkles, collection bursts and native
  treasure/save accounting. Normal Create BIN only needs the USA disc for these
  gems. All 35 retail slots and the fresh level passed composition/readback
  coverage; a full level can still require explicit removals to fit. Native
  collection and card persistence were checked in Artisans, with collection
  and the revised appearance also checked in the fresh level. This is not a
  full playthrough of every destination or every gem mixture.

- Portal destinations and per-level Return Home routes are editable. Routes
  require the original physical doorway and its travel path to remain present.
  Moving its stone arch is a separate terrain edit. Several doorways can share
  a destination, but each destination has one selected Return Home doorway.
  The fresh level must be saved before ID65 is offered. Native checks may refuse
  routes in a full level; the current full Twilight Harbor fixture lacks 400
  bytes of required buffer space. A route does not create a complete campaign.
  Links › Level Links… shows and changes all routes in one place. It offers
  levels (the game's, the new level, levels built in their places) as doorway
  destinations, not homeworlds. A homeworld rebuilt in the project keeps its
  own doorways, each leading to the level in its place; a route saved for the
  game's own homeworld before it was rebuilt stops Create BIN (Level Links says
  so and removes it with one press). Whether a level has its Return Home vortex
  is read from the saved levels and the editor's object cache (a level never
  opened shows "not known").
- Cross-level imports have broader class remapping and dependency support, but
  **all Mobys working in all levels is not complete**. Static composition does
  not certify AI, sound, collision, triggers or linked behavior. The browser and
  exporter report unresolved dependencies and native resource limits.
- Original Flight gate and chest replacement is supported only within matching
  objective categories and the unchanged original course. Gate replacements
  keep the original position and crossing plane. Some compatible choices still
  exceed memory capacity. A Sunny gate in Crystal and an Icy chest in Night
  passed their native objective count, time bonus, results and retry checks;
  full course completion, persistence and other combinations remain unverified.
  Flight objectives in ordinary levels are not enabled by these adapters.
- The Wizard Peak Armored Druid source variant has passed appearance, enemy
  attack, flame resistance and charge defeat in the edited Artisans test project.
  The Alpine Ridge row-1 variant now imports its missing player reaction
  animation and has passed native contact damage and recovery in Artisans.
  Enemy defeat and card reload were not exercised in that specific retest.
  Fitting into memory is separate from passing the game's behavior checks.
- Imported red, green, blue, gold and purple gem variants from Jacques passed
  native collection, ordinary card save and cold Load Game in Artisans. Their
  values remained 1, 2, 5, 10 and 25; all five stayed collected after reload.
  The final collection-effect retakes passed in both Artisans and a fresh level;
  the corrected game also loaded the earlier native save without duplicate gems.
  This verifies those exact variants and destination, not every source/level pair.
- Fresh levels use the regular editor and normal Create BIN, with authored
  geometry, collision, static native materials and Mobys. This build supports
  one fresh level in slot 65, up to 4,096 authored faces (5,000 drawn faces, 127
  sectors, 8,192 collision triangles), and the native coordinate,
  collision and memory limits. When textured faces are crowded, Create BIN checks
  the game's close-up texture queues for camera positions over the whole level
  (a simulation of the game's tests, with a margin) and names the place that is
  too dense; it can refuse a dense level the game would still draw. Vertices use whole editor units; collision vertices
  must stay within the native relative-coordinate range. Untextured faces are subdivided
  internally into whole-unit triangles no wider than 64 units per axis. Exact
  subdivision can require more triangles than the visible editor faces;
  unsupported shapes or excessive totals are refused.
  A fresh level does not automatically receive a portal network or campaign.
  Multiple placed objects retain the native dynamic-object reserve. A six-object
  scene passed collection, jumping and landing with 43/43 gems and one egg.
- **Start Blank in Current Level** saves a recovery snapshot and replaces terrain,
  collision and placed objects with an editable starter floor. It supports every
  normal (non-flight) level plus the fresh level. Artisans, Stone Hill, Town
  Square, Peace Keepers, Dry Canyon, Cliff Town, Magic Crafters, Beast Makers,
  Dream Weavers and Gnasty's World can all be cleared together, and so can the
  other twenty (Dark Hollow, Toasty and the rest): the first two of those use two
  spare places in the game for their start-up, every further one its own short
  start-up, rewritten to set its level's five callbacks and share the other four
  with the first copy (a Random Game of all 17 ordinary levels was played in the
  emulator). Cleared Town Square and the separate fresh
  level share game initialization storage and cannot be combined in one export.
  Player/companion models, the engine overlay, shared sound and particle support
  remain; this is not a proof of the smallest possible engine footprint.
  Recovery works after reopening. Old collected-state identities remain retired.
  Export requires a continuous 384-wide landing area around the player start
  for rebuilt retail levels and portal-accessible fresh levels. Older small
  starter floors may need enlarging. This checks floor coverage; keep the
  arrival area clear of walls and objects and test the finished route in-game.
- A copied tile is drawn from one side only, like the tile it was copied from, and a
  copy can be turned at most 90 degrees from its original (its collision would
  otherwise face the wrong way). Turn a copy so its visible side faces where
  players will look; copy a different tile for the other side.
- Existing-level terrain supports guarded XYZ edits, face copying, face removal
  and texture painting through the shared editor controls. Close and distant
  geometry, visibility and native collision are updated together. The editor
  applies the game's limits as you edit: no change to tiles without collision,
  at most 255 height difference inside one collision triangle, no folding, 64
  units of clear space under other ground, no crossing into another 256-unit
  collision lookup cell (the level's lookup table cannot grow), and a 1023-high
  / 2047-wide band per scene sector. Create BIN moves a sector's stored origin
  down when a lowered corner needs it and re-encodes the sector's other vertices
  in place; this was played in the emulator for one Artisans floor tile (Spyro
  stands at the new height) and is not a certificate for every sector. Large
  brush strokes may still exceed the lookup table; the brush then leaves those
  corners unchanged and says so. Translucent source faces and ambiguous
  collision ownership are not supported by structural terrain editing. These
  limits are separate from the fresh-level triangle limit.
- In a level you build, **Tile Type…** offers the kinds the game's executable
  handles everywhere (water, lava and ooze in both forms, supercharge ramp,
  invisible wall); Create BIN writes them into the level's own surface table.
  Water was played in Wumpa Village and Cloudspire Isles (Spyro sinks and loses a
  life) and lava in a test build; ooze, the supercharge ramp and the invisible
  wall were not played in a built level.
- **Tile Type…** writes the chosen kind into the tile's matched collision
  triangles through the same native surface-flag patch texture painting uses.
  Only kinds the level already defines are offered; portal and level-linked
  surfaces are never offered; a tile whose collision is cut differently from its
  picture cannot be changed on its own. In the emulator an Artisans pond tile
  made solid was stood on unharmed and a grass tile made water put Spyro in the
  water and cost a life. Other levels and kinds were not played.
- Removed objects free reusable physical slots. Models and textures are shared:
  deleting one copy will not free artwork still used by other copies or linked
  objects. **Find space for this object…** names proposed removals and checks
  the resulting composition; you choose which objects to remove. Saved
  collected-state identities remain finite and are not recycled. A successful
  capacity check does not certify every enemy's AI or linked behavior.
- Eye-free eggs, per-level/global inventory, collection and normal card save and
  cold-load were observed in Stone Hill. Checkpoint navigation for that save test
  used position-only assistance. Endgame bonus predicates have source and
  instruction tests; a complete endgame playthrough and every egg/level lifecycle
  combination have not been verified.
- Normal Create BIN includes saved retail edits and the saved fresh level.
  Its dialog chooses where New Game starts. Both choices passed complete
  readback with the existing Artisans project, including its eight imported
  objects and private terrain texture. The saved fresh level also passed native
  New Game, walking, jumping and egg collection with its 1/1 inventory count.
  This does not certify every authored scene or a complete campaign.
- **Fly Anywhere** is off by default. With **Let Spyro fly in every level** on,
  Spyro can fly in every normal level (jump, then ✕ again in the air); with
  levels chosen in **Choose levels**, only in those (the game's loader gives
  only chosen levels the flight animation slots, and the movement code reads
  that). A level of your own flies whenever at least one level is chosen. The
  five flight levels keep their own rules. It was played in the
  emulator in Artisans, Stone Hill, Toasty and Doctor Shemp: take-off, climbing,
  turning, landing, entering levels through portals, Exit Level while flying,
  and a death and respawn while flying. The Icy Flight demo plays frame for
  frame the same with the option on and off. With the option off the game only
  glides, and its files are identical to a project that never used the option.
  The other 26 normal levels, Gnasty's Loot among them, were not played with it. Flying
  lets the player reach places the levels were not built for, including out of
  bounds; that is the nature of the option. It is not stored on the memory card:
  it belongs to the game you export.
- Signs show one message at a time when several are close together. A sign
  with no message shows nothing.
- The macOS arm64 package was opened and used on the build Mac. It is signed
  but not notarized, so on another Mac macOS asks for confirmation the first
  time (see `MACOS-OPEN-INSTRUCTIONS.txt`). macOS also asks once whether the
  editor may use the Documents folder, where projects are kept, and the folder
  your disc image is in (Desktop, Downloads); the editor's window appears after
  the first question is answered. The Windows x64 package
  structure is checked; the Windows build was not run, because no Windows
  machine was available.
- Create BIN wants about 2.1 GB of free disk space (3.3 GB with a level you
  built) and refuses to start with less.
- The editor carries none of the three games' own code (1.0). Where it copies a
  routine of Spyro the Dragon into your game, or puts a game routine back under
  one it rewrote, it reads that routine from your disc as it makes the game and
  checks it against a fingerprint; a disc whose code is not the unchanged USA
  original is refused in plain words. The games come out byte for byte as before.
- Use the supported unchanged USA SCUS_942.28 source. Japanese eggs/signs require
  the supported SCPS_100.83 image supplied locally. Custom music import and every
  native texture format are not supported.

Original discs, projects, saves and earlier packages are preserved. Always test
an exported CUE before sharing an edited game or relying on its progression.
