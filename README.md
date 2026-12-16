# Drifter Crest

A Hollow Knight: Silksong mod that adds a new crest, the Drifter Crest.
Requires version 1.1 or newer of the game.

A crest themed around wind, found in the Far Fields. The needle attacks come with the
sound of wind, and most with wind you can see, which stops at walls, floors and ceilings like the
attacks do. It's drawn with the clouds of air of the Far Fields' updrafts: rushing down the
blasts of air, spinning round the spins and the tornado, and rising in the updrafts. Bouncing
off an enemy sends a faint updraft rising across the whole screen, over everything else.

## Moveset

- **Side attack:** a long, thin thrust. Hitting an enemy while in the air bounces Hornet up, like
  a down attack, and higher than one.
- **Down attack:** a square blast of air straight down, which stays where it was blown and
  leaves wisps of air behind like the Far Fields' updrafts. Each blast pushes Hornet back up a
  little, less with each one until she lands. Holding the button keeps Hornet floating in place
  while she charges for 0.65 seconds, even if the first blast hit an enemy. Then she shoots a
  much bigger blast that deals double damage and bounces her far higher than a normal pogo.
  Letting go during the charge cancels it.
- **Up attack:** a tornado that stays where it appears, rising slowly for 0.9 seconds. It hits
  each enemy inside it 3 times for 0.35x damage. Several can be out at once.
- **Needle Strike:** one large spin around Hornet, which knocks enemies away from her. Hitting an
  enemy while in the air bounces her up, higher than a down attack.
- **Dash attack:** Beast's leap forwards, with two smaller spins around Hornet. Enemies can't
  hurt her while she spins, and hitting one bounces her up higher than a down attack.
- **Bouncing:** the side attack, Needle Strike and dash attack bounce Hornet off anything a down
  attack can: enemies, and objects such as spikes and bounce objects. The down attack bounces off
  all of these too.
- **Bind:** once the crest has evolved (see below), for 5 seconds afterwards, the next silk skill costs no silk and is 25% bigger, both
  the way it looks and what it hits, and it comes with wind. Meanwhile the silk skills in the HUD
  show as usable, with wind circling them.
  - Silk Spear becomes a long gust of wind, blowing out as far as the spear would go.
  - Thread Storm has clouds of air spinning round it.
  - Cross Stitch gathers the wind round Hornet in her stance, and her counter blows a gust.
  - Sharpdart goes 25% farther, and leaves a trail of wind behind Hornet, with air rushing past
    her, as wide as its hitbox.
  - Rune Rage's runes look the same, but their blasts reach 25% farther: a ring of wind circles
    each rune as far as its blast reaches, and bursts out as it blasts.
  - Pale Nails' needles have streaks of wind orbiting them for as long as they're out.
- **Passive:** Hornet moves 20% faster sideways in the air, including dashes, dash jumps and
  floating with Drifter's Cloak.
- **Tools:** 1 blue and 1 yellow slot, and 2 silk skill slots (Up + Cast and Cast).
  Memory lockets unlock 1 more blue slot, 1 more yellow slot and 1 red slot (Down + Cast).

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
- **Bind:** how long the free silk skill lasts, and how much bigger its hitbox is (and how much
  farther a free Sharpdart goes).
- **Movement:** how much faster Hornet moves in the air.
- **Sounds:** which of the game's sounds each attack and the crest evolving play, by name, and
  their volume. The charged blast and the needle strike play a second, heavier sound under their
  own. The mod has
  three sounds of its own, wind_whistle, wind_gust and wind_boom. A volume above 1 makes them
  louder than the game's own sounds.

## Finding the crest

The crest is bound at the altar in the Chapel of the Drifter. Its door is in the Far Fields, in
Bone_East_14: in the highest room of the right-hand part of the area, at the far left, on the
ledge above the bone bridge. Once the crest has been taken, the chapel's candles go out, and on
the way out the stone slides down and shuts the door for good behind Hornet. She respawns in
front of it until she rests at a bench.

Anything lost by dying in the chapel can be picked up outside of its door.

The Seamstress has something to say about the crest the next time Hornet talks to her, once
they've met, and promises to share her memories of a Drifter as Hornet grows stronger. She gives
a memory locket for the crest's locked slots each time Hornet comes back after one of these:
defeating Widow, waking the Citadel, and defeating Lace in the Cradle.

The crest is found plain, with a simpler design and HUD frame, and binding with it only heals.
Once the Seamstress has given the second of her lockets, it evolves there and then, the way Eva
upgrades the Hunter crest, with her sounds and her message of the crest changing: Hornet powers
up in a gale, the screen flashes white, and she comes back wearing the evolved crest, with its
full design, which then binds to bless the next silk skill. Eva's room is loaded in the
background on the way into the Seamstress's for these, when the crest is about to evolve. Like the Hunter crest's upgrades, the evolved crest is a crest of its own that takes the
plain one's place, keeping its tools and unlocked slots. If the game is closed before it
evolves, it evolves the next time the save file is loaded.

Rest at a bench before removing the mod if the crest was the last thing you got. The game would
otherwise put Hornet back where it begins, since it doesn't know that respawn point.

If your save file already has the crest from an earlier version and you'd like to find it
properly, turn on `LockCrestOnNextLoad` in the mod's config file. It locks the crest again the
next time a save file is loaded, plain again if it had evolved, reopens the chapel, gives back
the lockets that were used on it, lets the Seamstress talk about it again (taking back the
lockets she gave), and turns itself off.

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
