# Low Skies 1.9.3

**RimWorld 1.7 · Compatible with Combat Extended**

Requires [Harmony](https://steamcommunity.com/sharedfiles/filedetails/?id=2009463077) and [Vehicle Framework](https://steamcommunity.com/sharedfiles/filedetails/?id=3014915404). Combat Extended and Vanilla Vehicles Expanded are optional.

[![Low Skies, a Shrike firing over a valley at dusk](Mod/About/Preview.png)](https://steamcommunity.com/sharedfiles/filedetails/?id=3867508148)

I wanted to fly over a raid and have my pawns shoot out of the helicopter instead of landing straight away.

Low Skies adds five original helicopters. Fly over the map, circle a raid, let your crew shoot through the open doors, drop off a squad, recover the wounded or bring a loaded cargo pod home. Paint all five with Vehicle Framework.

[Subscribe on Steam](https://steamcommunity.com/sharedfiles/filedetails/?id=3867508148) · [Download the mod](https://github.com/gabearro/Rimworld-Low-Skies/releases/download/v1.9.3/Low-Skies.zip) · [Hangar and cost planner](https://github.com/gabearro/Rimworld-Low-Skies/releases/download/v1.9.3/Hangar.html) · [Gameplay reel](https://github.com/gabearro/Rimworld-Low-Skies/releases/download/v1.9.3/Low-Skies-Gameplay.mp4) · [Crash landings](https://github.com/gabearro/Rimworld-Low-Skies/releases/download/v1.9.3/Crash-Landings.mp4) · [All release files](https://github.com/gabearro/Rimworld-Low-Skies/releases/tag/v1.9.3) · [Report a bug](https://github.com/gabearro/Rimworld-Low-Skies/issues)

[Install](#install) · [Fleet](#fleet) · [Research and prices](Research-and-costs.md) · [Raids](#raiding-without-a-landing) · [Weapons](#weapons) · [Squad orders](#squad-orders) · [Freight](#rescue-and-freight) · [Build](#build-from-this-source) · [Testing](TESTS.md)

## What changed in 1.9.3

* **Seating** now reflects the size of the cabin. The Kestrel seats 3, the Trestle 4, the Lantern 5, the Shrike 10 and the Gannet 13. Everyone aboard an older aircraft keeps their place until they get out.
* **Passengers** with suitable guns cover the open doors automatically. Use **Door fire** or **Auto doors** to start shooting. There’s no separate seat to assign.
* **Orbit** takes you to a distant circle at cruise speed. The pilot slows just before the turn and keeps the radius and direction you picked.
* **Insert squad** uses one fast rope. The pilot holds over the drop zone while soldiers slide down about a second apart. Each lands drafted on a separate cell.
* **Hoists** now show a winch drum, a steel cable and a canvas harness for standing pawns. A blue cross marks the padded stretcher for the wounded.
* **Automatic fire** on the Kestrel favors separate targets. Both guns can still engage the same enemy when there’s only one clear shot.

## What changed in 1.9.2

Mounted guns and door gunners can target manhunters even when the animals ignore vehicles. You can pick a target yourself or use automatic fire. The crew stops tracking an animal when it calms down.

## What changed in 1.9.1

* **Pawns** shows each crew member’s seat, weapon, magazine and needs on one row. Open doors highlight the exposed seats in amber. Drag a portrait to change seats or select a needs bar to see the full breakdown.
* The in-game mod page, helicopter descriptions and refits are shorter. Weapon upgrades show the ammunition used by your current game. If a weapon needs no supplies, its card skips the ammo line.

## What changed in 1.9.0

* Each mounted weapon has its own Vehicle Framework controls. Click the weapon to aim it, the reload button to choose ammunition or the gear to set a [cargo reserve](#set-ammo-targets).
* Open **Pawns** to check your crew before takeoff and see which riders are exposed in flight. **Cargo** lists spare ammunition and any attached freight pod. Use **Fit weapons** while parked.
* Without CE, aircraft guns use steel. Each rocket uses 10 chemfuel or one high-explosive shell. [Check magazine sizes and reload times](Research-and-costs.md#ammunition-and-payload).
* **Start Engine** lifts off. Right-click to move and drag with the right button to set your facing. **Stop** brakes to a hover. **Turn off** lands in place. You can give the first order while the rotors spin up.
* Direct flights now reach **18.5 to 23.5 cells per second**. The pilot slows for orbits, final approaches and winch work. [Compare local speeds](Research-and-costs.md#local-flight-speed).
* **Orbit** now lets you draw the flight path on the map. The arrows show which way the pilot will circle.
* The Vehicle Framework fuel gauge stays available in flight. Local flight uses the same fuel setting as the vehicle, with half the normal rate in a stationary hover. World flight costs are unchanged.
* Melee attackers lose reach at liftoff. The crew can fire over walls and rooftops when the line from the barrel clears them. Enemies under a roof stay protected from direct fire.

## What changed in 1.8.2

The cover now shows the Shrike and its two door gunners over an unbroken forest. The update only changes the artwork and release information. You can continue an existing save.

## What changed in 1.8.1

The Steam and in-game descriptions now link to the [source code](https://github.com/gabearro/Rimworld-Low-Skies) and [bug reports](https://github.com/gabearro/Rimworld-Low-Skies/issues). Flight, combat, crash recovery and cargo work as in 1.8.0. If you switch from a local installation to Steam, keep only one copy enabled.

## What changed in 1.8.0

* A crippled helicopter carries its momentum into a [crash landing](#emergency-landing). Open ground, water, trees, buildings and mountains have different consequences. A hard impact can leave a salvageable wreck.
* Even after a normally fatal hit, a conscious pilot has a chance to save the airframe on open ground. Lower speed and altitude improve the odds.
* Follow the skid marks back to scattered supplies. A damaged pod can be picked up with its contents still inside.
* Running out of fuel between maps opens a crash site. Rescue the crew or get the aircraft flying again. Hostile scavengers may arrive after a warning.
* The Trestle has a **150 kg onboard hold** and a separate **2,000 kg freight pod**. The braced load frame increases onboard space to **250 kg**. The helicopter keeps its weapons, ammunition and supplies when you drop off the pod.
* The **Cargo** tab lists the attached pod separately from the onboard hold. The [Hangar](https://github.com/gabearro/Rimworld-Low-Skies/releases/download/v1.9.3/Hangar.html) planner also shows both capacities.
* **Updating an existing colony** keeps every item in its original location. A Trestle with more onboard than the new limit can still land. Unload the excess from the aircraft before the next flight. Detaching the pod only removes the freight.

### Changes in 1.7.0

* Each helicopter remembers its [ammo targets](#set-ammo-targets). Haulers can replenish its reserves while it’s parked at home.
* A zero control reading by itself no longer forces a landing during a lift. The pilot checks the engine, rotor and controls while the winch is out. [Emergency landings](#emergency-landing) still protect the crew when the aircraft cannot stay up.
* The inspection panel shows the remaining HP of a failed component. The log records recent impacts, including the attacker and weapon when available.

### Changes in 1.6.0

* Fit any reusable ranged weapon from cargo on any free hardpoint. A bow, a beam graser and a heavy autocannon all qualify. The aircraft’s total payload limit still matters.
* With Combat Extended ammunition enabled, you can [choose rounds for each mount](#choose-ammunition). Carry both FMJ and AP and you can give each Kestrel wing a different job.
* If you select a round that runs out, that gun waits for more. Choose **Use available ammunition** to let the gunner pick from compatible stock again.
* A ground fire underneath a high hover no longer blocks **Launch**. Fire on the airframe, a burning launch pad and attached explosives still prevent takeoff.

### Changes in 1.5.0

* **Insert squad** and **Extract squad** move selected colonists one by one on the Shrike, Lantern and Gannet. Soldiers arrive drafted on separate cells. Single lifts and casualty recovery are still available.
* **Customize** installs the Rill, Rasp, Borer and Thistle directly on compatible aircraft. The Kestrel has two independent hardpoints. **Load cargo → Fit weapons** still works for ordinary guns and loose aircraft weapons from an older colony.
* The Shrike carries **450 kg** and the Gannet **600 kg** before upgrades. See [freight](#rescue-and-freight) for the Trestle’s separate storage limits.
* Try **Workshop → Compare cargo** in the Hangar. See how each build compares with the Mosquito, Louie and Cherokee, including the weight of the weapons you chose.

<details>
<summary>Earlier updates and save compatibility</summary>

### Version 1.4.1

Research Tree (Continued) and Vanilla Vehicles Expanded now preserve Fabrication as a requirement for Trestle, Helicopter refits and Shrike. This matters when an older colony already knows Lantern from the previous research system. If one of these branches is locked, check Fabrication and the multi-analyzer. Completed projects and installed equipment stay available.

### Version 1.4.0

Research each airframe separately. Fit three optional upgrades per helicopter through Vehicle Framework’s **Customize** tab. Open **Workshop** in the offline Hangar to price a build with or without Vanilla Vehicles Expanded.

The winch takes precedence over stale landing orders. Zero world travel speed alone cannot end a local hover. A brief pilot transfer or control check holds the load still. A genuine emergency triggers a specific alert. The cause stays in the helicopter’s inspection panel until its next flight.

### Rescue equipment

The Lantern and Gannet lift colonists through the rescue hatch in a harness or a horizontal stretcher. The Trestle turns to line up four cables with the lifting eyes on its freight pod. Heavy cargo takes longer to winch aboard.

The Trestle’s larger freight pod fills the bay between the landing legs. New pods occupy 3 × 4 cells. Pods and blueprints from older saves keep their original 2 × 3 cells, with the larger shell overhanging the old pad. The placement guide follows the size of the selected pod. Capacity and mass are unchanged.

You can fly while the winch runs. Choose **Hoist pawn**, enable **Hold winch**, right-click a destination and try **Stop**. Watch the load trail under acceleration, swing forward as the pilot brakes and settle in the hover. Switch off **Hold winch** to bring it aboard. The same controls work with **Hook pod**.

</details>

## Aircraft and weapons

Fitted weapons sit under the chin or wing, with a fixed mounting shoe and a moving gun. The Shrike uses a wing rail when you fit a rocket pod. Each Thistle fires through its center tube. Rockets in flight keep their visible height and exhaust when you reload a CE save. The pilot turns to line up the shot even while flying sideways or circling. An airborne arrival at the north edge also leaves room for the higher rotor disc where the terrain allows.

All five aircraft have sliding doors and visible riders. **Open doors** and **Close doors** work independently of the mount gunner. In flight, **Pawns** shows each exposed rider and their side of the helicopter. Replace the old LowSkies folder while the game is closed. Existing aircraft keep their crew, equipment and paint. A saved door fire order from 1.1 opens the doors on load.

Climbing separates the rotorcraft from a smaller, softer shadow of its hull and blades. The strongest wash appears close to the ground. Both hoist controls show a rescue harness with a hip belt. Guns and rockets now fire from the raised aircraft, with the targeting line and muzzle flash at the same barrel tip.

To preview the hardware, open **Hangar.html** from the release or rebuild it using the art tools below. Select a gun to fit or remove it. Select **Left** or **Right** for a Kestrel. On a Trestle, switch off **Show blades** and toggle **Attach pod** to check the fit between the legs. Painting the aircraft leaves the detachable pod bare metal. The saved SVG includes the fitted hardware.

## Install

Choose one installation. For Steam, subscribe to [Low Skies on the Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3867508148) and its two dependencies, then follow steps 2–4. For a manual install, use the [gameplay ZIP](https://github.com/gabearro/Rimworld-Low-Skies/releases/download/v1.9.3/Low-Skies.zip). A checkout of the repository also contains a ready-to-play `Mod` folder. Copy that folder as `Mods/LowSkies` if you prefer a local development copy.

1. Extract **Low-Skies.zip** into the game's **Mods** directory. Check for `Mods/LowSkies/About/About.xml` and avoid a second nested LowSkies directory. The source archive is for development.
2. Enable Harmony, Core, the expansions you use, Vehicle Framework and then Low Skies. If you have Vanilla Vehicles Expanded, load it and its requirements before Low Skies. If you play with Combat Extended, enable one CE installation after Low Skies. The CE assembly and armor patch load automatically. Vanilla Vehicles Expanded is optional.
3. Restart the game. Open the **Low Skies** research tab and select **Lantern rescue helicopter**. If you use Research Tree, search for **Lantern**.
4. Open **Architect → Vehicles**. Pick a clear outdoor site, build an aircraft and refuel it with chemfuel. Apply paint or patterns using Vehicle Framework. Select a colonist, right-click the parked aircraft and choose a role.

Keep a backup before changing a colony’s mod list. Keep the mod enabled for saves containing its vehicles, objects or jobs. Keep your current Combat Extended setup when upgrading an existing colony.

## Research and construction

See [Research and costs](Research-and-costs.md) for the 15 airframe upgrades, 17 hardpoint choices, examples of fully equipped airframes and comparisons with the Mosquito, Louie and Cherokee.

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

Choose **Workshop → Compare cargo** in Hangar.html to compare all five aircraft with the Mosquito, Louie and Cherokee. **Stock** shows the base capacities. **Supports** includes the rack upgrades. Choose **My plans** to see how much onboard space remains after your selected upgrades and mounted weapons. A freight pod has its own capacity.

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

### Airframe upgrades

For [aircraft weapons](#install-aircraft-weapons), use the hardpoints on the right. To add cargo supports, a tank or specialist equipment, use the airframe controls on the left.

Park, open **Customize**, select the supports on the left and choose **Upgrade**. Each aircraft has its own parts bill. The crew disembarks while workers haul and install the equipment. Finish or cancel the job before takeoff. With **Helicopter refits** researched you can fit either or both branches. A tank adds capacity and needs filling. Use the extra fuel or unload excess cargo before removing equipment. Remove the branch upgrades before their supports.

| Aircraft | Supports | Reserve tank | Specialist equipment |
| --- | --- | --- | --- |
| Lantern | Stretcher racks, +45 kg | +30 fuel | Long hoist, 6 to 8 cells |
| Gannet | Hull braces, +120 kg | +45 fuel | Long hoist, 9 to 11 cells |
| Trestle | Braced load frame, +100 kg onboard | +60 fuel | Long sling, 7 to 9 cells |
| Shrike | Armored racks, +90 kg | +50 fuel | Stabilized sight, 20% shorter mounted weapon aim time |
| Kestrel | Ammunition lockers, +40 kg | +40 fuel | Coaxial gearbox, +1.4 world speed and about 10% more local speed |

**Existing colonies** keep the helicopters and weapons unlocked by the old two projects. Extra points on unfinished projects carry into Gannet or Shrike. An active project pauses if the new prerequisites are missing. Its points stay available when you resume it. Reserve tanks and specialist kits require Helicopter refits research. Part-built frames retain work and usable materials. Surplus materials return beside the frame. Check each unfinished blueprint for the remaining ingredients.

## Fleet

The totals include the pilot, mount gunner and any stretcher spaces. The door gunner count shows how many passengers can fire at once. The pad is the unrotated ground footprint. Blades and tails overhang it.

| Aircraft | Seats | Max door gunners | Onboard cargo | Mounts | Pad | Specialty |
| --- | ---: | ---: | ---: | --- | --- | --- |
| L-3 Lantern | 5 | 1 | 225 kg | 1 | 3 × 5 | 6-cell hoist and two stretchers |
| G-8 Gannet | 13 | 2 | 600 kg | 1 | 3 × 7 | 9-cell hoist, one stretcher and shallow water landings |
| T-12 Trestle | 4 | 1 | 150 kg | 1 | 3 × 9 | 7-cell hook for a separate 2,000 kg pod |
| S-14 Shrike | 10 | 4 | 450 kg | 1 | 3 × 7 | Armored transport with a 6-cell troop winch |
| K-22 Kestrel | 3 | 1 | 200 kg | 2 | 3 × 7 | Coaxial attack aircraft with two hardpoints |

## On the map

* **Start Engine** lifts off on the current map. Board a conscious pilot, finish work on the pad and clear the roof above the whole aircraft. The same Vehicle Framework key switches the engine on and off. **Launch** opens the world map from the pad or in flight.
* **Right-click** to fly to a point and hover, even over a roof. Drag with the right mouse button from the destination toward the direction the nose should face. Hold **Shift** (the queue order key) to add stops. A new unqueued order replaces the route. The helicopter hovers at the end of the route. While you drag, a green outline means you can land there. Red means you can hover there but the landing area is blocked.
* The engine button changes to **Stop** while moving or orbiting. Press it to clear the route and brake to a hover. The engine stays on. The default shortcut is **R**.
* When stationary, the same button becomes **Turn off**. Press it to land where you’re hovering. A north, east, south or west heading carries through to touchdown. A diagonal heading rounds to a cardinal direction. The engine stays on until touchdown. If a pawn walks onto the pad, the pilot holds position. Stow the winch before landing.
* To change facing without moving, right-drag from your current tile. Keep the whole footprint clear of roofs, structures, trees, vehicles and pawns. Only Gannet can land on passable shallow water. Deep water is unsuitable for every aircraft. See [emergency landings](#emergency-landing) for pilot loss, fuel exhaustion and critical damage.
* **Orbit** lets you drag from the center to the rim or click those two points in sequence. The pilot flies to the nearest part of the circle at cruise speed, then slows for the turn. Change direction with the rotation buttons or keys (Q and E by default). Right-click to cancel the preview. Radius ranges from 6 to 25 cells and shrinks near the map edge.
* With multiple helicopters selected, a click keeps their spacing. A right-drag spreads them along a line. Use the rotation keys during the drag to set a common heading.
* **Fuel** uses Vehicle Framework’s gauge and automatic refueling switch. Set the target while flying. Land to refuel from cargo or let a worker fill the tank. The crew warns you at 10% remaining. The world targeter shows the cost of each trip. Leave fuel for the return and any time spent on station.
* The hull rises about 4½ cells on screen in a hover and just over five at speed. Click the hull to select the helicopter. Use the shadow and wash to judge the ground position for a pickup. The wash trails behind in forward flight.
* The wake changes with rotor speed, height, direction of travel, disc size, dry mass, payload, wind and rain. Dry soil and sand throw dust. Snow rises in a white cloud. Open water produces spray, foam and ripples. Paving kicks up much less dust. The wake fades on landing. It is cosmetic and creates no permanent filth, damage or pawn movement.

## Raiding without a landing

1. Use **Launch** on the ground or in flight. Choose a destination with Vehicle Framework’s world targeter and check the route’s fuel cost. Allow time for combat and the journey home.
2. Select **Attack …: Stay airborne** at a settlement. This is a real attack and can turn a neutral faction hostile. Use **Stay airborne over …** to enter an existing map or a supported site. Empty tiles and maps with no valid arrival option have no flyover order. If a site expires in transit, Vehicle Framework forms a caravan with the helicopter and crew. You can launch again from there. The regular landing choices remain available.
3. The helicopter looks for an open approach near the map edge and arrives in a hover facing inward. A northern approach leaves room for the raised tail and rotor. If every edge is obstructed, the pilot looks farther inland. The same pilot, gunner, riders and weapons come with you. You can move and target immediately. Use **Orbit** for close support. Set automatic fire separately for each eligible gun and for the door gunners. Aim rocket pods manually.
4. Choose **Launch** again to fly home, or **Turn off** while hovering to land locally. Only the crew and cargo aboard travel with you. Anyone who disembarked or was lowered stays on the map. Use the normal landing option at home or arrive in another hover and choose your own pad.

## Weapons

Select an armed helicopter to see a Vehicle Framework weapon control for each occupied hardpoint. On a Kestrel, **L** and **R** identify the two sides. You can load the guns on the pad and [give fire orders](#fire-orders) once airborne.

### Install aircraft weapons

Park the aircraft, open **Customize** and choose a weapon on the hardpoint you want. Select **Upgrade**. A mechanic brings the parts and installs the weapon. Board the crew again after the refit. On a Kestrel the left and right sides can carry different weapons, or you can install the same model twice. Pay once per installation.

Each installation requires the helicopter’s own research and the weapon project in the table. Cargo supports and **Helicopter refits** are independent of weapon installation. A replacement takes effect when the mechanic finishes. Cancel early to keep the previous weapon. If you need a free mount, use **Remove** in Customize.

A weapon reduces the available payload by its mass. The game accounts for the outgoing installation before charging the new weight. A loose gun already on that mount stays in cargo when the mechanic finishes. Make room for it and any ammunition before starting work.

| Aircraft weapon | Research | Payload | Steel | Components | Advanced | Plasteel | Work |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill light belt gun | Lantern | 6.5 kg | 80 | 5 | 0 | 0 | 575 |
| Rasp heavy gun | Gannet | 12 kg | 125 | 9 | 0 | 15 | 717 |
| Borer 20 mm cannon | Shrike | 27 kg | 195 | 10 | 2 | 35 | 900 |
| Thistle rocket pod | Aircraft rockets | 30 kg | 165 | 8 | 2 | 30 | 833 |

| Equipment | Fits | Standard CE ammunition |
| --- | --- | --- |
| Rill | All five helicopters | 7.62 × 51 mm NATO |
| Rasp | All except Lantern | .50 BMG |
| Borer | Shrike and Kestrel | 20 × 102 mm NATO |
| Thistle | Shrike and Kestrel | 57 mm direct-fire rockets |

### Fit a colony gun

Load a gun through **Load cargo** and wait for a hauler. While parked, open **Fit weapons**, click **Fit** beside an empty mount and pick the item. The physical weapon stays in cargo and counts toward the limit. Use **Change** then **Unfit** to leave the gun aboard. Removing the gun from cargo also frees the mount. A mount gunner can operate both Kestrel hardpoints. A door gunner uses their own equipped weapon. Unoccupied stations cannot fire.

Every free hardpoint accepts any reusable ranged weapon in cargo. There is no separate weight limit for a colony gun. A reloadable launcher with a one-round magazine qualifies. A launcher that destroys itself when fired does not. Reusable grenades qualify in the base game. A mod that turns them into single-use items changes their eligibility.

The gunner uses the regular attack. Secondary abilities stay with the gun. Aim explosives, overhead shots, beams and other special attacks manually. **Fit weapons** shows the range and marks manual attacks. In flight, hover over a weapon under **Pawns** to see its range and gunner. CE’s binocular radio marks a target for a friendly mortar on the same map. It cannot shoot ammunition. Door gunners need personal direct-fire guns.

### Choose ammunition

The bar below a weapon shows the magazine count and capacity. The number beside the ammunition icon counts spares in cargo. **Cargo** on the bar means the weapon feeds directly from the hold. **∞** means it needs no loose ammunition.

* **Reload now.** Board a gunner, click the mount’s reload button and choose a type from cargo. The menu shows how many you have. A manned, empty gun can also start loading on the pad when a crew member boards, changes seats or a delivery arrives. The gun uses the ammunition when the reload finishes.
* **Choose a type in advance.** Open **Choose ammo type…** from the reload menu, or **Fit weapons → Ammo** while parked. The list includes supported types even if you have none aboard. A specific choice makes that mount wait for the requested type. **Use available ammunition** lets it use compatible stock again.
* **Change rounds.** Selecting a different type clears that gun’s fire order. Unused rounds return to cargo when the gunner reloads. If the replacement is unavailable, the old magazine stays in place. Each mount remembers its choice through saves and travel.
* **Unload.** Click the ammunition icon to return recoverable rounds to cargo. A partly spent unit of steel can’t be returned as a whole item. Some colony weapons require you to finish a charge before switching.

**Without CE**, the Rill, Rasp and Borer use steel. The Thistle takes 10 chemfuel from cargo or one high-explosive shell per rocket. Keep rocket fuel in the hold, separate from the flight tank. [Compare costs and reload times](Research-and-costs.md#ammunition-and-payload).

**With CE ammunition enabled**, use the picker to see the rounds your current settings support. Door gunners use their loaded magazines, then personal stock, then cargo. **With CE ammunition disabled**, aircraft magazines still take time to reload, but you can leave spare rounds and rockets at home.

### Set ammo targets

**Set a cargo reserve.** Click the gear on a mount’s magazine bar to set how many spare items to keep for that type. Click the bar itself or open **Cargo → Ammo targets** to edit every compatible type. Use the sliders or enter exact amounts. A newly fitted gun with a magazine normally starts with two magazines’ worth of spares for its initial type. Set a target to zero to stop requesting that item.

[![Kestrel ammunition targets, loaded magazines and cargo reserves](Workshop/Screens/Ammo-targets.png)](Workshop/Screens/Ammo-targets.png)

**Both mounts draw from the same reserve.** If the gun holds 30 FMJ rounds and cargo holds 40, a target of 100 tells haulers to bring 60. After delivery, you have 100 spare rounds plus 30 in the gun. Each type has its own target. Crew inventories and the Trestle’s freight pod stay separate.

* **Save targets** remembers your settings. **Save and load** also requests the missing items immediately while parked. In flight, **Needed** shows the shortfall.
* **Top up while parked at home** is on by default. After a normal home landing, haulers keep checking for supplies as stock becomes available. Away landings and emergency landings never start automatic deliveries.
* Automatic requests use reachable, allowed supplies in colony storage or the home area. A manual request also respects Vehicle Framework’s **Show all items** setting. Haulers prioritize the ammunition selected on the mounts and stop at the available stock or remaining payload.
* Lowering a target leaves cargo aboard. Haulers finish any trip underway, then the remaining ammo request shrinks to match your target. Other cargo orders keep priority.
* Use **Cancel** to stop an ammo delivery. Automatic top-ups pause until you save the targets again, change a reserve or land normally at home.
* Removing a gun hides types no other mount can use. Fitting a compatible weapon restores their saved targets. Older saves keep the numbers you entered. Review these as spare quantities before resuming automatic loading on a parked aircraft.

**Upgrading an existing save.** Existing loose guns stay usable and keep their original cargo identity. Old production orders still refer to the correct weapon. New installations start in Customize. Remove any older production orders you no longer want.

### Door positions and ground fire

* **Open doors** slides the panels away over 24 game ticks. Armed passengers take the available positions. They keep their own guns, armor and ammunition. **Door fire** and **Auto doors** open the doors for you. The crew waits for full travel before shooting. Everyone else stays inside. The **Pawns** tab marks each exposed **Door gunner** and their side in amber.
* A lone rider can use either opening. Changing sides takes 18 ticks under cover. Crews on both sides can fire along the nose or tail. A broadside shot uses the opening facing the target. During a turn a rider can wait for a tracked target to come back into view.
* Ground shooters target the aircraft. A direct ranged hit from the side can reach a rider in the corresponding opening. The incident angle, door travel and impact position matter. A hit on a rider uses the pawn’s own health and apparel and consumes the hit once. If a gunner goes down, another armed passenger can take that opening. Everyone keeps their original seat.
* **Close doors** immediately ends door orders and automatic door fire. Riders withdraw as the panels close. Once the doors are less than halfway open, direct exposure ends. Normal vehicle armor and penetration rules still apply. The mounted guns keep their orders. **Cease fire** stops every weapon and closes the cabin.

### Shooting over cover

Once the skids clear the ground, a melee attacker cannot reach the aircraft. Ground fire can still hit the hull and exposed riders. Melee attacks become possible again on touchdown.

The mount gunner and door gunners check the path from each barrel to the target. A shot can pass over a low wall or a building and reach open ground beyond it. A wall close to the target can still block the descending shot. Flank it or try a steeper angle. A roof directly over the target protects it from direct fire. Thin rock needs more clearance than a built roof. Overhead mountain blocks the shot. These rules apply to automatic fire and manual orders, with or without CE.

### Accuracy

Hovering gives the crew steadier aim. Movement increases spread and aiming time. Personal weapons at the doors have more spread than fitted weapons. Shooting skill and weapon accuracy matter in both modes. The aircraft climbs a little farther at speed. Neither mode applies an extra accuracy modifier for height. Standard fire uses horizontal range and projects each round down from its original firing height. CE uses that height to calculate a three-dimensional trajectory, which can affect clearance and the angle of impact. In both modes the crew still checks horizontal range, roofs, obstructions and any nearby friendlies before releasing an explosive round.

### Fire orders

Both mounts and door gunners can engage animals that threaten your faction, including manhunter packs. This also works when Vehicle Framework prevents manhunters from attacking vehicles.

* **Aim one weapon.** Click its picture and choose a visible hostile to track it, or a cell for one burst. Each mount can have its own target. The fire-mode icon shows single shots or a burst. The gun waits if the pilot’s turn briefly blocks its view.
* **Aim both together.** On a Kestrel with two guns, open either reload menu and choose **Target with both mounts…**. With two pods, choose **Fire both rocket pods…**. A gun and a rocket pod take separate orders.
* **Automatic fire.** Tick the targeting box on a gun to engage visible hostiles. On a Kestrel, each gun looks for an enemy the other gun isn’t covering. If only one target is clear, both guns engage it. They check for new openings between bursts. Manual orders take priority. **Door fire** and **Auto doors** control riders separately. Explosives, overhead rounds and special attacks require direct orders.
* **Stop shooting.** Click the halt symbol on a weapon to clear its current target. Untick automatic targeting to prevent it from finding another. **Cease fire** cancels all targets and reloads, turns off automatic fire and closes the doors.

**Rocket pods.** Select the pod and choose a target for one unguided shot. The pilot turns to line up the tube while keeping your hover, route or orbit. Paired pods line up in succession. Watch for **Lining up** beside the rocket pod in **Pawns**. A yellow line shows the tube direction and a red line marks alignment. Turning also changes the door gunners’ view. Keep the blast area clear.

## Squad orders

| Aircraft | Standard reach | Long hoist | Passenger seats | Max door gunners | Stretcher spaces |
| --- | ---: | ---: | ---: | ---: | ---: |
| S-14 Shrike | 6 cells | Fixed | 8 | 4 | 0 |
| L-3 Lantern | 6 cells | 8 cells | 1 | 1 | 2 |
| G-8 Gannet | 9 cells | 11 cells | 10 | 2 | 1 |

Door gunners come from the passenger roster. A standing passenger can also use a stretcher space. With both crew aboard, the Lantern can drop three troops, the Shrike eight and the Gannet eleven. Reserve a place for each patient you plan to pick up.

1. Hover near the drop zone. Open **Insert squad**, review the roster and click **Choose drop zone**. The gunner stays behind unless you select them. The pilot always stays aboard.
2. Pick dry, visible ground with an open path for the cable. The pilot lines up once and keeps the rope down. The first pawn goes to the marked cell. The others take their own cells within 2.5 tiles. Troops arrive drafted. You can give them orders immediately.
3. For **Extract squad**, position the team within reach, choose the roster and select **Begin extraction**. The picker prioritizes casualties. Drafted troops keep their own orders until the cable reaches them. Keep them on their pickup cells. A pawn who moves away is skipped. A second helicopter cannot take a pawn already assigned to a winch.
4. **Stop squad** clears the remaining trips. A soldier still being lowered comes back up. If the harness is already attached during a pickup, the crew brings that pawn aboard. Anyone already dropped stays on the ground. A new flight order during the lift also clears the queue.

The pilot returns to the original hover after the last insertion or after each pickup. The crew pauses fire during the winch operation. Save and reload to resume midway through a lift. If a target becomes unsafe, check the remaining seats and troops before ordering another pickup.

**Lower pawn** and **Hoist pawn** handle individual trips. A standing colonist wears a harness. A downed colonist travels on a stretcher and needs a free stretcher space or cabin seat. The crew cannot lift a pawn who is on fire, in a mental state, carrying something or under a roof. Patients still need tending.

## Rescue and freight

The Trestle carries **150 kg onboard** or **250 kg with the braced load frame**. Mounted weapons, ammunition and supplies share this space. The detachable pod adds **2,000 kg** of separate storage. Even when the pod is full, an unarmed Trestle can still carry its full onboard load.

Build a **Trestle freight pod** under **Architect → Vehicles**. Select the pod, choose **Pack freight** and let colonists finish hauling. Hover within seven cells, or nine with a long sling. Choose **Hook pod**, then click the container. The pod can stay attached across a local landing or a world trip. The cables lift the goods and the 100 kg frame. The frame takes up no cargo space.

Vehicle Framework sends the crew outside when you start a refit. Board them again once the mechanic finishes.

Open **Cargo** on the map to see the onboard inventory and a separate list of the attached pod’s contents. While parked, hover over the cargo weight in **Fit weapons** for a breakdown. A Rasp weighs 12 kg, leaving **138 kg** onboard, or **238 kg** with bracing, before ammunition. A colony gun counts once as cargo even when fitted. The gunner and ammo haulers use onboard supplies. To use freight, lower the pod and unpack it first.

At the destination, hover and choose **Lower pod**. Pick a 3 × 4 or 4 × 3 pad. A green border means the site is clear. A red border means the pilot cannot deliver there. An amber square marks the first blocked cell. Click to see the reason, then clear the obstruction or choose another site. **Unload freight** empties the grounded container for reuse.

Start from a steady hover. A conscious colonist waits while the pilot moves the aircraft over the target. For a passenger transfer, the pilot turns the hatch into view where space permits. With no new flight order the pilot returns to the original hover and heading. Guns stay quiet, and landing and world travel stay locked until the gear is stowed.

### Emergency landing

You can fly with a suspended load. Routine landing and departure orders wait until the line is clear. If the combined flight control reading drops to zero, the pilot checks it again. The aircraft can hold the load in place for up to 20 game ticks while fuel continues to burn. If the pilot, engine, rotor and controls are working, the crew finishes the lift on the individual component readings. After the cable stows, the pilot checks again before descending if the combined reading is still zero.

If the pilot dies, becomes incapacitated or has a mental break, the helicopter looks for clear ground. It also does this if the pilot seat stays empty for 20 ticks. An empty tank in a steady hover also forces a landing. Anyone waiting for pickup stays on the ground. Secured passengers and freight stay with the aircraft during the descent.

**Loss of lift.** The helicopter goes down if the engine, rotor or flight controls fail, or if airframe integrity falls below 15%. Running out of fuel while moving also starts a glide. The helicopter follows its actual motion, even while aiming sideways, braking or orbiting. A hovering helicopter comes straight down. The crew stops shooting. There is no automatic ammunition order after a crash.

**Impact.** Height, speed, the failed system, load and terrain affect the outcome. Open ground gives the aircraft room to slide. A Gannet can ditch in shallow water. Trees and uneven terrain make the landing harder. A building can take damage, a thin roof can break and a mountain stops the aircraft. A hard impact can seriously injure the crew or leave a wreck. Check the crew first, then repair and refuel a surviving aircraft or deconstruct the wreck for scrap.

**Can the pilot save it?** An engine failure on clear ground usually leaves you with a repair job. Even if a hit would normally destroy the aircraft, a conscious pilot can sometimes bring it down in one piece. Slower and lower is better. The chance is set when the hit lands and survives a reload. The pilot has to stay at the controls until the helicopter touches down. An injury during the slide can hurt the pilot without undoing that landing. Another fatal hit or a collision with a building, trees or a mountainside can still wreck it.

On a clear, level approach, a stationary hover gives a 62% chance to save the airframe at full height, rising to about 87% at quarter height. At full height and cruising speed the Trestle has about a 52% chance and the Kestrel about 19%. These odds apply only to a hit that would otherwise destroy the aircraft. They describe the airframe’s survival. Crew injuries depend on the impact.

A successful last-chance landing leaves a badly damaged helicopter. The crew gets out. Mounted guns, cargo and any attached pod stay on the original aircraft. Tend injuries, have a builder repair it and refuel before flying again.

A ruptured tank can leave burning fuel along the slide with Combat Extended. The pilot tries to stop clear of the flames. If the fire covers every nearby spot, the helicopter can still survive the landing. The crew gets out and the crash letter warns you. Put the fire out quickly. It can still destroy the aircraft on the ground.

**Finding your gear.** Follow the skid marks back from the wreck. You’ll find dropped cargo and salvage along the path. A faster helicopter can leave a longer trail. The marks fade over two days. The items stay on the ground until someone picks them up or they deteriorate.

**Recovering a pod.** If a Trestle breaks apart, look behind the wreck. The crash letter marks both locations and gives you the distance between them. On a clear approach, the pod can break loose before the helicopter stops. Check the dented container for your freight. Unload it where it fell, or use another Trestle’s **Hook pod** order to bring it back. A builder can repair it in your home area. A Trestle that survives the landing keeps its pod.

**World travel.** If the tank runs dry between maps, a recovery map opens beneath the flight or on the nearest suitable ground. Survivors disembark. Send fuel and medicine, bring another helicopter or reform a caravan. A crash over an existing map uses that map.

**Scavengers.** A new site has a 45% chance to attract a hostile party if the storyteller allows major threats and a suitable faction is available. You get four to nine in-game hours of warning. Select the site to check the time left. The group stays away if the crew leaves or the faction becomes friendly. There is no scavenger event on Peaceful or on an existing map. The site stays open for at least one day and while survivors remain.

Select the aircraft to see the reason and the remaining HP of a failed component. The game log records the flight mode, winch phase, fuel, control reading and component health. It also lists the last impact within 60 ticks when available. A recent hit is a clue, and can involve a different part.

Helicopters clear of the ground can hover above a surface fire. Direct hits, explosions and flames attached to the aircraft can still cause damage. Ground fire can reach a helicopter on the pad and near touchdown. Keep landing and delivery sites clear of flames and spilled CE incendiary fuel.

### Flying during a lift

* Right-click a destination or choose **Orbit** while the line is descending for a pickup. The pilot waits for the crew to secure the load and lift it clear of the ground, then moves at reduced speed while the winch keeps running. Your flight order replaces the automatic return to the pickup area.
* A helicopter can slide sideways or fly backwards. The pilot holds the nose steady to keep the rescue rail or cargo locks aligned. Select the helicopter to see a white arrow near its shadow pointing in the direction of motion. A held winch also shows the direction in the inspection panel. The arrow disappears when you stop.
* **Hold winch** pauses a pickup partway up, with the load safely off the ground. If you switch it on later in the climb, the drum slows and stops near the current height. You can steer, turn or use **Stop** with a load hanging. Switch off **Hold winch** to finish the lift, even while moving. The pilot brakes and reels in if a tree, roof, wall, fog or the map edge blocks the suspended load.
* Acceleration in either direction, braking and wind affect the hanging load. The swing changes with cable length. The four-point freight rig damps it faster than a rescue line. **Stop** cancels a queued departure or brakes over a short distance. The winch continues working. A save preserves the order, cable length, load and motion.
* To deliver a suspended load, finish reeling it in, hover and choose **Lower pawn** or **Lower pod**. Ordering a move during a loaded descent brings the load back up. The pilot waits for clearance before accelerating.

* **Stop lift** is available until the load changes hands. Cancel a pickup before attachment to reel in empty. Cancel a delivery to bring the passenger or sealed pod back aboard. If the destination becomes blocked, the pilot also takes the load back.
* The ground handoff happens once. The moment the crew clips in a passenger or hooks the pod, the aircraft takes custody. On delivery the crew unhooks it at ground level. A healthy colonist can walk away while the empty line is still coming back up.
* The game uses the real pawn in a VF seat while suspended. A sealed container belongs to the aircraft and retains its cargo mass. Neither load gets a second map entry during travel. If you load an older save partway through a lift, the pilot checks the site again and starts the move from that hover.

## Build from this source

The development kit contains the XML, weapon definitions, sound loop, editable models, SVG paths, game textures, C# source and an isolated test driver. Game and Workshop dependencies are supplied by your own installation. The driver is always excluded from the gameplay download.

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
