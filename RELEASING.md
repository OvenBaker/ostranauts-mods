# Releasing

How a version of any of the mods gets from the `dev` branch to players. Written for the two people who do it: the author, who plays and uploads, and whoever builds.

## Before a release

1. **Play the build that will ship.** The DLL that is uploaded should be the one that was played, not a rebuild.
2. **Read `BepInEx\LogOutput.log`** after the session. Search for "unavailable", "failed" and "Could not"; the mods report their own faults there.
3. **Versions agree.** The `Version` constant in the source, the header of the mod's README, `workshop/mod_info.json` and a `## x.y.z` entry in `CHANGELOG.md` all name the same version. `tools/package.sh` refuses to package if the first, third and fourth disagree.
4. **The changelog entry is written for players**: what they will notice, what was fixed, and any setting whose standard value changed.
5. **The Workshop description** (`strNotes` in `workshop/mod_info.json`) matches what the mod now does.
6. **The README's "played" and "calculated" marks** are still true.
7. **Bug fixes that are not ours** (the table in the root README): on a new game version, recheck each row against that version and retire what the game now does itself.

## Package

    GAME="<game folder>" tools/package.sh

This writes:

- `dist/workshop/<Mod>/`: the folder the game uploads. It holds `mod_info.json`, `preview.png`, a `data` folder (the game requires one), `BepInEx/plugins/<Mod>.dll` and the source as `<Mod>.cs.txt`.
- `dist/<Mod>-<version>.zip`: for installing by hand. Unzip into the game folder.

If the played DLL differs from a fresh build, put the played one in both places before uploading.

## Upload to the Steam Workshop

1. Copy `dist/workshop/<Mod>` to `Ostranauts_Data\Mods\<Mod>` in the game folder.
2. `Ostranauts_Data\Mods\loading_order.json` lists it as `"<Mod>|edit"`. The `|edit` marks a local mod that can be uploaded.
3. Restart the game, open MODS from the main menu and upload the mod from there.
4. On the mod's Steam page:
   - add **BepInEx Mod Loader** (Workshop ID 3741030124) as a required item;
   - set visibility;
   - paste the changelog entry as the change note.
5. Note the Workshop ID Steam assigns and add the link to the mod's README.

**An update does not change the description.** The game sends `strNotes` to Steam only when it creates a new item; on an update it sends the title, files, preview and tags (read from `SteamWorkshopManager.SubmitUpdate`, 1.1.0.4). After updating, paste the new description into the item's Steam page by hand.

**Steam has no markdown.** Lists are `[list]` / `[*]` tags, bold is `[b]`. `strNotes` stays plain text with dash bullets because the game's MODS screen shows it as typed; `tools/steam_desc.py <Mod>` prints the Steam version to paste. Change notes are the exception: write them as plain text with dash bullets. Tags did not render properly there when tried (December 2026).

The game writes the Workshop ID into the package folder's `mod_info.json` as `strWorkshopID` after the first upload (seen on 1.1.0.4). That key is kept in `workshop/mod_info.json` here so later uploads update the same item; never overwrite the game's copy with one that lacks it. Not yet verified by us: whether an update also refreshes the Steam description from `strNotes`.

## Check the Workshop copy works

The author's own game loads the mods from `BepInEx\plugins` directly, which proves nothing about subscribers. Once, after the first upload:

1. Make sure the Workshop "BepInEx Mod Loader" is active: its `OstranautsWorkshopBepInExBridge.Preloader.dll` must be in the game's `BepInEx\patchers`.
2. Remove the hand-installed DLLs from `BepInEx\plugins`, subscribe to the mod, start the game.
3. `LogOutput.log` should show the mod loading, and the DLL should have been copied into `BepInEx\plugins` by the loader.

## Publish on GitHub

1. Merge `dev` into `main`.
2. Tag the release: `adaspera-vX.Y.Z`, `signals-vX.Y.Z` or `quartermaster-vX.Y.Z`.
3. Create a GitHub release on that tag with the changelog entry as its notes and the `dist/<Mod>-<version>.zip` attached.

## After a game update

See [what to check when the game updates](AdAspera/docs/GAME-UPDATES.md). Bump `strGameVersion` in `mod_info.json` and the "for game version" lines in the READMEs once a build has been played on the new version.
