# Spyro Multi-Editor 2.1.2

Internal build: `2.1.2`.

Spyro Multi-Editor changes the levels of the original PlayStation games *Spyro the Dragon*
(USA), *Spyro 2: Ripto's Rage!* (USA) and *Spyro: Year of the Dragon* (USA) and builds new,
playable copies of the games from your changes. It is Spyro Editor for all three games:
everything Spyro Editor 2.6 does, plus the Spyro 2 and Year of the Dragon tabs, objects, collectibles,
songs, skies and levels carried between the three games, Random Game on every tab, swimming,
Spyro 2's Spyro and the games' own buildings, trees and rocks in random levels. It never writes
to your own disc images, and it does not include any game.

## Randomizing a campaign

Open **Create → Random Game** and choose the stages to replace. Use **Choose sources** to mix gems, scenery, enemies,
music, level types, terrain and collectibles from the games you have loaded. **Chaos** enables every available source.
For a repeatable result, keep the same version, discs, selected stages, seed, difficulty and source settings.

Choose **Fit encounters** under size for more room around busy fights. After generation, expand **Campaign
settings and sources** to check the requested mix. **Check levels** shows stages to inspect, including unverified
side paths. **Copy report** includes every row, even when the list is filtered.

## Comparing individual levels

Use **Enlarge** and the map switches to see side trips, climbs and floor height. Diamonds suggest reward locations
and arrows point uphill. Lighter ground is higher in the height view. Use **Previous seed** and **Next seed** to
compare layouts with the current settings.

In Year of the Dragon, if a layout fails its checks, **Find a Fit** tries up to four more seeds with your settings.
Review the map before choosing **Make Level**. You can change your choices or cancel at any time.

Generate a fresh layout to get the new placement rules. If **Create BIN** flags a reward, move it to reachable ground
or try a different layout. Check the return trip, side areas and guidebook totals in the exported game.

## Spyro Multi-Editor and Spyro Editor

Spyro Multi-Editor 2.1.2 is a separate app from Spyro Editor:

- **Its own app.** **Spyro Multi-Editor.app** on a Mac (bundle `local.spyro.multieditor`),
  **Launch Spyro Multi-Editor.bat** on Windows. It can be installed beside Spyro Editor;
  neither replaces the other.
- **Its own folders.** Projects in `Documents/Spyro Multi-Editor/Projects`; settings, update
  downloads and backups in `~/Library/Application Support/Spyro Multi-Editor` (Windows:
  `%LOCALAPPDATA%\Spyro Multi-Editor`); logs in `~/Library/Logs/Spyro Multi-Editor`. It never
  opens a project kept in Spyro Editor's folders, so it can never change a project into
  something Spyro Editor cannot read.
- **Copying a Spyro Editor project in.** **☰ → Copy a Spyro Editor Project In…** lists the
  projects in `Documents/Spyro Editor/Projects` (or **Choose Another Folder…**) and copies
  the one you pick into the Multi-Editor as a new project, with its saved changes, its chosen
  game and what was read from the disc. The Spyro Editor project is only read: it is not
  changed, moved or locked, and Spyro Editor goes on using it. A name the Multi-Editor already
  has a project under is refused. The games it made stay where they are unless you tick
  **Also copy the games it made**. While the Multi-Editor has no project with work in it, a bar
  at the top of the window offers the same.
- **Its own game files.** **Create BIN** names the Spyro the Dragon games it makes after the
  Multi-Editor: `Spyro Multi-Editor - All Saved Edits.cue` (and `.bin`), or
  `Spyro Multi-Editor - Authored Level.cue` for a game with levels of your own, in the project's
  `output` folder. Before 1.0.1 they were called `Spyro Editor - …`; a project that still has one
  keeps it until the next Create BIN makes the new one in its place.
- **Its own updates.** **Check for Updates** reads only the releases of
  `github.com/monty19933-hub/SpyroMultiEditor` ("Spyro Multi-Editor X.Y"). Spyro Editor never
  offers the Multi-Editor, and the Multi-Editor never offers a Spyro Editor release.
- **The discs it uses**, all your own and only read: *Spyro the Dragon* (USA), needed; *Spyro 2:
  Ripto's Rage!* (USA) for the Spyro 2 tab and everything that comes from Spyro 2; *Spyro: Year of
  the Dragon* (USA, Rev 1) for the Year of the Dragon tab and everything that comes from Year of
  the Dragon; *Spyro the Dragon* (Japan) for dragonfly eggs and signs; *Crash Bandicoot: Warped*
  (USA) for Crash's boxes and enemies and Play as Crash.

Everything below is the same as in Spyro Editor (version numbers in it are Spyro Editor's:
Spyro Multi-Editor 2.1.2 has everything of Spyro Editor 2.6), except where it names the Multi-Editor's own app and folders.

## The short version

1. Open **Spyro Multi-Editor.app** on an Apple Silicon Mac, or **Launch Spyro Multi-Editor.bat**
   on Windows x64.
2. Choose **☰ → Open Game…** and select your own unchanged USA *Spyro the Dragon*
   disc image (a `.bin` or `.cue` file).
3. Click a level in **Your game**, the list on the left.
4. Change things in the five tabs on the right: **Ground**, **Objects**, **Look**,
   **Links** and **Game**. If you are not sure where something is, type it in
   **Find any command** at the top (⌘K on Mac, Ctrl+K on Windows).
5. Press **Save**, then **Create BIN**. When the game is done, the editor opens its
   folder and selects the new `.cue` file: open that file in your emulator.
   **☰ → Show Game File** takes you to it again, and **☰ → Save Created Games To…**
   chooses the folder.

Projects and backups are stored outside the application folder (in
`Documents/Spyro Multi-Editor`, apart from Spyro Editor's), so replacing the app with a newer one keeps your work.
On a Mac, macOS asks once whether Spyro Multi-Editor may use your Documents folder;
choose **Allow**. The editor's window appears after you answer. It asks the
same for the Desktop or Downloads folder if your disc image is kept there. If
access was refused, the editor opens a small window that says where to allow it.

## Finding things

The window is laid out by what you are doing. Every feature of earlier versions
is still there and works the same; only where it lives has changed.

- **Your game**, on the left, lists every homeworld with its levels, then your
  own world and the levels you created. Click a level to open it. A level you
  built in one of the game's places shows "built". **Find a level** at the top
  of the list narrows it down.
- **Find any command**, at the top (⌘K on Mac, Ctrl+K on Windows): type what you
  want (a doorway, the music, a random level, Stone Hill) and press Enter. It
  finds every menu command, every card of every tab and every level.
- **Create ▾** makes something new: **New Level…**, **Random Level…**, **Random
  Homeworld…**, **Random Game…** (every level of the game at once), **Random
  Objects…**, **New World…**, then **New Level from Spyro the Dragon…** (greyed on
  this tab: its levels are here already), **New Level from Spyro 2: Ripto's
  Rage!…** and **New Level from Spyro: Year of the Dragon…**.
- **Save** and **Create BIN** come next, then a badge that gives the export check
  in a few words; click it for the full check.
- **☰** holds the project and the editor: **Open Game…**, **Save Level**, **Undo
  Last Change** (the last brush stroke or removal, as ⌘Z / Ctrl+Z), **Open Created
  Level…**, **Copy a Spyro Editor Project In…**, **Start Blank in Current Level…**, **Fill In What the Level Needs…**,
  **Restore Before Clear…**, **Free Deleted Objects' Save Rows…**, **Check for
  Export Issues…**, **Left Out of the Game…**, **Show Game File**,
  **Save Created Games To…**, **Clear Entire
  Project to Base Game…**, **Dark Mode**, **Project Data**, **Check for Updates** and **Help**.
- **☰ → Dark Mode** turns the whole editor dark, every tab and every window, and
  light again when you choose it once more. It is ticked while it is on, and the
  editor starts the way you left it. The level view, the pictures and the colour
  samples look the same in both.
- **Create ▾** and **☰** are the same on all three games' tabs (see *Create ▾ and
  ☰ on every tab* under *Spyro 2: Ripto's Rage!*).
- The **Selected** box at the top of the right-hand panel shows what you clicked
  in the view, whichever tab is open, with everything that acts on it (see
  "What you selected" under the Objects tab). Click its heading to fold it away,
  and again to bring it back. For a tile it offers **Show Tile Tools**, which
  opens the Ground tab.
- The five tabs:
  - **Ground**: the level's tiles: painting, moving, shaping and texturing them.
  - **Objects**: adding objects, Random objects, the list of what the level
    holds, and Recovery.
  - **Look**: this level's name, music, sky and lighting, and colours.
  - **Links**: how Spyro gets into levels and back out: Level Links, the balloon
    route, doorways, the world entrance, portals and Return Home.
  - **Game**: what applies to the whole game: Spyro's colours, the egg thieves'
    colour, Hover, Fly Anywhere, Play as Crash and memory, then the export check
    under "Before you play".

If you used an earlier version: the old **File ▾** and **More ▾** menus are gone.
Their commands that make something new are in **Create**, the rest are in **☰**,
and **Level Links…** and **World's Balloon Route…** are buttons on the Links tab.
The Terrain tab is now **Ground**, and its Doorways and World Entrance cards are
on **Links**. The Environment tab is **Look → Sky and lighting**. Game Settings
and the Colours tab are shared out: the level's name, music and colours are on
**Look**, portals and Return Home on **Links**, and everything for the whole game
on **Game**.

## Save and Create BIN

- **Save** (⌘S on Mac, Ctrl+S on Windows) keeps the open level's changes in your
  project. It does not make a game.
- **Create BIN** saves first, then builds a new BIN and CUE from everything saved
  in the project. When it is done, the editor opens the folder and selects the CUE,
  on all three games' tabs. Your original disc is never changed.
- **☰ → Save Created Games To…** chooses where the games go, for all three games: in
  the project's `output` folder (as before), in a **Created Games** folder next to the
  editor, or in a folder you choose. A new game replaces the last one of the same name
  in that folder, so copy the ones you want to keep. If the folder can't be used, for
  example because its disk is unplugged, the game stays in the project's `output` folder
  and Create BIN says so.
- **Next to the editor** means next to the version you are using: a newer version comes
  in its own folder. On a Mac, move the app out of your Downloads folder first; macOS
  runs a freshly downloaded app from a temporary copy that has no folder of its own.
- Create BIN needs working room on the disk that holds your project: about
  2.1 GB, or 3.3 GB when the project has a level you built. With less it says
  so and starts nothing.
- Create BIN builds the whole project whichever level is open: every level you
  changed or built, your new world, and the Game tab's settings.
- If something cannot be put in the game, the editor says what and where, and
  nothing half-built is written: the game you created last stays exactly as it
  was. **☰ → Check for Export Issues…** (or the badge beside Create BIN) runs the
  same check without building.
- **Fix It For Me**: whenever Create BIN stops on something in your project,
  this button appears beside the message at the bottom of the window (and in
  **Details**). One press gets the game made: the editor runs Create BIN itself,
  as often as it takes, and at the end says everything it did. Each run is a
  whole Create BIN, so a hard case can take several minutes; the status line
  says which try it is on.
  - What it can repair, it repairs. When your new world's homeworld has no
    balloonist (players reach your world by balloon, and he flies Spyro back),
    it stands one with his balloon on open floor near where Spyro arrives, and
    says how far away; move them afterwards if you like. (If you chose a
    doorway into your world as well and none is placed yet, Create BIN places
    it itself, on level open ground near where Spyro arrives in the homeworld
    the world is entered from; in Gnasty's World, which has no free place, it
    says so and you place it yourself.) When your
    world's homeworld has more objects
    than it can hold (82), it first gives back the save rows of objects you
    deleted and then, if needed, takes out loose gems, the least valuable first;
    it says how many and what they were worth, and keeps the level as it was in
    the project's `backups/fix-it` folder. When an object you added has no
    room in its level's texture memory (Year of the Dragon eggs in Artisans, for
    example), Create BIN names it, and Fix It For Me leaves out just that kind
    and makes the rest of your changes there.
  - Anything else, it gets past by making the game **without the part of your
    project that stops it**. It finds that part by trying: a level the message
    names first (a stop while a level you built is made names that level), then
    in halves (everything of yours out once, then the half that still gets past
    the stop, and so on: a level you built, your new world, your changes to one
    of the game's levels, a game setting such as Hover or the colours). It stops
    trying after 40 minutes and says what it found. For one of the game's own
    levels it tries leaving out only one kind of your changes (objects, ground,
    sky, music or name) before the whole level, and when it is the objects,
    only the kinds of object you added
    that cause the stop (every copy of one creature, for example): it puts your
    other objects back and tries the added kinds in halves, which takes a few
    more runs. Saved changes the game cannot take (an egg thief's run moved
    off its ground, for example) are left out by themselves and named each time.
  - Nothing is deleted. A left-out part stays in your project and is only kept
    out of the game. When Fix It For Me has left something out, a window opens
    that says what and why; Create BIN also says it in its window and after
    every game. **☰ → Left Out of the Game…** lists each part with what
    Create BIN said about it, and **Put Back** includes it again. A newer
    version of the editor starts with nothing left out.
  - It is not offered when the computer is the problem (no disc image chosen, a
    full disk, no permission to write): the message then says what to do.
- A terrain shape the game cannot stand on (for example a corner dragged so far
  that the ground folds over itself) raises a red bar with **Show it** and
  **Undo that change**.
- Work the editor does behind the window (object pictures, the lists of Add
  Object, previews, a level's sky or ground being read) that fails opens a small
  **Something did not finish** window saying what did not finish and why, in a
  few words, and writes the details to the editor's session log; the editor keeps
  running and nothing you saved is changed, so carry on or try again. A second
  one while the window is open is added to it. A list that can't be read says so
  in its own window instead of "Reading…" for ever.

## The view

**Edit Map** looks straight down at the whole level; **Game Camera** flies
through it. **Fit All**, **Frame Selection** and **Return to Entry** bring the
view back.

- Click selects. Drag moves what you selected. Double-click opens its settings.
- Right-drag (or middle-drag) pans the map or looks around; the mouse wheel zooms
  the map or moves the camera forward and back.
- Game Camera keys, after clicking in the view: **W A S D** fly, **Q** and **E**
  go up and down, the arrow keys turn.

Shortcuts for the level only work after you click in the view. While you are
typing in a box, keys only affect that box. Changes to objects are written when
you leave a level or close the editor; terrain changes ask first.

## Ground tab

- **Ground** (in a level you build: New Level or Start Blank): nine buttons —
  Grass, Dirt, Stone, Sand, Snow, Wood, Water, Lava and Goo. Click one, then
  click tiles in the view to paint them; selected tiles take it at once. A ground
  sets both how a tile looks (a texture from one of the game's own levels) and
  what Spyro finds on it: water, lava and goo cost him a life, as in the game.
  Esc or **Stop Painting** goes back to selecting tiles.
- **Tiles**: click a tile to select it; ⌘-click (Ctrl-click on Windows) selects
  several; drag to move; Shift-drag to change height. **Move Tile…** and
  **Edit Corner…** take exact amounts. **Raise**, **Lower** and **Reset Height**
  work on the selected tile. Corners that several tiles share move together,
  as they do in the game. The Tiles card names the selected tile's kind (solid
  ground, water, …). On another tab, the Selected box's **Show Tile Tools**
  brings you back here.
- **Tile Type…** changes what Spyro finds on the selected tiles: solid ground,
  water, lava or ooze, a supercharge ramp, and whatever else the level already
  defines. Spyro cannot swim: water, lava and ooze cost him a life (he sinks; the
  "at once" kinds take it immediately). The picture of the tile stays; use
  **Choose Texture…** for that. Changing a pond tile to solid ground lets Spyro
  stand on it unharmed; changing grass to water makes him sink. **Undo Terrain**
  puts the kind back. Only tiles whose collision matches the tile can be changed;
  the editor says so otherwise. In a level you build (New Level or Start Blank)
  Tile Type offers water, lava, ooze, a supercharge ramp and an invisible wall,
  which the game handles in any level. Charging down a supercharge ramp needs
  Spyro's supercharge moves, which only the levels with supercharge ramps of their
  own have (Magic Crafters, High Caves, Wizard Peak, Tree Tops, Lofty Castle,
  Haunted Towers, Twilight Harbor). In any other level Create BIN adds them,
  which takes about 14 KB of the level's memory. Peacekeepers, Beast Makers,
  Misty Bog, Dream Weavers and Dark Passage are too full for them: there Tile Type
  says so, unless **Game → Memory** is set to Emulator (8 MB RAM).
  **A supercharge track:** Spyro speeds up only charging *down* supercharge ground,
  and he is supercharged once he is fast enough: give a straight downhill strip of
  tiles (12 to 18 degrees; Spyro walks back up anything under 20) the supercharge
  ramp kind, about 740 units long at 15 degrees (longer when gentler), and keep it
  clear. Supercharged, he stays supercharged on any ground while you hold the
  charge, and breaks a **metal chest** (Add Object › Chests & Containers › Metal
  chest, from Peace Keepers, Terrace Village or Haunted Towers) that a charge or a
  flame only bounces off. Add Object refuses a metal chest in a level with no
  supercharge ground, and says why.
- **Add Terrain** copies the selected tile so you can move the copy into place.
  **Remove Terrain** (or Delete in the view) takes the selected tiles out.
  **Undo Terrain** puts the selected tile back the way it was, or brings removed
  tiles back.
- **Brush**: Raise, Lower, Smooth, Level or Restore the ground under the circle.
  Keys 1 to 5 choose a brush; 0 or Esc switches it off. **Undo Stroke** is
  ⌘Z / Ctrl+Z in the view; **Redo Stroke** is ⇧⌘Z / Ctrl+Y. With **Whole tiles**
  ticked the brush moves every tile it touches evenly. Brushes switch off when
  you leave the Ground tab.
- **Textures**: **Choose Texture…**, then click tiles to paint them. Esc stops.
- **Corner by corner** moves one corner at a time.
- **Restore Original Terrain…** undoes every terrain change in the level, after
  asking.

The exporter updates what you see, the distant version of the level, visibility
and collision together. A corner shared by several tiles moves with all of them.
The game's level format has limits, and the editor now refuses a change at the
moment you make it, in plain words, rather than at Create BIN:

- A tile the game has no collision under (scenery: walls, decoration, the
  underside of things) cannot be moved; Spyro never touches it, and the game
  cannot store a change to the picture alone.
- Within one piece of collision, corners can differ by at most 255 in height.
  To go higher or lower, raise or lower the neighbouring tiles too, or use the
  brush for a slope. Ground must not fold over itself.
- Ground needs 64 units of clear space under anything above it, so a tile
  under a low bridge or arch cannot be changed.
- The game looks ground up in a grid of 256-unit cells and keeps a fixed-size
  table for it; a tile cannot cross into another cell when the level's table
  has no spare room. The message tells you the range it can stay in.
- Each part of the level stores its heights within a band of 1023 and its
  sideways positions within 2047; Lower now works down to the bottom of that
  band, because the editor moves the band when needed.

A brush stroke simply leaves the corners it cannot move where they are and
says how many. Translucent original tiles cannot currently be copied or removed.

Doorways and the World Entrance, which used to be on this tab, are on the Links
tab.

## Objects tab

**Add to this level**

- **Add object…** searches every object from every level. Choose one, check its
  preview, then place it. The window checks in the background whether the
  object fits this level; you can keep searching while it checks. Esc cancels a
  placement.
- **Add dragonfly egg** and **Add sign** place the editor's own collectibles and
  readable signs (see below).
- **Add a gem or copy an object…** offers the standard gems and copies of what
  is already in the level.
- **Collectibles › Objectives** holds the other games' collectibles: **Spyro 2's
  orb** (with your Spyro 2 disc, chosen on the Spyro 2 tab) and **Year of the
  Dragon's egg** (with that disc, chosen in Look › Music). The orb bounces and
  turns as in Spyro 2; touched, it flashes, plays Spyro 2's orb sound and shows
  Spyro 2's own orb counter at the bottom of the screen (its orb, numbers and
  letters, all pictures from your Spyro 2 disc). The egg stands still, as in its own game, and hatches when touched.
  They are counted as the game
  counts its own: the inventory shows each kind found and placed, level by level
  and for the whole game (the extra column shows orbs and Year of the Dragon eggs
  in turn); a Year of the Dragon egg is one of the game's eggs; 100% is every
  dragon, egg and orb with 12,000 treasure; the memory card keeps them; and the
  doorway to Gnasty's Loot asks for them (Game › Gnasty's Loot doorway). Orbs go
  in the game's own levels and your new level, not yet in a new world's levels.
  A game has orbs and Year of the Dragon eggs or dragonfly eggs, not both.
  When a Year of the Dragon egg hatches, Spyro turns to face it once he stands
  still (as he does in Year of the Dragon), and keeps facing it afterwards.

**Random objects** fills a level you built with enemies, chests, gems, dragons
and the way out (see Random objects under Random levels).

**Objects in this level** lists what the level holds; **Find placed objects…**
and the category list narrow it down.

**Recovery** holds **Restore entire level** and **Restore Before Clear…** (also
in **☰**).

### What you selected

Select an object in the view and the **Selected** box at the top of the
right-hand panel holds everything that acts on it, whichever tab is open:

- **Edit…** changes the name, gem or reward value, position and facing.
- **Replace…** swaps a chest or enemy for another kind known to work in this level.
- **Copy** and **Paste** (⌘C / ⌘V, or Ctrl+C / Ctrl+V, in the view) duplicate the
  selected object at the pointer.
- **Undo** puts the selected object back the way it is in the original game.
- **Remove** (or the Delete key in the view) takes the object out and leaves
  nothing selected. **Undo last removal** (⌘Z / Ctrl+Z in the view) brings it
  back.
- **Height and ground** slides the object up or down, keeps it on the ground
  while you drag it, or jumps it to the floor above or below.
- **What it gives** appears for an enemy, a chest or anything else that pays out
  a gem when beaten or opened: choose any of the five gems (red 1, green 2, blue
  5, gold 10, pink 25) and that is what Spyro gets. It works for the level's own
  creatures and for ones you added from other levels; the level's treasure total
  follows. A creature that gives nothing in the game (it gives butterflies, or
  comes back to life) has no such choice.
- For an egg thief (and any object that walks a route): **Edit Route…** and the
  **Its run** tools (see An egg thief's run). An egg thief you added shows these
  and **What it gives** too; before 2.5 they did not appear for one.

Dragons keep their pedestal and rescue scene with them when moved. The ENTRY
marker is where Spyro lands when he flies into the level. Double-click a dragon
statue to give it your own color.

### Objects from other levels

Different levels sometimes reuse an object number for a different look or
behavior, so check the source name and the preview. Some objects need artwork,
sounds or helper objects the destination level has no room for; the window
explains those cases.

If an object does not fit, choose **Find space for this object…**. The editor
tries the object's versions one by one, shows its progress, and lists each way
to make room as soon as it finds one; **Stop searching** ends the search early.
Nothing is removed automatically: remove what you choose, then open
**Add object…** again. When no combination of original objects would make
room, it says so, and removing objects you added or choosing a smaller object
is the way forward. **Only what fits here** lists only objects whose check has
finished successfully.

Removing one copy of an object frees its slot, but its model and textures may
still be needed by other copies. That is why the number of removed objects alone
cannot predict whether a new enemy will fit.

### Dragonfly eggs and signs

These come from the Japanese version of the game, so the editor asks for your
own unchanged Japanese disc the first time.

- **Dragonfly eggs** come in seven colors. Select an egg and choose **Edit…** to
  recolor it. The game's inventory shows eggs collected and available for the
  whole game and per level, under a spinning gold egg. Collected eggs are saved
  with the ordinary game save and count toward completion.
- **Signs** show your message when Spyro stands next to them: up to three lines
  of 24 characters, in the game's own letters (A–Z, 0–9, space and `! ? . ,`;
  lowercase is shown in capitals). Select a sign and choose **Edit…** to type it.
  When several signs are close together the game shows one message at a time.

### Crash Bandicoot boxes

**Crash crate**, **TNT crate** and **Nitro crate** (Interactive › Crash Bandicoot) use
box art and sounds from Crash Bandicoot: Warped (USA). Press **Choose Crash disc…**
in the Add Object browser once and pick your copy; it is only read. They can go in
any ground level (not the flight levels).

- **Crash crate** breaks when Spyro flames it, charges it or lands on it (he
  bounces, Crash style). Choose its contents in the list: a red, green, blue, gold
  or purple gem, which counts toward the level's treasure, or a butterfly. Broken
  crates stay broken, like Spyro's baskets.
- **TNT crate**: landing on it bounces Spyro and starts 3, 2, 1, with beeps; then it
  explodes. Flame or charge sets it off at once. Spyro loses one Sparx level if he
  is within about two crate widths. The blast breaks nearby crates and baskets and
  sets off nearby TNT and Nitro.
- **Nitro crate** hops and rattles. Anything touching it (walking into it, charging,
  landing on it) makes it explode and takes all of Spyro's health. Flame it from a
  distance, or set it off with a TNT blast.

### Crash Bandicoot enemies

**Crash frog**, **Crash knight** and **Crash wizard** (Enemies › Crash Bandicoot) are
Crash Bandicoot: Warped's medieval enemies, converted from your Crash disc with their
own models, textures, animations and sounds (choose the disc as for the boxes). They
can go in any ground level.

- **Crash frog** sits croaking, then hops towards Spyro when it sees him. Touching it
  costs a Sparx level. It leaves a butterfly.
- **Crash knight** turns to face Spyro, marches up to him and swings his sword; a hit
  costs a Sparx level. He walks back to his spot when Spyro gets away. He drops a
  green gem (2).
- **Crash wizard** stands his ground, turns to face Spyro and casts a zap when Spyro
  is close and in front of him; it costs a Sparx level. He drops a blue gem (5).
- Flame, charge or jump on any of them and they are knocked flying, Crash style
  (jumping on one bounces Spyro off). The wizard's robe blows off first. Their gems
  count toward the level's treasure.
- Frogs and knights move up to about 100 units from where you put them and keep
  their height, so place them on level ground away from edges. Wizards do not move.

Use a separate memory card for each edited game.

### Teal and rainbow gems

**Add object… → Collectibles → Gems** has **Teal gem (50)** and
**Rainbow gem (100)**: double-size gems that add 50 or 100 to collected
treasure and to the level's total. In the game they tumble and shine exactly
like the original gems; the rainbow gem cycles red, gold, green, teal, blue and
purple. They use only your USA disc.

**Add object… → Interactive → Chests & Containers** has **Spring chest (Teal
reward)** and **Spring chest (Rainbow reward)**: the game's own spring chest
holding a teal or rainbow gem. Flame it or charge it and the gem springs up out
of the lid; Spyro has to grab it quickly, or it vanishes in a burst of sparkles
and the chest closes, ready to be opened again (jumping onto the lid does not
open it, as with any spring chest). The gem adds 50 or 100 to collected
treasure and to the level's total, and once collected the chest is gone for
good. They can be placed wherever a spring chest can (not in Artisans, Gnorc
Cove or Twilight Harbor, which have no room for one), in the game's own levels
and in levels you build.

### Replace a Flight gate

In a flight level, select an original gate and choose **Replace Flight gate…**.
Pick a replacement, review its time bonus and fit check, then choose
**Replace gate**. **Undo** restores the original.

## Look tab

How the open level looks and sounds. What you choose is kept in your project as
soon as you apply it (the dragon statues' colour with the level, so press
**Save**), and Create BIN puts it in the game.

- **A level you built** (New Level, a random level, Start Blank, a level from
  another game) shows its own settings first: its name, where Spyro starts, its
  sky colour, its skybox (your own, or borrow a level's sky) and **Import a
  sky…**.
- **Level name** (one of the game's levels) changes the name on portals, loading
  screens and in the guidebook (capital letters, spaces and apostrophes).
- **Music** picks the level's track, for a level you built too (a random level,
  a New Level): **Save Music** keeps it in the level. The list has a heading per
  game: Spyro the Dragon's own tracks, **Spyro 2: Ripto's Rage!**'s 38 songs
  (named after the levels that play them), **Spyro: Year of the Dragon**'s 34
  level songs (named after the level that plays each), then the other games'
  (Crash Bandicoot: Warped). Create BIN copies a Year of the Dragon song byte for
  byte from your Year of the Dragon disc (**Year of the Dragon disc…** under the
  list) the same way: Lost Fleet's into the place it always took, the others into
  whichever free place is left (Super Bonus Round's, at 4:35, is longer than any
  place and is greyed out). Create BIN copies a Spyro 2 song byte
  for byte from your Spyro 2 disc (**Spyro 2 disc…** under the list, or the one
  open on the Spyro 2 tab) into one of the game's **eight free song places**,
  so the disc stays the same size. So a game holds eight songs from other games
  (Spyro 2's, Crash's and Year of the Dragon's together; one song counts once,
  however many levels play it); once all eight places are taken, the others
  are greyed out and say which songs in which levels hold them. Two of the
  places are tracks the game never plays. The other six are the second copies
  of six late-music songs the game has twice, byte for byte (the songs a level
  switches to after 8 to 12 minutes): a game with three songs from other games
  or more plays the first copy of those late-music songs instead, which sounds
  the same. A New Level and the levels of your world play Spyro the Dragon's
  own tracks only.
- **Sky and lighting**: the level's sky (below).
- **This level's colours**: its enemies, chests, dragons and animals (below).
- **Level details** says how many tiles and objects the level has and what you
  have changed in it.

### Brand-new songs

**Look › Music › Make a new song…**, on all three game tabs, makes a song nobody
has heard before. The tune, chords and rhythm are new. The instruments are single
sounds picked out of the music on your own discs, so open the disc of each game
whose sounds you want on its tab. The editor contains no game music.

1. Pick a **Mood** (the one that suits the level is chosen for you), **How busy**
   the song is, and the games whose sounds it uses.
2. Press **Play** to hear it, twice through and to its end, where it fades away as
   the games' own songs do (the game then starts it again).
3. **Another One** rolls a different song. **The One Before** goes back, and
   **Heard so far** lists the last songs you listened to.
4. **Use in** *the level* gives it to the open level. **Put Back the Song Before**
   on the Music card takes it back. **Save as WAV…** keeps it as a sound file.

Every song has a **Song number**. The same number, mood, busyness and games make
the same song again, so you can write one down and share it.

**Random Level…** has **Brand-new song (made from the seed)** in its Music list, and
**Random Game…** has **Brand-new songs**, which gives each level it makes a song that
suits what it looks like and is unlike its neighbours' songs: levels of one homeworld
differ in speed, instruments, beat and how their songs begin.

**Create BIN** makes the songs again from your discs and puts them in the game,
where they play round and round. A level of your own (a New Level or a level of your
new world) plays Spyro the Dragon's own tracks only. When a game has no place left
for another song, the window says which levels to free one from; levels can share a
song.

### Sky and lighting

Recolor the level's sky, borrow another level's sky, use a ready-made one, or
import your own. The 3D view (Game Camera) shows the sky the game will draw
behind the level: the original, your recoloured or borrowed one, or the one you
imported, updated when you click **Apply Sky**, **Restore Original Sky** or
change a level of your own's skybox.

#### Importing a sky

**Import a sky** takes a 360° panorama picture (PNG, JPEG, WebP or BMP; twice as
wide as it is tall, as skybox makers export them), a sky model (OBJ or FBX, with
its textures next to it or packed inside), or a `.sky` file. In a game level
choose the **Import a sky** mode in Sky and lighting and **Choose Sky File…**; in
a level of your own use **Import a sky…** in the level's own settings at the top
of the Look tab.

Spyro skies are made of coloured triangles around the player, not pictures, so
the editor converts what you choose and shows exactly what the game will draw
before you use it:

- **Detail** sets the number of triangles (1,000–4,000; the game's own skies use
  250–4,300). More detail keeps sharper shapes but makes the level bigger
  (about 20–55 KB). Small details such as single stars or writing soften.
- **Turn** turns the sky around the player. Without it, the middle of the
  picture faces east (+X; right in the Map view, where north is up).
- **Flip left and right** is for a model made to be looked at from outside,
  whose pictures read backwards from inside.
- A model is seen from its centre. Parts it leaves open, such as a dome without
  a floor, continue its nearest colours.

### This level's colours

The open level's enemies, chests, dragons and animals, each drawn as it will
look, in four lists. Click a kind's colour to choose one of the quick colours or
type one as #RRGGBB and press **Use**; **Its own** puts it back. **Randomize**
beside a list gives that list's kinds other colours (press again for others),
**Randomize All** does every list at once, and **Their Own Colours** clears them.
A colour is for this level only, so the same gnorc or chest can be red in
Artisans and blue in Dark Hollow. A thing keeps its shading, and what is of
another colour on it (skin, armour, eyes) stays; a thing with no colour of its
own (grey metal, stone) takes the colour all over. In a level you built the card
lists what you placed in it. Two kinds that share a texture share its colour.

- **The whole game**: **Randomize Every Level** gives the enemies, chests and
  animals of every one of the game's levels other colours at once, each level
  its own (press again for others); **Every Level Its Own** clears them all.
  Levels you built and your world's levels keep what they have: open one and
  use Randomize All there.
- **Dragons**: **Dragon statues** sets one crystal colour for every dragon
  statue of the level (their own is green). It is kept with the level, so
  press **Save**. One statue alone can still be given a colour in its Edit
  window (Selected box). The **fairy at a freed dragon's pedestal** is
  listed too. The dragon who steps out of the statue for his speech keeps his
  own colours.
- The Green Wizard in three levels and Haunted Towers' Summoning Wizard are
  not listed: the editor cannot read their models' colours yet.

## Links tab

How Spyro gets into levels and back out, and how the whole game hangs together.

- **The whole game**: **Level Links…** shows every homeworld's doorways and every
  level's Return Home on one page; **World's Balloon Route…** places your world
  among the balloonists' worlds; **New World…** is the same as **Create → New
  World…**. All three are described below.
- **Doorways**: in a homeworld you rebuilt and in your world's homeworld (below).
- **World Entrance**: in the game's homeworlds, an optional doorway into your
  world (below).
- **Portals & Return Home**: choose where each portal leads and where Return
  Home goes. **Open Level Links…** at the top opens Level Links. **Select
  Portal** moves the trigger, lettering and travel path together; move the
  stone arch with the Ground tab's tools.

### Level Links: the way in and the way back

**Level Links…** (or **Open Level Links…** in Portals & Return Home) shows on one
page how Spyro gets into every level and back out:

- **Doorways**: every homeworld's doorways, named by the level they lead to in
  the game, each with a **leads to** list: the game's levels, your new level
  (Create → New Level…) and the levels you built in the game's places, by the
  names you gave them. A level you built in Stone Hill's place is reached by
  the Stone Hill doorway without any change here.
- Choose another level for a doorway and it is saved at once. **Return Home
  from that level then brings Spyro back out of that same doorway**, and the
  level the doorway led to before comes back out of the doorway that still
  leads there. Choosing the game's own level again puts the doorway back.
- **Return Home**: for every level, where its Return Home vortex (and Exit Level
  in the pause menu) brings Spyro back out. **Automatic** is the doorway that
  leads to the level; choose another doorway only if you want him to come out
  somewhere else. Each row also says whether the level has its Return Home
  vortex: a level you built needs one added (☰ → Fill In What the Level
  Needs…, or Add Object: search for "Return Home"), or Spyro can leave it only by
  Exit Level.
- At the top, plain sentences say what needs looking at: a level no doorway
  leads to, two doorways to one level (and which one Return Home uses), a level
  without its vortex, or a link Create BIN cannot make, with a button where one
  press puts it right.
- A homeworld you rebuilt (Start Blank or Random Homeworld) keeps one doorway
  for each of its own levels, each always leading to the level in that place;
  move, add or remove them with the Doorways card on the Links tab in that
  homeworld.
- Your own world (Create → New World…) is summed up at the foot, starting with
  one sentence on how players get there and back, for example "Players reach
  GLOOMY FEN by balloon: Artisans' balloonist flies Spyro there once he has
  found 50 treasure, and GLOOMY FEN's balloonist NILS flies him back to
  Artisans (and on to Peace Keepers)." Then whether its balloonist stands in
  its homeworld, which of its levels have a doorway there, and a doorway into
  it only if you chose one; with buttons to open the homeworlds and the balloon
  route. The homeworld whose balloonist flies Spyro to your world says so in
  its own part of the window.
- **Undo Last Change** takes the last change back. Create BIN puts the links in
  the game.

### Your world on the balloon route

The game's balloonists fly Spyro from world to world in a fixed order, each once
Spyro has done what he asks (ten dragons in Artisans, 1,200 treasure in Peace
Keepers, and so on). **World's Balloon Route…** gives your world (Create → New
World…) a place in that order.

- The window starts by saying how players reach your world and come back, in
  the same words as Level Links, and what your world's homeworld still needs.
- **Your world comes** after one of the game's six homeworlds: "After Dream
  Weavers, before Gnasty's World", for one. The balloonist of the homeworld
  before it then flies Spyro to your world, your world's own balloonist flies him
  back and on to the world that used to come next, and every balloonist's menu
  lists your world in its place once it is open.
- **To fly Spyro to your world** the balloonist before it asks for what you
  choose: nothing, a number of dragons rescued, an amount of treasure found, or a
  number of dragon eggs recovered, counted over the whole game. **To fly Spyro
  on**, your world's balloonist asks for what you choose in the same way. A new
  place starts from the game's own pace: free to your world, and what the game
  asks at that point to fly on. Dragons and treasure of your world's levels
  count; dragon eggs are the twelve the game's thieves carry.
- A balloonist who asks for something else than he does in the game says so in
  his own words ("Come back when you have rescued 40 dragons."), and invites
  Spyro to the right world by name.
- **Your world's balloonist** has a name of your choosing (his talk is headed
  with it). He stands in your world's homeworld with his balloon: New World puts
  him there, **Objects → Random objects** places him ("The way out"), or add a
  balloonist with **Add object…**. If he is missing, Create BIN stops and Fix It
  For Me stands him near where Spyro arrives.
- **After Gnasty's World** your world is the last on the route: Gnasty's World's
  balloonist opens it with everything else and can ask for nothing; your world's
  balloonist then flies Spyro back to any world.
- **Not on the balloon route (a doorway instead)**: the balloonists do not know
  your world; players walk in through its doorway (the World Entrance card on
  the Links tab of the homeworld it is entered from) and out through its
  homeworld's doorway back.
- A world that has no place chosen follows the homeworld chosen in the New World
  window, with the game's own pace: free to your world, the game's price to fly on.
- The balloon sets Spyro down where your world's homeworld starts.

With your world on the route, a saved game made before (from the original game
or an earlier export) may find one more world open than it had.

### Doorways in a homeworld you rebuild

A homeworld you rebuilt with Start Blank (Artisans, Peace Keepers, Magic Crafters,
Beast Makers, Dream Weavers or Gnasty's World) has a **Doorways** card on the
Links tab. Other levels show it too, with the reason they cannot have doorways:
the game keeps its doorway code in the homeworlds only.

- **Add Doorway…** asks where it leads (the levels that homeworld's own doorways
  lead to; each level has one doorway), its **shape** from nine pictures — Stone
  Arch, Pointed Arch, Square Gate, Round Ring, Wide Arch, Hex Gate, Tall Arch,
  Gable Gate and Slanted Gate — its size,
  and its frame's texture (the same texture grid as Choose Texture…). It stands
  on the selected tile, or on the ground in front of the camera, facing the
  camera: Spyro walks into it away from you.
- Select a doorway in the list, or click its frame in the view. **◀ ▲ ▼ ▶** move it
  16 units (west, north, south, east as in the Map view), **Up**/**Down** 8 units;
  **To Selected Tile** and **In Front of Camera** put it somewhere new; **⟲ ⟳**
  turn it 15° or 90°. **Shape…** changes its shape or size, **Leads To…** where it
  goes, **Front Texture…** and **Side Texture…** its frame's look, and **Remove
  Doorway** takes it out with its frame.
- The frame is made of ordinary tiles. Selecting a doorway selects its whole
  frame, so the Ground tab's Ground card or Choose Texture… repaint it in one
  go; click single frame tiles to paint them one by one. Moving, turning or
  reshaping the doorway rebuilds the frame there and keeps its textures.
- In the game the opening shows the sky of the level it leads to. Spyro walks in,
  the level loads, and Return Home or Exit Level brings him back out of the same
  doorway. The game draws a doorway's sky inside an opening of at most ten
  corners that never bends inwards; the shapes are made that way.
- Doorways made before this tool (such as Lost Fleet's) keep working as they
  were; the first change finds their frame and moves it with them.
- Your new world's homeworld (Create → New World…) has the same card: a doorway
  to each of the world's levels. It needs no doorway back out: your world's
  balloonist flies Spyro back. Only if you chose a doorway into your world as
  well (below) does it offer one back to the game's homeworld the world is
  entered from (listed as "the way back out of your world").

### World Entrance: a doorway into your world as well (optional)

If you want players to be able to walk into your world (Create → New World…)
through a doorway too, open one of the game's homeworlds: its Links tab has a
**World Entrance** card. While your world is reached by balloon only, the card
says so and offers **Add a Doorway As Well…** (or **Build It As Well** for a
doorway placed there before). With a doorway, your world's homeworld also needs
its doorway back out to that homeworld (Doorways card, **Add Doorway…**, then the
homeworld's name). **Remove Entrance** makes the world balloon-only again.

- **Add a Doorway As Well…** (or **Place Entrance…**) asks for the doorway's
  shape (the same shapes as the Doorways card) and size, and puts it on the
  selected tile or on the ground in front of the camera, facing the camera:
  Spyro walks into it away from you. Give it open, level ground in front: coming
  back, Spyro walks out of it a good way, as he does from the homeworld's own
  doorways.
- **◀ ▲ ▼ ▶**, **Up**/**Down**, **To Selected Tile**, **In Front of Camera** and
  **⟲ ⟳** move and turn it; **Shape…** changes its shape or size; **Front
  Texture…** and **Side Texture…** pick its frame's look from the homeworld's own
  textures (until you do, it uses the texture of the homeworld's own arches);
  **Remove Entrance** takes it out. The view draws it over the level; it becomes
  part of the homeworld when Create BIN builds the game.
- In another homeworld the card says where the world is entered from;
  **Use This Homeworld** moves the entrance there.
- The homeworld keeps its own five doorways (four in Gnasty's World): the
  entrance is a sixth, the most the game allows.
- Its opening shows your world's sky. A homeworld has little spare memory, so the
  card checks it: Artisans and Gnasty's World have room for a whole sky; Peace
  Keepers, Magic Crafters, Beast Makers and Dream Weavers take the part of the
  sky near the horizon (or just its colour) on a PlayStation, and the whole sky
  with **Game → Memory → Emulator (8 MB RAM)**.
- Leaving your world's homeworld through its doorway home brings Spyro back out
  of the entrance. Add that doorway with the Doorways card in your world's
  homeworld (**Add Doorway…**, then the homeworld's name). Create BIN asks for
  both together: an entrance without a way back would trap Spyro in your world.

## Game tab

What applies to the whole game you create, in every level. What you choose is
saved at once and Create BIN puts it in the game; Create BIN can make a game
with only these settings, without any level edits.

- **Spyro's colours**: give Spyro any colours you like, part by part: **Body**
  (head, back, legs, snout and tail), **Belly**, **Horns**, **Head spikes** (the
  spiky fins behind his head), **Wing frame**, **Wing skin**, **Tail tip**,
  **Eyes** and **Pupils**. The picture at the top of the card is Spyro as he
  will look in the game, redrawn as you choose. Click a part's colour to choose:
  a quick colour, the **Hue**, **Richness** and **Brightness** sliders, or a
  colour typed as #RRGGBB (the picture tries it on while you choose), then **Use
  this colour**. The small square in the corner of a changed part is his own
  colour, and **His own** puts it back. The looks under the picture (**Ember**,
  **Ice**, **Emerald**, **Gold**, **Shadow**) set every part at once,
  **Surprise me** makes one up, and **Classic** gives him his own colours again.
  Each part keeps his shading, and the colours are in every level, on the title
  screen, the loading screens and in the cutscenes. They are saved with the
  project. **A look for one level**: set **Colours for** at the top of the
  card to the open level, then choose a look or change a part; Spyro has it in
  that level only (Classic there gives him his own colours in that level,
  whatever the rest of the game has). **Same as the Whole Game** takes the
  level's look away again. The title screen and cutscenes always have the whole
  game's look.
- **Egg thieves' colour**: the egg thieves' robes in any colour in place of
  their blue: pick one of the ready colours, type one as #RRGGBB and press **Use
  This Colour**, or **Surprise me**; **Their own blue** puts it back. The card
  draws a thief in the colour. It is the same in every level that has thieves and
  for thieves you add to levels you build; they keep their shading and their
  eyes. In High Caves the tornado wizards wear the same cloth as the thieves, so
  they change with them.
- **Hover**: tick **Let Spyro hover (from Spyro 3)** and, in the games you
  create, pressing ▲ while gliding makes Spyro flutter: he beats his wings
  quickly, rises about as high as a short jump and drifts on a little before he
  drops, as in Spyro 2 and 3: good for a ledge just out of reach. As in those
  games he can't glide again until he lands. It is in every level of the game;
  unticked, ▲ in a glide drops Spyro straight down as in the original game. It
  is saved with the project. The wing flap is the flight levels' own, which
  Create BIN adds to each level that has room for it on a PlayStation; Tree
  Tops, Haunted Towers and Twilight Harbor have none, so there Spyro hovers
  without flapping. In levels where Fly Anywhere is on, Spyro flies instead of
  gliding, so there is no glide to hover from.
- **Sparx points to treasure**: tick it and, in the games you create, holding L2
  and R2 together (or clicking the left stick) sends Sparx out toward the nearest
  treasure you haven't found: a gem on the ground, or a chest or enemy that still
  holds one. When nothing is left he faces you and shakes his head. Spyro needs
  Sparx with him. Each button alone turns the camera as before. A few levels have
  no memory to spare for it on a PlayStation's 2 MB (Create BIN names them).
- **Skill points in every level**: tick it and each level of the games you create
  gets one extra challenge, as in Spyro 2 and Year of the Dragon. Pause the game to
  read the level's challenge and how many you have. Earning one gives an extra life
  and is saved with your game; losing a life starts the count again. A level you
  make anew, or change a lot, gets a challenge made for what stands in it. The
  original levels' challenges are listed on the card, closed at first because they
  give the surprises away. A new world's own levels have none yet.
- **Spyro's look**: choose **Spyro 2's Spyro (from your Spyro 2 disc)** and, in
  the games you create, Spyro 2's own Spyro takes Spyro's place, with Spyro 2's
  own animations in step with every move: standing, running, jumping, gliding,
  charging, flaming, rolling, hurt, losing a life, waiting, flying in the flight
  levels, swimming (in levels from Spyro 2 and Year of the Dragon) and hovering
  (his own wing flap). In the films (a dragon's rescue, flying into or out of a
  level, the title) the game's own Spyro shows. Spyro's colours colour him too.
  He needs memory in every level: with the 8 MB setting every level has him
  (the fullest with fewer frames of his moves, or only his main ones); on a
  PlayStation's 2 MB, 14 of the game's levels have no room and keep the game's
  own Spyro, and some have only part of him (Create BIN names them). In a few
  levels with no picture memory to spare he has his colours painted on. It
  needs your Spyro 2: Ripto's Rage! (USA) disc, chosen on the Spyro 2 tab, and it
  can't go with Play as Crash. **Spyro the Dragon's own Spyro** puts him back.
- **Play as Hunter**: under **Spyro's look**, choose **Play as Hunter (Year of
  the Dragon disc)** and Hunter the cheetah takes Spyro's place in the
  games you create. Circle shoots his bow instead of flaming: the arrow goes to
  the nearest enemy, chest or vase in front of him and does what Spyro's flame
  does. Hold Square and he runs on all fours, faster than Spyro charges, and
  swings his bow at what the charge rams. An arrow that meets something the flame
  can't hurt bounces off with a clink; it flies a short way and sinks at the end.
  Gliding brings out the wings he wears in Year of
  the Dragon's speedways; with Hover on he flaps them. He talks to the dragons
  he frees, and swims in levels from Spyro 2 and Year of the Dragon. The life
  counter shows his face. His legs keep pace with the ground, so he walks, jogs or
  runs by how fast he goes, also round a dragon he has freed. Flying into or out
  of a level and the title still show Spyro, and Spyro's colours don't colour him.
  With the 8 MB setting every level has him, but for a few very full random ones (Create
  BIN names them). On a PlayStation's
  2 MB, 18 of the game's levels have no room and keep Spyro (Create BIN names
  them), though the faster charge is there too. It needs your Spyro: Year of the
  Dragon (USA) disc, chosen on its tab, and it can't go with Play as Crash.
- **Play as Ripto**: under **Spyro's look**, choose **Play as Ripto (Spyro 2
  disc)** and Ripto takes Spyro's place in the games you create. Circle shoots
  red lightning from his scepter instead of flaming: it goes to the nearest
  enemy, chest or vase in front of him and does what Spyro's flame does. Hold
  Square and he runs with his head down, as fast as Spyro charges, and slams his
  scepter down on what the charge rams. A bolt bounces off what the flame can't
  hurt. He glides on his tall collar, and swims in levels from Spyro 2 and Year
  of the Dragon. While a fairy's
  superflame is on him, his eyes glow as they do in his last fight, and every
  shot is three bolts. His face counts the lives. As with Hunter, 8 MB under
  **Memory** has him in every one of the game's own levels, and with 2 MB he
  fits 17 of the 35. It needs your Spyro 2: Ripto's Rage! (USA) disc, chosen on
  the Spyro 2 tab, and it can't go with Play as Crash.
- **Fly Anywhere**: tick **Let Spyro fly in every level** and the game you
  export lets Spyro fly in every normal level the way he does in Gnasty's Loot:
  jump, then press ✕ again in the air. Steer with the direction buttons; land by
  flying down to the ground. Open **Choose levels** to tick only the levels you
  want instead; everywhere else Spyro moves as in the original game. A level of
  your own flies whenever at least one level is ticked. It is off unless you
  turn it on, it is saved with the project, and unticking everything gives back
  the game's normal gliding in the next Create BIN. The five flight levels keep
  their own rules. This is separate from the editor's **Game Camera**, which
  always flies.
- **Play as Crash**: Crash Bandicoot takes Spyro's place in the levels you tick.
  His model, animations and sounds come from your Crash Bandicoot: Warped disc
  (chosen with **Choose Crash disc…**, as for the Crash boxes). Each level needs
  about 70 KB of free game memory: Create BIN names any of the game's own levels
  that are too full, and levels you clear with Start Blank or build with New
  Level have room.
- **Gnasty's Loot doorway**: what opens the doorway to Gnasty's Loot, the end of
  the game. **Everything** (the game's own rule, and the default) asks for every
  dragon, egg and orb the game holds and 12,000 treasure; **a whole-game total**
  asks for that many dragons, eggs and orbs found in all; **a completion
  percentage** asks for that much on the inventory's percentage (which counts
  every kind the game holds). Create BIN writes it into the game last and says
  what the game holds.
- **Memory**: how much memory the games you create may use. **Emulator (8 MB
  RAM)** is the usual choice and what a project has until you choose: each
  level's objects load into the extra memory DuckStation has with Settings ›
  Console › Enable 8MB RAM, so levels hold more. A game made this way still
  plays on a normal 2 MB set-up wherever its levels fit 2 MB, and Create BIN
  says which levels need 8 MB. Choose **PlayStation (2 MB)** for a real console
  or a disc: every level must then fit 2 MB and Create BIN stops when one does
  not. (The 8 MB setting goes into the unchanged USA game only; with any other
  game open, games are made for 2 MB as before.)
- **Before you play**: the export check lists anything that would stop Create
  BIN, the same as the badge in the top bar and **☰ → Check for Export
  Issues…**.

## Levels of your own

- **Create → New Level…** starts a level of your own that opens when you choose
  New Game. It begins as a meadow that already looks like a Spyro level: grass,
  a stone path from the start, a ramp up to a raised ledge, a pond with a sand
  rim, and Artisans' sky. Repaint it with the Ground tab's **Ground** card, move
  or remove its tiles and add your own. It uses the same Ground and Objects
  tools. A project holds one such
  level: if you already have one, the editor asks before replacing it and keeps
  a copy in the project's `backups` folder.
- **☰ → Open Created Level…** reopens the level you made.
- **☰ → Start Blank in Current Level…** replaces the open level with the
  same meadow so you can rebuild it. A recovery copy is saved first;
  **Restore Before Clear…** brings the previous version back, also after
  reopening the project.
- **☰ → Clear Entire Project to Base Game…** starts the whole project over.
  Everything you have made is taken out: your changes to every one of the
  game's levels, the levels and the world you built, and your game settings
  (Hover, colours, memory, doorways and the rest). The editor then opens the
  original game again, as on the day you first opened it. You do not have to
  choose your game again, and the games you already created (the BIN and CUE
  files) stay where they are.
  - It asks first. The question lists what is in your project now, and only
    **Yes, I am sure** clears; **Cancel**, Return and Escape leave everything as
    it is. Changes you have not saved are lost with the rest (the question says
    so when there are any).
  - Your work is moved, not deleted. It goes into a folder named after the
    project and the time, inside **Old projects** beside your project folder
    (for the usual project: Documents › Spyro Multi-Editor › Old projects). The line
    at the bottom of the window says where, and the folder holds a note that
    says how to bring the work back: clear the project, close the editor, move
    the folder's contents into the project folder, open the editor. Delete the
    folder when you are sure you do not want the work.
  - If the clear cannot finish (a file is in use, the disk refuses), nothing is
    changed and the editor says so.

When a project has a level of your own or a blank level, **Create BIN** asks
which level **New Game** starts in. Use New Game for the first test; a saved game
from before keeps what it had already collected.

Before exporting a rebuilt level, place the player above a solid floor. Levels
reached through a portal need a continuous landing area at least 384 units wide
centered on the start; the starting floor provides it.

Start Blank works in every normal level (not flight levels) and in the level of
your own, and every one of them can be cleared (or made anew by Random Level, Random
Game or New Level from another game) in one game. Twenty of them (Dark Hollow,
Toasty and most levels of the later worlds) have the game's short start-up code,
with no room for a rebuilt level's: the first two such levels of a game get a copy
of the full start-up in two spare places of the game, and every further one gets
its own start-up rewritten to set what its level needs and share the rest with the
first copy. A cleared Town Square and a level of your own cannot currently be
exported together.

A rebuilt level holds up to 4,096 terrain tiles. Untextured tiles are split into
smaller triangles automatically. Walls stop Spyro from the side you can see them.
The game gives close-up detail to the textured tiles near the camera, and only so
many at once: Create BIN checks camera positions all over the level and names the
place if textured tiles are too crowded there. Use larger tiles there (a few hundred
units across, like the game's own) or untextured faces.

### How players reach your new world

Players reach the world made with **Create → New World…** (also on the Links tab)
**by balloon**, like the game's own worlds: the balloonist of the homeworld
before it on the route (the one chosen in the New World window, Artisans unless
you choose another) flies Spyro there once he has what he asks, and your world's
own balloonist flies him back. **World's Balloon Route…** on the Links tab sets
where it lies and what each balloonist asks (see Your world on the balloon
route). Nothing is built into the game's homeworlds, and your world's homeworld
has no doorway back out. A doorway into your world as well is your choice: see
World Entrance under the Links tab.

- New World puts your world's balloonist and his balloon in its homeworld at
  once, near where Spyro arrives (when your original disc is chosen). If he is
  ever missing, Create BIN stops and Fix It For Me stands him there again.
- A Random Homeworld made in your world's homeworld's place has a doorway to
  each of your world's levels and none back out; it has no balloonist until you
  fill it with objects (Random objects, "The way out") or Fix It For Me stands
  one.
- Your world is called by its homeworld's name, as the game's worlds are: a
  Random Homeworld made in its place names it (GLOOMY FEN instead of SKY ISLES),
  and renaming the homeworld (its name on the Look tab) renames the world. The
  balloonists' menus and the inventory show that name.
- A project whose world was made before works the same way: it is reached by balloon.
  A doorway into it that was placed before stays in the project but is not
  built, and Create BIN takes the world's old doorway back out of its homeworld
  (keeping the level as it was in the project's `backups/fix-it` folder) and
  says so. Its balloon route and prices stay as they were.

### Your new world in the game

**Create BIN** builds your world into the game with everything else: its
homeworld, its levels and their doorways, and the balloonists' route with your
world on it (and, only if you chose one, the doorway into it and its way back).
Its status line ends with the sentence that says how players reach your world.

- Spyro flies in by balloon and his balloon sets him down where your world's
  homeworld starts; your world's balloonist flies him back (**Links → World's
  Balloon Route…**). In your world's homeworld each doorway
  leads to its level; **Return Home** and **Exit Level** in a level bring him back
  out of that level's doorway. With a doorway as well, he can also walk in
  through it, and its doorway home takes him back out of it. Create BIN can also
  start **New Game** in your world.
- The inventory has a page with your world's name, after the game's six worlds,
  listing its levels with their gems and dragons.
- A game with a new world saves in its own save file on the memory card (shown
  as a separate file next to the original game's). Saves from the original game
  or earlier exports are left alone; start a new save in the new game.
- Levels of your world are built like a New Level. They play Spyro's own music,
  not songs from other games, and objects whose code the game changes for one
  level only are refused by Create BIN with the level's name.
- **Dragons in your world.** A level of your world (its homeworld too) can have
  dragons: **Add object… → Collectibles → Dragons** puts in any dragon of the
  game with its pedestal, its fairy and its own rescue scene (the dragon, his
  voice, the camera, filmed where you stand him), and **Random objects** places
  the dragons of the level whose objects you chose (in the homeworld,
  Artisans'). Three rules, each said in plain words when you meet it:
  - a level's dragons all come from **one level of the game** (Stone Hill's four,
    say, or Dark Passage's five): each level of the game frees its dragons with
    its own code, and a level can run one level's. Another level of your world
    can have another level's dragons;
  - **six dragons** in a level at most (the same dragon may stand twice);
  - a level with a dragon keeps room among its 256 objects for the rescue's
    splinters and sparks: at most 192 objects, 165 when many of them are
    enemies and chests that drop gems. A dragon with a long speech also takes
    game memory (up to about 280 KB while it plays); Create BIN says so when a
    level is too full for it, and a dragon with a shorter scene may still fit.

  A dragon stands with his feet on the ground where he is put, and his pad is
  then level with it. It works, but a flat pad like Artisans' shows only its
  edge: raise the dragon about 8 units and the pad lies on the ground as in the
  game's levels.
- **The dragon count follows the dragons**: every dragon in your world is one
  more in the inventory's count, in the 100% count and in what Gnasty's Loot's
  door asks for, and a level of the game rebuilt without its dragons makes it
  fewer. Your world's page of the inventory shows each level's dragons
  (rescued/there). Create BIN says how many dragons the game has when it is not
  the game's 80. A game can hold 99 (the counter on screen has two digits).

## Random levels

**Create → Random Level…** makes a whole new level the way the game's own levels
are made, from a seed and a few choices, then puts it where you say so you can add
objects and enemies yourself.

- **Laid out like the game's levels**, in one of eleven ways. Four are one piece
  of land of many parts, each at its own height, running into each other on the
  level, a step or a flight of steps up or down, now and then a path out to a
  part further off: a wide land with raised and sunken parts round a great middle
  (like Artisans); a low floor with plateaus standing round and in it, some on
  others (like Dry Canyon); long terraces climbing a hillside, zigzagging up (like
  Magic Crafters); and squared yards side by side on a grid at their own heights
  (like Town Square or Lofty Castle). The others: a way from room to
  room with a clear end (side rooms off it, sometimes a ledge over an earlier
  room); a ring that comes back over its start (the way round ends with a drop
  back to it); a clearing with rooms round it; one great room with a
  hill, a stepped mound or a moat in the middle; a hill of two to four terraces,
  each reached by a ramp that winds round it, with steps to the summit and a
  glide down; a winding gorge whose reaches run together with steps between
  them; or a web of rooms with more than one way round. Rooms are anything from
  about 300 to 1,150 units across: some levels have a few big rooms, some many
  small ones. Rooms have flights of steps, long paths that climb as they wind,
  raised terraces, hollows, islets in pools, steps to jump up, lookouts to glide
  from and hidden nooks; hilltops and islands get one of the look's tall things
  or a tower. Rooms are not round: their edges are rock shelves with flat sides
  and corners, long terraces or squared yards, straight across where a path or a
  flight of steps meets them.
- **Side branches off the way, as Insomniac's levels have them:** once the rooms
  and everything in them are laid, short ways off the rooms fill the floor still
  free round them: a path out to a nook a little up or down, an alcove let into a
  room's edge, a perch a jump up beside the room (in canyons, caves and castles
  mostly alcoves and perches; on islands an islet over stepping stones or a
  bridge; on a coast or by a swamp's water always landward). Each is a dead end
  of its own, away from the others, with Random objects' reward waiting in it (two
  or three gems, the better the farther along the walk, one where no more fits;
  laid before the rest of the level's gems, so every end past the start has one).
  A level has as many as its size and faces allow, some levels fewer than others,
  as in the game; the rest of the level is laid exactly as it would be without
  them.
- **Built on and watered like them:** houses round the rooms, a few together like
  a village (Spyro walks round them; the games' own where the editor has read
  them, see below, else made ones with pitched roofs, doors and windows); castle
  walls with a tower at each end along rooms' straight edges, with battlements,
  and battlements along a castle level's own walls; rivers across
  big rooms with a wooden bridge over them; marshes at a room's side with a
  boardwalk or stepping stones out to an islet with treasure.
- **Built like them:** one sheet of four-cornered faces about 128 units across
  whose lines follow the edges of the land, as in the original levels, enclosed by
  steep banks, rock walls, peaks, open water or the sky.
- **Painted like them:** with the textures the chosen level itself uses for its
  ground, banks, rock and paths, in the colours that level paints them with, under
  its sky and to its music. The steep side slopes (the banks) are bare rock all
  the way down, with no odd patches of grass. With your project's levels loaded,
  that level's own towers, trees and rocks are lifted from it and stood in the
  new level.
- **Seen like them:** the land between two parts of the level (up to about 1,850
  units apart) stands only a little over the higher floor (too high to jump on,
  under Spyro's eyes), so from one part you see the next and what waits in it, as
  the games' fields and yards open on to each other; in Spyro the Dragon's levels
  most of the level's edge is low too, to look out over to the sky (never where a
  jump and glide could carry Spyro over). A level between banks with faces to
  spare has its rooms made up to a fifth bigger (about three seeds in five: the
  rest keep their size, as the games' levels differ). Caves, canyons, castles and islands keep their walls.
  In Spyro 2's and Year of the Dragon's new grounds (their Spyro climbs ledges)
  the land between parts stands a little higher and the level's edge as high as
  ever. Spyro starts towards the first room's edge, looking in across it the way
  on, with the level's centrepiece (its tallest building, or a keep) where he sees
  it, and nothing planted in that first view.
- **Planted like them:** trees in clumps of two to six, their crowns touching,
  in the corners and along the rooms' edges (one may stand at the bank's foot; as
  in the games, about a third stand alone and a fifth or more in clumps of four
  or more), a few out in big fields and more up on the hills round the level;
  boulders in ones to fives at the foot of the edges. Where the look's ground is sand, stone or metal (Dry
  Canyon, Peace Keepers, Cliff Town, Twilight Harbor, Tree Tops' decks), rock
  spires and boulders stand instead. Spyro can walk into a tree's boughs but not
  through its trunk. The trees take the game's own shapes (Stone Hill's bushy
  trees; tiered pines where the look is snowy; round crowns on bent trunks in
  bogs and at dusk), each leaning and tinted a little differently, in the game's
  own leaf, needle and bark pictures, lit a little brighter than the ground.
- **With the games' own buildings, trees and rocks:** the first time you make a
  random level the editor reads the buildings, trees, rocks and crystals standing
  in all three games' levels (Spyro 2's from your Spyro 2 disc, chosen on the
  Spyro 2 tab; Year of the Dragon's from your Year of the Dragon disc, chosen in
  Create ▾ › New Level from Spyro: Year of the Dragon…; Spyro the Dragon's from
  the levels you have opened) and keeps them with the project (about a quarter of
  a minute). About 300 pieces were looked at one by one and are what random levels
  stand: houses and huts (Sunny Villa's villa, Sheila's Alp's chalet, Midday
  Garden's cottage, Magma Cone's and Skelos Badlands' huts, Seashell Shore's
  shell huts), temples and pavilions (Glimmer's, Autumn Plains', Frozen Altars',
  Fireworks Factory's pagoda), towers (Artisans' and Stone Hill's, Town Square's,
  Night Flight's, Aquaria Towers'), castle pieces (Artisans' gatehouse, Terrace
  Village's fort, Gnasty's World's gate), arches, pillars and statues, Year of the
  Dragon's trees and snowy pines, and the trees and rocks of the other two games.
  Each level takes those that suit its look and kind: where its plan builds houses
  it stands one of the games' own (one model for the village, as the games repeat
  theirs; huts by a lagoon or a coast, temples in a temple town), its front to the
  room's middle and its back to the room's edge, on its floor laid flat for it; a
  tower of the look where paths leave rooms and at castle walls' ends; a tall
  landmark (a tower, a temple, a keep, a great statue) on its hilltops and at the
  back of its deepest room; a few arches and pillars inside the rooms' edges; and
  over a gap the plan bridges (between islands, over a river, out to an islet in a
  marsh) one of the games' own bridges where one fits (Cliff Town's stone hump
  bridge, Misty Bog's and Spooky Swamp's plank boardwalks), made as long as the gap
  needs, each end of its deck on the floor's height. None
  stands on a path, in a doorway or where Spyro starts, and a room's buildings
  keep a lane between them. Spyro bumps into a building's walls and stands on its
  roofs and ledges where its own game lets him. **Buildings and trees from**
  chooses all three games where they suit the look (the usual), the game the level
  is for only, Spyro the Dragon and Spyro 2 always mixed (as before Year of the
  Dragon came in), or all three games always mixed; without the Year of the
  Dragon disc the window says so and the other two games' are used. A building
  with more pictures than the level has room for is painted with the few of its
  own it has most of. Made houses, towers, trees and boulders stand only where
  none of the games' own fit (no room, no faces or no texture memory left), and
  the level's summary says what came from where, what was made and why. Click a
  tree, rock or crystal to select, move or remove it whole.
- **With parts of the real level:** with your project's levels loaded, about
  half of all random levels have a part of the level they look like standing in
  them, whole, in a room of its own and joined to its ground (every level but
  islands in the water tries; it stands where a room is big enough for one): Stone Hill's keep or its
  round tower, Cliff Town's oval keep, Dry Canyon's fort, Misty Bog's walled
  causeway, Wizard Peak's hall, Lofty Castle's spiral tower and about forty
  more (every look but Dark Passage has at least one). **Parts of real levels**
  under **What it has** asks for one or leaves them out.
- **Named like them:** each random level and homeworld gets a made-up name of at
  most 15 letters, the most the game's level window shows (so a homeworld made in
  your world's place can always give the world its name). The name comes from the
  seed and choices, like the rest of the level, so the same seed always gives the
  same name. Type another in the window's name box and the level has it everywhere,
  the plan's description included; change it later on the Look tab. Spyro 2 and
  Year of the Dragon call the level by it too: in the Guidebook or the Atlas and in
  "Complete!" and "Talisman". Their lists of names are short; when one is full, the
  last levels keep the game's names. What people say in a level still uses the old name.

The choices:

- **Kind of level:** listed under their game. **Spyro the Dragon:** clearings
  among the hills (like Artisans), islands in the water, islands in the sky (like
  Lofty Castle), caverns and tunnels, a canyon (like Dry Canyon) or castle
  courtyards. **Spyro 2: Ripto's Rage!:** a lagoon with the land climbing round it
  (like Idol Springs), a coast with beaches and the sea (like Sunny Beach), a
  temple town of terraces (like Glimmer and Colossus) or badlands of low mesas
  (like Skelos Badlands); see *Spyro 2's kinds of level* below. **Spyro: Year of
  the Dragon:** a mountain climbed in terraces (like Sheila's Alp and Icy Peak), a
  swamp of water and boardwalks (like Spooky Swamp) or the ruins of an old town
  (like Desert Ruins); see *Year of the Dragon's kinds of level* below. **Surprise me
  from all three games' kinds** (the first choice for a new level) lets the seed pick
  a game, each as likely as the others, then one of its kinds; **Surprise me** lets
  it choose one of Spyro the Dragon's kinds (as before); **Surprise me from Spyro 2's
  kinds**, **from both games' kinds** and **from Year of the Dragon's kinds** choose
  among those.
- **Laid out as:** one of the eleven layouts above, or **Surprise me** to let the
  seed choose one that suits the kind of level.
- **In the style of:** the levels of both games, listed under their game.
  **Spyro the Dragon:** Artisans, Stone Hill, Dark Hollow, Town Square, Peace
  Keepers, Dry Canyon, Cliff Town, Ice Cavern, Magic Crafters, High Caves, Wizard
  Peak, Misty Bog, Tree Tops, Dream Weavers, Dark Passage, Lofty Castle, Haunted
  Towers or Twilight Harbor. **Spyro 2: Ripto's Rage!** (with your Spyro 2 disc,
  chosen on the Spyro 2 tab): its three homeworlds, its eighteen levels and Dragon
  Shores. At the top of the list: **Surprise me** (Spyro the Dragon's looks, as
  before), **Surprise me from both games**, **Mix both games** (one game's ground
  with the other's rock) and, under Spyro 2, **Surprise me from Spyro 2**.
  **Spyro: Year of the Dragon** (with its disc, chosen in Create ▾ › New Level from
  Spyro: Year of the Dragon… › Choose Year of the Dragon disc…): its four homeworlds,
  its levels (Sheila's, Sgt. Byrd's, Bentley's, Agent 9's and Sparx's among them) and
  the Super Bonus Round, with **Surprise me from Year of the Dragon**; and at the top
  **Surprise me from all three games** (each game as likely as the others; the first
  choice for a new level wherever another game's looks can be had) and **Mix all
  three games** (one game's ground with another's rock). See *Both games' looks* below.
- **Size** and **Difficulty:** Easy, Medium, Hard or Kaizo. Easy levels have wide
  paths, bridges, short hops and room to spare. Hard ones have narrow paths,
  stepping stones in place of most bridges, more ledges and lookouts, glides with
  little to spare, and pools that cost a life at once. Kaizo leaves next to
  nothing to spare. Every jump and glide is still inside what Spyro can do.
- **What it has:** caves (in caverns, more rooms under rock; in canyons and
  castles, tunnels), charge ramps (a ramp too steep to walk, marked with arrows,
  up to a hidden nook), glides (steps up to a lookout and a ledge across the room
  that Spyro reaches only by gliding from it), pools and marshes, bridges
  (between islands; without them, stepping stones), hidden nooks, rivers, houses,
  castle walls, parts of real levels and supercharge tracks (see below). A tick asks for a feature, an empty box leaves it out, a
  filled square leaves it to chance.
- **Supercharge tracks** (one of the **What it has** boxes): a straight run of
  supercharge ground down from a room's edge to a little room below it, where a
  metal chest waits that only a supercharged Spyro breaks. Charge across the room
  onto the track and keep charging: he is supercharged on the way down and smashes
  the chest at its foot (a charge or a flame only bounces off it). Each track is
  laid off the way through the level (a dead end), at 14 to 16 degrees on average
  and long enough by what was measured in the game (Spyro was supercharged 640
  units down Haunted Towers' ramp; the tracks are longer than that), walked back up
  afterwards. **Random objects** puts the metal chest at its foot, with good gems in
  it, and nothing else on the way down. Castles, canyons and valleys have them
  most often when left to chance; islands and homeworlds never. On the Spyro 2 and
  Year of the Dragon tabs too (Random Level Here…): see **Supercharge tracks and
  metal chests in Spyro 2 and Year of the Dragon** below.
- **Swimming** (one of the **What it has** boxes; ticked where the place can swim):
  lakes Spyro swims in, as in Spyro 2. See **Swimming in random levels** below.
- **Water, ooze or lava:** what the rivers, marshes, pools and moats are full
  of: water, the purple ooze or lava, or **Surprise me** (the look's own as a
  rule, now and then another). On Hard and Kaizo a fall in costs a life at once.
  (Lakes to swim in are always water and never cost a life.) Water is always drawn
  as water, lava as lava and ooze as ooze: the look's own where it has one, else
  the nearest in colour of that kind from a look like it, never a ground's, a
  wall's or a building's texture; their banks and beds are rock, earth and sand,
  even in a castle.
- **Textures:** that level's own textures and colours, or new pictures painted in
  the look's colours. **Use My Own Pictures…** puts your own picture (PNG, JPEG,
  WebP or BMP) on any kind of surface; pictures need your original disc. Under it,
  **Textures: matching (the usual)** keeps every texture of the level in one family,
  chosen by the look; **Textures: anything goes (the old mix)** makes the level as
  before. See *Matching textures* below.
- **Paths:** **as the level's kind usually has** (the usual: as often as the three
  games' own levels of that kind have them), **always** (trodden paths in every
  level, as before) or **never** (open ground). See *Levels without paths* below.
- **Sky:** that level's sky, or a sky painted to match. Below the horizon the sky
  takes the ground's colour (except on sky islands), so the hairline gaps the game
  leaves near the camera between finely cut and whole floor tiles show ground, not
  sky.
- **Music:** the song the level plays: the look's own (one of its level's songs,
  picked by the seed) or any song of the game. A game level's place can also take
  Spyro 2's songs and the other games' (listed under their game, as in Look →
  Music; greyed with the reason when they can't come in). Change it later in
  **Look → Music**.
- **Seed:** the same seed and choices always make the same level. **New Seed**
  makes another; **Rebuild** makes this seed again with changed choices. (A seed
  makes a different level than it did in 2.2.)

In a level with paths (see *Levels without paths* below), rooms have **trodden
paths** across them, from every way in (a path, a doorway,
where Spyro starts) to a meeting place near the middle, in the look's path surface;
gems lie in lines along them. They are laid in the ground itself, in one piece,
about one and a half to two faces of the ground wide; a path from another room
comes in at its own width and narrows. A trodden path keeps to its room's own
gentle floor: it ends at a ledge, mound, house or pool in its way, and never runs
up a bank or down a steep shore. No tree or rock stands in one. A level with pools and marshes has at least one
marsh: a wide pool at a room's side with an islet, a boardwalk (or, when hard,
stepping stones) and treasure on it.

Every jump, glide and climb is built inside what Spyro can really do (measured in
the game): steps are 56 units high, stepping stones an easy jump apart, paths
slope no more than about 16°, a charge ramp about 26°, and a glide's ledge lies
within the glide from the lookout's height. Before a level is shown, the editor
checks on the finished faces that every floor can be reached from the start and
left again, and tries another layout if not.

### Spyro 2's kinds of level

Each of Spyro 2's kinds is laid out by rules measured from Spyro 2's own levels: how
much of each level is water, lava or ooze, how high it climbs from its lowest floor to
its highest, on how many terraces, how much wall it has to its floor and how much of its
box it fills. Random levels are smaller than Spyro 2's, so they climb less, but keep the
same shares.

- **A lagoon, the land climbing round it** (Idol Springs, Sunny Beach and Summer Forest
  are 8 to 11% water): the middle room is a great lagoon, about a tenth of the level's
  floor, with a beach all round, an islet in it with gems on top and treasure on its deep
  floor. Spyro starts at the room's edge, and the rooms round it climb away from the
  water on terraces.
- **A coast with beaches and the sea** (Sunny Beach; Dragon Shores is 42% water): the
  land lies along one side of a sea, with a winding coastline and beaches down to the
  water; the sea is swum in, and a wall you can't see out at sea keeps Spyro in the
  level. Its paths keep their height down to the shore.
- **A temple town of terraces** (Glimmer, Colossus, Cloud Temples and Zephyr stand on 6
  to 10 terraces, with half to nearly twice as much wall as floor): courts and terraces
  climbing to temples, towers and houses, with walls round them.
- **Badlands of low mesas** (Skelos Badlands: a fifth of it lava, climbing only about
  540 units on 11 terraces and filling under half its box): wide, low plateaus on many
  shallow steps, longer hops between them, few houses, and lava as a rule.

### Year of the Dragon's kinds of level

Measured the same way from Year of the Dragon's levels (their main areas' floors, walls
and water on the USA Rev 1 disc):

- **A mountain climbed in terraces** (Sheila's Alp, Icy Peak, Cloud Spires, Midnight
  Mountain and Sgt. Byrd's Base climb 1,210 to 2,270 units on 7 to 13 terraces, with
  1.5 to 2.6 times as much wall as floor): built like a canyon, with higher cliffs, a
  hill of tall terraces in its big rooms, and glides down from its heights.
- **A swamp of water and boardwalks** (Spooky Swamp is 39% water and spans only 670
  units; Lost Fleet and Crystal Islands 11 and 12%): low land with reedy water along
  one side, marshes, pools and rivers across it, crossed by boardwalks and bridges.
- **The ruins of an old town** (Desert Ruins, Haunted Tomb and Fireworks Factory span
  640 to 890 units with 1.5 to 2.2 times as much wall as floor, Desert Ruins a fifth
  lava): low walled yards on the ground (not paved), temples among them, and lava in
  their pools about half the time.

When **In the style of** is left to surprise, a Spyro 2 or Year of the Dragon kind leans
toward the looks of the levels it is measured from.

### Hills are natural, walls are built

A random level's natural landforms (its banks and cliffs, a hill of terraces, a stepped
mound, a hollow, an islet, cave rock, the land under floating islands) are always drawn
with the look's natural textures: its rock, earth, grass, sand or ice. Only what is built
(a castle's walls and steps between its yards, ramparts, houses, doorways) takes the
look's stonework. Where a look's own rock is itself stonework (Lofty Castle's bricks and
arches, Dark Hollow's stone blocks, Sunny Villa's walls), the hills take the look's own
natural rock or ground instead (Lofty Castle's purple rock), else the natural rock of the
Spyro the Dragon level nearest it in colour. In a castle, a temple town or ruins, a hill's
or a mound's sides are rock and its top is ground, while the yards stay paved and walled.
The ramp up a hill keeps the look's path or paving. (The textures were sorted by eye into
natural and built for every look of the three games.)

### Every texture does its own job

Every terrain texture of the three games' levels has a job, measured from how its own
level uses it (how many faces, whether it lies beside itself and tiles, which way its
faces look, which textures it always stands beside) and from its picture (big shapes,
bands, contrast), then checked by eye: **natural ground** (grass, earth, sand, snow),
**path or paving**, **natural rock**, **built wall** (bricks, stone blocks), **planks**,
**roof**, a **natural edge** (grass hanging over rock), and the textures with **one
purpose**: trims and borders, doors, windows, signs, emblems, faces, eyes, lamps and the
pieces of a larger picture. A random level uses each only for its own job:

- the ground takes natural ground; hills, banks, cliffs and cave rock natural rock (or
  ground); paths paths; a castle's walls walls; roofs roofs; bridges planks;
- a trim, a one-purpose picture or a piece of one is never fill anywhere (Spider Town's
  two lit eyes, Dark Passage's red emblem, Sunny Villa's windows and doors, Enchanted
  Towers' arched windows no longer cover hills or mountainsides);
- where a look has no texture of its own for a job, it takes one for that job from a
  look like it (the same game first, the same kind of place, nearest in colour), else
  Spyro the Dragon's nearest in colour; never one made for another job.

On the **Spyro 2** and **Year of the Dragon** tabs, where the level's own textures stand
in for the look's (always on Year of the Dragon's tab; on Spyro 2's when its texture
memory is full), each face takes the level's own texture for its job: its grass for the
ground, its rock for the cliffs, its stone blocks for the walls, never its emblems or
windows. A level with no natural rock gives cliffs its grass; one with neither its own
walls and paving, as it draws its own.

This applies to **Random Level…**, **Random Level Here…**, **Random Homeworld…** and every
**Random Game** (Everything new included). The same seed still makes the same level, but
levels made before this version look different with the same seed.

When **In the style of** is left to surprise, a Spyro 2 kind leans toward the looks of
the levels it is measured from. The lagoon and the coast swim wherever the place can
(see below); without Swimming the lagoon is a moat and the coast's sea is water that
costs a life, as Spyro the Dragon's water does.

### Swimming in random levels

With **Swimming** ticked (it is, wherever the place can swim) the level gets one or two
lakes in its biggest rooms, laid out like Spyro 2's water levels' pools:

- a wide **beach** on the near side, sloping gently down to the water, and under the
  shallow water a **shelf** of sand as gentle as a ramp Spyro walks: he wades in, swims,
  and walks back out the same way, anywhere along the beach;
- the far side runs into the bank or the foot of the rock walls;
- past the shelf the bed falls away to a **deep floor** of bare earth 130 to 185 units
  under the water, deep enough to dive to (□ on the surface over deep water);
- **treasure on the deep floor** (Random objects puts a few gems there, one of the better
  colours, floating a little over the bed where a swimmer reaches them; nothing else goes
  under the water), and now and then an **islet** out in the
  lake that only a swim reaches, with treasure on it.

**Islands in the water** with Swimming: the sea round the islands is swum in, their
coasts are beaches, treasure lies on the sea's bed by the coasts, and a wall you can't
see at the sea's edge keeps Spyro in the level.

How Spyro swims depends on the game the level is made for:

- **Spyro the Dragon** (Create → Random Level…): the swimming Spyro the Dragon gets for
  levels from Spyro 2 (Spyro 2's surface speed; □ dives where the water is deep; under
  water ←→ turn, ✕ swims, □ swims fast, ↑ deeper, ↓ up; ✕ jumps out of the water; see
  **Levels from other games** for how it looks and feels). Treasure under the water lies on
  the deep floor at the slope's foot, where a swimmer reaches it. It goes
  in a level that takes one of the game's ground levels' places and in the levels of your
  own world. The new level slot and a flight level's place can't have it: the box is
  greyed there and its tip says why.
- **Spyro 2** (Create → Random Level… on the Spyro 2 tab): the lakes are Spyro 2's
  own swimming water. Spyro 2 lets Spyro swim only in levels made with swimming water
  (of its ordinary levels Idol Springs, Aquaria Towers, Sunny Beach and Mystic Marsh),
  because Spyro's swimming moves come with those levels' own files; elsewhere the box is
  greyed with that reason. As in the game, diving needs Moneybags' lesson first.
  Random Objects there puts a few of the level's gems on the lakes' bottom.

Without Swimming a level is made exactly as before for the same seed and choices.

### Both games' looks

A random level can look like a level of Spyro 2 as well as one of Spyro the
Dragon's. The first time you choose one, the editor measures Spyro 2's levels on
your Spyro 2 disc (about a minute, then kept with the project): which of each
level's textures is its ground, its banks, its paths, its rock walls, its rims and
stepping stones, its ceilings, its water, lava and ooze (by how much of the level
each covers and where: floors, walls, overhead, on the water), the colours the
level paints each with, and its sky. Nothing of the game comes with the editor:
all of it is read from your disc.

- **In Spyro the Dragon** the level is built from those textures, painted in the
  Spyro 2 level's colours, under its own sky (turned into Spyro the Dragon's sky
  format; or a painted one if you ask). Spyro the Dragon keeps a level's pictures
  in texture slots of your original disc that can carry another picture, as it
  does for Spyro 2's trees and Crash's and Year of the Dragon's levels. Spyro 2's
  water is drawn see-through over its pool beds; in a random level it is drawn
  solid, over a bed of its own colour. Spyro can't swim in it: a random level made
  for Spyro the Dragon keeps Spyro the Dragon's rule.
- **What doesn't fit:** when there are no slots left (or texture memory runs
  short), the textures that don't fit take Spyro the Dragon's texture nearest in
  colour that does the same job, and the summary under the map says which
  ("Spyro 2's Glimmer came with 6 of its own textures; the paths took Spyro the
  Dragon's texture nearest in colour instead…"). Jobs a Spyro 2 level has no
  texture for (castle walls in Glimmer, say) take the look's own nearest texture
  as Spyro the Dragon's looks do. Made trees, the music, the name's words, the
  doorway shapes of a homeworld and the level type Random objects starts on come
  from the Spyro the Dragon look nearest to it (Glimmer goes with Dark Hollow).
- **Mix both games** takes the ground, banks, paths and paving of one game's look
  and the rock walls, rims, ceilings, castle walls and roofs of the other's, the
  sky and water of the first (the seed picks both looks and which comes first;
  the second is likeliest of the same kind, green, snowy, dark or sandy).
- **Year of the Dragon's looks** are measured the same way from your Year of the
  Dragon disc the first time (a few seconds; kept in the project's editor-cache,
  yotd-looks) and work as Spyro 2's do: in Spyro the Dragon its pictures ride in the
  spare texture slots and its own sky comes with it (turned into Spyro the Dragon's
  sky format); on the Spyro 2 tab its pictures come in as new textures and its sky comes
  with it where the level has the memory. On the Spyro 2 and Year of the Dragon tabs a
  look of Spyro the Dragon (or a mix with its floors) brings its level's sky too, turned
  into those games' sky layout. **Mix all three games** pairs looks of two different games.
  Without the Year of the Dragon disc its looks are greyed out, the window says where
  to choose the disc, and **all three games** takes the other two games' looks.
- **Then fill it with objects for me** fills a level in a Spyro 2 look (or a mix)
  with both games' objects, and a level in a Year of the Dragon look (or a mix with
  one) with all three games' (see *Random objects*).
- Without your Spyro 2 disc the Spyro 2 looks are greyed out, and a level asked
  for in one is made in a Spyro the Dragon look (the notes say so). A level made
  with Spyro the Dragon's looks is the same level as before for the same seed and
  choices.

**Put it** in place of the open level (a recovery copy is kept, and **Restore
Before Clear…** brings it back), as the project's new level, or in a level of
the world made with **Create → New World…**. Tick **Then fill it with objects for
me** to have Random objects (below) place enemies, chests, gems, dragons and the
way out at once, at the level's difficulty; otherwise add them yourself with Add
Object. Everything the generator makes is ordinary terrain: paint, move or remove
any tile afterwards.

### Matching textures

A random level can take pictures from many levels of three games: its look's ground
and rock, the buildings, trees and rocks of the games' levels, the textures standing
in for pictures that found no spare slot. With **Textures: matching** (the usual) they
come from one family, chosen by the level's look:

- **Buildings, trees and rocks** come from the look's own level and from levels whose
  pictures are drawn in the look's colours (most of a piece within a small step of
  one of the look's colours, a little more for another game's), at most three levels
  in all, the look's own game first. Where a building, tree or rock is wanted and
  only clashing ones are left, the nearest in colour stands in its own shape, painted
  with the level's own textures by what each face is made of (stone walls with the
  look's castle walls or rock, wood with its planks, roofs with its roofs, leaves
  with its leaves), lit as it was and solid where it was; the summary says how many.
- **Mix both games** and **Mix all three games** pair two looks only where the second
  look's rock walls, rims and castle walls are drawn near the first's in colour (a
  green meadow with a green-grey rock, not a purple night harbour's). Where no look
  of another game matches, the level keeps its look's own rock and the notes say so.
- **Stand-ins:** a Spyro 2 or Year of the Dragon picture that finds no spare texture
  slot takes the texture of the Spyro the Dragon look beside it (one level) where it
  is near in colour, else the nearest of all, as before.
- **Trees of a Spyro 2 or Year of the Dragon look** that are made (or painted with
  the level's own textures) take its own banks' texture for their crowns and its
  planks or rock for their trunks, painted as its level paints those. Spyro the
  Dragon's looks keep the game's own leaf and bark pictures.
- **Objects** placed by Random objects (Spyro 2's and Year of the Dragon's among them)
  keep their own models' textures.

The editor measures how well a level's textures go together the way it measures the
games' own levels: how many levels' pictures it shows, how far its colours spread,
how much of it is in a colour far from its main palette and how many families of
colour it has, scored out of 100 against what the games' own levels do. The games'
own 85 levels score 96 (the middle one; the lowest tenth 81). Random levels scored
88 (the lowest tenth 76); with matching textures they score 95 to 100 (88), the worst
jumbles rising from 53 to 69 to 88 to 100. **Textures: anything goes** makes every
level exactly as before.

### Levels without paths

Not every level of the games has a path. Measured from the 69 levels of the three
games walked from room to room (a path being a strip of floor drawn in another colour
than the ground, laid in it or between banks, covering 4% of the floor or more):
19% have trodden paths, 49% paved roads, 16% carry the way over water (bridges and
boardwalks) and 16% have none. With **Paths: as the level's kind usually has**, each
random level takes its way as often as the games' own levels of its kind do:

- **Trodden paths** across the rooms (as before).
- **Paved roads:** the same ways laid in the look's paving.
- **Stepping stones** or **bridges** between islands, with no paths on the islands.
- **Rivers crossed by bridges** (clearings, caverns, lagoons, coasts and badlands):
  the way on crosses the rivers, with no paths.
- **No path:** open ground. The ways between rooms are the rooms' own ground between
  the banks; the way on is shown by the level's landmarks, a round stone plaza at the
  meeting place of some big rooms (with a ring of gems round it), the trees and rocks
  standing clear of where a path would run, and the gems lying in lines along the way
  (Random objects' gem trails and lamps follow it as well).

The shares by kind (trodden, paved, over water, none, from the games' levels of the
kind): clearings 2, 6, 1, 4 (Artisans, Stone Hill, Dark Hollow, Magic Crafters, Alpine
Ridge, Autumn Plains, Shady Oasis, Winter Tundra, Robotica Farms, Sheila's Alp,
Crawdad Farm, Midday Garden, Agent 9's Lab); islands in the water 1, 1, 4, 3; islands
in the sky 0, 3, 0, 1; caverns 0, 5, 1, 0; canyons 2, 3, 0, 0; castles 1, 7, 0, 3;
lagoons 1, 2, 2, 0; coasts 1, 2, 2, 0; temple towns 4, 3, 0, 0; badlands 1, 2, 1, 0.
Every way is still now and then seen in a kind where no level of it measured so.

The level's summary says which way it has ("No paths: open ground, the way on shown
by a landmark, 2 stone plazas, …"). **Paths: always** gives every level trodden paths,
exactly as before; **never** gives every level open ground. A level without paths is
the same level as with them: its rooms, start, layout and side branches, every floor
proved reachable from the start and back; only the paths' faces are the ground again.

### Random homeworlds

**Create → Random Homeworld…** (or **Make: A homeworld** in the Random Level
window) makes a homeworld, laid out in any of the level layouts; left to chance,
it is one land (a wide land, plateaus, terraces or yards) or a web, ring, climb or
journey. A doorway stands for every level the homeworld leads to: a big part of
the land holds two or three near its edge, backs to the bank and facing the land,
a smaller part one in its middle, each with open floor in front of it (which may
run on into the next part on the level) and behind it for Spyro to come back out
onto. Spyro flies in through the lower part
of each opening, whatever its shape and size, so every doorway loads its level.

- A generated homeworld goes in the place of any of the game's six homeworlds
  (open that homeworld first) or in the homeworld of your own world.
- In a homeworld's place it gets a doorway to each of that homeworld's levels
  (in Artisans' place: Stone Hill, Dark Hollow, Town Square, Toasty and Sunny
  Flight; four in Gnasty's World). In your own world it gets a doorway to each
  level you made (and the way back out to the game only if you chose a doorway
  into your world as well: otherwise its balloonist flies Spyro back), and your
  world takes its name.
- The doorways' look follows the level and is different every time: a shape of
  the look's kind (round, wide and tall stone arches in the Artisans' style;
  square, slanted and gabled gates for the Peace Keepers; pointed and tall
  arches for the Magic Crafters; six-sided and gabled gates for the Beast
  Makers; rings for the Dream Weavers; wide arches and heavy gates in Gnasty's
  harbour), usually one shape for the whole homeworld as in the game, sometimes
  a different one for each doorway; each doorway its own size, the farthest one
  the grandest; and frames of the level's own stone in the level's colours. The
  destination's sky fills each opening exactly.
- **In the games' own arches:** with the games' own buildings read (see Random
  levels), a Spyro the Dragon homeworld's doorways each stand in one of the
  games' own arches instead (Metalhead's, Dream Weavers', Tree Tops' or Misty
  Bog's, Spyro 2's Winter Tundra, Year of the Dragon's Sunrise Spring, Sunny
  Villa or Bentley's Outpost, as the look and **Buildings and trees from**
  allow), the same arch round every doorway as in the game; each doorway's
  opening is the biggest doorway shape that fits inside the arch, so the sky
  fills it and Spyro walks in through the arch. The arch is part of the level's
  ground: moving or reshaping a doorway on the Doorways card afterwards leaves
  the arch where it stands. Where no arch fits the
  homeworld (its look, its pictures), the doorways have their frames of the
  level's stone as before; the level's report counts them, and its bridges, as
  made. The **Doorways** card on the
  Links tab moves, turns, reshapes or retargets any of them afterwards; their
  frames are ordinary tiles you can repaint.
- With **Then fill it with objects for me**, the homeworld also gets its
  balloonist and his balloon (the way to the other worlds) and, in a homeworld of
  the game, its dragons. Arriving by balloon, Spyro is set down where the
  homeworld starts.

### A random game

Enter a positive whole number in **Seed**, or click **New Seed**. Reopening
**Random Game…** loads the project's last choices. **Make It Again** uses the
saved game settings for the selected level. Tick **Another way** to give that
level a new seed.

On the Spyro 2 tab, **Objects from** lets you choose the source independently
of the terrain style when **Place each level's gems, vases, baskets, animals and
enemies afresh** is checked. Open the matching game discs to enable cross-game
objects.

On the Year of the Dragon tab, **Stop After This Level** restores the previous
game after the current step finishes. Undo after a successful Random Game restores
its previous edits and saved route. Create BIN checks whether the edited game's
modeled progression still works, including the route to an extra homeworld.

**Create → Random Game…** makes every level of the game anew at once, from one
seed. Each level you tick is made the way Random Level makes one, in its own
place in the game (as **In place of …** does), and filled the way Random objects
fills a level, so it keeps its role in the game:

- its dragons (each place's own, with their rescue scenes), its egg thieves (the
  place's own: none is added), its share of the world's treasure, its locked chest and key where it had one,
  and its Return Home vortex;
- the homeworlds' doorways lead to the new levels as they led to the old, and
  Return Home brings Spyro back out of them, so New Game, Save and Load work as
  ever.

The window has the game's **Seed** (the same seed and choices always make the
same game; **New Seed** rolls another), **Difficulty**, **Kinds of level** and
**In the style of** (the seed's choices of the Random Level window: Spyro the
Dragon's, Spyro 2's, Year of the Dragon's, both games' or all three games'; a new
game starts with all three games' kinds and looks, and all three games' objects when
their discs are chosen), **Buildings and trees from** (all three games
where they suit the look, one game's only, or always mixed), **Objects from**
(both games: Spyro 2's gems, pots, chests and animals among Spyro the Dragon's; all
three games: Year of the Dragon's too),
**Size** (each level's seed picks small or medium; large levels are left out of a
whole game so every level fits its memory) and **Lakes to swim in**. Under **Other
games' collectibles** you can spread **Spyro 2 orbs** and **Year of the Dragon
eggs** over the new levels (at most 12 in a level, more where a level has more
treasure; they need those discs).

All three tabs offer **Kinds of level**, **Level layout** and **Paths and roads**.
Choose a particular kind or let the seed deal kinds from the games you pick.
Homeworlds use layouts with room for their portals.

In Spyro the Dragon, turn on **Set treasure targets by level** to give any
selected level a specific treasure value. Leave the other fields blank to share
the rest of that world's treasure. A world with every target set must use its
full budget. The plan preserves 12,000 treasure before Gnasty's Loot and checks
the campaign's progression routes.

Every level Random Game makes fits a PlayStation's 2 MB, whatever **Game → Memory**
says, so the game it makes plays on a console and in DuckStation as it comes. A
level that would not fit is made again with only its place's own kinds of object,
then small; a place where none fits keeps the game's own level, and the summary
says so (the level made stays in your project, under **More › Left Out of the
Game…**). A place whose new level has no room for all of its dragons (no open floor
to stand them on) is made again with the next seeds, and keeps the game's own level
if none holds them, so every dragon of the game is there to be freed. Homeworlds are made after the levels their doorways lead to (each doorway
carries a copy of its level's sky). A game made by an earlier version whose level
does not fit is stopped by Create BIN, and **Fix It For Me** makes that level again.

**Each game gets its share.** With a choice of several games (all three games' kinds or
looks, both games'), the game deals its levels out: each game gets a third of them (half
for both games), shuffled by the seed, and no look comes twice in one game until every
one of its game's looks has come once (no kind twice before its game's other kinds). A
level in another game's look plays that game's song (the look's own level's where it
has one) while a free song place takes it (Spyro the Dragon keeps eight for other games'
songs; Spyro 2 copies them onto the end of its disc while there is room), else its
look's own. The same seed and choices still make the same game.

**Levels made anew** lists every place of the game by world. The 17 ordinary
levels are ticked, and a game of them makes all 17 anew. The homeworlds (made by
Random Homeworld, with a doorway to each of their levels and their balloonist), the
bosses' levels (a level made anew has no boss) and Gnasty's Loot can be ticked too
(**Everything That Can Be**: 28 places). A new Gnasty's Loot is a level like the others:
the game's own extra ending, for all of its treasure, belongs to its own Gnasty's Loot
and is not shown.
The flight levels stay as they are (Spyro flies the whole time there), and so do
Gnasty's World (its doorway to Gnasty's Loot asks for the game's end goal) and
Gnasty Gnorc's level (the game ends there: a level made anew would have no Gnasty). The
foot of the window shows each kind's total for the whole game, each its own:
dragons, eggs, treasure, orbs and Year of the Dragon eggs, how many are in the new
levels, and that everything found makes 100% (120% with Gnasty's Loot's treasure).

**Make Game** makes the levels one after another (a minute to three each: the
level, a check that its textures fit, its objects, and a check that Create BIN
takes them; **Stop After This Level** keeps the levels made so far). When Create
BIN would refuse the objects of the level it looks like in that place (another
level's creatures can need things of their own level), it is filled with the
place's own kinds of object instead, and if need be made again small. A few
places keep most of their save rows for their own objects (Ice Cavern's, Dark
Passage's): the tightest places are made first, and the treasure (and any orbs or eggs) such
a level has no room for goes to the next level made anew **in the same world** that has
room, so the game still comes to 12,000 and no balloonist asks for treasure that now lies
beyond him; a locked chest with its key that finds no room goes with it to a level of that
world without one (and if none can take it, the result says so plainly); each level's line in the
inventory shows its own total. Then a window lists every new level with what it holds against what its
place held, and offers **Create BIN** for the whole game (Fix It For Me leaves out
a level that still does not fit, and says so).

#### The game's logic: every boss, the ending and every level can be reached

A random game must still be finishable: the balloonists ask for the game's own numbers
(10 dragons to Peace Keepers, 1,200 treasure to Magic Crafters, 5 eggs to Beast Makers,
50 dragons to Dream Weavers, 6,000 treasure to Gnasty's World) and Gnasty's Loot's
doorway for every dragon, egg and orb the game holds and 12,000 treasure (or your end
goal). The editor plays the game through in its head, world by world, with what each
level really holds (everything Random objects places stands on the level's walk, so Spyro
can get it on foot): before anything is made (the window shows one line under the
totals, and greys **Make Game** if the plan could not be finished), again when the game is
made, and again each time you press Create BIN.

When the game as made cannot be finished, it is fixed by itself, in this order: what may
move (treasure, orbs and eggs a full level had no room for, a locked chest with its key)
is placed in a level of the same world (or an earlier one) that has room (a level that
would then no longer fit is made again as it was, and the next one is tried); the level that
stops the game is made again with another seed (twice at most); and last, that place
keeps the game's own level (its new level is left out of the game, as Fix It For Me
leaves things out: **More › Left Out of the Game…** puts it back). If it still cannot be
finished, it says what is blocked in plain words, for example: *"CRAY's balloon from
Beast Makers to Dream Weavers needs 50 dragons; only 47 can be reached before it."*, and
Create BIN stops until it can be finished.

The result shows one line, for example *"This game can be finished: the 5 bosses and the
ending (Gnasty Gnorc beaten) reached in 5 steps; every level can be reached (35
levels)."*, and the route is saved in the project as **random-game-route.json**: step by
step, the levels newly reached, what is got there and what Spyro has after it (step 1:
the Artisans levels and their dragons; step 2: Peace Keepers, once 10 dragons are
rescued; and so on to Gnasty Gnorc and Gnasty's Loot).

**Random Level Here**, **Random Homeworld** and **Fix It For Me** say so at the end of
their line when the game as a whole can no longer be finished (for example a level made
in Stone Hill's place without its 200 treasure keeps Gnasty's Loot shut: *"Gnasty's
Loot's doorway in Gnasty's World needs 12,000 treasure found; only 11,800 can be reached
before it."*); they do not stop you.

What each place got is kept in the project (random-game.json). Opening Random
Game… again starts from that game, and **One level again** makes one of its
levels again (**Another way** gives that place a new seed of its own); the other
levels stay as they are. A level made anew replaces what you built in that place
(a recovery copy is kept, as with Start Blank).

### Random objects

**Objects → Random objects** fills a level you built (a random level, a New
Level, a level from another game, a level you cleared with Start Blank) with
objects placed the way the game places them. Choose and press **Randomize**; press
it again for another arrangement (what the last press placed is taken away
first); **Remove Them** takes them all away. What you added yourself stays.

- **Objects from:** **This game** (Spyro the Dragon's, as before) or **Both games**:
  Spyro 2's gems (red to pink), pots, vases, gem jars, chests and gem boulders,
  sheep, frogs, ladybirds and rats, its Skelos Badlands bone warrior and its
  torches and lamp posts join Spyro the Dragon's own, in the same arrangements
  (about half of a kind's places, a little group of gems all of one game). Each
  keeps its Spyro 2 look and size and does what the nearest Spyro the Dragon object
  does (a pot breaks like a basket and gives its gem, the bone warrior bounds at
  Spyro like Stone Hill's ram, swings its bone and drops its gem), so the treasure
  you type is still exact and the game's saves, inventory and 100% work as always.
  Needs your Spyro 2 disc. Kinds the level has no room for are left out and named.
  The figures (the caveman, Hunter, Elora and Moneybags) are not placed.
  **All three games** adds Year of the Dragon's: its gems, gem baskets, vases and
  bottles, bunnies, frogs and lizards, its rhynoc and scorpion and its torches (needs
  your Year of the Dragon disc; without it the other two games' are placed and the
  notes say so).
- **Spyro 2 orbs** and **Year of the Dragon eggs** (none unless you ask): hidden
  at the level's hardest places, like dragonfly eggs. They are collectibles of the
  game: the inventory counts them level by level, the memory card keeps them,
  they are part of 100% and of what opens Gnasty's Loot (as **Collectibles ›
  Objectives** in Add Object). Orbs need your Spyro 2 disc, eggs your Year of the
  Dragon disc; orbs go in the game's own levels and your new level, not yet in a new
  world's levels. The
  inventory's extra column counts these. Dragonfly eggs can be in the same level:
  they are saved too, but that column does not count them then.
- **Level type:** whose animals, chests and gems (a level of the game).
- **Enemy type:** whose enemies: the same level's or another level's, all of its
  kinds or one kind only.
- **Difficulty:** Easy places a few enemies, well back from where Spyro comes into
  a room, and plenty of animals for Sparx. Medium is like the game's own levels.
  Hard places many enemies close together, few animals, and more of the treasure
  behind enemies and chests. Kaizo has enemies everywhere, no animals for Sparx
  and no extra life.
- **Gems:** type the treasure the level should hold. Loose gems of every colour
  (red, green, blue, gold and pink), with what the chests and enemies give, come
  to exactly that number; the best gems lie at the places hardest to reach. About
  a third of the loose gems lie in **trails** of four to seven along the level's
  paths and trodden paths (in a level without known paths, along the way on from
  the start), and most bigger groups are short lines, as in the game (where two in
  five gems lie in lines of three or more). Everything is spread along the whole
  walk from the start the way the game's levels spread it: little right by the
  start, the far end as well rewarded as the middle.
- **Dragonfly eggs:** how many to hide (they come from the Japanese version of
  the game: choose that disc in Add object… first).
- **Chests of every kind:** baskets and vases, strong chests, chests that take
  three flames, firework and spring chests, an extra life, and a locked chest
  whose key lies somewhere else in the level, floating as the game's keys do,
  most often up on a ledge or a perch (jump up to it). A locked chest and its
  key are a pair: adding a Key Chest (here or with Add Object) adds its key with
  it, each is moved on its own, and removing one removes both. (In games made
  before 2.6 a randomized key could be seen only now and then and could not be
  picked up: the chest did not know its key. Create BIN again and it does;
  nothing needs to be placed again.)
- **Teal gems (50)** and **Rainbow gems (100)** (off unless you tick them): rare
  gems worth 50 and 100, each alone at one of the hardest places to reach (a
  perch, a high place, the far end of a way), counted in the treasure you typed.
  A level needs about 100 gems of treasure for a teal gem and 200 for a rainbow
  one (150 for one teal when both are ticked, 300 for one of each); up to four
  teal and three rainbow gems. The card says when the treasure is too low.
- **Trees, torches, flowers** (on unless you untick it): the level type's own
  trees, cactuses, torches, lamps, flowers and grass, placed where the game puts
  them: trees in little groups along the banks, torches and lamp posts along a
  random level's paths and trodden paths, a few hundred units apart on alternate
  sides, just past the path's edge (never in the path). They go in last, so they use only save rows nothing else needs.
- **Animals, egg thieves, dragons, the way out:** the level type's animals in
  little groups; the egg thieves and dragons that belong to the level's place in
  the game, each thief with room to run, the dragons from the middle of the walk on
  and as a rule a little aside from the paths (a short detour, as in the game); a
  Return Home vortex well along the walk, in the room that comes back nearest the
  start (the game's levels loop round so: their vortex lies three quarters of the way
  along, a third of the level's breadth from the start), never right by the start
  (at least 1,100 units from it where the level allows) (in a homeworld, the
  balloonist).
  - A level in a place that never had a Return Home vortex gets one too: each
    level of a world of your own (its vortex brings Spyro back to the world's
    homeworld, in front of the doorway that leads to the level) and your new
    level. Jump onto it, as in the game. The line under the level's treasure,
    Level Links and the Create BIN window say when such a level has none.
  - A place with no egg thief of its own (a world of your own, homeworld and
    levels; your new level; many of the game's levels) gets one egg thief, the
    level type's or another level's, with a run of his own. Every thief is one
    more egg of the game: Create BIN says how many eggs the game has, and the
    inventory, 100% and the doorway to Gnasty's Loot count that many.
  - A level of your new world (and your new level) has no place in the game, so
    its dragons are those of the level type you chose (in your world's
    homeworld, Artisans'), the ones with the shortest scenes first.

How much of everything, and where, follows the game's own thirty levels on foot,
measured from the disc:

- For the gems you ask for there are about as many chests, enemies and loose gems
  as a level of the game with that treasure has: for every hundred gems about ten
  chests, seven enemies (fewer when easy, more when hard) and sixteen loose gems.
- About a third of the treasure lies loose, nearly half is in chests and the rest
  comes from enemies. Chests are mostly baskets and strong chests, with some
  spring chests and a few three-flame and firework chests, and each gives what
  its kind gives in the game (a basket mostly a green or a blue gem). Enemies
  give what they give in their own level; when that would leave too little for
  loose gems of every colour, chests and then enemies give a colour less.
  (Select any of them and use **What it gives** in the Selected box to choose
  yourself.)
- Loose gems are mostly reds and greens, in ones, twos and threes about a hundred
  units apart, a group all one colour, more than half of them by the walls and
  the rest along the paths and out in the rooms; the best gems go to the hardest
  places, and one of every colour is always there when the total allows.
- Most of it comes in the game's own little arrangements: over a thousand
  groups measured in the game's levels (two baskets or two spring chests tucked
  in a corner, a pair of enemies on a narrow way, three or four gems up on a
  raised place), each stood at the same kind of place in your level: a corner,
  the foot of a wall, a narrow way, a raised place or the open floor, about as
  often as the game uses each (two in three in corners or up high).
- Chests stand in ones, twos and threes a chest's width apart, most of them a
  step or two from a wall or where a walk ends. Enemies wait in ones, twos and
  threes (now and then a pack), spread through the rooms beyond the first,
  facing the way Spyro comes in, and on the paths between; most chests and gems
  stand where no enemy is close, as in the game.
- About a quarter of the chests and gems go up on raised places and small
  separate floors ("perches"), most keys go on a perch, and the extra life and
  the locked chest go to tucked-away places. Three or more gems are as often a
  little knot (a triangle, a square, a ring) as a line. Everything stands on the
  level's floor, never out on its banks or in the sea.

Nothing is put inside a tower or against a wall, and enemies keep away from a
homeworld's doorways. Before anything is placed, each kind is tried on in the
level the way Create BIN will build it: a kind this level cannot hold (some
creatures need things of their own level, and some kinds cannot share a level)
is left out and named, so what Randomize places always builds. Everything
Randomize places is an ordinary object: move, change or delete any of it. A level with few save rows left (a level built in
Artisans' place, for one) gets less of everything, each thing worth more; the
card says so.

### Objects stand on the floor

Everything the editor places stands on the floor the way the three games stand
their own objects. Each kind of object has the height its own game gives it
over the floor (measured in every level of the three games): most stand with
their feet on it, gems rest on it, keys, orbs and fairies float at their own
heights. The editor tests the floor under the whole of an object, not only its
middle: one that would straddle a slope or a step, hang over an edge or stand
in a wall is moved a little onto flat floor at the same height (so Spyro still
reaches it).

This happens on every tab when Random Level, Random Game and Random objects
finish, when you add an object with Add Object or copy one, and when you drag
an object that stood on the floor (it keeps standing on it; one you raised on
purpose keeps the height you gave it). Things that float (orbs, talismans,
fairies) are only set to their height, rewards are never moved away from where
they were put, and a homeworld's vehicle, Midnight Mountain's way to the
Sorceress and Moneybags' chase stay together as they are. The games' own objects
in their own levels are left where the game put them.

Nothing Spyro must reach is left out of bounds: gems, chests, baskets and vases,
orbs, eggs, keys, dragons, talismans and enemies that give gems stand on floor
he walks, jumps or glides to from his start, inside the level, over the height
where the game takes his life, never over a pit or inside scenery. One that is
not is moved to the nearest such floor (gems floating over a swimming lake's
bed stay there: a swimmer reaches them).

When you press **Create BIN**, the editor checks every object you placed or
moved. If some are half in the ground, floating, on a slope, over an edge or
out of Spyro's reach, it says which, in plain words, and offers **Fix It** (they are stood right and the
game is made) or **Make It As It Is**.

### Egg thieves

**Add object… → Enemies → Egg Thieves** puts an egg thief in any level or
homeworld, also one that has none. Each egg thief in the game is one dragon egg:
the inventory, the 100% count and Gnasty's Loot's door count the eggs the game
really holds, so one added makes 13, one taken out 11. Create BIN says how many
eggs the game has when it is not the game's 12. Eggs of thieves past the third
world, in a level you built or in your new world are counted together in a spare
place the save keeps, so they are kept like any egg.

### An egg thief's run

Select an egg thief (one you added, or one of the game's own; also any added
object that walks a route, such as a sheep): **Edit Route…** or **Edit Run
Path** and the **Its run** tools appear in the Selected box, and the run's
numbered points show in the 3D view. (In 2.5 they appear for an egg thief you
added too, with **What it gives**; before, they were not shown for one.)

- Drag a point in the 3D view to move it (it stays on the ground), or type the
  points in **Edit Route…**.
- **New Loop Here** makes a new round run about where the thief stands, as wide
  as the open floor allows; press it again for another.
- **Bigger**, **Smaller** and **Turn** change the whole run about its middle;
  **Other Way Round** makes him run it the opposite way; **As It Came** brings
  back the run he had in his own level.
- A point goes onto the ground the thief runs on, and only where he can still
  run to it and on from it: ground all the way, and no step up or down of more
  than 150 units (where the game's own run already has a bigger step, that one
  stays allowed). Water, lava and ooze count as no ground: the thief could run
  there, but Spyro sinks and can't catch him. A point he can't take stays where
  it was and the editor says why; the run card warns while a thief stands in
  water.
- The run keeps to one level of floor (a thief cannot jump), and no step is
  longer than the game can follow. Give a thief room to run and Spyro room to
  chase: a round of 1,500 to 3,000 units on open floor plays best.

## Levels from other games

Open the level whose place the new level takes (a level or homeworld, not a flight
level), then choose **Create → New Level from Spyro: Year of the Dragon…**. It
rebuilds one of Year of the Dragon's levels from your own Year of the Dragon (USA)
disc: its ground, walls, textures, water and lava, its distant scenery, and a start
where its level begins. Lava and acid can be deadly as in that game; Spyro swims in its
water (see below). Its sky's shapes are not converted: the level
gets a plain sky colour, or borrow a Spyro sky with the skybox in the level's own
settings on the Look tab.

**Create → New Level from Spyro 2: Ripto's Rage!…** does the same with a level of
your Spyro 2 (USA) disc (choose the disc in the window if the editor doesn't know it
yet). Spyro starts on the landing pad where that level begins. The biggest Spyro 2
levels don't fit one level of this game whole: the window then asks for **the half
where it begins** or **the rest of it**, and you can build the other half in another
place. Lava and acid burn and throw Spyro back as in Spyro 2 unless you tick
**deadly at once**.

A level keeps its own game's swimming rule. In a level from Spyro 2 or Year of the
Dragon Spyro swims in its water as in that game: ✕ jumps out, □ dives where it is
deep; under water ←→ turn, ✕ swims and □ swims fast. Tick **Drain its water** in the
window and its pools become dips Spyro walks through instead (some sides may be too
steep to climb out of). Spyro the Dragon's own levels never swim. Swimming needs a
ground level's place (not a flight level) and some memory: Create BIN says when a
full level has no room for it and suggests draining. When the level is built, the
places reached by swimming are listed, and Fill In keeps dragons, thieves and gems out
of them. How Spyro swims (the same in random levels with **Swimming**):

- **On the surface** he swims with Spyro 2's own stroke (see below): head, shoulders and
  wings out of the water, legs paddling under it, at Spyro 2's swimming speed, and when he
  stops he floats upright treading water, wings out, as Spyro 2's Spyro does; the camera
  stays over the water. Each stroke is heard (a light paddle).
- **✕** jumps out: a tap is a full jump out of the water (Spyro 2's), enough for a bank or
  a pool's rim, a held ✕ the game's own high jump. He walks out wherever the bottom comes
  up to a beach.
- **□** over deep water dives: nose down and under at once, then a plunge that eases to
  his depth. The camera stays behind him as Spyro 2's does: as he plunges nose down it looks
  down on him through the water from over it, then follows him under the water, behind him,
  looking down on him as he dives and up at him as he climbs; coming up it rises from behind
  him to its place over the water. Falling, jumping or gliding into deep water takes him under
  the same way and he comes up by himself; into shallow water he lands. The water splashes
  (Spyro the Dragon's own splash, seen and heard) as he goes in, dives (a deeper splash), comes
  up and jumps out.
- **Under water** ✕ swims and □ swims fast with Spyro 2's strokes. When you release either
  button, Spyro coasts to a stop and treads at the same depth. ← and → turn him, ↑ takes
  him down, and ↓ takes him up. His body points the way he climbs or sinks, and his wings
  stay folded. He keeps clear of the bottom, slides along the water's edges, and rises
  with the shore until he reaches the surface. To jump after swimming up with ✕, release
  it on the surface and press it again. The muffled dash sound stops when you release □.
  Bubbles rise in a burst as he dives and occasionally while he swims. When the camera
  goes underwater, the screen takes on a blue tint.

**Spyro 2's own swims, on Spyro's own body.** With your Spyro 2 disc chosen on the Spyro 2
tab, Create BIN takes Spyro 2's five swimming animations from it (floating, swimming on the
surface, diving and swimming under water, still under water, swimming fast) and moves them
onto Spyro the Dragon's own Spyro: each point of his body follows the nearest points of
Spyro 2's (his head with Spyro 2's head, his wings with its wings, each leg with the leg on
its own side), turning with them, so his legs paddle, his body and tail sway and his wings
fold as Spyro 2's do, in Spyro the Dragon's own model and colours. They go into each level
that swims (about 27 KB; Random Game keeps room for them in its levels). A level without
room for all of them gets every second frame (the game blends between frames), or none, and
Create BIN names it. Without a Spyro 2 disc his own moves stand in (his charge for the
stroke, his fall for treading water, with a gentle bob and rock). With **Spyro's look** set
to Spyro 2's Spyro, Spyro 2's own Spyro swims instead. Your new world's levels swim the same
way (Spyro 2's swims, his tilt, the water's light, sounds, bubbles and the tint).

Water, glass and glows that are see-through in Spyro 2 and Year of the Dragon are
see-through here too: their pictures are added onto what lies behind them, as in
those games, so you see the floor of a pool through its water. Far away, where the
level shows its simpler distant scenery, they look solid, as they do in those games.

The water Spyro swims in is always clear: water that was drawn solid (Spyro the Dragon's
own water in a random level, or a picture brought solid) is drawn half see-through, so
from above you see the bed, treasure on it and Spyro under the surface, and from under
the water you see the surface. What lies under such water is tinted as water colours it,
blue-green and deeper bluer, by what its texture shows (a sand or grass bed reads blue under the
water, not dark green); right by the shore the bed takes the water's own look, so where the game
draws a piece of the shallow bed over the water no bare sand shows along the beach. Its light moves
across it in a slow wave. Water that doesn't swim (in Spyro the Dragon's own levels,
or a level made without swimming) is drawn as before.

**Lava, ooze and water move in random levels.** In a random level in one of the game's places or
in your new world, lava glows and flows slowly (its red and yellow brighten and darken in a wave
across it), ooze bubbles (its green pulses quickly, here and there), and water that costs a life
shimmers as the swimming water does. A small piece of code with the level does it (about 4 KB;
Random Game keeps room for it). Spyro the Dragon's own levels, imported and hand-made levels, and a
random level in the new level slot are made as before.
A few faces the other game draws with a blank picture (nothing at all) are left out,
with their ground kept.

**Spyro 2's objects in Spyro the Dragon's levels.** With your Spyro 2 disc chosen (on
the Spyro 2 tab), **Add object** offers 21 Spyro 2 kinds under "Spyro 2: Ripto's
Rage!": its gems, pots, vases, gem jars, chests and gem boulders, frogs, sheep,
ladybirds and rats, the Skelos Badlands bone warrior, torches and lamp posts, and the
Skelos Badlands caveman, Hunter, Elora and Moneybags as figures. Each keeps its Spyro 2
look and its size beside Spyro (a pot comes up to his head, as in Spyro 2) and does
what the nearest Spyro the Dragon object does (a pot breaks like a basket and gives its
gem; a sheep runs from Spyro and turns into a butterfly; the bone warrior bounds at
Spyro like Stone Hill's ram, swings its bone at him and falls flat when flamed). The
animals and the bone warrior play their own Spyro 2 moves for what they are doing: the
frog hops, the rat scurries, the ladybird scuttles with its wing cases open. The caveman
is a figure only: his Spyro 2 model has no attack or defeat moves (cavemen placed as
enemies before this still come in as they were). They take a level's memory like any
other object (the bone warrior about 17 KB, a gem about 1 KB). Orbs, talismans, people
who talk or trade, portals and swimming creatures are not offered.

**Sizes.** An object of another game is the size it is in its own game, next to Spyro
(Spyro is the same size in all three games). Each game draws its models its own way (Spyro
2 and Year of the Dragon draw still models, such as gems and pots, at twice their stored
size; Spyro the Dragon its still models at twice their stored bytes); the editor converts
each so it is drawn at its own game's size, and every kind was measured in every game it
can go into. Gems are the one exception: a gem of another game is drawn at the size of the
level's own gem of the same value, so every gem of a level looks alike (Spyro the Dragon's
gems are about half the size of Spyro 2's and Year of the Dragon's in their own games: 128
by 182 units against 184-248 by 234-448). It keeps its own game's cut and colour, and Spyro
still collects it by touch. Gems that other games' chests and creatures give are the level's
own gems already. This holds wherever the gems come from: Add Object, Random objects,
Random Level Here, Random Game and Fill In.

**Year of the Dragon's objects in Spyro the Dragon's levels.** With your Year of the
Dragon disc chosen, **Add object** offers its kinds under "Spyro: Year of the Dragon",
made the same way as Spyro 2's (its own model and pictures, read from the level it
stands in in Year of the Dragon, on the nearest Spyro the Dragon object's behaviour):
its gems (red 1 to pink 25), gem basket, gem vase (only a charge breaks it) and gem
bottle, a bunny, a frog and a lizard (they run from Spyro and turn into butterflies),
Sunny Villa's rhynoc with his gong-shield, Desert Ruins' scorpion, Lost Fleet's crab,
Charmed Ridge's cat witch and Molten Crater's rhynoc with a sword (they come at Spyro
like Stone Hill's ram, hit him and drop a green gem when flamed), a torch, a pine tree,
a cactus and a flower pot (decoration), and Moneybags, Sheila, Sgt. Byrd, Bentley and
Agent 9 as figures (decoration: they stand and move as at their levels' starts but do
not talk): 25 kinds. The creatures play their own Year of the Dragon moves for what they
are doing (the frog hops and leaps, the rhynoc runs at Spyro, swings and is knocked
flat, the crab scuttles, pinches and flips over, the cat witch hops, casts and shrinks
away). Played in the emulator in Stone Hill: the gems counted (45 with the basket's),
the basket, vase and bottle broken and their gems counted, the animals flamed into
butterflies, the rhynoc and the scorpion hurting Sparx and beaten, saved at a dragon and
loaded (Load Game) with everything kept; later the crab, the cat witch and the sword rhynoc
hurting Sparx and beaten (their green gem counted) and the five figures drawn. A creature takes about 16 to 25 KB of a
level's memory and a figure 12 to 18 KB, so a small level such as Stone Hill takes one
creature or two figures at a time. Year of the Dragon's ninjas, spiders, dinosaurs,
crawdads and other creatures are not offered yet: each one's moves must first be matched,
frame by frame, to what Spyro the Dragon's creature does.

Crash Bandicoot: Warped's boxes, enemies and songs are still offered in Add Object and
the Look tab's Music; building whole Crash levels is not offered for now.

Building takes about a minute. The open level is emptied the way Start Blank empties
it, with a recovery copy, and keeps playing its own song. Characters, enemies and
boxes of the other game are not brought over.

**☰ → Fill In What the Level Needs…** (done for you at the end of the command
above) puts into a level you built:

- the level's own dragons, spread out on open floor;
- its egg thieves, each with a run around open ground;
- a Return Home vortex at the far end;
- enemies and animals of the level's own kinds, spread along the way;
- gems worth the level's treasure, where the other game had its gems.

Everything goes on floor Spyro can walk or glide to from the start, and everything is
an ordinary object you can drag, turn or remove. Each object takes one of the level's
256 save rows (a dragon three); if the gems don't all fit, fewer gems carry the total.

Under each level's treasure, **To finish 100%** counts its own dragons and egg
thieves and says whether it has its Return Home vortex. It turns amber and names what
to add when something is missing; Create BIN lists the same before you play.

An object you add that walks a route (an egg thief, a patrolling enemy) can have its
route changed with **Edit Route…** in the Selected box.

Create BIN keeps every level you build within what the game can draw in a frame: it
checks the views from every spot Spyro can reach and, where a view would draw too
much, draws distant scenery more simply and brings textures a little closer. A level
that is still too heavy is refused with the place named.

## Spyro 2: Ripto's Rage!

The tabs at the very top of the window switch between **Spyro the Dragon** (everything
above), **Spyro 2: Ripto's Rage!** and **Spyro: Year of the Dragon** (below). Each game
keeps what is open in it while another is shown; nothing you do in one changes the others.

All three games' editors are the same editor (since Multi-Editor 1.0): the same top bar,
the same **Your game** list, the same side panel and the same five tabs, in the same places
and the same look. Only what is in them is each game's own.

- **The top bar**: the game's name, **Find any command** (⌘K on a Mac, Ctrl+K on
  Windows: a command, a card of a tab, a level's name or an object of the open level; Enter
  runs, opens or finds it), **Create ▾**, **Save**, **Create BIN**, the **export check**
  badge (click it: the game is checked as Create BIN would check it, and it says "Ready to
  play" or how many things to fix; a change makes it say "Not checked yet" again) and
  **☰** (the same entries on every tab: see *Create ▾ and ☰ on every tab* below).
  Under it: **Edit Map | Game Camera**, **Fit All** (on the Game Camera: **Frame
  Selection** or **Return to Entry**) and, on the right, the disc that is open.
- **Your game** on the left: the homeworlds, each folding open (▾) and shut (▸) from its
  heading, with their levels; each level tagged with what it is (homeworld, speedway,
  boss…) and **edited** or **new ground** once you change it. **Find a level** filters it.
- **The side panel** on the right: the open level's name, its gems against the game's (the
  **gem line**) and what it is; **Selected** (it folds away from its heading); then the
  **Ground, Objects, Look, Links** and **Game** tabs, their contents in cards as on Spyro
  the Dragon's tab.
- What a game can't do yet is **greyed out**, in its menus and on its tabs, and pointing at
  it says why (for example **Create ▾ → New Level…**, **Links → Level Links…**, **Game → Fly
  Anywhere** on Spyro 2 and Year of the Dragon).

### Create ▾ and ☰ on every tab

The three tabs' **Create ▾** and **☰** are one list: the same entries, in the same order, with
the same words (since Multi-Editor 1.0). An entry a game can't do is greyed out on its tab, and
pointing at it (or finding it with **Find any command**) says why. Spyro 2's and Year of the
Dragon's entries took Spyro the Dragon's names: Random Level Here… is **Random Level…**, Extra
Homeworld… is **New World…**, Ground from Spyro the Dragon… is **New Level from Spyro the
Dragon…**, Put Back Its Own Ground is **☰ → Restore Before Clear…** (the Ground tab keeps its
buttons by their old names) and Open Spyro 2 Disc… / Open Year of the Dragon Disc… is **☰ →
Open Game…** (each tab opens its own game's disc).

| Entry | Spyro the Dragon | Spyro 2 | Year of the Dragon |
|---|---|---|---|
| Create ▾ → New Level… | a level of your own | greyed: its list of levels is fixed | greyed: its list of levels is fixed |
| Random Level… | yes | yes, in the open level's place | yes, in the open level's main area |
| Random Homeworld… | yes | yes: Random Level… in a homeworld's place | yes: Random Level… in a homeworld's place |
| Random Game… | yes (also a card on the Game tab) | yes | yes |
| Random Objects… | opens Objects → Random objects (a level you built) | yes | yes |
| New World… | yes | yes (Extra Homeworld…) | yes (Extra Homeworld…) |
| New Level from Spyro the Dragon… | greyed: its own tab | yes (a level's new ground) | yes (a level's new ground) |
| New Level from Spyro 2: Ripto's Rage!… | yes | greyed: its own tab | greyed: not yet |
| New Level from Spyro: Year of the Dragon… | yes | greyed: not yet | greyed: its own tab |
| ☰ → Open Game… | yes | yes (the Spyro 2 disc) | yes (the Year of the Dragon disc) |
| Save Level | yes | yes | yes |
| Undo Last Change | the last brush stroke or removal | greyed: not yet | yes |
| Open Created Level… | yes | greyed: it has no created levels | greyed: it has no created levels |
| Start Blank in Current Level… | yes | yes | yes |
| Fill In What the Level Needs… | yes (a level you built) | yes | yes |
| Restore Before Clear… | yes | yes: the level's own ground back | yes: the level's own ground back |
| Free Deleted Objects' Save Rows… | yes | greyed: not needed | greyed: not needed |
| Check for Export Issues… | yes | yes | yes |
| Left Out of the Game… | yes | yes | yes |
| Show Game File | yes | yes | yes |
| Save Created Games To… | yes (for all three games) | the same | the same |
| Clear Entire Project to Base Game… | yes (the whole project, all three games) | the same | the same |
| Dark Mode | yes (for all three games) | the same | the same |
| Project Data, Check for Updates, Help | yes | yes | yes |

What the entries do on Spyro 2 and Year of the Dragon:

- **Random Homeworld…**: Random Level… in a homeworld's place, with a doorway to each of its
  levels (on Spyro 2 also its boss's door). With another level open it offers to open that
  level's homeworld first.
- **Start Blank in Current Level…**: the level starts over on a blank ground: a wide, flat field
  of grass with a stone path from Spyro's start, with a doorway to each of a homeworld's levels,
  or (Year of the Dragon) into each of a level's sub-areas. Its own objects are placed afresh over
  it, so its gems still add up. On Spyro 2, **Ground → Tiles, Brush and Paint** shape it and
  paint it. It asks first.
- **Fill In What the Level Needs…**: the level's own gems, gem baskets, vases and chests,
  animals and enemies are placed afresh over the ground it has, the way the game's levels place
  them, on floor Spyro reaches from his start (its gems still add up; characters, orbs,
  talismans, eggs, portals and machinery stay).
- **Restore Before Clear…**: puts back the level's own ground after Start Blank, Random Level…
  or New Level from Spyro the Dragon… (as **Ground → Put Back Its Own Ground**), asking first.
- **Left Out of the Game…**: when **Create BIN** stops on a level's changes, its window offers
  **Leave Out and Create BIN**: the game is then made with that level as the game has it, and
  your changes to it stay in your project. **☰ → Left Out of the Game…** lists the levels left
  out, each with **Put Back**, and **Leave … Out** leaves the open level out by hand.
- **New Level from Spyro the Dragon…** (Year of the Dragon, as on Spyro 2): one of Spyro the
  Dragon's levels as the open level's ground, with a doorway into each sub-area on floor Spyro
  walks, jumps or glides to from his start (never in or behind its deadly water; where open floor
  is short, a doorway frame's own footprint, then a low stone platform on open floor; a level
  with too little floor Spyro reaches is refused, saying so: 28 of the 35 have room for three,
  not Twilight Harbor, Dark Passage, Gnasty's World or the flight levels). The level's own
  objects are placed afresh over it. Its water, ooze and lava look like the level's own of their
  kind; a level without one (Cloud Spires has no water) is given it from another Year of the
  Dragon level.
  Spyro can't swim there, and he drowns in its water, ooze and lava as on the Spyro 2 tab
  (below): Year of the Dragon's own sinking (Charmed Ridge's), which Create BIN gives a level
  without it. Homeworlds take only a random level.
- **Clear Entire Project to Base Game…** clears the whole project, all three games' changes
  (its window lists your Spyro 2 and Year of the Dragon changes too).

On the Spyro 2 tab:

- **Ground**: *This level's ground*, *New ground* (**Random Level Here…**, **Ground from
  Spyro the Dragon…**), then *Tiles*, *Brush* and *Paint* (see *Spyro 2: Ground*).
- **Objects**: *Add to this level* (**Add Object…**), *Random objects* (**Random
  Objects…**), then *Objects in this level* (the list, with a kind filter and **Find placed
  objects…**).
- **Look**: *Level name*, *Music*, *Sky*, *This level's colours*, *Fly-in* and *Level
  details*, each a card that folds.
- **Links**: *The whole game* (**Extra Homeworld…**), *Ways in and out* (the level's
  portals: click one to see it).
- **Game**: *Spyro's colours*, *Random Game* (**Random Game…**), then *Before you play*
  (the export check, with **Check Now**).

- **☰ → Open Game…** (on the Spyro 2 tab) chooses your Spyro 2: Ripto's Rage! (USA) disc image
  (SCUS-94425). The editor remembers it. Nothing from Spyro 2 ships with the editor.
- **Your game** lists its 29 levels under Summer Forest, Autumn Plains and Winter
  Tundra (speedways and boss arenas are marked). Click one to open it.
- **The view** shows the level's ground with its own textures, and every object as a
  small picture of itself: its own model drawn from your Spyro 2 disc as the game draws it
  (gems in their colour and cut, vases, baskets, animals, enemies, Moneybags, Hunter,
  Elora, Zoe…, with their glows and see-through parts). A kind its level has no model for
  is drawn from the level that has one; Spyro the Dragon's objects brought in are drawn
  from their Spyro the Dragon models (with that disc open on its tab). The levels' unseen
  controllers and triggers, which have no model anywhere, get a small symbol (a gear for
  a level's controller, a flag for a marker, a dashed ring for the rest). The pictures
  are made in the background the first time a level is opened (well under a second) and
  kept with your project in `editor-cache/spyro2-icons`; until then an object is a marker
  coloured by kind: gems green, orbs light blue, vases and baskets brown, animals light
  green, enemies red, characters purple, portals blue. The **Objects** tab's list (sorted
  by kind), **Selected** and the **Add Object** window show the same pictures. Click an
  object, or choose it in the list, to see in **Selected** what it is and where it stands.
- **Moving about**: **Edit Map** (scroll to zoom, right-drag to pan) or **Game Camera**
  (W A S D to fly, Q / E up and down, right-drag to look), as on Spyro the Dragon's tab.
  The ground is drawn in a few large batches, so moving about even the biggest levels is
  smooth.

### Changing Spyro 2 levels

- **Drag** an object to move it (it keeps its height above the ground); turn it with its
  arrow. **Delete** removes it; it stays in the Objects tab as "removed", where **Put Back**
  returns it. **⌘C** then **⌘V** (or **Add a Copy** in Selected) puts a copy of it beside
  it. **Put Back** also undoes a move, a turn or a new value.
- **Gems, vases and baskets**: Selected has **Gives** (1 red, 2 green, 5 blue, 10 gold,
  25 pink).
- **Spyro's start** is the orange marker: drag and turn it. It is where he begins on a
  new game or Load Game; coming back from a level he stands by its portal.
- Changes are kept in your project as you make them (`_local/spyro2/spyro2-edits.json`).
  Your Spyro 2 disc is never changed.
- **Create BIN** makes **Spyro 2 - Edited.bin** and **.cue** in your folder for created
  games: your game with your changes. Open the CUE in your emulator. **Show Game File**
  (bottom bar) shows it.

What Create BIN holds you to, as the game does (it says which level and why):

- **Every level's gems add up as in the game** (400, none in the boss arenas and Dragon
  Shores): the game counts a level as finished only at exactly that. The gem line under
  the level's name, at the top of the side panel, says how many the level has now. Move gems, change values, add or
  take out gems, as long as the total stays the same.
- **Gems, vases and baskets only among a level's first 255 objects**: the game remembers
  what you collected for those. Glimmer can take about 50 more; Summer Forest, Idol
  Springs, Hurricos and Aquaria Towers (already over 255 objects) can't take more, but
  their gems can be moved and given new values.
- **Memory**: a copy of a gem or basket costs little; a copy of a creature can cost far
  more, and some levels (Aquaria Towers, Mystic Marsh) have little to spare.

### Spyro 2: Add Object

**Objects → Add Object…** brings an object of any Spyro 2 level into the open one: a
vase, a basket, an animal (it becomes a butterfly for Sparx), an enemy, a character…
Choose the level, then the kind; it is placed beside the selected object (or Spyro's
start). Its model, pictures, sounds, settings and its behaviour come with it, so it
works as in its own level. Objects of the open level are added as copies. Brought
objects are moved, turned, copied and taken away like any other.

Some kinds can't travel, and the window says why when you choose one: level
controllers, objects that work together with another object of their own level (Scorch's
boar and the like), objects that would need two levels' behaviour at once. A level can
also run out of memory, texture room or room for more kinds of objects (61); Create BIN
says so. Moneybags' gates don't come with him, and portals are part of the ground.

**Spyro the Dragon's objects** come in from the top of the same window's list ("Spyro the
Dragon"), with your Spyro the Dragon disc open on its tab: gems, chests, the life chest,
animals, enemies, the crystal dragon statue, pedestals and scenery. Each keeps Spyro the
Dragon's look and does what the Spyro 2 object named beside it does: a gem is a Spyro 2
gem of the same value (the level's gems must still add up to 400), a flame chest breaks
like a basket, a charge or metal chest like a vase, the life chest gives a life like the
life jar, an animal turns into a butterfly, an enemy fights with a Spyro 2 enemy's moves
(in the homeworlds, where Spyro 2 has no enemies, it walks about as the level's animals do,
and one hit defeats it), and the statue talks (Spyro 2 has no dragons to free). Gems lean as they spin, as Spyro
2's do. A level holds up to 26 kinds from Spyro the Dragon; small levels (Colossus,
Aquaria Towers, Mystic Marsh) have room for few.

### Spyro 2: dragons and eggs (objectives)

The other games' objectives can be collected in Spyro 2 too. In **Add Object**, choose
**Collectibles › Objectives** at the end of the list:

- **Dragon (Spyro the Dragon, to free)**: Spyro the Dragon's crystal dragon (needs your
  Spyro the Dragon disc, open on its tab). Spyro touches it to free it: it bursts into
  sparkles with the gem's chime and is gone.
- **Dragon egg (Year of the Dragon)**: Year of the Dragon's egg, turning where it stands
  (needs your Spyro the Dragon disc and your Year of the Dragon disc). Collected on touch
  the same way.

They are moved, turned, copied and taken away like any other object. In the game:

- **The memory card remembers them**: a dragon freed or an egg collected stays so after
  Save Game and Load Game, and when you leave the level and come back.
- **The Guidebook counts them.** A level's page (pause › Guidebook, then the level) shows
  a small golden dragon and an egg, each with its count beside it (found / placed), for the
  kinds that level holds, in the row after its orbs (for a speedway or a level with four
  orbs, at the foot of the left page). The world page shows the whole game's row above
  Select. A kind the game doesn't hold is never shown. The pictures come from your own discs.
- **Percentage.** The percentage beside each level in the Guidebook's contents counts its
  dragons and eggs as it counts an orb (200 gems' worth each, as the game weighs an orb:
  a gem 1, an orb 200, the talisman 500), so a level shows exactly 100% only with every
  gem, orb, talisman, dragon and egg in it found. Spyro 2 has no count above 100% (its
  skill points are a list of their own), so there is no bonus share.
- **Spyro faces them.** When he frees a dragon or an egg hatches, Spyro turns to face it
  once he stands still, from whichever side he came (as Spyro the Dragon turns him to the
  dragon), and a freed dragon turns to him. Pushing the stick at any time gives him back to
  you.
- A game with no dragons or eggs is built exactly as before.

- **"Complete!"**: the banner the game shows when a level is finished (its 400 gems, every orb
  and its talisman) now waits for the level's dragons and eggs too.
- **Crowded levels**: every level takes both kinds. Where a level's texture memory has no room
  for a dragon's or egg's pictures they are drawn smaller (or in their own colours), and where it
  is short of memory the dragon and egg are drawn simpler, in their own colours (the editor says so).

Limits: a game holds up to 180 dragons and eggs in all. Each needs one of the level's 256
saved bits; the code that collects and counts them (4 KB: two of the disc's sectors) goes into every level's
program once the game holds any, and a level holding a dragon or egg keeps that memory for it.
Spyro 2's orbs can't be placed as loose collectibles (each comes from a task).

### Spyro 2: power-ups and power shrines

**Add Object › Power-ups and power shrines** (the last entry of the list) offers each power
for a while and for good:

- **A power-up** is the game's own power-up gate. Choose how long it lasts (seconds) and
  how many enemies Spyro must defeat in the level before it lights (0: lit from the
  start; the game counts every enemy defeated in the level, the ones remembered from an
  earlier visit too). Walking through the lit gate gives the power, with the game's own
  timer on the screen. **Superflame**, **superfly** and **invincibility** work in every
  level; **supercharge** only in Idol Springs, Hurricos and Robotica Farms and
  **superfreeze** (ice breath) only in Cloud Temples, whose own code has them (elsewhere
  the game stops, so the editor refuses and says why).
- **A power shrine** looks like the gate and gives its power **for good**: superflame,
  superfly or invincibility. Choose what it asks for, from everything the whole game
  holds: dragons and dragon eggs (placed as objectives), orbs, talismans and gems (gems
  found, whatever was paid to Moneybags). It stays dark until the game's counts reach every
  number, then lights; walking into it gives the power with sparkles. The power stays in
  every level, and the memory card keeps it (Save Game, Load Game). A shrine can't ask for
  more than the game holds, or a kind Spyro 2 can't count (dragonfly eggs, thief eggs).

- **Metal box (only superflame breaks it)**: Sunny Beach's metal box. Flame and a charge
  bounce off it; superflame breaks it (and its gems fall out). Put a superflame power-up
  (or shrine) where Spyro reaches it first.

The row in the Objects list says what each gives and asks ("Power shrine: Superfly for
good, for 40 orbs and 8,000 gems"). The game itself doesn't show a shrine's needs in words
yet.

**Random Game** (Spyro 2 tab) has **Power-ups in some levels, and power shrines in Winter
Tundra**: a superflame or supercharge power-up in up to one level in three, always with
something that needs it: straight ahead of it stands a metal box only that power breaks,
with some of the level's own gems in it wherever the level lets it hold any (the level's
total stays the same). The power-up is
lit after a few of the level's enemies, or from the start where the level has none. A level
full of what the other games brought makes room first: rare kinds of brought chests become
plain ones with the same gems, then a few brought creatures stay out. A level that still has
no room goes without, and the summary names it. In Winter Tundra (the last homeworld) stand
three shrines: invincibility for half of the whole game's orbs, talismans, gems and
objectives, superfly for three quarters, superflame for everything (as Dragon Shores gives
it). The progression checker makes sure each can be had.

Limits: every level's program carries the shrines' code (about 1 KB: one of the disc's
sectors) once the game holds a shrine, so a level full to its memory may refuse. An enemy
only a power beats is not offered (the metal box is the thing only superflame opens).

### Spyro the Dragon: power-ups and a power shrine

**Add Object › Power-ups** (it needs your Spyro 2 disc: the look is Spyro 2's power-up gate):

- **Superflame power-up**: Spyro the Dragon's own superflame, the Haunted Towers fairy's
  kiss (red fireballs). Choose how long it lasts and how many of the level's enemies and
  animals Spyro must defeat before it lights (0: lit from the start; the ones defeated on
  an earlier visit count too). A lit one sparkles; walking into it gives superflame.
- **Power shrine: Superflame for good**: choose what it asks for from the whole game:
  dragons, eggs (the egg thieves' and Year of the Dragon's), gems and Spyro 2 orbs. It
  stays still until the game's counts reach every number, then sparkles; walking in gives
  superflame for good: it stays after a death, in every level, and the memory card keeps it
  (Save Game, Load Game). A game with a shrine changes 22 words of the game's own code in
  place (no free room is taken).
- **Metal chest** (the game's own): only a supercharge or superflame breaks it. Add Object
  now offers it in a level with a superflame power-up too.

**Random Game** (Spyro the Dragon tab) has **Power-ups in some levels, and a power shrine in
your new world**: a superflame power-up in up to one level in three it makes, lit after
one to three of the level's enemies and animals, with a metal chest a short run ahead of
it, on the way Spyro walks, and in your
new world's homeworld (File › New World…, the sixth homeworld) the shrine of superflame for
good for everything the game holds. Each level is measured as Create BIN measures it
(2 MB, model slots): what does not fit is taken out again, in words. Without a new world
there is no shrine (said in words).

### Year of the Dragon: power-ups and power shrines

**Add Object › Power-ups** (the list after the collectibles; it needs your Spyro 2 disc for
the gate's look, and your Spyro the Dragon disc for the metal chest):

- **Superflame power-up**: the game's own superflame, in the four levels whose main area has
  its fireball (Midday Garden, Charmed Ridge, Scorch's Pit and the Super Bonus Round). Other
  levels refuse it in words (there the fireball has no model and the game stops drawing it;
  Bamboo Terrace and Fireworks Factory have it only in a sub-area).
- **Invincibility power-up** works in every level; **superfly** only in Sunrise Spring
  (elsewhere Spyro has no flying pose and the game stops, so the editor refuses).
- Each lights (turns and sparkles) once Spyro has defeated the enemies and animals you
  choose since he came into the level, and gives its power for the seconds you choose. It
  counts the creatures the editor knows by name; in a level with none of those (Bamboo
  Terrace's pandas' level, for one) choose 0 so it is lit from the start, or add a creature
  from another game.
- **Power shrines**: **superflame for good** or **invincibility for good**, for the whole
  game's dragons and orbs (placed as objectives), gems and eggs. Walking into a lit shrine
  sets one of its level's saved bits: the power is kept in every level and by the memory
  card.
- **Metal chest (only a power breaks it)**: Spyro the Dragon's metal chest as a gem
  holder; flame and a charge bounce off it, superflame or a charge while invincible breaks
  it and its gems come out.

**Random Game** (Year of the Dragon tab) has **Power-ups in some levels, and power shrines
in Midnight Mountain**: a superflame or invincibility power-up in about one level in three,
with a metal chest a short run ahead of it that holds one of the level's own gems, and in
Midnight Mountain invincibility for good for half of the game's
collectibles and superflame for good for all of them. Midnight Mountain's own ground leaves
too little memory for the shrines (about 5 KB): then they go to Evening Lake (else Sunrise
Spring, else Midday Garden), and the summary says so. The whole game is checked as Create
BIN checks it; a level that can't take its power-up loses it, in words.

Every level's program carries the power-ups' code (one sector, 2 KB) once the game holds
any power-up, shrine or metal chest. A level with no memory left for it and no power-up of
its own goes without, and the build says so: what a shrine gives does not work there. Only
superflame for good needs the code in every level; Random Game leaves that shrine out when a
level has no room for it. Superflame for good, like the game's own, works in the
places that have the fireball (those four levels, and Bamboo Terrace's and Fireworks
Factory's superflame sub-areas); invincibility for good works everywhere.

### Spyro 2: Ground

On the **Ground** tab the view works on the ground:

- Click a tile to select it; drag it to move it (the tiles round it follow),
  **Shift-drag** to raise or lower it; drag one of its corner points to move that corner.
- **Brush**: Raise, Lower, Smooth or Level, with a size and a strength; drag over the
  ground. A brush only changes ground at about the height you start on, so cliff tops
  above are left alone.
- **Paint**: choose one of the level's own textures, then click tiles.
- **Selected → Ground** sets what a tile is, among the kinds the level was made with
  (a level with water can have more water; Glimmer has none, because Spyro 2 stops the
  moment Spyro steps on a kind of ground its level wasn't made with). **Put Back**
  returns a tile, **Put Back All of This Level's Ground** the whole level.

### Spyro 2: Look and Game

- **Look → Level name**: what the game's menus and Guidebook call the level. Letters,
  digits, spaces and ! ' , - . / : ? % only (the game's font has no others), and no wider
  than the widest name the game shows (Canyon Speedway); the note under it says when a
  name won't fit. **Game's Name** puts the original back. Speech that mentions a level by
  name keeps the old name.
- **Look → Music**: any of Spyro 2's 38 songs, one of Spyro the Dragon's 48 tracks
  (under its own heading, with its length; needs Spyro the Dragon's disc open on its
  tab) or one of Year of the Dragon's 34 level songs (under its heading; needs your Year
  of the Dragon disc, copied the same way). Spyro 2's music file has no room for another song, so Create BIN copies the
  chosen Spyro the Dragon tracks onto the end of the Spyro 2 disc, which grows by them
  (the made disc must still fit a 74-minute CD-R: about 20 minutes of Spyro the Dragon
  music on top of the game's own 53). A level that plays one gives up its own song's
  place in the game's song list for it; the title's song and the songs some levels
  switch to part-way are kept. A track that can't come in is greyed out with the reason.
- **Look → Sky**: another Spyro 2 level's sky (shown behind the level in the Game Camera
  view), or, under **Spyro: Year of the Dragon's skies**, one of Year of the Dragon's 37
  levels' (needs your Year of the Dragon disc; the two games keep skies the same way, so it
  goes in as it is, read from your disc when you choose it and kept in your project), or,
  under **Spyro the Dragon's skies**, one of Spyro the Dragon's 35 levels' (read from your
  project's Spyro the Dragon disc and turned into Spyro 2's sky layout: every triangle where
  it was, with its colours, drawn in the same order). A big
  sky may not fit a full level's memory: a Year of the Dragon or Spyro the Dragon sky that
  doesn't is refused at once, saying why; for Spyro 2's own Create BIN says so and suggests
  the smallest skies (Shady Oasis's, Mystic Marsh's, Aquaria Towers'; of Spyro the Dragon's,
  Beast Makers', Misty Bog's, Peace Keepers' and Icy Flight's, the only ones Aquaria Towers
  and Mystic Marsh have room for).
- **Game → Spyro's colours**: his body, belly, horns, head spikes, wing frame and skin, tail
  tip, eyes and pupils, as #RRGGBB, for the whole game (every level, the films and the
  title screen). **Original** puts a part back.
- **Game → Who you play as**: **Spyro**, **Hunter (from your Year of the Dragon disc)** or
  **Ripto** in the games you create. As Hunter, Circle shoots his bow instead of flaming: the arrow goes to the
  nearest enemy, chest or vase in front of him and does what Spyro's flame does. Hold Square
  and he runs on all fours, a quarter faster than Spyro charges, and swings his bow at what the
  charge rams. An arrow that meets something the flame can't hurt bounces off with a clink; it
  flies a short way and sinks at the end. He doesn't aim by himself at chests an arrow can't
  open. Gliding brings out the wings he wears in Year of the Dragon's speedways, and he flaps
  them to hover. His legs keep pace with the ground, and he has his own strokes for the surface
  and under water. The life counter shows his face. Everything else works as it does for Spyro.
  The films keep Spyro, and
  **Spyro's colours** don't colour Hunter. It needs your Spyro: Year of the Dragon (USA) disc,
  chosen on its tab.
  As Ripto, Circle shoots red lightning from his scepter: it goes to the nearest enemy, chest or
  vase in front of him and does what Spyro's flame does, and bounces off what the flame can't
  hurt. Hold Square and he runs with his head down, and slams his scepter down on what the charge
  rams. He glides on his tall collar. While one of
  the level's powers is on him (a superflame, or being unbeatable), his eyes glow as they do in
  his last fight, and every shot is three bolts. He needs no other disc here; in his own
  fights you play as him against him.
- **Look → This level's colours**: the open level's enemies, vases and baskets, animals,
  characters and other things, each given a colour of its own (#RRGGBB) in this level only.
  Each keeps its light and shade; eyes, teeth, metal and the like keep their colours.
  **Randomize** per group, **Randomize All** and **All Their Own**. Gems, orbs, portals and
  Sparx keep theirs (their colours say what they are, or Spyro's health).

### Spyro 2: fly-in (like Spyro the Dragon's)

Spyro the Dragon greets Spyro in every level the same way: on the way in he flies through
the level's sky with "ENTERING …" written in the game's gold letters and the treasure found
pouring from one gold chest into another, then glides down out of the sky onto the start.
Spyro 2 has its own flying screen (the level's name and "Treasure Found" in its own
lettering, beside a spinning gem) but puts Spyro straight down on the start. With
**Look → Fly-in when Spyro enters (like Spyro the Dragon)** ticked for a level (off unless
you choose it), Create BIN gives that level a fly-in:

- Spyro glides down out of the sky beyond the start (as the level's first camera sees it),
  towards the camera, and lands on it; the camera stays where the level puts it, looking
  on, and he turns to face the way the level starts him.
- "Entering …" (the level's name, as Look → Level name has it) is written at the top in
  Spyro 2's own lettering, the one its flying screen uses.
- Spyro 2 has no treasure chest (its gems come in wicker baskets, vases and jars), so the
  gems go into the level's own **gem basket** (a vase in Metropolis, the gem jar in Aquaria
  Towers) standing beside where he lands. Every gem already found in the level flies into it,
  one after another, each looking as it does in its own game: Spyro 2's gems in their
  colours and Spyro the Dragon's gems (brought in with Add Object) as Spyro the Dragon's,
  with the gem's sound as it lands; a basket's or vase's gems as Spyro 2's of that value.
  "Treasure Found" (the game's own words) counts them up at the bottom.
- **✕ skips it** (Spyro lands on the start at once). Pausing, a talk or anything else that
  stops the play ends it the same way.
- It plays every time Spyro comes into the level (from its doorway, as Spyro the Dragon's
  does), not after he loses a life.

Only Spyro 2's ordinary levels can have it (and the extra homeworld's two levels): not the
homeworlds (Spyro walks out of a doorway there), the speedways (he flies the whole time) or the
boss arenas and Dragon Shores. Its letters are drawn from two small areas of its own, one for each
of the game's two frame buffers: the game runs a level's code just after it starts drawing a frame,
when its own pointer for new letters still points into that frame's buffer, so letters written
there could be overwritten before they were drawn and the game stopped a second or two at a time
with a strip of noise along the top of the screen (seen in Zephyr in seed 4242's Random Game). The gems shown are the ones the level remembers (its placed gems, baskets and
vases); gems an enemy drops count in the game's own total but don't fly in. Spyro picks up
any gem he flies through on the way down, as he would in play. **Random Level Here…** and
**Random Game…** on the Spyro 2 tab have the same tick for the levels they make. The Year
of the Dragon tab has one too: see **Year of the Dragon: fly-in** below.

### Supercharge tracks and metal chests in Spyro 2 and Year of the Dragon

Both games have Spyro's supercharge (a fast, glowing charge that smashes what a charge can't),
but only in the few levels made with it (Spyro 2's Idol Springs, Hurricos, Fracture Hills,
Robotica Farms and the speedways; Year of the Dragon's Molten Crater and Icy Peak): in any
other level the game stopped. Create BIN now gives a level that needs it the supercharge from
those levels (Hurricos' and Icy Peak's own code for it, and Spyro's supercharged run and jump),
so it works anywhere.

- **Random Level Here…** (both tabs) has **Supercharge tracks** in **What it has**, as on the
  Spyro the Dragon tab: a straight downhill strip of supercharge ground from a room's edge to a
  little room below it, where a **metal chest** waits. Charge onto the strip and keep charging:
  Spyro is supercharged on the way down and smashes the chest (a flame or a charge just bounces
  off it). Not in a speedway (Spyro flies there) or a friend's level (only Spyro charges).
- **The metal chest.** Spyro 2: Sunny Beach's own metal box (superflame breaks it as in Sunny
  Beach, and a supercharged Spyro now too). Year of the Dragon: Spyro the Dragon's metal chest,
  whose code lets a hit through only while Spyro is supercharged; it holds the gems of one of the
  level's own baskets, which it takes the place of, so the level's gems still add up.
- **Random objects** puts a metal chest at the foot of each track and keeps the track's way down
  clear.
- **Add Object**: on the Spyro 2 tab, **Power-ups and power shrines › Supercharge power-up** (the
  game's own gate) now goes into any level, and the **Metal box**; on the Year of the Dragon tab,
  **Spyro the Dragon › Metal chest**, only in a level whose new ground has supercharge ground (the
  editor says so otherwise).
- **Random Game** (both tabs) leaves supercharge tracks to each level's seed, as Spyro the
  Dragon's does, each level measured with them as Create BIN measures it; the Year of the Dragon
  checker counts a metal chest's gems only when a track leads to it.

### Year of the Dragon: fly-in

**Look → Fly-in when Spyro enters (like Spyro the Dragon)** on a Year of the Dragon level (its
main area; off unless you choose it) gives it a fly-in, like the Spyro 2 tab's: Spyro glides
down out of the sky onto the start as the level begins, "Entering …" is written at the top in
Year of the Dragon's own lettering, and every gem already found in the level flies into a Year of
the Dragon basket (the level's own, else its vase or bottle) beside him, each looking as it does in
its own game (Year of the Dragon's gems in their colours, Spyro the Dragon's and Spyro 2's gems as
their own), with the gem's sound, while "Treasure Found" counts them up. A talk or the pause menu
ends it at once (Spyro on the start). **Random Level Here…** and **Random Game…** on the Year of
the Dragon tab have the same tick. Only ordinary levels: not the homeworlds, the friends' and
Sparx's levels, the speedways or the bosses.

### Spyro 2: a new ground

**Create → Random Level…** (or **Ground → New ground → Random Level Here…**) gives the open level a whole new ground made by the random
level generator, in the same window as Spyro the Dragon's Random Level (Create › Random
Level…), set to the open level's place: **Make**, **Kind of level**, **Laid out as**, **In
the style of**, **Size** and **Difficulty**, the **What it has** boxes, **Water, ooze or
lava**, **Textures**, **Buildings and trees from**, **Sky** and **Music**, with the map and
summary of the new ground, its name, **Seed**, **New Seed** and **Rebuild**. What Spyro 2
can't do yet is greyed out and its tip says why: **Make: A homeworld with its doorways** (open
one of the three homeworlds instead: see **Spyro 2: random homeworlds** below), a large level
(more than a Spyro 2 level's memory holds), painted pictures, your own pictures and a painted sky. **Water, ooze or lava** offers only the kinds the level has
(Spyro 2 sinks, burns or swims Spyro only in those); a level with none of its own (Glimmer,
say) gets no rivers or pools, and those boxes are greyed out. **Swimming** (lakes Spyro swims
in) is there in Idol Springs, Aquaria Towers, Sunny Beach and Mystic Marsh, greyed elsewhere
(see **Swimming in random levels**). **Sky**: that
level's sky (a look of any of the three games brings its level's sky where the level has
the memory: a Spyro the Dragon look's turned into Spyro 2's sky layout) or **Its own sky**. **Music**: its own song, any of Spyro 2's,
or one of Spyro the Dragon's (as in Look → Music).
At the foot, **Its objects** keeps them (those off the new ground move onto it) or takes
them all out, and **Then fill it with random objects** places its own gems, vases, baskets,
animals and enemies afresh on the new ground (in a Spyro the Dragon look or a mix, with
Spyro the Dragon's objects in its groups as well when that disc is open), as Objects ›
Random Objects does. **In the style of** lists both games' levels, **Surprise me from both
games** and **Mix both games**: in a look of another Spyro 2 level the ground takes that
level's textures (brought in as new textures where the level has room, else its own nearest
in colour); in the level's own look it keeps its own textures; a Spyro the Dragon look
brings its textures in. **Create → Ground from Spyro the
Dragon…** gives it one of Spyro the Dragon's levels' ground (open your Spyro the Dragon game
on its tab first; big levels such as Stone Hill don't fit most Spyro 2 levels' memory). The
new ground brings its own pictures (a random level's leaves, bark and grass; a Spyro the
Dragon level's own textures) into the level's texture memory; any that don't fit take the
level's own texture nearest in colour. A random ground's buildings, trees and rocks are the
games' own where they suit its look (**Buildings and trees from**, as in Spyro the Dragon's
Random Level window; Year of the Dragon's and other levels' bring their pictures in as new
textures); the level's own keep its own textures. The level keeps its sky, sounds and
objects: those still standing on the new ground stay, the others move onto the nearest open
floor so the level's gems still add up (or choose to take them all out). In a random level
Spyro swims where the level has Spyro 2's swimming water; in a Spyro the Dragon level he
can't, as in his own game, and its water, ooze and lava still cost him a life (in Spyro the
Dragon every one of them does). The editor reads them from the level's ground in your Spyro the
Dragon disc. Every one of them is drawn as the level's own water, lava or ooze of its kind
(see-through where the level's own is), its see-through water and open sea too; a level without
one of the kind (Glimmer has no liquid) is given it from another Spyro 2 level. Spyro drowns in
them as in Spyro the Dragon: he goes in with a splash, flails with his wings up
and sinks under the surface while the camera stays above, the screen fades, a life goes and he
starts again at the level's start. A ground made before Spyro drowned in every level is
upgraded by Create BIN, no need to make it again. That is Spyro 2's own sinking (Mystic Marsh's marsh): in
Crystal Glacier, Scorch, Shady Oasis and Mystic Marsh the level's own code does it (it is given
the deadly kind); every other level is given that ground too, and Create BIN gives it Mystic
Marsh's sinking (a small program in the level's code, and Spyro's sinking animation brought with
the level where its memory allows; without the room he falls over as he sinks). Lava burns where
the level has burning ground, else it sinks him the same way. Water drawn over plain ground (safe
in Spyro the Dragon) stays ground he walks on, and the few pools that lie over other ground
(Dark Passage, Dream Weavers, Lofty Castle, Haunted Towers, Gnorc Cove) stay ground too, as the
report says. A random level's lakes still swim. Create BIN lowers the height below which
Spyro falls to his death in that level (each Spyro 2 level has one: Sunny Beach's, Skelos
Badlands' and Fracture Hills' lie above most random grounds) to under the new ground's lowest
floor, and the machinery of Aquaria Towers and Breeze Harbor no longer moves pieces of the
ground (the new ground has none of theirs). Speedways, bosses and Dragon Shores can't take
a new ground yet, nor can a homeworld take Spyro the Dragon's ground (only a random level
keeps a place for each of its doorways): asked on one, a small window says why and offers
the nearest level that can (on Summer Forest, **Open Glimmer**), then goes on there. The
Ground tab then says the level has a new ground; **Put Back Its Own Ground** (or **☰ →
Restore Before Clear…**) returns the level's own ground, start and objects.

### Spyro 2: random homeworlds

**Create → Random Level…** (and **Create → Random Homeworld…**) works in **Summer Forest, Autumn Plains and Winter Tundra**
too. The window says so under **Make**: the new ground gets **every doorway** (Summer Forest
7, Autumn Plains 10, Winter Tundra 6), each a frame of the random level's stonework round an
opening the size of the game's own, leading to its own level as before, with the level's
name and sky showing through it as in the game; and a place for the **boss's door** (Crush's,
Gulp's, Ripto's). The random level keeps a doorway place in a room of its own where it can;
when it kept too few, the rest stand on open, level floor of the new ground, as far from each
other as it allows (Spyro 2's portals stand free in the open). What stands at a doorway moves
with it as one piece: its doorway gate (the swirl that stays shut until the level is open),
**Moneybags at a doorway he opens** (Autumn Plains' Zephyr and Icy Speedway, Winter Tundra's
Canyon Speedway) and Elora or Hunter beside it; the boss's door goes with its own doorway.
The game keeps **where Spyro comes back out of each level** in its executable (one place per
level, and one for each boss) and **where a saved game starts** in a homeworld (three per
homeworld): Create BIN moves them with the doorways, onto the new floor in front of each
doorway (or at the new start). So walking into a doorway loads its level, and **Exit Level**
(or finishing the level) brings Spyro back out of that doorway. The other people, Moneybags
who sell a move or open a wall, the star pads to the other homeworlds (each with its sign),
gems, vases and animals stand on the new ground, moved onto the nearest open floor (or placed
afresh with **Then fill it with random objects**); talking and paying still work as in the
game (paying Summer Forest's Moneybags 400 gems plays the wall's opening, though the new
ground has no such wall). A saved game loads at the new ground's start. Played in the
emulator: random Summer Forest (in and out of Idol Springs, Colossus, Hurricos, Aquaria Towers
and Sunny Beach, back in front of each doorway; Moneybags paid; Save Game and Load Game; at
Crush's talisman door Elora says it opens only with all six talismans, and Spyro can't get in
from any side) and random Autumn Plains made by Random Game (in and out of Skelos Badlands, itself
random, Crystal Glacier and Zephyr; Save Game). Not played: the star pads between homeworlds
(the game shows them only after the boss is beaten), the talisman door opening, and Winter
Tundra (built and checked like the others; see **Known limitations**).

### Spyro 2: an extra homeworld

**Create ▾ → New World…** (or **Links → The whole game → Extra Homeworld…**) adds a fourth world to Spyro 2 with **two levels of its own**.
Spyro 2 keeps room for 32 levels in every table of its executable and its saved game but uses
29, so the new homeworld and its two levels each get one of the spare places (counting their
own gems, orbs and save bits). In the window choose:

- **Name**, and a name for each level (the game's capital letters; the window refuses what its
  font can't draw).
- **Made from**: the homeworld whose people, doorways and code the new homeworld has.
- **Entrance**: one of that homeworld's doorways leads to the new world instead (by default
  Winter Tundra's doorway to Dragon Shores); the new homeworld's own doorway to that level still
  leads to it.
- **Way back**: the new homeworld's doorway to this level leads home.
- **Level 1 and 2**: two of the homeworld's levels the new world's levels are made from (their
  people, enemies, gems and code; their doorways in the new homeworld lead to them).

When you press **OK**, each of the three gets **a new random ground of its own** (made as a
Random Game makes a level: the homeworld with all its doorways, measured with the code the game
puts in every level), and the orbs whose tasks needed the old ground are placed on the new
ground as the game's own free orbs, so each level can still be finished. A place whose new ground
can't be made (it doesn't fit) keeps its template's ground and the window says so.

**They are levels like any other.** Your game lists them under the new world's name; open one
to move, add, copy or take out objects, **Add Object**, **Random Level Here** (another ground),
**Random Objects**, the **Look** tab (its name renames it in the game; its song, sky, colours
and fly-in), and **Create BIN** writes each with its own changes. Their edits are kept under
places 29, 30 and 31 in the project's Spyro 2 edits, not under the levels they are made from.
Turning the extra homeworld off takes its places and their changes out.

In the game Spyro walks out at the right place everywhere: coming from the homeworld it is made
from, out of each of its levels (Exit Level), and back home in front of the entrance. The game
keeps one such place per level in a full table, so Create BIN adds to the loading code a few
words that put the new homeworld's places into that table while the new world loads, and the
game's own back for any other level. The Guidebook gets a fourth world page listing the new
homeworld and its levels with their percentages, and the pause menu and "Entering" screens show
their names. Spyro 2's films use the same spare places, so the disc entries of those places are
filled in by the level being loaded (the films' or the new world's), from a library function the
game never calls; the new world's entries go after the end of the disc. The new homeworld has no
boss's door (its template's boss trigger and the boss's name are taken out of it).

**Random Game…** has **Extra homeworld**: with it ticked, the new homeworld and its two levels
are made new with the rest of the game (dealt after the game's own levels, which come out as they
would without it), checked by the game's logic with the rest (the new world is reached after Ripto,
through the entrance), and given fly-ins with the rest. Dragons, eggs, placed talismans and
power-ups stay in the game's own 29 levels (the game saves them only for those).

Played in the emulator (seed 4242, every option ticked): Winter Tundra → the new homeworld (Spyro
walks out of its way-back doorway) → each of its levels with its fly-in and back by Exit Level
(Spyro walks out of their doorways), home to Winter Tundra, Save Game and Load Game in the new
world, and an object moved in one of its levels in the editor standing where it was moved. See
**Known limitations**.

### Spyro 2: Random Objects

**Objects → Random Objects…** places the open level's own gems, vases, baskets, animals and
enemies afresh, the way Spyro 2's levels place them, on its own ground or its new ground;
its gems still add up to 400. The window is laid out like Spyro the Dragon's Random objects
(**Objects from**, then **Seed** with **New Seed**, **Treasure**, **Enemies** and **Animals**,
each with what it does in its tip); **Randomize** places them. Characters, orbs, talismans, portals and water creatures
stay. On a new ground (Random Level Here) every gem, vase, basket, animal and enemy is placed
afresh, also those the new ground had left in a heap at its edge, spread along the walk as Spyro 2's
own levels spread theirs, with no enemy within about 520 units of where Spyro starts and no more than four gems within a walk of about 900 of it. Speedways and boss arenas have nothing of the kind to place: asked on one, a small
window says so and offers the nearest level that can, as Random Level Here does.

**Add Object** lists, after Spyro 2's levels, **Spyro: Year of the Dragon**: its gem baskets,
vases and bottles, bunny, frog, lizard, rhynoc, scorpion, crab, cat witch, sword rhynoc, props
and its friends and Moneybags as figures (20 kinds), each keeping its Year of
the Dragon look and doing what the Spyro 2 object named beside it does (they come in as
Spyro the Dragon's objects do, so Spyro the Dragon's disc must be open on its tab too; Spyro
2's gems are already Year of the Dragon's own cut). **Objects from: All three games** in
Random Objects brings them in with Spyro the Dragon's.

With **Objects from: Both games** it brings Spyro the Dragon's objects into the level's own
arrangement: about a third of its groups of gems, baskets, vases and chests become Spyro the
Dragon's gems, baskets and chests holding exactly the gems of the level's own ones they
stand in for (those are taken out), so the level still adds up to 400, and a few of its
enemies and animals join the level's own (each does the job of the nearest Spyro 2 kind).
The next arrangement takes them out again and puts the level's own back. When the level
has no room for all of them (memory, its 255 places for gems) its enemies, then its
animals, then its chests are left out, and the status line says so. Needs your Spyro the
Dragon disc open on its tab.

### Spyro 2: a random game

**Create → Random Game…** on the Spyro 2 tab gives every ordinary Spyro 2 level a
new ground at once, from one seed, as Random Level Here makes it (the same choices:
seed, difficulty, kinds, looks, buildings and trees, size, lakes), and places each
level's own gems, vases, baskets, animals and enemies afresh. Each level keeps its
objects (those off the new ground move onto it) and its gems still add up to the
level's own total, so the game's 10,000 do too. A level whose new ground does not
fit its memory is made again small, then without placing its objects afresh, and
otherwise keeps its own ground (the window at the end says which). **Homeworlds too**
gives Summer Forest, Autumn Plains and Winter Tundra new grounds as well, each with all its
doorways and its boss's door, made medium at least and tried with more seeds until every
doorway has floor in front of it (see **Spyro 2: random homeworlds**). Speedways, bosses and
Dragon Shores keep their grounds. **One level again** makes one
level again, the others staying.

**Everything new** (ticked when the window opens): every ordinary level **and** the three
homeworlds get a new ground, and none keeps its own. An orb or talisman whose task needed the
old ground (a race course, Aquaria Towers' drained towers, Colossus' rink, a climb), or whose
giver ends up where Spyro can't go, is **placed on the new ground as a collectible**: an orb is
the game's own free-standing orb (the kind Summer Forest has on its ledges) carrying that task's
own orb, and a talisman is **the level's own talisman picture from the Guidebook** (Glimmer's
Magic Pick, Sunny Beach's turtle, Crystal Glacier's star…) standing a little taller than a
Gemcutter, turning and twinkling, so it can't be taken for an orb or a gem. Spyro touches
it and the game counts and saves it exactly as its own: the Guidebook ticks the orb's row by its
name and shows the talisman, the orb and talisman counts the doors ask for go up, and the memory
card keeps it. They are placed where Spyro 2 puts its own rewards (measured on the game's levels):
about one in four on a ledge a jump or more up, the rest on ground Spyro reaches — dead ends,
corners, the foot of a wall, by enemies — spread from a quarter of the way along the level to its
far end; never on the main way through, near the start, by a doorway or on another object. A
reward that finds no such spot tries again with the rules eased a step at a time (either height;
narrow ways and closer to the others; anywhere away from the start), and if even that finds none
the level is made again from its next seed (twice at most) before the window says so. Tasks that
need only people and objects (Twitchy at the end of Glimmer, the statues, the thieves' loot)
still work as tasks. The window ends with the list of rewards placed, level by level, with the
kind of place each stands in (and `random-game-spyro2-rewards.json` keeps it).

**New objectives.** Most of those orbs aren't just picked up: up to three of the level's own
people each ask Spyro for something that can be done on the new ground, and hand over the orb
for it:

- **beat** some of the level's creatures (only kinds that Spyro's flame or charge beats),
- **break** some of its baskets and vases,
- **find** their lost animals (walk up to each),
- or **look up a friend** who stands somewhere else in the level.

They speak up when Spyro comes near for the first time, and later with △. A message at the
bottom of the screen shows how far he is ("2 of 5 creatures") and whom to go back to. What he did before they
asked counts too, and it stays done after a lost life. The orb is the task's own: the Guidebook
ticks it, the doors count it and the memory card keeps it. In the editor the people and animals
are in the **Objects** list and the view with what they ask for ("Bounsa (asks to find 5 lost
ladybirds)"). Move or turn them like any object. Take an animal out and one fewer is asked for;
take the person out and the orb lies in their place to be picked up. A level with creatures or
containers taken out asks for as many as are left. Homeworlds and speedways keep their orbs as
they are, and an orb nobody can ask for stays one to pick up.

In the new homeworlds each boss's door
works: Elora's scene plays as in the game (six talismans for Crush, fourteen for Gulp) and Spyro
walks into the boss's place, where the boss's name stands, to drop in; Ripto's opens on forty
orbs. The game is checked for every boss, Dragon Shores' park (55 orbs, 8,000 gems) and 100%
(64 orbs, 14 talismans, 10,000 gems). Untick it to make the game as before.

**What people say on a new ground.** The people keep their lines, but a line that points at a
place of the old ground (Elora's shiny thing up a wall, Hunter's smashed bridge, the hole in the
floor by a boss's door) or belongs to a task
whose reward was placed on the new ground (Hunter's lesson, Bounsa's lizard hunt, King Flippy's
towers, the manta ride…) says a short neutral line in the game's own way instead ("Keep your eyes
open, Spyro!"), shown without the recorded voice that
said the old words. Lines of tasks that still work, the lessons (the camera, swimming, climbing,
the headbash), the story and the speedways are the game's own. Any level with a new ground does
this (Random Level Here too); a task's line changes only when its reward was placed.

**The game is checked before it is made, and again before Create BIN.** Random Game plays
the whole game through on paper (the game's progression map: every talisman, orb, Moneybags
price and door, and what each needs), so the bosses and every new level can still be reached:

- A level's orbs and talisman come from its characters' tasks. On a new ground a task that
  needs only people and objects (talk to Twitchy at the end of Glimmer, flame the statues,
  catch the thieves' loot) still works; a task built round the level's own ground (Aquaria
  Towers' drained towers, Colossus' hockey rink, a race course, a ladder) can't be done there.
  A level whose new ground would lose a talisman (Crush's door asks for all six of Summer
  Forest's, Gulp's for all fourteen) or orbs Ripto's door needs (40) **keeps its own ground**,
  and the window says why for each. With every ordinary level ticked that is Aquaria Towers,
  Sunny Beach, Crystal Glacier, Breeze Harbor, Shady Oasis and Magma Cone; the other twelve
  get new grounds, and 43 of the 64 orbs can be won (Ripto's door asks for 40; Dragon Shores'
  park, which asks for 55, stays shut, and 100% can't be had).
- A boss's door and the hole Spyro drops through to the boss are a piece of the homeworld's
  own ground. On a new ground the boss's trigger stands where the boss's name stands and asks
  for the door's own condition instead of the drop (Create BIN writes this into the homeworld's
  code): the keeper's scene plays as in the game, then walking into the boss's place loads the
  boss. So **Homeworlds too** gives Summer Forest, Autumn Plains and Winter Tundra new grounds
  in a Random Game as well.
- Moneybags who sells a piece of a level's ground (Glimmer's bridge, Summer Forest's wall,
  Aquaria Towers' submarine, Autumn Plains' bridge to the little castle, Crystal Glacier's
  bridge, Magma Cone's elevator) is taken out of every new ground: it has no such piece, so he
  would take the gems for nothing, and what lay behind it is open. His other prices (swimming,
  climbing, the headbash, Zephyr's and the speedways' portals) stay.
- When the levels are made, each new ground is checked as Create BIN writes it: anyone who
  gives a task, and any gems, that Spyro's walk from his start does not reach are moved onto
  it (the window says how many). If the game still could not be finished, more levels keep
  their own ground.
- The route the check found (step by step: where to go, what to get, what to pay) is saved in your
  project folder as `random-game-route-spyro2.json` (the record all three tabs' Random Games keep) and
  `random-game-spyro2-route.txt` (the same in words), and the window ends with one line:
  whether the game can be finished, at which step each boss can be beaten, how many
  talismans and orbs can be won, and which levels kept their own ground.
- **Create BIN** refuses a Random Game that can't be finished (for instance after Random Level
  Here gave Aquaria Towers a new ground again), saying which levels to put back; the rewards an
  all-new game placed count.

**A Random Game is always one Create BIN makes.** Each level is made measured with the code the game
will put in it (its fly-in, the code for the other games' dragons and eggs and the placed talismans,
the power shrines' code, which every level carries once the game holds any), as Create BIN measures it;
a homeworld whose new ground leaves no room for that code is made small where its doorways fit. A
power-up, a fly-in or a dragon or egg goes in only where Create BIN would make the level with it (the
window says where one didn't; a level without room for its share of dragons and eggs passes it on to
the next). Then the whole game is measured exactly as Create BIN measures it (each level's objects,
memory and texture room, the code every level carries, the disc space, the logic), everything placed
is stood on the floor, and a level Create BIN would refuse loses its power-up or its fly-in, or is made
again from its next seed (its rewards, dragons and eggs placed again); the window says what was done. An
object of another level you added yourself is taken out first if the game would stop with it there.
For a Random Game made before, **Create BIN**'s window offers **Fix It For Me**, which does the same
and goes on to make the game (it also offers to leave a level out, as before).

Not yet: Crash's songs in Spyro 2, painted or imported skies.
Removing a character or a portal can leave a level impossible to
finish. Some objects are not named yet ("Object 0x…"), and orbs and talismans appear only
when the game gives them, so a level shows none (except those an all-new Random Game placed).
A placed talisman is the level's own talisman picture from the Guidebook, stood up as a card
(Spyro 2 has no talisman model in its levels); in a level whose texture memory is full to the
last corner it falls back to the small shine the game shows when it hands out a reward.

## Spyro: Year of the Dragon

The third tab at the top of the window, **Spyro: Year of the Dragon**, shows Year of the
Dragon's levels and changes their objects. It is laid out like the Spyro 2 tab (**Your
game**, the view, **Selected**, the **Ground, Objects, Look, Links** and **Game** tabs,
**Find any command** with ⌘K or Ctrl+K, the export check's badge) and keeps what is open
while another game is shown. Its top bar has **Create ▾**, **Save**, **Create BIN**, the
badge and **☰**; **Add Object…** and **Undo** are on the **Objects** tab (*Add to this
level* and *Your changes*; see *Changing Year of the Dragon levels* below) and **Look**
changes a level's music and sky (see *Year of the Dragon: music and sky* below); the ground
can't be reshaped yet, but a level can have a whole new ground: **Ground → New ground →
Random Level Here…** or **Ground from Spyro the Dragon…**, or **☰ → Start Blank in Current
Level…**.

- **Ground**: *This level's ground*, *New ground* (**Random Level Here…**, **Ground from
  Spyro the Dragon…**, **Put Back Its Own Ground**); *Tiles*, *Brush* and *Paint* are greyed:
  not on Year of the Dragon yet.
- **Objects**: *Add to this level* (**Add Object…**), *Random objects* (**Random
  Objects…**), *Your changes* (**Undo**), *Objects in this level*.
- **Look**: *Music*, *Sky*, *Level details*; *Level name*, *This level's colours* and
  *Fly-in* greyed, saying why.
- **Links**: *This level's areas* (the main area and its sub-areas), *The whole game*
  (**Extra Homeworld…**).
- **Game**: *Who you play as* (**Spyro**, **Hunter** with his bow, his run on all fours
  and his wings, or **Ripto** with his lightning, his scepter and his collar, as on the Spyro 2 tab
  (Ripto needs your Spyro 2 disc); the films keep Spyro, and the parts you play as
  Sheila, Sgt. Byrd, Bentley, Agent 9 or Sparx stay theirs), *Random Game* (**Random
  Game…**), *Before you play* (the export check);
  Spyro's colours, moves, Fly Anywhere, Play as Crash and memory greyed, saying why.
- **☰** has **Undo Last Change**, as on every tab (see *Create ▾ and ☰ on every tab*).

- **☰ → Open Game…** (on the Year of the Dragon tab) chooses your Spyro: Year of the Dragon (USA,
  Rev 1) disc image (SCUS-94467). It is the same disc Look → Music uses for its songs, so
  if you chose it there it is already open here. Nothing from Year of the Dragon ships
  with the editor.
- **Your game** lists the 37 levels under Sunrise Spring, Midday Garden, Evening Lake and
  Midnight Mountain, in the game's order, with the game's own names. A level says what it
  is: homeworld, Sheila's, Sgt. Byrd's, Bentley's or Agent 9's level, Sparx level (the
  top-down ones), speedway (flying), boss or bonus level. A level's **sub-areas** are
  listed under it (↳ Sub-area 1, 2, 3): the parts of a level the game loads in its place
  when Spyro or a friend goes there (a skateboard park, a character's challenge, a
  submarine…). 17 levels have them, 38 in all. The game gives them no names, so they are
  numbered as the game numbers them.
- **The view** shows the area's ground with the level's own pictures and colours, its sky
  behind it in the Game Camera, and water, lava and ooze where the game has them. **Game
  Camera** starts where the game starts Spyro, looking his way (W A S D to fly, Q / E up
  and down, right-drag to look). The ground is drawn in large batches, as on the Spyro 2
  tab, so moving about is smooth.
- **Objects** are drawn as small pictures of their own models, made from your disc the way
  the Spyro 2 tab makes Spyro 2's (gems in their colour and cut, baskets, vases and bottles,
  eggs, rhynocs and the other enemies, animals, Zoe, Moneybags…). The pictures are made in
  the background the first time an area is opened and kept with your project in
  `editor-cache/yotd-icons`; until then an object is a marker coloured by kind (eggs pink).
  The levels' unseen helpers, which have no model anywhere, get a small symbol. Click an
  object, or choose it in the **Objects** list (sorted by kind), and **Selected** shows its
  picture, its name, its kind, its class number, what a gem is worth or a gem holder gives,
  and where it stands. Kinds the editor has no name for yet show as "Object 0x…" with their
  picture.
- **Links** lists the open level's areas (its main area and its sub-areas); click one to
  open it. **Look** says what the level is and its sky's colour, and changes its music
  and sky. **Ground** counts its faces and liquids; click a face of the ground to see it.
- If a level can't be read from your disc (a disc that is not the USA Rev 1 release, or a
  damaged image), a window says so and the level that was open stays open.

### Changing Year of the Dragon levels

Every level and sub-area can have its objects changed. Your changes are kept in your
project (`_local/yotd/yotd-edits.json`) as you make them; a drag a moment after you stop.
**Save** or ⌘S saves at once.

- **Drag** an object to move it: it keeps its height above the ground. Drag its arrow to
  turn it. **Delete** removes the selected object, **Put Back** (in Selected) brings it
  back as the game has it. ⌘C then ⌘V, or **Add a Copy** in Selected, puts a copy beside
  it. A removed creature, person or other object the game doesn't remember as collected is
  sent far under the level and put away, as the game puts away a collected gem, so its code
  doesn't run there.
- A gem's worth, and what a basket, vase or bottle gives, can be changed in **Selected**
  (1, 2, 5, 10 or 25).
- **Dragon eggs** can be moved but not taken out or copied: the game counts each level's
  eggs (the totals are in its code), so a level must keep its own.
- **Spyro's start** is a marker in a level's main area: drag or turn it to change where
  Spyro begins when he comes in from his homeworld or a new game. A sub-area starts him
  where the level's challenge puts him, so it has no start to move.
- **Add Object…** lists every area of the game: choose one and a kind of object it has,
  and a copy of the first one there comes in beside the selected object (or Spyro's start).
  Kinds from the open area always come. A kind from another area or another level comes
  when the open area holds its model (it can draw it) and the level runs that kind itself
  (each level has its own code, which the game checks, so the editor never adds to it).
  A kind that can't come is marked "can't come in" (choose it to see why), and if a change ever can't go in
  (for example the level has no memory left for more copies) it is taken back at once and
  a window says why.
- **Undo** (Objects → *Your changes*, ☰ → **Undo Last Change**, or ⌘Z in the view) takes
  back the last change, one step at a time (a whole drag is one step).
- **The gem line** under the level's name, at the top of the side panel, counts the gems
  placed in the whole level (all its areas) against the game's: the game counts a level finished only with all of its gems,
  so they must add up as before. If they don't, it says how many are short or over;
  change a value, or add or take out a gem, until they do.

**Create BIN** makes a playable game, `Spyro - Year of the Dragon - Edited.bin` and its
`.cue`, in your folder for created games, from your disc and your changes (your disc is only read).
Only the levels' object lists change. The game checks its own code each time a level loads
and quietly breaks itself if the code was changed, so the editor never changes code: that
check passes, as the emulator showed. A level whose objects grow moves the levels after
it on the disc (the game finds them through its table, which the editor rewrites). Create
BIN stops, and a window says why, when a level's gems don't add up, when a level's growth
doesn't fit the memory it leaves free (from about 4 KB in Haunted Tomb to 690 KB in Bugbot
Factory), or when an object would be numbered past what the game remembers (gems, gem
holders and eggs only among an area's first 255 objects). **Show Game File** on the status
line shows the game it made.

### Year of the Dragon: music and sky

- **Look → Music** lists the level's song from all three games, each under its heading:
  Year of the Dragon's 34 level songs (its own first), Spyro the Dragon's 48 tracks (needs
  Spyro the Dragon's disc open on its tab) and Spyro 2's 38 songs (needs your Spyro 2 disc
  open on its tab), with their lengths. A sub-area plays its level's song. Another of Year
  of the Dragon's songs just changes which song the level plays. A song of another game is
  copied byte for byte from its disc onto the end of the Year of the Dragon disc at Create
  BIN, and the disc grows: the made disc must still fit a 74-minute CD-R (the game itself is
  62:48, so up to eight songs of the other games fit; more only when short ones can share).
  A level that plays one gives up its own song's place in the game's song list for it. The
  game plays Sheila's, Sgt. Byrd's, Bentley's and Agent 9's themes in their sub-areas and
  three short jingles itself, so their levels have no place to give, and the four Sparx
  levels share one song (it is free once all four play something else); levels can share a
  song. A song that can't come in is greyed out with the reason. The game checks its own
  code each time a level loads; the music tables lie after that code, so nothing needs
  balancing (the emulator showed the code unchanged and the songs playing).
- **Look → Sky** gives the level (and its sub-areas, which show the level's sky) another
  Year of the Dragon level's sky or, under **Spyro 2: Ripto's Rage!**, a Spyro 2 level's
  (needs your Spyro 2 disc open on its tab; the two games keep skies the same way), or,
  under **Spyro the Dragon**, one of Spyro the Dragon's 35 levels' (read from your project's
  Spyro the Dragon disc and turned into this game's sky layout, every triangle where it
  was). The sky
  is read from the disc when you choose it, kept in your project and shown in the Game
  Camera. A larger sky costs the level memory; one it has no room for is refused at once,
  saying why. **Its own sky** puts the level's back.
- **Undo** takes back a song or sky like any other change, and Create BIN writes them.

### Objects from Spyro the Dragon and Spyro 2

**Add Object…** on the Year of the Dragon tab starts with two lists above the game's own
areas: **From Spyro the Dragon** and **From Spyro 2: Ripto's Rage!**. Each kind shows its
picture (made from your discs: Spyro the Dragon's disc as its own tab has it, your Spyro 2
disc as the Spyro 2 tab has it), what it does in the open level, or "can't come in" (choose
it to see why). An object of another game keeps its own game's look and does the job of one
of the level's own kinds, whose code runs it (the game's own code is never changed):

- **Gems** (Spyro the Dragon's red 1, green 2, blue 5, gold 10 and purple 25): Year of the
  Dragon gems of that value. Spyro collects them by touching them and they count toward the
  level's gems; the gem line counts them too, so take out gems of the same worth (or change
  values) for the level to add up. Spyro 2's gems are not offered: they are the very same
  model as Year of the Dragon's.
- **Gem holders** (Spyro the Dragon's chests; Spyro 2's pot, vase, gem jar and chest): Year of
  the Dragon baskets. A flame or a charge breaks them and the gems they hold (choose how many
  in Selected) come out.
- **Animals** (Spyro the Dragon's sheep, rabbit, chicken, spotted chicken, goat, bat and frilled
  lizard; Spyro 2's frog, ladybird, rat and sheep) do the job of the level's own animal: they
  wander, run from Spyro, and a flame turns them into a butterfly. **Creatures** (Spyro the
  Dragon's gnorcs of every sort: small, large, with a spear, armoured, in the snow, with a gun
  or a cannon; the ram, shepherd, bull, dog, rat, banana boy, strongarm, crocodile, attack frog,
  druids, snowballer, dockworker, lamp fool and fat bat; Spyro 2's bone warrior) do the job of
  the level's own enemy: they come at Spyro and are defeated as it is, dropping its gems. Each
  shows its own animations in the level's creature's place.
- **Scenery and figures** (Spyro the Dragon's trees and alpine trees, lamp posts, lanterns,
  torches, flags, a banner, cacti, an ice stalactite, a tent, tulips, grass and a dragon
  pedestal; Spyro 2's torch and lamp post, and Hunter, Elora, Moneybags and the Skelos Badlands
  caveman as figures that do not talk) are drawn where you put them, with their own animation.

That is 69 of Spyro the Dragon's kinds (every one the Spyro 2 tab offers that has a job here)
and 16 of Spyro 2's. Not offered, and the window says why: Spyro the Dragon's wavy-shield gnorc,
green wizard and Beast Makers' torch (their models change their faces from frame to frame,
which the editor does not convert yet), its life chest (Year of the Dragon's gem holders give
gems, not lives), its dragons, balloonist and fairies, and Spyro 2's gems, orbs, talismans and
talking characters.

A kind needs the open level to have a kind of its own doing that job (gems, baskets, an
animal, a creature) and comes into a level's main area (a sub-area keeps its models inside
its ground, which the editor does not change yet). Their models use the level's memory
(an animal about 9 KB, a creature 13 to 18 KB, a figure up to 31 KB) and their pictures the
level's free texture memory; when that is full a kind is drawn in its pictures' colours
instead (Create BIN still makes the game). They can be dragged, turned, copied, taken away
and undone like the game's own objects. Played in the emulator in Desert Ruins: gems
collected and counted, a chest and a pot broken and their gems counted, a sheep and a frog
flamed into butterflies, a bone warrior and a gnorc defeated, and the level left and played
again; later Spyro the Dragon's firework chest and Spyro 2's gem boulder broken (their gems
counted), the goat flamed, the spear gnorc defeated and the tent drawn. A level takes the
other games' creatures only where it has room: each creature fits 6 to 11 of the levels,
each piece of scenery nearly all of them.

### Year of the Dragon: dragons and orbs (objectives)

The other games' objectives can be collected in Year of the Dragon too. In **Add Object**,
choose **Collectibles › Objectives** (after the two lists of the other games):

- **Dragon (Spyro the Dragon, to free)**: Spyro the Dragon's crystal dragon statue (needs
  your Spyro the Dragon disc, open on its tab). Spyro touches it to free it: it bursts into
  a gem's sparkles with the gem's sound and is gone.
- **Orb (Spyro 2)**: Spyro 2's orb in its gold cage, bouncing and turning where you put it
  (needs your Spyro 2 disc, open on the Spyro 2 tab). Collected on touch as in Spyro 2:
  it vanishes, glows a moment where it was and plays Spyro 2's own orb sound (copied from your
  Spyro 2 disc into the level's sounds; the gem's sound where the level has no sound memory left),
  and Spyro 2's own orb counter slides up at the bottom of the screen: the turning orb, the
  count and the letters, all pictures from your Spyro 2 disc.

They go into a level's main area and are moved, turned, copied and taken away like any other
object; they give no gems, so the gem line is unchanged. In the game:

- **The game's save remembers them**: a dragon freed or an orb collected stays so after
  pause › Options › Save Game and Load Game, and when you leave the level and come back.
- **The Atlas counts them.** A level's page (pause › Atlas, a world, then the level) shows
  a small golden dragon and Spyro 2's orb under its "% complete", each with its count beside
  it (found / placed), for the kinds that level holds; a count turns gold when all of that
  kind are found. The contents page shows the whole game's row under its "% complete". A kind
  the game doesn't hold is never shown.
- **Percentage.** Year of the Dragon counts a gem 1 and an egg 100 (100 gems' worth). Its 100%
  is every gem and egg of every level but the Super Bonus Round; that level's 5,000 gems and
  its egg are the game's bonus above 100% (117% with everything; its skill points are a list
  of their own and count toward no percentage). Each dragon and orb counts as an egg in a
  level's percentage and in the game's, and is part of the 100%: the game shows exactly 100%
  only with every dragon and orb found as well, and its bonus still adds on top.
- **Spyro faces a freed dragon** once he stands still, from whichever side he came, and the
  dragon turns to him, in the short rescue as in the spoken one.
- A game with no dragons or orbs is built exactly as before.

Limits: about 180 dragons and orbs fit the 2 KB of code every level then carries (more take
4 KB, which a level already full to its memory may refuse); each needs one of the level's 256
saved bits that none of its own objects uses. The memory card slot's percentage on the title
screen and the level's "Complete!" are the game's own (gems and eggs only). The world pages
list their levels' gems and eggs as before: every row is full (name, gems, eggs, friend) and
the eight rows fill the page, so a level's dragons and orbs are on its own page (cross on its
row) and the whole game's on the contents page. The Atlas opened in the extra homeworld or its
levels shows them too.

### Year of the Dragon: Random Level Here

**Create ▾ → Random Level…** (or **Ground → New ground → Random Level Here…**) gives the open level's main area a whole new ground: a
random level made in the same **Random Level** window as Spyro the Dragon's and the Spyro 2
tab's (the same choices by the same names; see *Random levels*), with what Year of the
Dragon can't do yet greyed out and its tip saying why. The level keeps its textures (each new
face takes the level's own texture nearest in colour to the look's: its sub-areas share
them), its ground kinds, sounds, songs and sub-areas. **Sky**: **That level's sky** (the
usual) gives it the look's own level's sky, whichever of the three games the look comes from
(a Spyro the Dragon look's turned into this game's sky layout), where the level has the
memory for it; its sub-areas show it too. **Its own sky** keeps the level's.

- **Water**: Spyro swims in the new ground's lakes only in a level that has his swimming
  moves (Sunny Villa, Seashell Shore, Bamboo Terrace, Lost Fleet, Crystal Islands, Dino
  Mines); elsewhere water is the level's own sinking, deadly or burning ground, or plain
  ground in a level with none (the summary says so). **Water, ooze or lava** offers only
  what the level has. Dry ground never takes the pictures the level draws its sea, acid or
  lava with (they go only on the new ground's own water, ooze or lava).
- **Its objects** come along, placed afresh over the new ground: its gems, baskets, vases
  and bottles (so its gems still add up), every egg, its creatures (with their homes and
  paths) and people, the way the games lay theirs out. Its unseen helpers stay. **Its
  objects: all three games'** also swaps some of them for Spyro the Dragon's and Spyro 2's
  kinds doing their jobs (see *Year of the Dragon: Random Objects*).
- **Spyro's start** is open floor near where the level started him, with room behind him
  for the camera and nobody standing over him; the new ground is turned and moved to lie
  where the level's own lay, and raised over the height below which the game takes a life
  (each level has its own).
- **Levels that can take one**: all sixteen levels Spyro plays on foot (Sunny Villa,
  Cloud Spires, Molten Crater, Seashell Shore, Icy Peak, Enchanted Towers, Spooky Swamp,
  Bamboo Terrace, Frozen Altars, Lost Fleet, Fireworks Factory, Charmed Ridge, Crystal
  Islands, Desert Ruins, Haunted Tomb, Dino Mines). Seashell Shore, Enchanted Towers, Lost
  Fleet, Fireworks Factory, Desert Ruins and Dino Mines keep their collision with their
  models (the part of their memory their sub-areas load over): the new ground's goes there
  too. Icy Peak's own machinery moved one piece of its old ground; on the new ground it
  moves none. Speedways, bosses, Sparx's levels and the bonus level say why and offer the
  nearest level that can.
- **The friends' levels** Sheila's Alp, Sgt. Byrd's Base and Bentley's Outpost take one
  too: the friend stands just ahead of the start as in the level (talks to Spyro, then you
  play as the friend), and the random level is made without glides, charge ramps or
  swimming (only Spyro has those moves). Agent 9's Lab says why not: it could not be
  started for a test in the emulator (its own level stopped there too).
- **The homeworlds** (Sunrise Spring, Midday Garden, Evening Lake, Midnight Mountain) take
  one too, with **all their doorways**: each stands in the random level as a frame round an
  opening the size of the game's own, leading to its level as before (the eggs it needs
  stay with it). Coming back out of a level (Exit Level) Spyro walks out of that doorway
  and stands in front of it, facing away from it: the game keeps where he walks out to in
  its executable, one place per level (and one for coming back from the boss), and Create
  BIN moves those places with the doorways (only tables after the code the game checks
  change). The people and gates standing at a doorway move with it as one piece
  (Moneybags and the cage at a friend's doorway, a doorway's signs), and the boss's place
  gets one of the random level's places of its own with whatever stands there (Sunrise
  Spring's sign to Sparx's level); things standing at one spot stay together (the parts of
  a balloon, an egg on its stand); everything else (Zoe, the eggs, gems and people's
  errands) is placed afresh. Evening Lake's raised doorways had Spyro jump down from them:
  on a new ground he walks out of every doorway onto the floor in front. A doorway keeps the
  eggs it needs (Seashell Shore's 14 stops Spyro until he has them, as in the game). Played
  in the emulator: doorways of all four homeworlds in and back out. Not played yet: coming
  back from a boss or a Sparx level, and saving in a homeworld. A random level whose
  doorways would stand outside the game's space, or without floor in front, is refused
  (Random Game tries other seeds).
- The sub-areas keep their own ground; the ways into them were part of the old ground, so
  Spyro may not reach them from the new one.
- Every piece of the new ground in view is drawn: the level's own list of which pieces are
  seen from where (made for its old ground) is left out, as in the game's boss arenas.
- **Put Back Its Own Ground** (or **☰ → Restore Before Clear…**) brings the level's own ground
  back, with its objects and start as the game has them. **Create BIN** writes the new ground (it never changes the game's code).

### Year of the Dragon: Random Objects

**Create ▾ → Random Objects…** places the open level's objects afresh from a seed (the
same seed places them the same way), on the ground it has:

- **On its own ground** its gems, gem baskets, vases and bottles, animals and creatures are
  laid out again where Spyro walks from his start (never under the height below which the
  game takes a life). Its eggs, people, keys and everything else stay where the game puts
  them, so its tasks and skill points are as they were.
- **On a new ground** (Random Level Here) all its objects are placed afresh, as Random Level
  Here placed them.
- **Objects from: all three games** swaps some of them for the other games' kinds, each
  doing the job of one of the level's own: some gems become Spyro the Dragon's gems of the
  same value, some baskets and vases Spyro the Dragon's chests or Spyro 2's pots, vases, jars
  and chests giving the same gems, some animals and creatures the other games' (sheep,
  rabbits, chickens, frogs, ladybirds, rats, gnorcs, rams, bone warriors) where the level has
  an animal or creature of its own whose code they can run. Each is a copy of the very
  creature it replaces (its settings, the way it wakes and walks, the gems it gives when it
  is defeated), so the level's gems, placed and dropped, still add up; eggs are never
  swapped. As many kinds come in as the
  level has room for (creatures cost the most memory, then animals, then chests; gems
  almost none); the status line says which. Spyro the Dragon's kinds need its disc (on
  its tab), Spyro 2's the Spyro 2 tab's disc.
- **Collectibles to add**: how many of Spyro the Dragon's dragons and Spyro 2's orbs (0 to 10
  each) to put on floor Spyro walks to, mostly in the farther part of his walk, apart from
  each other and from the level's objects (the ones it put down before are taken back first).
- The levels Spyro (or a friend) plays on foot (a homeworld, speedway, boss, Sparx's level,
  Agent 9's Lab or the bonus level says why not); a friend standing at the start stays
  where the level has them; only the level's main area (its sub-areas keep theirs).
  **Undo** takes it back.

### Year of the Dragon: an extra homeworld

**Create ▾ → New World…** (or **Links → The whole game → Extra Homeworld…**) on the Year of the Dragon tab: the same window as Spyro 2's.
Year of the Dragon kept three empty level places on its disc (levels 37-39) and room for 40
levels in its tables, all after the code the game checks, so nothing of its code changes: the
new homeworld (a copy of Sunrise Spring, Midday Garden, Evening Lake or Midnight Mountain) and
its two levels (copies of that homeworld's ordinary levels) go into those places with their
own gems and eggs, and their names into the game's name list. By default Sunrise Spring's
doorway to Mushroom Speedway is the entrance, Seashell Shore's in the copy the way back.
**Random Game…** has **Extra homeworld**. Its doorways load its own levels: the new places
take level numbers the game never uses (19, 51 and 52 for a copy of Sunrise Spring), and the
new homeworld's code carries a small program (one sector added after its own code, outside
the code the game checks) that makes it act as the homeworld it was copied from and, coming
back out of one of its levels (Exit Level or the level's way out), stands Spyro in front of
that level's doorway (in from the entrance, in front of the way back, which leads home). The copy's other doorways lead to the game's own
levels, and coming back from those Spyro is in the homeworld they belong to.

### Year of the Dragon: a random game

**Create ▾ → Random Game…** on the Year of the Dragon tab makes every level Spyro plays on
foot anew at once, from one seed, in the same window as Spyro the Dragon's and the Spyro 2
tab's Random Game: seed, difficulty, kinds of level, In the style of (all three games'
looks), buildings and trees, objects from this game or all three games, size, lakes, and
**One level again** (the others stay).

- **The levels** (three choices):
  - **Everything new** (the first choice, and a new game's): every one of the sixteen levels
    Spyro plays on foot, three friends' levels (Sheila's Alp, Sgt. Byrd's Base, Bentley's
    Outpost) and, with **Homeworlds too** (ticked with it), the four homeworlds get a new
    ground, made as Random Level Here makes it, their objects placed afresh over it. A task
    that was made for a level's own ground (a thief's run, Moneybags' bridge, Hunter's glide
    lesson, the seals' jail, a friend's errand) has **its egg put on the new ground to pick
    up**: the game's own kind of egg, counted in the Atlas, the egg totals and every
    doorway's count and saved like the others; it lies where Insomniac hides eggs (the end of
    a side way, off the main way, a ledge to glide to, by a creature or a sub-area doorway).
    The thief and a Moneybags who sold a piece of the old ground (Cloud Spires' bellows,
    Charmed Ridge's steps, Crystal Islands' bridge, Desert Ruins' tomb door) are left out, so
    no one pays for nothing. Tasks the editor has played on a new ground stay tasks (Sunny
    Villa's mayor, Molten Crater's chief). In a homeworld the vehicle stands whole (where
    Spyro boards it, the vehicle, its helpers and the people at it: Sunrise Spring's balloon,
    Midday Garden's whirligig, Evening Lake's rocket), Midnight Mountain's way to the Sorceress
    too (her gate, the portal and Bianca), Moneybags' chase runs over the new ground, and
    Enchanted Towers' doorway opens on its eggs (the doodad above it was a piece of Midday
    Garden's old ground). The window at the end lists every task that became an egg to pick up
    and who was left out. The eggs to pick up also show in the level's **Objects** tab and in
    the view, as "Egg to pick up: " and the Atlas's name for it; they come and go with the new
    ground, so they can't be moved, copied or removed there (make the level again to lay them
    somewhere else).

    **New objectives.** Not every egg just lies there: in each of the sixteen levels Spyro plays
    on foot, up to two of the level's own people ask Spyro for something the new ground has, and
    hand over an egg for it. They ask him to **beat** some of the creatures, to **break** some of
    the baskets and vases, to **find** their lost animals (walk up to each) or to **look up a
    friend** who stands somewhere else in the level. Sheila's Alp, Sgt. Byrd's Base and
    Bentley's Outpost do the same: there you talk to the friend at the start as always and then
    do it as Sheila, Sgt. Byrd or Bentley, with what each of them can beat and break. (Agent 9's
    Lab keeps its own ground and tasks.) They speak up when Spyro first comes near,
    and later with △. A message at the bottom of the screen shows how far he is ("2 of 5
    creatures") and whom to go back to; the egg then hatches in front of him as the game's own
    do, and the Atlas ticks it. What he did before they asked counts too, and it stays done after
    a lost life. At least one egg still lies in the level to be found.
    The game itself leaves some creatures out while it is played on an easier setting: nobody asks
    for so many that it takes those. In the editor the people and animals are in the **Objects**
    list and the view with what they ask for. Move or turn them like any object. Take an animal
    out and one fewer is asked for; take the person out and the egg lies in the level again.

    **What people say on a new ground.** A line that points at something only the old ground had
    (the drawbridge of Bamboo Terrace, the ice across Icy Peak's path, Frozen Altars' laser,
    Frederico's whirlwind in Crystal Islands) says something else in the same person's way,
    without the recorded voice of the old words. The greetings, the lessons, the story and lines
    about things that came along (Spooky Swamp's tea lamps can still be lit) are the game's own.
    Any main area with a new ground does this; a task's line changes only when its egg is won
    another way.
  - **A new ground for every level whose tasks work on one**: as before (a level whose task
    needs its own ground keeps it).
  - **Every level keeps its ground: its objects re-laid** re-lays them all as Random Objects
    does instead.
  A new ground that does not fit is made again small, else the level keeps its own ground with
  its objects re-laid (the window at the end says so).
- **Songs**: each level its own, Year of the Dragon's songs shuffled among the levels, or
  **songs across all three games** (Spyro the Dragon's and Spyro 2's copied from their discs
  onto the end of the Year of the Dragon disc at Create BIN, within a 74-minute CD-R and the
  game's song places; a song with no room gives way to one of Year of the Dragon's).
- **Skies**: each level its own, Year of the Dragon's levels' skies shuffled, or **skies
  from all three games' levels** (Spyro 2's with its disc open; Spyro the Dragon's turned into
  this game's sky layout; a sky the level has no memory for is left out, measured as Create
  BIN measures it).
- **Kept**: each level's eggs (the game counts them in its code: on a new ground they are
  moved, on its own ground they stay), its gems' total, its skill points as the game has them
  (one built round its old ground may not be done on a new one).
- **Homeworlds too** (ticked, with "A new ground for every level"): the four homeworlds get
  a new ground each as Random Level Here makes it (with all their doorways, Spyro coming
  back out in front of each; see *Year of the Dragon: Random Level Here*).
- **Not randomized**: the homeworlds unless you tick Homeworlds too, the speedways, the
  bosses' arenas, Sparx's levels, Agent 9's Lab, the Super Bonus Round and every level's
  sub-areas (their own ground and objects; only their doorways move with a new ground).
- **Collectibles over the whole game**: how many dragons and orbs the game holds; they are
  dealt over the levels made (each in turn, at most 10 of each in a level) and put down as
  Random Objects does; the window at the end says how many had room.
- **The game can always be finished.** After the levels are made, the editor plays the whole
  game through on its progression map (every egg door, Moneybags price, friend, vehicle and
  boss; the Sorceress's 100 eggs; 100% in the Atlas; the Super Bonus Round's 149 eggs and
  15,000 gems). A level
  whose new ground would lose something the game needs keeps its own ground, with its objects
  re-laid (a homeworld or a friend's level stays as the game has it); the window at the end
  says which and why. A game that still could not be finished is not made at all (nothing
  changes; try another seed). The route is kept in the project as random-game-route-yotd.json.
- **Sub-area doorways on a new ground**: each of the level's sub-areas gets a doorway (a stone
  frame) on floor Spyro reaches from the start; he walks through it into the sub-area and
  comes back out in front of it. A doorway that needs a friend's first egg (Sheila, Sgt. Byrd,
  Bentley, Agent 9) or a Moneybags payment stays shut until then, as in the game.
- **Everything new: the homeworlds' ways out.** All four homeworlds take a new ground. Each
  vehicle comes out as in the game: Sunrise Spring's balloon when its five helpers stand at
  it, Midday Garden's whirligig once the first eggs of Icy Peak, Enchanted Towers, Spooky
  Swamp, Bamboo Terrace and Sgt. Byrd's Base are got (with fewer, the half-built whirligig),
  Evening Lake's rocket once the first eggs of Frozen Altars, Lost Fleet, Fireworks Factory,
  Charmed Ridge and Bentley's Outpost are got. The balloon (to Buzz), the whirligig (to
  Spike), the rocket (to Scorch), the Sorceress's portal and Moneybags' chase (to his last gem
  and his egg) were played on new grounds.
- **Levels that keep their own ground for their tasks** (the second choice): Cloud Spires (the bellows' clouds are
  pieces of its ground), Charmed Ridge (the castle steps), Crystal Islands (the bridge),
  Desert Ruins (the tomb's door), Icy Peak and Fireworks Factory (their cannons), Bamboo
  Terrace (the drawbridge and its thief), the homeworlds (Hunter's glide lesson, the thieves,
  the doodad, Evening Lake's rocket, Moneybags' chase), and every level whose main task has not
  yet been played on a new ground (the seals, the sorceress statue, Shiny the firefly, the
  snowmen, the temple dweller, the jail break, the friends' errands). Sunny Villa, Molten
  Crater and Lost Fleet get new grounds (their tasks were played on new ones).
- What each level got is kept in the project (random-game-yotd.json); **Undo** takes the
  whole game back; **Create BIN** puts it on one disc.

## What this package does not contain

No game image, BIOS, emulator, memory card or extracted game assets. See
`public-known-limitations.md` for the supported scope and what has been verified.
