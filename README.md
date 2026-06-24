# Combined Albums

Adds two new buttons to your Collection Binder so you can browse **all your cards at once** instead of one set at a time.

- **All Pokemon** — opens every modded card (from your Enhanced Prefab Loader expansions) in a single album.
- **All Tetramon** — opens every base-game card (Tetramon, Destiny, Ghost, Megabot, FantasyRPG, CatJob, and the rest) in a single album.

Normally the binder only shows one expansion at a time. With this mod you can flip through your entire collection as one big album, and the game's normal Sort options (Price, Amount, Type, and so on) work across the whole set.

The same two buttons also show up on the **Card Storage Shelf / Bulk Donation** screen. Picking one there makes **Quick Fill** pull from the whole group — it fills shelf by shelf across every set in that group, respecting your rarity, price, and minimum filters, until the shelf is full.

> **Good to know:** the game only remembers a single set per shelf, so the "All" choice on the Quick Fill screen stays active for your current session but resets when you close and reopen the shelf. The Collection Binder buttons don't have this limitation.

## Requirements

- **TCG Card Shop Simulator**
- [BepInEx 5](https://github.com/BepInEx/BepInEx) installed for the game
- [Enhanced Prefab Loader](https://www.nexusmods.com/tcgcardshopsimulator/mods/496) — this mod depends on it

## Installation

1. Make sure BepInEx 5 and Enhanced Prefab Loader are installed and working.
2. Drop the release zip into your mod manager, or extract it into your game folder so the DLL ends up at `BepInEx/plugins/CombinedAlbums/CombinedAlbums.dll`.
3. Launch the game. You'll see the new buttons in the binder's expansion list.

## Options

Settings live in `BepInEx/config/drskillissue.combinedalbums.cfg`. You can edit them by hand, or use the BepInEx Configuration Manager mod to change them in-game.

| Option | Default | What it does |
|---|---|---|
| `Enabled` | `true` | Turn the whole mod on/off. |
| `PokemonButtonLabel` | `All Pokemon` | Text shown on the modded-cards button. |
| `TetramonButtonLabel` | `All Tetramon` | Text shown on the base-game button. |
| `ShowPokemonButton` | `true` | Show or hide the All Pokemon button. |
| `ShowTetramonButton` | `true` | Show or hide the All Tetramon button. |
| `InsertAtTop` | `true` | Put the buttons at the top of the list (`false` = bottom). |

## Linux (Steam Play / Proton)

Add this as a Steam launch option (right-click the game → Properties → Launch Options):

```
WINEDLLOVERRIDES="winhttp=n,b" %command%
```

## Building from source

If you want to build it yourself:

```
dotnet build CombinedAlbums/CombinedAlbums.csproj -c Release
```

The modding libraries download automatically. The game location is detected from your Steam install; if auto-detection fails, copy `Directory.Build.props.user.example` to `Directory.Build.props.user` and set `GameRoot` to your game folder. Run `./scripts/release.sh` to produce a ready-to-upload zip.

## Credits & License

Released under the [MIT License](LICENSE). TCG Card Shop Simulator and Enhanced Prefab Loader belong to their respective owners; this mod is a fan project and isn't affiliated with or endorsed by them.
