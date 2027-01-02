"""Choose combined SkyTest scenarios for a change. Planning never starts RimWorld."""
import argparse
import re
import subprocess
from pathlib import Path, PurePosixPath

ROOT = Path(__file__).resolve().parents[1]

# One scenario can cover several components in the same game. Flags describe
# the isolated profile expected by that case. No automatic cross-product.
GROUPS = {
    'controlsapproachsave,vanilla': 'Flight',
    'controlsorbit,vanilla,window': 'OrbitTargeter',
    'controlsbrake,vanilla,window': 'FlightIgnition FlightMovement FlightOrders',
    'controlsfuel,vanilla,window': 'FlightFuel',
    'squadLanterncontrolsavewounded,vanilla': 'SquadOrders SquadWindow Cable Winch',
    'pendulumorbit,vanilla,window': 'SuspendedFlight',
    'riglitter,vanilla,window': 'WinchDrawing',
    'payloadshared,dev,window': 'Cabin CabinDrawing Muzzles',
    'roster,vanilla,window': 'CrewRoster CrewTabs',
    'payload,vanilla': 'Helicopter',
    'mountsplit,dev,window': 'FireControl MountHandling',
    'mountreserve,dev,window': 'AircraftMagazine AmmoSupply AmmoSupplyWindow AmmunitionWindow MountGizmo Magazine',
    'mountswitch,dev,window': 'Armament FlightPanel Hardpoints NativeEmitter Adapter',
    'projection,dev,window': 'AirProjection ProjectileProjection',
    'aircover,dev,window': 'AirSight',
    'rail,vanilla,window': 'Rockets',
    'reach,vanilla': 'Melee Protections SurfaceFire',
    'guardlinesave,vanilla': 'Emergency',
    'crashmatrixsavepreview,vanilla,window': 'Descent SkidMarks Survival Wreckage',
    'crashworldsaveattack,vanilla': 'RecoverySite WorldEmergency',
    'raidmenusaveworldstores,vanilla,window': 'WorldFlight',
    'slingworldgannettraffic,vanilla,window': 'Freight PodSeparation',
    'refits,vanilla,window': 'Refits',
    'scientist,vanilla': 'Research',
    'cabinsave,vanilla,window': 'Rendering Shadow',
    'wash,vanilla,window': 'RotorWash',
}
SOURCE = {stem: case for case, stems in GROUPS.items() for stem in stems.split()}
DEFS = {'VehicleDefs':'Helicopter', 'Research':'Research', 'Upgrades':'Refits',
        'Weapons':'Hardpoints', 'FlightArrival':'WorldFlight', 'Pod':'Freight',
        'Recovery':'WorldEmergency', 'Downwash':'RotorWash'}
ART = {'Rig':'WinchDrawing', 'Cabin':'CabinDrawing', 'Cargo':'Freight',
       'Hulls':'Rendering', 'Rotors':'Rendering', 'Shadows':'Shadow',
       'Wrecks':'Wreckage', 'Equipment':'Hardpoints', 'Effects':'RotorWash'}


def git(*args):
    return subprocess.check_output(['git', *args], cwd=ROOT).decode()


def changes(base):
    rev = git('rev-parse', '--verify', '--end-of-options', base + '^{commit}').strip()
    tracked = git('diff', '--name-only', '--no-renames', '-z', rev, '--')
    others = git('ls-files', '-z', '--others', '--exclude-standard')
    for raw in (tracked + others).split('\0'):
        if not raw:
            continue
        path = PurePosixPath(raw)
        if raw.startswith(('Source/', 'Mod/')) and path.suffix in ('.cs', '.xml'):
            # Skip comment-only code edits and simple XML wording changes.
            diff = git('diff', '--no-ext-diff', '-U0', rev, '--', raw)
            lines = [s[1:].strip() for s in diff.splitlines()
                     if s.startswith(('+', '-')) and not s.startswith(('+++', '---'))]
            if lines and all(not s or s.startswith('//') or
                             re.fullmatch(r'<(description|label|modVersion)>.*</\1>', s) for s in lines):
                continue
        yield raw


def plan(paths):
    selected, unknown = set(), set()
    ui = binary = False
    for name in paths:
        path = PurePosixPath(name)
        s, parts = str(path), path.parts
        if not parts:
            continue
        if s == 'Source/SkyUI.cs':
            ui = True
            continue
        if s.startswith('Source/') and path.suffix == '.cs':
            area = path.stem
        elif s == 'Fleet.json':
            area = 'Helicopter'
        elif s.startswith('Mod/1.7/Defs/'):
            area = DEFS.get('VehicleDefs' if 'VehicleDefs' in parts else path.stem)
            if not area and path.stem in ('FlightSounds', 'LegacyBills'):
                area = 'FlightIgnition' if path.stem == 'FlightSounds' else 'Hardpoints'
        elif s.startswith('Mod/Textures/LowSkies/') and len(parts) >= 5:
            area = ART.get(parts[3])
            if not area and parts[3] in ('UI','Icons','Refits'):
                ui = True
                continue
        elif s in ('Art/winch.cjs','Art/cabin.cjs'):
            area = 'WinchDrawing' if 'winch' in s else 'CabinDrawing'
        elif s.startswith('Mod/') and path.suffix == '.dll':
            binary = True
            continue
        elif s.endswith('.csproj') and not s.startswith('Tests/'):
            area = 'Adapter' if 'CE' in s else 'Flight'
        elif s.startswith('Mod/') and path.suffix == '.xml' and 'Languages' not in parts:
            area = 'Flight'
        else:
            continue
        if area not in SOURCE:
            unknown.add(s)
        else:
            selected.add(SOURCE[area])
    if unknown:
        raise ValueError('Choose a focused scenario for ' + ', '.join(sorted(unknown)))
    if not selected and (ui or binary):
        selected.add('cabinsave,vanilla,window')
    return sorted(selected)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--base', default='HEAD', help='Compare the working tree with this Git revision')
    parser.add_argument('paths', nargs='*', help='Explicit repo-relative paths instead of Git discovery')
    args = parser.parse_args()
    try:
        cases = plan(args.paths or changes(args.base))
    except ValueError as exc:
        parser.error(str(exc))
    for case in cases:
        print(case)


if __name__ == '__main__':
    main()
