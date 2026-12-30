# Drifter Crest

A Hollow Knight: Silksong mod that adds a new crest, the Drifter Crest.
Requires version 1.1 or newer of the game.

> Ride the wind and strike with gusts of air. Bind to enhance your Silk abilities.

## Moveset

- **Side attack:** a long, thin thrust.

  ![Side attack](https://raw.githubusercontent.com/sjhardy1/drifter-crest-mod/master/media/sideslash-drifter.gif)

- **Down attack:** a blast of wind straight down. Holding the attack button prevents Hornet from pogo-ing and charges up a super-strong blast of wind.

  ![Down attack](https://raw.githubusercontent.com/sjhardy1/drifter-crest-mod/master/media/downslash-drifter.gif)
  ![Charged down attack](https://raw.githubusercontent.com/sjhardy1/drifter-crest-mod/master/media/downslash-charged-drifter.gif)

- **Up attack:** a tornado that damages enemies over three ticks.

  ![Up attack](https://raw.githubusercontent.com/sjhardy1/drifter-crest-mod/master/media/upslash-drifter.gif)

- **Needle Strike:** one large spin all around Hornet.

  ![Needle Strike](https://raw.githubusercontent.com/sjhardy1/drifter-crest-mod/master/media/needlestrike-drifter.gif)

- **Dash attack:** Hornet leaps forward and performs a spinning attack.

  ![Dash attack](https://raw.githubusercontent.com/sjhardy1/drifter-crest-mod/master/media/dashattack-drifter.gif)

- **Updraft:** Whenever Hornet's side attack, dash attack, or needle strike make contact with a target while she is airborne, a gentle breeze will lift her up, triggering a pogo that launches her extra high.

  ![Updraft](https://raw.githubusercontent.com/sjhardy1/drifter-crest-mod/master/media/updraft-drifter.gif)

  Then, her next midair attack becomes a diagonal follow-up strike (holding down does a normal down attack instead)

  ![Updraft Follow-Up](https://raw.githubusercontent.com/sjhardy1/drifter-crest-mod/master/media/updraft-fua-drifter.gif)

  With the **Weighted Belt** equipped, the updraft lifts Hornet half as high. 

- **Bind:** once the crest has evolved (see below), for 5 seconds after binding, the next silk skill costs no silk and is 50% larger.
- **Passive:** Hornet travels 20% faster while not on the ground.
- **Tools:** 1 blue and 1 yellow slot, and 2 silk skill slots.
  Memory lockets unlock 1 more blue slot, 1 more yellow slot and 1 red slot.

## Settings

Start the game once with the mod, then edit
`BepInEx/config/io.github.sjhardy1.driftercrest.cfg`, or use the config editor of your mod
manager. Changes take effect the next time a save is loaded.

- **Needle:** time between attacks, whether bouncing off an enemy sends wind up across the whole
  screen or a column of air under Hornet, how strong and how fast the clouds of air are, how far out
  the clouds round the spins are, how much higher than a pogo the other attacks bounce Hornet, and how many wind streaks the bind's wind makes.
- **Side Slash, Down Slash, Tornado, Needle Strike, Dash Slash:** the damage and size of each
  attack. The down attack also has how long to hold before charging, how long the charge takes,
  how high the charged blast bounces Hornet, and how hard the blasts push her back up. The
  tornado also has its number of hits, duration and how far it rises.
- **Follow Up:** the dive's damage, size, speed and length, and how long after an updraft it can
  come.
- **Bind:** how long the free silk skill lasts, and how much bigger its hitbox is (and how much
  farther a free Sharpdart goes).
- **Tools:** how much of the updraft's rise is left with the Weighted Belt.
- **Movement:** how much faster Hornet moves in the air.
- **Sounds:** which of the game's sounds each attack and the crest evolving play, by name, and
  their volume. The charged blast and the needle strike play a second, heavier sound under their
  own. The mod has
  three sounds of its own, wind_whistle, wind_gust and wind_boom. A volume above 1 makes them
  louder than the game's own sounds.

## Finding the crest

The crest is bound at the altar in the Chapel of the Drifter. Its door is in the Far Fields, in
Bone_East_14: in the highest room of the right-hand part of the area, at the far left, on the
ledge above the bone bridge.


  ![Location](https://raw.githubusercontent.com/sjhardy1/drifter-crest-mod/master/media/drifter-location.png)

The Seamstress has something to say about the crest the next time Hornet talks to her, once
they've met, and promises to share her memories of a Drifter as Hornet grows stronger. She gives
a memory locket for the crest's locked slots each time Hornet comes back after one of these:
defeating Widow, waking the Citadel, and defeating Lace in the Cradle.

The crest is found in its unevolved form, with a simpler design and HUD frame, and no special bind effect.
Once the Seamstress has given the second of her lockets, she will also evolve the Drifter crest for you.

Rest at a bench before removing the mod if the crest was the last thing you got. The game would
otherwise put Hornet back where it begins, since it doesn't know that respawn point.

If your save file already has the crest from an earlier version and you'd like to find it
properly, turn on `LockCrestOnNextLoad` in the mod's config file. It locks the crest again the
next time a save file is loaded, plain again if it had evolved, reopens the chapel, gives back
the lockets that were used on it, lets the Seamstress talk about it again (taking back the
lockets she gave), and turns itself off.

## Languages

English, French, German, Italian, Spanish, Brazilian Portuguese, Russian, Japanese, Korean,
Simplified Chinese and Traditional Chinese, following the game's language setting. The
translations haven't been checked by native speakers, so corrections are welcome. The
text is in `languages/` next to the mod's `.dll`, one file per language (`zh_tw.json` is
Traditional Chinese).

## Building

1. Install the .NET SDK.
2. Copy `SilksongPath.props` from another Silksong mod, or run `dotnet new silksongpath`, so
   that `SilksongPluginsFolder` points at your r2modman profile's `BepInEx/plugins` folder.
3. `dotnet build -c Release` builds the mod, installs it into that folder and packages it for
   Thunderstore in `thunderstore/dist`.

The crest, the HUD frame round the silk orb and the icons are drawn by
`python tools/generate_crest_art.py` (needs Pillow), which writes them into `Assets/` and
`thunderstore/`.

## Dependencies

- [BepInExPack_Silksong](https://thunderstore.io/c/hollow-knight-silksong/p/silksong_modding/BepInExPack_Silksong/)
- [Needleforge](https://thunderstore.io/c/hollow-knight-silksong/p/Voidlings/Needleforge/)
- [FsmUtil](https://thunderstore.io/c/hollow-knight-silksong/p/silksong_modding/FsmUtil/)
- [SilksongPrepatcher](https://thunderstore.io/c/hollow-knight-silksong/p/silksong_modding/SilksongPrepatcher/)
- [I18N](https://thunderstore.io/c/hollow-knight-silksong/p/silksong_modding/I18N/)

## Compatibility with other mods

### Silksong Multiplayer (SSMP)

The crest works with [SSMP](https://thunderstore.io/c/hollow-knight-silksong/p/SSMP/SSMP/), with
some limits that can't be fixed from this mod:

- SSMP only knows the game's own crests, so other players see you wearing the Hunter crest.
- Other players don't see the Drifter Crest's own attacks and effects. When an attack shares a
  name with a vanilla one, they see Hunter's version instead.
- In PvP, your hits on other players are Hunter's attacks, not the Drifter Crest's.

### Crest Wheel

With [Crest Wheel](https://thunderstore.io/c/hollow-knight-silksong/p/BatAtVideoGames/CrestWheel/)
1.1.4 or later, the Drifter Crest gets its own place on the wheel. Older versions of Crest Wheel
only know the game's own crests, so the wheel won't open while you wear the Drifter Crest.

### Other mods

If another mod throws an error, this mod logs it and carries on. A move that runs into an error
ends early, and Hornet gets control back. If something still goes wrong, please send your
`BepInEx/LogOutput.log`. Setting `UnityLogListening = true` in `BepInEx/config/BepInEx.cfg`
adds other mods' errors to that log.

## Feedback

Feel free to contact me on discord @greatbabyred
