# Drifter Crest

A Hollow Knight: Silksong mod that adds a new crest, the Drifter Crest.
Requires version 1.1 or newer of the game.

> Work in progress. The crest is available from the start and uses Hunter's moveset until its
> own is made.

- **Tools:** 1 Silk Skill, 1 red, 1 blue and 1 yellow slot.

## Settings

Start the game once with the mod, then edit
`BepInEx/config/io.github.sjhardy1.driftercrest.cfg`, or use the config editor of your mod
manager. Changes take effect the next time a save is loaded.

## Building

1. Install the .NET SDK.
2. Copy `SilksongPath.props` from another Silksong mod, or run `dotnet new silksongpath`, so
   that `SilksongPluginsFolder` points at your r2modman profile's `BepInEx/plugins` folder.
3. `dotnet build -c Release` builds the mod, installs it into that folder and packages it for
   Thunderstore in `thunderstore/dist`.

## Dependencies

- [BepInExPack_Silksong](https://thunderstore.io/c/hollow-knight-silksong/p/silksong_modding/BepInExPack_Silksong/)
- [Needleforge](https://thunderstore.io/c/hollow-knight-silksong/p/Voidlings/Needleforge/)
- [FsmUtil](https://thunderstore.io/c/hollow-knight-silksong/p/silksong_modding/FsmUtil/)
- [SilksongPrepatcher](https://thunderstore.io/c/hollow-knight-silksong/p/silksong_modding/SilksongPrepatcher/)
- [I18N](https://thunderstore.io/c/hollow-knight-silksong/p/silksong_modding/I18N/)
