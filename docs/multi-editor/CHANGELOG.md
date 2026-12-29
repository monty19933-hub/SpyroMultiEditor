# Spyro Multi-Editor 2.1.2

## Changes since Spyro Multi-Editor 2.1.1

A small update with two important repairs for Year of the Dragon.

**If you built a game of Year of the Dragon with 2.1.1, open its project and press Create BIN again.** The levels stay the same, only the faults go. That is also true of a Random Game made with 2.1.1. A Random Game made with 2.1 or earlier should be made anew, as the notes of 2.1.1 say.

### Year of the Dragon: no more stop on the way into a level

- In a built game with objects from the other games, the game could stop as a level opened, once another such level had been visited before it. A single level tried by itself worked, so it did not show until several were played one after the other.
- It happened to levels with a **fly-in** (its basket and gems) and to levels whose people **ask for help**. The game keeps a list of which object looks like what and never empties it. So something that was not there yet as the level opened could be given a look that belonged to the last level.
- Now everything that only shows up later gets its look when it does. Spyro 2 has worked that way since version 0.2.
- A fly-in still under way ends when Spyro goes into a sub-area.

### Year of the Dragon: no more scrambled colours

- While our own words stood on the screen ("1 of 4 found", "Go back to Marco", "Entering Sunny Villa...", the dragonfly eggs' signs), all colours of a level could turn into garbage until you left it. In bad cases the game stood still for a while.
- It took a view that suddenly got fuller, such as a long fall. The words lay in a piece of the drawing memory that the game used again while the picture was still being drawn. Now they have a place that nothing else uses.
- The signs that belong to the dragonfly eggs had the same fault in Spyro 2. It is gone there too.
