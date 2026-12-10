# Spyro Multi-Editor 1.0.2

## Changes since Spyro Multi-Editor 1.0.1

Spyro Multi-Editor 1.0.2 fixes things found while making the tutorial video.

### Fixed

- **New Level: Create BIN works the first time when Town Square has objects from another level or game**, such as a Crash crate. It used to stop with "No class switch was found in the level update function", and Fix It For Me then left the new level out. The new level and Town Square now each keep their own start-up.
- **Random levels in another game's look are lit by that level's daylight.** A look no longer takes a colour its level uses for one dark place only: Year of the Dragon's new Sunny Villa in Sunrise Spring Home's look was a flat dark blue. Spyro 2's and Year of the Dragon's looks are measured again once.
- **Return to Entry puts the Game Camera behind Spyro, looking his way, on every level**, instead of on the start point facing east (Stone Hill, Crystal Flight and others). On the Spyro 2 tab, opening a level and Return to Entry go to Spyro's start instead of a far overview.
- **Look › Sky says in plain words why a sky can't go in, and which skies can.** The technical reason is in Details.
- **Add Object: when a level's texture space is used up, the message says so plainly** and what you can do: Find space for this object…, remove an object you added, or add it to another level.
- **Add Doorway… "on the ground in front of the camera" works when the camera stands outside the level**, as it does after New World: the doorway goes where the ground starts.
- **Links › Doorways shows in a game's own homeworlds** and says why doorways aren't added there and what to do instead (Level Links…, Random Homeworld…, Start Blank or New World). Add Doorway… and the Doorways search say the same instead of nothing.
- **Level Links waits for the editor to finish and lets you change links as soon as it's done**, without reopening it. Opened from a new level's ready window, it is no longer "busy".
- **Your game keeps a long level name readable:** its tags move under it (a new world's homeworld showed only "… built · your world's homeworld").
- **Tips no longer open over the mouse pointer near the bottom of the screen**, where they took the click meant for the button under them (the first press of Add Doorway… could open nothing).
