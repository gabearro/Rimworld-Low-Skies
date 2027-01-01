# Low Skies on the Steam Workshop

[Private Steam item](https://steamcommunity.com/sharedfiles/filedetails/?id=3867508148) · [Workshop text](Description.bbcode) · [Change notes](Changes-1.8.0.txt) · [Private release](https://github.com/gabearro/Rimworld-Low-Skies/releases/tag/v1.8.0) · [Launch drafts](Launch/README.md)

I wanted to fly over a raid and have my pawns shoot out of the helicopter instead of landing straight away.

![A Shrike and its two door shooters above the valley](../Mod/About/Preview.png)

**Compatible with Combat Extended.** Requires [Harmony](https://steamcommunity.com/sharedfiles/filedetails/?id=2009463077) and [Vehicle Framework](https://steamcommunity.com/sharedfiles/filedetails/?id=3014915404). Combat Extended, Vanilla Vehicles Expanded and Research Tree (Continued) are optional. The only required Steam items are Harmony and Vehicle Framework.

## Flying over a raid

[![All five helicopters](Gallery/06-Fleet.png)](Gallery/06-Fleet.png)

| Choose Stay airborne | Circle a hostile settlement |
| --- | --- |
| [![Attack menu and flight controls](Gallery/08-Raid.png)](Gallery/08-Raid.png) | ![Kestrel orbiting a raid](Gallery/07-Airborne-raid.gif) |

## Door fire and hardpoints

[![Shrike and Kestrel compared](Gallery/09-Combat.png)](Gallery/09-Combat.png)

| Open doors and fire personal weapons | Line up a Thistle and fire one rocket |
| --- | --- |
| ![Shrike shooting through its side door](Gallery/01-Shrike-door-fire.gif) | ![Kestrel launching a rocket](Gallery/02-Kestrel-rocket.gif) |
| [![Weapon and aircraft compatibility](Gallery/11-Weapons.png)](Gallery/11-Weapons.png) | [![Colony guns and aircraft upgrades](Gallery/10-Hardpoints.png)](Gallery/10-Hardpoints.png) |

**Customize** installs a dedicated weapon on a parked helicopter. **Load cargo → Fit weapons** accepts any reusable ranged weapon. [See a Kestrel carrying both](Screens/Mixed.png).

## Insertion and extraction

| Choose the team | Put three soldiers on the ground |
| --- | --- |
| [![The Shrike roster and squad commands](Gallery/12-Tactics.png)](Gallery/12-Tactics.png) | ![Three soldiers land on their own cells](Gallery/03-Shrike-insertion.gif) |

Shrike and Lantern reach 6 cells. Gannet reaches 9. Troops arrive drafted. Keep each pawn on their pickup cell until the harness arrives. **Stop squad** cancels the remaining trips.

## Casualties and freight

[![Lantern and Gannet recovery roles](Gallery/14-Rescue.png)](Gallery/14-Rescue.png)

| Lantern harness | Gannet litter |
| --- | --- |
| ![A lifted pawn swings as the Lantern brakes](Gallery/13-Lantern-rescue.gif) | ![A downed colonist travels on the litter](Gallery/04-Gannet-litter.gif) |

The Trestle carries **150 kg onboard** or **250 kg with bracing**. The pod adds **2,000 kg of separate storage**. Your ammo and other onboard supplies stay with the helicopter when it sets down the pod.

| Pack, hook and deliver the pod | In flight |
| --- | --- |
| [![Trestle freight instructions](Gallery/15-Freight.png)](Gallery/15-Freight.png) | ![Trestle hoisting a loaded container](Gallery/05-Trestle-freight.gif) |

## Research, equipment and supplies

| Research path | Airframe upgrades |
| --- | --- |
| [![Seven Low Skies projects](Gallery/16-Research.png)](Gallery/16-Research.png) | [![Supports, fuel and specialist equipment](Gallery/17-Refits.png)](Gallery/17-Refits.png) |

[![Standard play and Combat Extended ammunition](Gallery/18-Ammunition.png)](Gallery/18-Ammunition.png)

Open **Ammo** beside a mount to use the [CE ammunition picker](Screens/Ammo.png). See [both wings](Screens/Selected-ammo.png) with one gun set to switch on reload and the other waiting for its selected round.

Open [Ammo targets](Screens/Ammo-targets.png) to set how many rounds of each type to keep aboard. Set the FMJ slider to 120 with 45 already aboard and the haulers bring 75. Enable **Top up after landing at home** to refill after a normal landing.

[![Ammo already aboard, target and number of rounds the haulers bring](Gallery/19-Ammo-targets.png)](Gallery/19-Ammo-targets.png)

Download [Hangar.html](https://github.com/gabearro/Rimworld-Low-Skies/releases/download/v1.8.0/Hangar.html) and open it locally to turn, paint and arm each model. The Workshop tab calculates parts, work, research and cargo space for the selected installations. Choose [Compare cargo](Screens/Cargo.png) for the onboard limits before upgrades, after cargo supports and with your chosen equipment. [Workshop.html](https://github.com/gabearro/Rimworld-Low-Skies/releases/download/v1.8.0/Workshop.html) includes all the media and the current and future text for review.

## Updating the same item

The item is **3867508148**. Keep the package ID `gabriel.lowskies`, the title **Low Skies** and tags **Mod** and **1.7**. The private page points players to the comments for support. Repository and issue links are prepared separately in [Launch](Launch/). Opening either service to the public is a separate decision.

Use the existing Workshop ID in `Mod/About/PublishedFileId.txt` only for the owner’s update. The manual installation ZIP deliberately omits the publishing ID. Only the game files in `Mod` belong in Steam’s content directory. The Workshop kit, source and test driver stay outside that upload.

Check the dependency list, changelog, cover, text, all 19 gallery entries and private visibility on the existing item. Use a separate profile with one copy of the mod enabled for a subscription test. Keep a backup of the colony.

## Artwork and recordings

The vector helicopters, equipment, wordmark and control symbols come from this project. The cover uses a [separate dusk landscape](../Art/Briefing/Valley.png) produced with the built-in OpenAI image generator. The [prompt](../Art/Briefing/Background-prompt.md) and editable composition are included. The two pawns in the opening were captured in RimWorld. The maskable hulls in the game keep the neutral Vehicle Framework paint channels.

The seven silent clips and interface crops are from in-game recordings on disposable maps. They show staged test flights, with changes to playback speed and captions for clarity. They include RimWorld and installed mod visuals. Game and dependency assets retain their respective ownership. Review the current terms and credits before public distribution. No game or dependency assemblies are bundled.

### Regenerate the listing

Use the repository checkout for these commands. The separate source kit plus the Workshop kit also include the editable inputs. Run from the project root after installing the [build dependencies](../README.md#art-and-definitions).

```sh
node Art/build.cjs
python3 Tools/fleet.py
python3 Tools/weapons.py
cp Art/Print/Hangar.html Workshop/Hangar.html
node Workshop/Tools/guides.cjs
node Workshop/Tools/captions.cjs
python3 Workshop/Tools/launch.py
python3 Workshop/Tools/check.py --vectors
python3 Workshop/Tools/preview.py Art/Print/Workshop.html
python3 Workshop/Tools/archive.py
```

For a combined export of the source and Workshop kits, add `--kit` to the check and archive commands. Exported kits omit the publishing ID.

[Gallery.json](Gallery.json) defines the display order, source recording names, edits, poster times and compression settings. FFmpeg and FFprobe are used for video and thumbnails. To recut the clips, point `ORIGINALS` at the private recording masters and run `bash Workshop/Tools/recordings.sh gif` or `bash Workshop/Tools/recordings.sh hd`. A C compiler is required for the GIF encoder. The masters use a 1600 × 1000 game view with a 100-pixel footer that is cropped before placing the new caption. The finished clips are included in [Gallery](Gallery/). Rebuilding the guides and preview uses those files directly.
