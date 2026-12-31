# Low Skies 1.4.1

Five original, paintable helicopters for RimWorld 1.7 and Vehicle Framework. Pilot them on a colony map or launch them on the world map. Combat Extended is optional.

[![Low Skies helicopters flying at sunset](Mod/About/Preview.png)](https://steamcommunity.com/sharedfiles/filedetails/?id=3867508148)

**[Steam Workshop · private](https://steamcommunity.com/sharedfiles/filedetails/?id=3867508148)** · [Download 1.4.1](https://github.com/gabearro/Rimworld-Low-Skies/releases/download/v1.4.1/Low-Skies.zip) · [Offline hangar](https://github.com/gabearro/Rimworld-Low-Skies/releases/download/v1.4.1/Hangar.html) · [Gameplay clips](https://github.com/gabearro/Rimworld-Low-Skies/tree/main/Workshop)

Start with the Lantern for medical evacuation. Add the Gannet for water landings or the Trestle for freight. The Shrike and Kestrel open the combat branch. All five can enter a map in flight, orbit a target and leave without landing.

[Install](#install) · [Fleet](#fleet) · [Research and prices](Research-and-costs.md) · [Flight orders](#on-the-map) · [Weapons](#weapons) · [Hoists and freight](#rescue-and-freight) · [Build](#build-from-this-source) · [Testing](TESTS.md)

## What changed in 1.4.1

Research Tree (Continued) and Vanilla Vehicles Expanded now preserve Fabrication as a requirement for Trestle, Helicopter refits and Shrike. This matters when an older colony already knows Lantern from the previous research system. If one of these branches is locked, check Fabrication and the multi-analyzer. Completed projects and installed equipment stay available.

## What changed in 1.4.0

Research each airframe separately. Fit three optional upgrades per helicopter through Vehicle Framework’s **Customize** tab. Open **Workshop** in the offline Hangar to price a build with or without Vanilla Vehicles Expanded.

The winch takes precedence over stale landing orders. Zero world travel speed alone cannot end a local hover. A brief pilot transfer or control check holds the load still. A genuine emergency triggers a specific alert. The cause stays in the helicopter’s inspection panel until its next flight.

## Rescue equipment

The Lantern and Gannet lift colonists through the rescue hatch in a harness or a horizontal litter. The Trestle turns to line up four cables with the lifting eyes on its freight pod. Heavy cargo takes longer to winch aboard.

The Trestle’s larger freight pod fills the bay between the landing legs. New pods occupy 3 × 4 cells. Pods and blueprints from older saves keep their original 2 × 3 cells, with the larger shell overhanging the old pad. The placement guide follows the size of the selected pod. Capacity and mass are unchanged.

You can fly while the winch runs. Try **Hoist pawn → Hold winch → Fly to → Hover**. Watch the load trail under acceleration, swing forward as the pilot brakes and settle in the hover. Switch off **Hold winch** to bring it aboard. The same controls work with **Hook pod**.

## Aircraft and weapons

Fitted weapons sit under the chin or wing, with a fixed mounting shoe and a moving gun. The Shrike uses a wing rail when you fit a rocket pod. Each Thistle fires through its center tube. Rockets in flight keep their visible height and exhaust when you reload a CE save. The pilot turns to line up the shot even while flying sideways or circling. An airborne arrival at the north edge also leaves room for the higher rotor disc where the terrain allows.

All five aircraft have sliding doors and visible riders. **Open doors** and **Close doors** work independently of the mount gunner. The crew panel shows which side each rider occupies and marks exposed seats. Replace the old LowSkies folder while the game is closed. Existing aircraft keep their crew, equipment and paint. A saved door fire order from 1.1 opens the doors on load.

Climbing separates the rotorcraft from a smaller, softer shadow of its hull and blades. The strongest wash appears close to the ground. Both hoist controls show a rescue harness with a hip belt. Guns and rockets now fire from the raised aircraft, with the targeting line and muzzle flash at the same barrel tip.

To preview the hardware, open **Hangar.html** from the release or rebuild it using the art tools below. Select a gun to fit or remove it. Select **Left** or **Right** for a Kestrel. On a Trestle, switch off **Show blades** and toggle **Attach pod** to check the fit between the legs. Painting the aircraft leaves the detachable pod bare metal. The saved SVG includes the fitted hardware.

## Install

Choose one installation. For Steam, subscribe to the private Workshop item and its two dependencies, then follow steps 2–4. For a manual install, use the [gameplay ZIP](https://github.com/gabearro/Rimworld-Low-Skies/releases/download/v1.4.1/Low-Skies.zip). A checkout of the repository also contains a ready-to-play `Mod` folder. Copy that folder as `Mods/LowSkies` if you prefer a local development copy.

1. Extract **Low-Skies.zip** into the game's **Mods** directory. Check for `Mods/LowSkies/About/About.xml` and avoid a second nested LowSkies directory. The source archive is for development.
2. Enable Harmony, Core, the expansions you use, Vehicle Framework and then Low Skies. If you have Vanilla Vehicles Expanded, load it and its requirements before Low Skies. If you play with Combat Extended, enable one CE installation after Low Skies. The CE assembly and armor patch load automatically. Vanilla Vehicles Expanded is optional.
3. Restart the game. Open the **Low Skies** research tab and select **Lantern rescue helicopter**. If you use Research Tree, search for **Lantern**.
4. Open **Architect → Vehicles**. Pick a clear outdoor site, build an aircraft and refuel it with chemfuel. Apply paint or patterns using Vehicle Framework. Select a colonist, right-click the parked aircraft and choose a role.

Keep a backup before changing a colony’s mod list. Keep the mod enabled for saves containing its vehicles, objects or jobs. Keep your current Combat Extended setup when upgrading an existing colony.

## Research and construction

See [Research and costs](Research-and-costs.md) for all 15 upgrade bills, weapon recipes, examples of fully equipped airframes and comparisons with the Mosquito, Louie and Cherokee.

Use a high-tech research bench. With Vanilla Vehicles Expanded (VVE), start after Machining, Batteries and Aerial vehicles. Without VVE, start after Machining, Microelectronics and Biofuel refining. Trestle, gunship, rocket and refit projects also use a multi-analyzer.

| Project | Base RP | Prerequisites | Unlocks |
| --- | ---: | --- | --- |
| Lantern rescue helicopter | 1,800 | Starting requirements above | Lantern and Rill |
| Gannet amphibious helicopter | 1,400 | Lantern | Gannet and Rasp |
| Trestle heavy lift | 2,800 | Lantern and Fabrication | Trestle and freight pod |
| Helicopter refits | 1,600 | Lantern and Fabrication | Reserve tank and specialist upgrades |
| Shrike assault helicopter | 3,000 | Lantern, Fabrication and Gas operation | Shrike and Borer |
| Aircraft rockets | 1,600 | Shrike and Mortars | Thistle rocket pod |
| Kestrel attack helicopter | 2,800 | Shrike, Precision rifling and Advanced fabrication | Kestrel |

These are industrial base costs. A rescue colony can skip all combat research. A ground crew can fit rockets on Shrike before researching Kestrel.

### Materials at standard settings

These totals include the ingredients of all vehicle parts. With VVE, make or obtain the parts shown on the blueprint. Without it, construction includes the same materials and labor. Guns, the detachable pod and optional upgrades are separate. Chemfuel in a manufactured tank is a construction input. Refuel before flying.

| Item | Construction | Steel | Components | Advanced | Plasteel | Silver | Gold | Chemfuel | Work |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Lantern | 7 | 1,000 | 44 | 2 | 20 | 12 | 2 | 0 | 1,267 |
| Gannet | 8 | 1,360 | 64 | 4 | 45 | 22 | 3 | 60 | 1,800 |
| Trestle | 9 | 1,800 | 92 | 8 | 80 | 32 | 4 | 60 | 2,567 |
| Shrike | 10 | 1,520 | 76 | 10 | 150 | 24 | 4 | 60 | 2,250 |
| Kestrel | 11 | 1,280 | 74 | 14 | 180 | 20 | 6 | 0 | 2,400 |
| Freight pod | 6 | 160 | 4 | 0 | 0 | 0 | 0 | 0 | 127 |

### Refitting

Park, open **Customize**, select the supports on the left and choose **Upgrade**. Each aircraft has its own parts bill. The crew disembarks while workers haul and install the equipment. Finish or cancel the job before takeoff. With **Helicopter refits** researched you can fit either or both branches. A tank adds capacity and needs filling. Use the extra fuel or unload excess cargo before removing equipment. Remove the branch upgrades before their supports.

| Aircraft | Supports | Reserve tank | Specialist equipment |
| --- | --- | --- | --- |
| Lantern | Litter racks, +45 kg | +30 fuel | Long hoist, 6 to 8 cells |
| Gannet | Hull braces, +80 kg | +45 fuel | Long hoist, 9 to 11 cells |
| Trestle | Braced load frame, +300 kg | +60 fuel | Long sling, 7 to 9 cells |
| Shrike | Armored racks, +70 kg | +50 fuel | Stabilized sight, 20% shorter mounted weapon aim time |
| Kestrel | Ammunition lockers, +40 kg | +40 fuel | Coaxial gearbox, +1.4 world speed and about 10% more local speed |

**Existing colonies** keep the helicopters and weapons unlocked by the old two projects. Extra points on unfinished projects carry into Gannet or Shrike. An active project pauses if the new prerequisites are missing. Its points stay available when you resume it. Reserve tanks and specialist kits require Helicopter refits research. Part-built frames retain work and usable materials. Surplus materials return beside the frame. Check each unfinished blueprint for the remaining ingredients.

## Fleet

Every aircraft has a pilot seat and a separate mount gunner seat. The seat count below includes both. Clearance is the unrotated ground footprint. Blades and tails overhang it.

| Aircraft | Seats | Door shooters | Cargo | Mounts | Pad | Specialty |
| --- | ---: | ---: | ---: | --- | --- | --- |
| L-3 Lantern | 7 | 1 | 225 kg | 1 × 8 kg | 3 × 5 | 6-cell hoist and two litters |
| G-8 Gannet | 10 | 2 | 420 kg | 1 × 13 kg | 3 × 7 | 9-cell hoist, one litter and shallow water landings |
| T-12 Trestle | 5 | 1 | 1,650 kg | 1 × 13 kg | 3 × 9 | 7-cell hook for a detachable freight pod |
| S-14 Shrike | 9 | 4 | 350 kg | 1 × 32 kg | 3 × 7 | Armored assault transport |
| K-22 Kestrel | 3 | 1 | 200 kg | 2 × 32 kg | 3 × 7 | Coaxial attack aircraft with two hardpoints |

## On the map

* **Lift off** starts local flight. Wait for boarding, hauling, refitting and painting to finish. A conscious pilot, working flight controls and fuel are required. The helicopter needs open sky across its entire footprint. **Launch** is Vehicle Framework’s separate world travel command, available while parked.
* **Fly to** moves to a point and ends in a hover. **Hover** stops a maneuver. **Orbit** offers a radius of 10, 16 or 24 cells and a choice of direction. Choose the center last. A nearby map edge can reduce the radius.
* **Land** asks for a facing, then a site. Keep it clear of roofs, structures, trees, vehicles and pawns through touchdown. Only Gannet can land on passable shallow water. Deep water is unsuitable for every aircraft. If the pilot becomes incapacitated, fuel runs out or controls fail, the crew stops firing and searches for a clear landing site.
* The hull rises about 4½ cells on screen in a hover and just over five at speed. Click the hull to select the helicopter. Use the shadow and wash to judge the ground position for a pickup. The wash trails behind in forward flight.
* The wake changes with rotor speed, height, direction of travel, disc size, dry mass, payload, wind and rain. Dry soil and sand throw dust. Snow rises in a white cloud. Open water produces spray, foam and ripples. Paving kicks up much less dust. The wake fades on landing. It is cosmetic and creates no permanent filth, damage or pawn movement.

## Raiding without a landing

1. Use **Launch** on the ground or **Leave map** while flying. Choose a destination with Vehicle Framework’s world targeter and check the route’s fuel cost. Allow time for combat and the journey home.
2. Select **Attack …: Stay airborne** at a settlement. This is a real attack and can turn a neutral faction hostile. Use **Stay airborne over …** to enter an existing map or a supported site. Empty tiles and maps with no valid arrival option have no flyover order. If a site expires in transit, Vehicle Framework forms a caravan with the helicopter and crew. You can launch again from there. The regular landing choices remain available.
3. The helicopter looks for an open approach near the map edge and arrives in a hover facing inward. A northern approach leaves room for the raised tail and rotor. If every edge is obstructed, the pilot looks farther inland. The same pilot, gunner, riders and weapons come with you. You can move and target immediately. **Orbit** and the two independent fire switches are useful for close support. Rockets require a manual order.
4. Choose **Leave map** for another world flight, or **Land** for a local touchdown. Only the crew and cargo aboard travel with you. Anyone who disembarked or was lowered stays on the map. Use the normal landing option at home or arrive in another hover and choose your own pad.

## Weapons

| Item | Crafting | Steel | Components | Advanced | Plasteel | Work |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill light belt gun | 6 | 80 | 5 | 0 | 0 | 575 |
| Rasp heavy gun | 7 | 125 | 9 | 0 | 15 | 717 |
| Borer 20 mm cannon | 9 | 195 | 10 | 2 | 35 | 900 |
| Thistle rocket pod | 9 | 165 | 8 | 2 | 30 | 833 |

Load a gun through **Load cargo** and wait for a hauler. While parked, open **Fit weapons**, choose an empty mount and pick the item. The physical weapon stays in cargo and counts toward the limit. Removing it frees the mount. A mount gunner can operate both Kestrel hardpoints. A door shooter uses their own equipped weapon. Unoccupied stations cannot fire.

Ordinary repeating direct-fire guns use the standard shooting verb for the active combat system. Single-use weapons, artillery, thrown weapons, special abilities, beams and custom firing verbs are excluded. Check the fit menu for the particular item. The four aircraft weapons below are purpose-built equipment.

| Equipment | Fits | Bench | Standard CE ammunition |
| --- | --- | --- | --- |
| Rill light belt gun, 6.5 kg | All | Machining table | 7.62 × 51 mm NATO |
| Rasp heavy gun, 12 kg | All except Lantern | Machining table | .50 BMG |
| Borer cannon, 27 kg | Shrike and Kestrel | Fabrication bench | 20 × 102 mm NATO |
| Thistle rocket pod, 30 kg | Shrike and Kestrel | Fabrication bench | 57 mm direct-fire rockets |

### Door positions and ground fire

* **Open doors** slides the panels away over 24 game ticks. Door shooters lean out with their own apparel, headgear and guns. **Door fire** and **Auto doors** open the doors for you. The crew waits for full travel before shooting. The pilot, gunner, passengers and litter patients stay inside.
* A lone rider can use either opening. Changing sides takes 18 ticks under cover. Crews on both sides can fire along the nose or tail. A broadside shot uses the opening facing the target. During a turn a rider can wait for a tracked target to come back into view.
* Ground shooters target the aircraft. A direct ranged hit from the side can reach a rider in the corresponding opening. The incident angle, door travel and impact position matter. A hit on a rider uses the pawn’s own health and apparel and consumes the hit once. Downed riders stop shooting. The shooters remain in the original VF seats throughout flight.
* **Close doors** immediately ends door orders and automatic door fire. Riders withdraw as the panels close. Once the doors are less than halfway open, direct exposure ends. Normal vehicle armor and penetration rules still apply. The mounted guns keep their orders. **Cease fire** stops both groups and closes the cabin.

### Accuracy

Hovering gives the crew steadier aim. Movement increases spread and aiming time. Personal weapons at the doors have more spread than fitted weapons. Shooting skill and weapon accuracy matter in both modes. The aircraft climbs a little farther at speed. Neither mode applies an extra accuracy modifier for height. Standard fire uses horizontal range and projects each round down from its original firing height. CE uses that height to calculate a three-dimensional trajectory, which can affect clearance and the angle of impact. In both modes the crew still checks horizontal range, roofs, obstructions and any nearby friendlies before releasing an explosive round.

### Fire orders

**Mount fire** and **Door fire** issue independent orders. Select a visible hostile to track it, or a cell for one burst. Each group has an automatic switch. **Cease fire** clears orders and switches both off. Range, line of sight and roofs matter. A gun waits if its view is blocked during an orbit. The helicopter remains visible over unrevealed ground and cannot shoot through the ridge.

**Fire rocket** orders one shot per ready pod. The pilot turns the nose to bring the rail onto the target while keeping your hover, route or orbit. With two pods, the pilot lines up the two tubes in succession. Watch for **Lining up** in the crew panel. The selected helicopter shows a short yellow line along the tube until it can draw a red line to the target. Turning changes which door shooters can see their target. Once launched, a rocket is unguided. Dispersion and CE ballistics still apply. Automatic targeting skips explosive rounds. Keep the flight path and blast area clear.

* **Without CE** the guns use standard game projectiles. Each Thistle shot consumes one high-explosive shell from cargo.
* **With CE ammunition enabled** the crew uses CE projectiles and the current ammunition sets. Aircraft equipment draws from cargo. A personal weapon uses its actual magazine. Door shooters draw loose ammunition from their own inventory first, then cargo. Check **Crew panel** and the **Ammo** menu to see what the current settings accept. Loaded magazines retain their cartridge type until emptied.
* **With CE ammunition disabled** no loose rounds or warheads are required. Magazine reloads still take time. Generic ammunition follows CE’s current sets.

## Rescue and freight

Hover a Lantern or Gannet with an open path to the target. Leave room in the cabin or on a litter. **Hoist pawn** lifts a friendly colonist, including a downed patient. Burning, incapacitating mental states, carrying another object or being under a roof can block the lift. The hoist transfers a patient. Medical care still needs to be arranged. **Lower pawn** sets a non-pilot down on clear, dry ground.

Build a **Trestle freight pod** in Vehicles. Select it, choose **Pack freight** and let colonists finish hauling. A pod carries up to 1,500 kg of goods and weighs 100 kg empty. Its complete weight counts toward the Trestle’s 1,650 kg limit (1,950 kg with bracing) along with guns and other cargo. Hover within seven cells, or nine with a long sling. Choose **Hook pod**, then click the container. The pod can stay attached across a local landing or a world trip.

At the destination, hover and choose **Lower pod**. Pick a 3 × 4 or 4 × 3 pad. A green border means the site is clear. A red border means the pilot cannot deliver there. An amber square marks the first blocked cell. Click to see the reason, then clear the obstruction or choose another site. **Unload freight** empties the grounded container for reuse.

Start from a steady hover. A conscious colonist waits while the pilot moves the aircraft over the target. For a rescue, the pilot turns the hatch into view where space permits. With no new flight order the pilot returns to the original hover and heading. Guns stay quiet, and landing and world travel stay locked until the gear is stowed.

### Emergency landing

You can still fly with a suspended load. Routine land and leave-map orders are blocked until the cable clears. A stale control reading is checked again. If the pilot briefly changes seats or flight control is uncertain, movement and the winch pause for up to 20 game ticks. Fuel still burns. Recovered control resumes the operation. Empty fuel, a downed or dead pilot, a pilot in a mental break or a disabled flight component immediately start an emergency descent. Sustained absence of a capable pilot or persistent loss of flight control also forces descent.

A patient or pod awaiting pickup stays on the ground. A patient or pod already secured stays aboard until an actual delivery. The aircraft seeks a clear site and retries if it becomes blocked. The message and inspection panel explain the cause. The game log records the flight mode, winch phase, fuel and control value.

Helicopters clear of the ground can hover above a surface fire. Direct hits, explosions and flames attached to the aircraft can still cause damage. Ground fire can reach a helicopter on the pad and near touchdown. Keep landing and delivery sites clear of flames and spilled CE incendiary fuel.

### Flying during a lift

* **Fly to** and **Orbit** can be queued while the line is descending for a pickup. The pilot waits for the crew to secure the load and lift it clear of the ground, then moves at reduced speed while the winch keeps running. Your flight order replaces the automatic return to the pickup area.
* A helicopter can slide sideways or fly backwards. The pilot holds the nose steady to keep the rescue rail or cargo locks aligned. Select the helicopter to see a white arrow near its shadow pointing in the direction of motion. A held winch also shows the direction in the inspection panel. The arrow disappears when you stop.
* **Hold winch** pauses a pickup partway up, with the load safely off the ground. If you switch it on later in the climb, the drum slows and stops near the current height. You can steer, turn or **Hover** with a load hanging. Switch off **Hold winch** to finish the lift, even while moving. The pilot brakes and reels in if a tree, roof, wall, fog or the map edge blocks the suspended load.
* Acceleration in either direction, braking and wind affect the hanging load. The swing changes with cable length. The four-point freight rig damps it faster than a rescue line. **Hover** cancels a queued flight order or brakes over a short distance. A save preserves the order, cable length, load and motion.
* To deliver a suspended load, finish reeling it in, hover and choose **Lower pawn** or **Lower pod**. Ordering a move during a loaded descent brings the load back up. The pilot waits for clearance before accelerating.

* **Stop lift** is available until the load changes hands. Cancel a pickup before attachment to reel in empty. Cancel a delivery to bring the passenger or sealed pod back aboard. If the destination becomes blocked, the pilot also takes the load back.
* The ground handoff happens once. The moment the crew clips in a passenger or hooks the pod, the aircraft takes custody. On delivery the crew unhooks it at ground level. A healthy colonist can walk away while the empty line is still coming back up.
* The game uses the real pawn in a VF seat while suspended. A sealed container belongs to the aircraft and retains its cargo mass. Neither load gets a second map entry during travel. If you load an older save partway through a lift, the pilot checks the site again and starts the move from that hover.

## Build from this source

The development kit contains the XML, physical equipment, sound loop, editable models, SVG paths, game textures, C# source and an isolated test driver. Game and Workshop dependencies are supplied by your own installation. The driver is always excluded from the gameplay download.

### Assemblies

Use a .NET SDK that can build `net10.0`. Set `STEAM` to the absolute path of your Steam library’s `steamapps` directory. The default paths in `Directory.Build.props` match a macOS Steam installation. For another layout, place an untracked `Local.props` beside it. Point `GameManagedPath` at the directory containing the game DLLs and `VehiclesPath` at the 1.7 Vehicle Framework assemblies.

```xml
<Project>
  <PropertyGroup>
    <GameManagedPath>/path/to/game/managed/assemblies</GameManagedPath>
    <VehiclesPath>/path/to/VehicleFramework/1.7/Assemblies</VehiclesPath>
    <HarmonyPath>/path/to/Harmony/1.7/Assemblies/0Harmony.dll</HarmonyPath>
    <CEPath>/path/to/CombatExtended/Assemblies/CombatExtended.dll</CEPath>
  </PropertyGroup>
</Project>
```

```sh
dotnet build LowSkies.CE.csproj -c Release
python3 Tools/package.py --kind mod
```

Building the CE project builds both assemblies. For development with only the base game, Harmony and VF, build `LowSkies.csproj` on its own and test the `Mod` directory without CE. Packaging the dual-mode distribution requires both DLLs. The archive is written under `dist`.

### Art and definitions

The shipped art is already rendered. For iteration, use Node.js 22, npm and Python 3.10 or later. Run these commands from the project root.

```sh
npm ci --prefix Art --no-audit --no-fund
node Art/build.cjs
python3 Tools/fleet.py
python3 Tools/weapons.py
python3 Tools/workshop.py --check
python3 Tools/package.py --kind both
```

* `Tools/progression.py` defines projects, refit effects, components and labor. `Tools/fleet.py` writes the XML for direct construction and the VVE patch. `Tools/weapons.py` defines the guns. `Tools/workshop.py` feeds the offline viewer and checks the packed material totals. Pass a VVE 1.7 folder after `--check` to compare against installed part recipes.
* Edit proportions, rotor diameter, capacities, assembly costs and flight tuning in `Fleet.json`. Shape each airframe in `Art/Model/aircraft.cjs`. Components use one set of solid shapes for the cabin, nose, wings, wheels, boom and tail.
* `Art/Model/project.cjs` projects the same forms into each cardinal view. It resolves which faces are visible and traces named SVG paths with a single outer outline. The red-on-black masks leave glass, rubber and metal neutral. `Art/draw.cjs` exports the hulls, rotors, attachment coordinates and scale. Update the vehicle definitions after rebuilding this geometry.
* Edit shared command shapes in `Art/symbols.cjs`, actions in `Art/icons.cjs`, item portraits in `Art/portraits.cjs`, refit icons in `Art/refits.cjs` and particle textures in `Art/wash.cjs`. The build regenerates `Art/Vectors`. Keep manual changes in the generator or save separate SVG copies.
* `node Art/check.cjs` checks padding, dimensions, grayscale hulls, mask coverage, scale and attachment points. The optional sheets, menu illustration and offline turntable are generated under `Art/Print`. Fonts used for the illustrated sheets depend on the machine. The game loads the supplied PNGs.
* `Art/shadows.cjs` uses vertical views of the original models to make soft and sharp silhouettes. It also exports the loaded Trestle and each rotor. The live Vehicle Framework blade angles turn the projected blades. `Source/Muzzles.cs` supplies the visible barrel positions to both projectile systems.
* `Art/cabin.cjs` generates neutral bays, sills and panels. The door positions come from the aircraft model. `Source/CabinDrawing.cs` uses RimWorld’s current pawn atlas and equipped weapon graphics. The crew stays in VF’s roster.
* The hangar reprojects the models at any heading. Drag the aircraft, use the arrow keys or hold Shift for one-degree steps. Pick any paint color, spin or hide blades and turn the Trestle pod on or off. **Save SVG** exports an editable drawing. The game uses four directional hulls with heading rotation and separate rotor layers. Its pattern renderer supplies the final paint.

See `TESTS.md` for the actual game checks and the isolated driver.
