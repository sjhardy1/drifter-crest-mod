# Drifter Crest

A Hollow Knight: Silksong mod (BepInEx + Needleforge) that adds the Drifter Crest.

- Read `docs/CREST_MOD_GUIDE.md` before working on a feature. It covers how the owner works,
  the plugin's structure, and the pitfalls found while making the Forgemaster Crest.
- The Forgemaster Crest mod is checked out at `../forgemaster-crest-mod`. Copy and adapt code
  from its `src/` folder instead of rewriting it.
- Build without installing: `dotnet build -c Release -p:SilksongPluginsFolder= </dev/null`.
  Build and install only when the game isn't running (`tasklist | grep -i silksong`). Never
  close the game.
- Commit or push only when asked.
