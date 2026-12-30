# T-72B 1985 / 1989 for Gunner, HEAT, PC!

[简体中文](README.zh-CN.md) · [Download v0.2.8 in full](https://github.com/kare984/GHPC-T-72B-1985-1989/releases/download/v0.2.8/T-72B-1985-1989-0.2.8-full.zip) · [Release notes](CHANGELOG.md) · [Report an issue](https://github.com/kare984/GHPC-T-72B-1985-1989/issues)

**v0.2.8**

- Both T-72B models now show the small red laser ring in the 1A40 sight when using displaced fire control. Centre the ring on the target before ranging. It follows each vehicle’s own rangefinder while the black aiming marks move with range.
- A dim outline stays visible while the laser lamp resets. The stabilized mode and the existing fire control setting are unchanged.
- In displaced mode, lase with the main gun and keep tracking manually. The gun takes horizontal lead while the graticule stays horizontally fixed in both day and night sights.

Choose either T-72B in the vehicle showcase or the mission customizer, or put both in the same platoon. The 1985 carries rows of Kontakt-1 blocks. The 1989 has the wedge-shaped Kontakt-5 array. Each vehicle tracks its own rounds, smoke grenades and internal damage.

[![T-72B 1989 on the left and T-72B 1985 on the right in woodland netting](docs/images/pair-summer.png)](https://raw.githubusercontent.com/kare984/GHPC-T-72B-1985-1989/v0.2.8/docs/images/pair-summer-4k.png)

*1989 on the left, 1985 on the right. Select the photo above for the original 3840 × 2160 PNG.*

## Installation and upgrades

Both T-72Bs show the edges of their composite armour in X-ray view while the inner layers remain translucent. The colours of Kontakt-1 and Kontakt-5 and the protection values are unchanged.

The two vehicles now use the configuration file for loadouts and replacement chances. The main menu panel has been removed. In-mission ammunition selection and replenishment are still available.

Tested on Windows x64 with GHPC `0.1.0-alpha+20261222` and MelonLoader `0.7.1`.

1. Install [MelonLoader](https://github.com/LavaGang/MelonLoader/releases) for GHPC. Start the game once and close it.
2. Download [T-72B-1985-1989-0.2.8-full.zip](https://github.com/kare984/GHPC-T-72B-1985-1989/releases/download/v0.2.8/T-72B-1985-1989-0.2.8-full.zip) for a new install or an upgrade. Merge its `Mods` folder into the `Bin` folder next to `GHPC.exe`. Replace matching files. Keep backups outside `Mods`.
3. Start GHPC and look for **T-72B 1985** and **T-72B 1989**. Keep the historical `T72B1985` filename and folder name. Both years use them.

```text
Bin/
├── GHPC.exe
└── Mods/
    ├── T72B1985.dll
    └── T72B1985/
        ├── mesh_manifest.json
        ├── 1989/
        └── …
```

To uninstall, close GHPC and remove only the DLL and matching folder shown above. [T-72B3A](https://github.com/kare984/GHPC-T72B3A) and [GHPC Mod Bridge](https://github.com/kare984/GHPC-Mod-Bridge) are optional, separate downloads.

## Fire control and reticle illumination

![Rangefinder ring before and after ranging on both T-72B variants](docs/images/ranging-ring.png)

- Both model years share one fire control setting. Leave it at `false` for the existing stabilized mode or select `true` for the GHPC T-72’s displaced-reticle behaviour. Changing range moves the graticule vertically in displaced mode and leaves it centred in stabilized mode.
- The red ring marks the laser direction in the daytime and image intensifier channels. Its position can differ between vehicles. Use the ring again for the next reading, even if the chevron has moved.
- Both modes use the mod’s own 1A40 artwork, including the independently lit image intensifier. The switch is in the configuration file.
- Press **Reticle Illumination** (default `I`) in the active sight to switch between dark and illuminated red markings. Illumination starts on at night and off by day. Each sight remembers its own setting and uses your GHPC key binding.

Start the updated game once, then exit. In `Bin/UserData/MelonPreferences.cfg`, edit the existing line in this section and restart the game.

```toml
["T-72B 1985-1989"]
"Use Stock T72 Fire Control" = true
```

## Mission vehicles and ammunition

Launch GHPC once, close it and edit `["T-72B 1985-1989"]` in `Bin/UserData/MelonPreferences.cfg`. Set `"Ammo Mode"` to `"preset"` or `"custom"`. Changes apply to newly spawned vehicles.

- Set separate replacement chances for each year. Eligible vehicles include KPz T-72, T-72 LEM, T-72 LEM mod, T-72 ÜV1 and T-72 ÜV2. The mod leaves T-72M and T-72M1 alone.
- All replacement chances default to 100% on a fresh install. A platoon of three eligible vehicles then gets one of each year and a random third. A single vehicle has equal odds of either year. Set all chances to zero and save to keep the original lineup.
- Both variants share the same loadout settings. A full load holds up to 22 ready rounds including the chamber, plus 23 in reserve. A custom load allows 0–45 rounds. Press `Q` to choose ammunition or replenish an empty carousel from reserve stowage.

| Type | Default load | Other choices |
| --- | --- | --- |
| APFSDS | 22 × 3BM42 | 3BM32, 3BM26, 3BM22 |
| HEAT | 8 × 3BK18M | 3BK21B, 3BK25, 3BK29 |
| HE | 11 × 3OF26 | — |
| Missile | 4 × 9M119 | 9M120, 9M119M |

### 1985 · Kontakt-1

[![The 1985 turret with the net removed, showing Kontakt-1 and the NSVT](docs/images/pair-1985.png)](https://raw.githubusercontent.com/kare984/GHPC-T-72B-1985-1989/v0.2.8/docs/images/pair-1985-4k.png)

### 1989 · Kontakt-5

[![The 1989 turret with the net removed, showing Kontakt-5 and the NSVT](docs/images/pair-1989.png)](https://raw.githubusercontent.com/kare984/GHPC-T-72B-1985-1989/v0.2.8/docs/images/pair-1989-4k.png)

## X-ray view

| T-72B 1985 | T-72B 1989 |
| :---: | :---: |
| [![T-72B 1985](docs/images/xray-1985.jpg)](docs/images/xray-1985.jpg) | [![T-72B 1989](docs/images/xray-1989.jpg)](docs/images/xray-1989.jpg) |

## Controls

| Default control | In game |
| --- | --- |
| `F`, then `Shift` | Cycle the main gun, coaxial PKT and roof NSVT, then open the selected sight. |
| Main gun tracking (displaced mode) | With stabilization on and an eligible unguided round selected, range with the red ring. Keep the aiming chevron on the target manually. Range moves the graticule vertically. The gun leads in the direction of your pan. Lead decays when you stop. Lase again after Dump Lead, a manual range change or a weapon switch. |
| Laser rangefinder and tracking (stabilized mode) | With stabilization on, lase and keep following the target using the main gun or coaxial PKT. GHPC updates horizontal lead as you traverse. Lase again after using Dump Lead, changing the range manually or switching weapons. Guided rounds and the roof NSVT are excluded. |
| `C` with the main gun selected | Use the framed gunner's periscope. Both years have the 1A40 sight and night vision. Neither has thermal imaging. |
| Smooth Aim with the NSVT selected | In commander or third-person view, hold the right mouse button and move the mouse. Release to look around. You can leave the unstabilized mount facing aft to clear your view. `Shift` opens the K-10T. The NSVT has a 50-round belt and 500 in reserve. |
| Toggle Illumination and Convoy Lights | Use the first for the gun-linked IR searchlight in night vision and the second for the convoy lamps. |
| Smoke | Fire four of the eight 3D6 grenades. Fired tubes stay empty. |

## Seasonal camouflage

[![Both T-72Bs on the winter range with snow nets and patchy whitewash](docs/images/pair-winter.png)](https://raw.githubusercontent.com/kare984/GHPC-T-72B-1985-1989/v0.2.8/docs/images/pair-winter-4k.png)

Winter whitewash leaves the base paint visible. The net panels follow each hull and turret, with cutouts for the hatches, ejection port and left rear exhaust. They hide in X-ray view.

After the first launch, find `["T-72B 1985-1989"]` in `Bin/UserData/MelonPreferences.cfg`. Close the game before editing. `Summer Camouflage Net`, `Winter Camouflage Net` and `Winter Paint` each default to `true`. Switching off winter paint keeps the snow material fix. Existing settings take priority on upgrades. Missing ammunition settings can carry over from the older 1985 section.

## Building from source

Install the .NET 8 SDK. From the repository root, run this command in PowerShell with your GHPC folder.

```powershell
.\build.ps1 -Bin "D:\Games\Gunner HEAT PC\Bin"
```

The script uses GHPC and MelonLoader assemblies from your installation. You can also set `GHPC_BIN`. Install the matching full release for external runtime assets, then copy `Staging/T72B1985.dll` to `Bin/Mods`. GitHub source archives contain the build inputs only.

## Credits and feedback

KARE created this unofficial player mod for GHPC. The rebuilt vehicle models use vehicles from Gaijin's *War Thunder* as visual references. All game and third-party material belongs to its respective owners.

When [reporting a problem](https://github.com/kare984/GHPC-T-72B-1985-1989/issues), include the game and mod versions, mission, vehicle year and steps to reproduce it. For rendering issues, include weather, camera view and anti-aliasing settings. Remove personal paths and names from log excerpts.
