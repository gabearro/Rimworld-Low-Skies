# Low Skies on the Steam Workshop

[Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3867508148) · [Workshop text](Description.bbcode) · [Change notes](Changes-1.9.3.txt) · [GitHub release](https://github.com/gabearro/Rimworld-Low-Skies/releases/tag/v1.9.3) · [Publication checks](Launch/README.md)

I wanted to fly over a raid and have my pawns shoot out of the helicopter instead of landing straight away.

![A Shrike and its two door gunners above the valley](../Mod/About/Preview.png)

**Compatible with Combat Extended.** Requires [Harmony](https://steamcommunity.com/sharedfiles/filedetails/?id=2009463077) and [Vehicle Framework](https://steamcommunity.com/sharedfiles/filedetails/?id=3014915404). Combat Extended, Vanilla Vehicles Expanded and Research Tree (Continued) are optional. The only required Steam items are Harmony and Vehicle Framework.

## Flying over a raid

Choose **Start Engine** for local flight. Right-click to fly and right-drag to set a heading. The engine button becomes **Stop** to brake to a hover, then **Turn off** to land. **Orbit** lets you draw a circle and reverse it with the rotation keys. The pilot cruises to the circle and slows for the turn. Use **Launch** on the ground or in flight to choose a world destination.

[![All five helicopters](Gallery/06-Fleet.png)](Gallery/06-Fleet.png)

| Choose Stay airborne | Circle a hostile settlement |
| --- | --- |
| [![Attack menu and flight controls](Gallery/10-Raid.png)](Gallery/10-Raid.png) | ![Kestrel orbiting a raid](Gallery/07-Airborne-raid.gif) |

## Door gunners and hardpoints

[![Shrike and Kestrel compared](Gallery/14-Combat.png)](Gallery/14-Combat.png)

| Open doors and fire personal weapons | Line up a Thistle and fire one rocket |
| --- | --- |
| ![Shrike shooting through its side door](Gallery/03-Shrike-door-fire.gif) | ![Kestrel launching a rocket](Gallery/02-Kestrel-rocket.gif) |
| [![Weapon and aircraft compatibility](Gallery/16-Weapons.png)](Gallery/16-Weapons.png) | [![Colony guns and aircraft upgrades](Gallery/15-Hardpoints.png)](Gallery/15-Hardpoints.png) |

**Customize** installs a dedicated weapon on a parked helicopter. **Load cargo → Fit weapons** accepts any reusable ranged weapon. [See a Kestrel carrying both](Screens/Mixed.png).

## Insertion and extraction

| Choose the team | Put three soldiers on the ground |
| --- | --- |
| [![The Shrike roster and squad commands](Gallery/11-Tactics.png)](Gallery/11-Tactics.png) | ![Three soldiers land on their own cells](Gallery/08-Shrike-insertion.gif) |

Shrike and Lantern reach 6 cells. Gannet reaches 9. The helicopter holds position while troops slide down one rope about a second apart. They arrive drafted on separate cells. Keep each pawn on their pickup cell until the harness arrives. **Stop squad** cancels the remaining trips.

## Casualties and freight

[![Lantern and Gannet recovery roles](Gallery/12-Rescue.png)](Gallery/12-Rescue.png)

| Lantern harness | Gannet stretcher |
| --- | --- |
| ![A lifted pawn swings as the Lantern brakes](Gallery/01-Lantern-rescue.gif) | ![A downed colonist travels on the stretcher](Gallery/04-Gannet-litter.gif) |

The Trestle carries **150 kg onboard** or **250 kg with bracing**. The pod adds **2,000 kg of separate storage**. Your ammo and other onboard supplies stay with the helicopter when it sets down the pod.

| Pack, hook and deliver the pod | In flight |
| --- | --- |
| [![Trestle freight instructions](Gallery/13-Freight.png)](Gallery/13-Freight.png) | ![Trestle hoisting a loaded container](Gallery/05-Trestle-freight.gif) |

## Research, equipment and supplies

| Research path | Airframe upgrades |
| --- | --- |
| [![Seven Low Skies projects](Gallery/09-Research.png)](Gallery/09-Research.png) | [![Supports, fuel and specialist equipment](Gallery/17-Refits.png)](Gallery/17-Refits.png) |

[![Standard play and Combat Extended ammunition](Gallery/18-Ammunition.png)](Gallery/18-Ammunition.png)

Select a weapon to aim it. Its reload menu lets you choose compatible ammunition. On a parked aircraft, **Fit weapons** also has an **Ammo** button beside each mount. Open **Pawns** to see who is operating each gun.

On automatic fire, the Kestrel’s two guns prefer separate targets. They share a target if there’s only one clear shot. Choose **Target with both mounts** from either gun’s reload menu to focus fire.

The gear on a gun sets how many spares to keep in cargo. Open **Cargo** and choose [Ammo targets](Screens/Ammo-targets.png) to adjust every type. A target of 100 with 40 in cargo requests 60 more, even with 30 already loaded. Enable **Top up while parked at home** to keep receiving deliveries when stocks run short.

[![How 40 rounds in cargo and a delivery of 60 meet a target of 100](Gallery/19-Ammo-targets.png)](Gallery/19-Ammo-targets.png)

Download [Hangar.html](https://github.com/gabearro/Rimworld-Low-Skies/releases/download/v1.9.3/Hangar.html) and open it locally to turn, paint and arm each model. The Workshop tab calculates parts, work, research and cargo space for the selected installations. Choose [Compare cargo](Screens/Cargo.png) for the onboard limits before upgrades, after cargo supports and with your chosen equipment. [Workshop.html](https://github.com/gabearro/Rimworld-Low-Skies/releases/download/v1.9.3/Workshop.html) includes all the media and the current and future text for review.

## Updating the same item

The item is **3867508148**. Keep the package ID `gabriel.lowskies`, the title **Low Skies** and tags **Mod** and **1.7**. The mod’s website button opens GitHub. The Workshop page links to the [source code](https://github.com/gabearro/Rimworld-Low-Skies) and [issue tracker](https://github.com/gabearro/Rimworld-Low-Skies/issues). Players can also ask for help in the Workshop comments.

Use the existing Workshop ID in `Mod/About/PublishedFileId.txt` only for the owner’s update. The manual installation ZIP deliberately omits the publishing ID. Only the game files in `Mod` belong in Steam’s content directory. The Workshop kit, source and test driver stay outside that upload.

Check the dependency list, changelog, cover, text, all 19 gallery entries and public visibility on the existing item. Use a separate profile with one copy of the mod enabled for a subscription test. Keep a backup of the colony.

## Artwork and recordings

The vector helicopters, equipment, wordmark and control symbols come from this project. The cover uses a [separate dusk landscape](../Art/Briefing/Valley.png) produced with the built-in OpenAI image generator. The [prompt](../Art/Briefing/Background-prompt.md) and editable composition are included. The two pawns in the opening were captured in RimWorld. The maskable hulls in the game keep the neutral Vehicle Framework paint channels.

The seven silent clips and interface crops are from in-game recordings on disposable maps. They show staged test flights, with changes to playback speed and captions for clarity. They include RimWorld and installed mod visuals. Game and dependency assets retain their respective ownership. No game or dependency assemblies are bundled.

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
