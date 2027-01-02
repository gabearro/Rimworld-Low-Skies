"""Check the exact gallery, links, game data and labels before a Workshop update."""
import hashlib
import json
import re
import struct
import subprocess
import sys
import xml.etree.ElementTree as ET
from pathlib import Path
from launch import active_text, launch_text, repo, workshop

if not __debug__:
    raise RuntimeError('Run without -O so validation checks are enabled.')
root = workshop.parent
sys.path.insert(0, str(root / 'Tools'))
from workshop import reference, verify
about = root / 'Mod/About'
defs = root / 'Mod/1.7/Defs'
art = root / 'Art/Print'
data = reference()
fleet = {f['name']: f for f in json.loads((root / 'Fleet.json').read_text())}
listing, ingame = active_text()
catalog = json.loads((workshop / 'Gallery.json').read_text())


def bbcode(text):
    tags = []
    for tag in re.findall(r'\[([^\]]+)\]', text):
        name = tag.split('=')[0]
        if name == '*':
            assert tags == ['list']
        elif name.startswith('/'):
            assert tags and tags.pop() == name[1:], tag
        else:
            assert name in ['url', 'h1', 'list', 'b', 'img'], name
            if name == 'url':
                assert tag.startswith('url=https://')
            tags.append(name)
    assert not tags and text.count('[*]') == len(fleet) and len(text.encode()) < 7999


def check_text():
    metadata = ET.parse(about / 'About.xml')
    assert metadata.findtext('packageId') == 'gabriel.lowskies'
    assert [t.text for t in metadata.findall('supportedVersions/li')] == ['1.7']
    version = metadata.findtext('modVersion')
    assert version in (workshop / ('Changes-' + version + '.txt')).read_text().splitlines()[0]
    owner_id = about / 'PublishedFileId.txt'
    if owner_id.exists() or '--kit' not in sys.argv:
        assert owner_id.read_text().strip() == '3867508148'
    assert metadata.findtext('url') == repo
    deps = [r.text.rsplit('/',1)[1] for r in metadata.findall('modDependencies/li/steamWorkshopUrl')]
    assert deps == ['2009463077', '3014915404']
    assert re.findall(r'\[url=https://steamcommunity.com/sharedfiles/filedetails/\?id=(\d+)\]',listing) == deps
    assert re.findall(r'\[url=(https://github\.com/[^\]]+)\]', listing) == [repo, repo + '/issues']
    # The mod list is read before the player’s settings are available.
    assert 0 < len(ingame.split()) <= 60 and 'Vehicle Framework' in ingame
    assert not any(term in ingame for term in ('http', 'CE ', 'Combat Extended', 'Choose ', 'Click '))
    for path in (root/'Mod/1.7/Defs').rglob('*.xml'):
        for node in ET.parse(path).iter('description'):
            text=(node.text or '').replace(r'\n',' ')
            assert len(text.split()) <= 55, (path, text)
            assert not re.search(r'\b(CE|Combat Extended|Customize|right-click|click)\b',text,re.I), (path, text)
    bbcode(listing)
    assert listing.count('[h1]') == 8 and len(listing.split('[h1]Source code and bug reports[/h1]')[0].split()) < 725
    assert listing.endswith('help me reproduce the problem.') and len(listing.split()) < 770
    assert listing.startswith('I wanted to fly over a raid and have my pawns shoot out of the helicopter instead of landing straight away.')
    assert 'Combat Extended is optional.' in listing.split('[h1]',1)[0]
    assert 'high-explosive shell' in listing
    assert 'single-use' in listing.lower() and 'direct orders' in listing.lower()
    assert 'one at a time' in listing and 'drafted' in listing
    assert 'open doors' in listing and 'shoot back' in listing
    assert 'vehicle framework' in listing.lower() and 'before Low Skies' in listing and 'after Low Skies' in listing
    for target in re.findall(r'\[img\](.*?)\[/img\]', listing):
        assert re.fullmatch(r'https://images\.steamusercontent\.com/ugc/[0-9]+/[a-fA-F0-9]{40}/', target)
        assert any(hashlib.sha1((workshop/'Gallery'/row['file']).read_bytes()).hexdigest() == target.split('/')[-2].lower() for row in catalog)
    assert len(set(re.findall(r'\[img\](.*?)\[/img\]', listing))) == listing.count('[img]')
    embedded = {url.split('/')[-2].lower() for url in re.findall(r'\[img\](.*?)\[/img\]', listing)}
    assert embedded == {hashlib.sha1((workshop/'Gallery'/r['file']).read_bytes()).hexdigest()
                        for r in catalog if r.get('source') in
                        ('Raid-flight.mp4','Trestle-in-motion.mp4','Rocket-launch.mp4','Lantern-under-fire.mp4')}
    for craft in fleet.values():
        header = f"[b]{craft['code']} {craft['name']}[/b]"
        section = listing.split(header,1)[1].split('[h1]',1)[0].split('\n',1)[0]
        assert f"{craft['cargo']:,} kg" in section, header
        seats = 2 + craft['cabin'] + craft['stretchers']
        assert f"{seats} seats" in section, header
    text = listing
    assert 'any reusable ranged weapon' in text.lower() and 'total payload' in text.lower()
    assert 'limit per mount' not in text and 'Most repeating guns' not in text
    assert 'crash site' in text and 'scavengers' in text and 'mountainside' in text
    assert 'Ammo targets' in text and 'Top up while parked at home' in text
    capacity=fleet['Trestle']['cargo']
    assert f"{capacity} kg onboard" in text
    assert f"{capacity+data['kits']['Trestle']['refits'][0]['amount']} kg" in text
    assert '2,150 kg' not in text and '2,550 kg' not in text
    assert 'I wanted to fly over a raid and have my pawns shoot out of the helicopter instead of landing straight away.' in text
    for craft in fleet.values():
        assert craft['code']+' '+craft['name'] in text
    assert '—' not in text and f"{data['pod']['capacity']:,} kg" in text
    for name, content in launch_text().items():
        assert content == (workshop / 'Launch' / name).read_text()
        if name.endswith('.bbcode'):
            assert repo in content and repo + '/issues' in content
            bbcode(content)
    # Detailed controls stay in the manual. The public listing only names core orders.
    manual = (root/'README.md').read_text()
    for title in ('Stay airborne', 'Orbit', 'Stop', 'Start Engine', 'Turn off', 'Launch', 'Door fire', 'Choose ammo type',
                  'Insert squad', 'Extract squad', 'Customize', 'Load cargo', 'Fit weapons',
                  'Ammo targets', 'Top up while parked at home', 'Cargo', 'Pawns'):
        assert '[b]'+title+'[/b]' in listing, title
    code = '\n'.join(f.read_text() for f in (root / 'Source').rglob('*.cs'))
    code += (root / 'Mod/1.7/Languages/English/Keyed/FlightOrders.xml').read_text()
    # VF localizes its engine labels. Check the native keys in code and the English labels in the guides.
    for key,label in (('VehicleDef.draftLabel','Start Engine'),('VF_StopVehicle','Stop'),
                     ('VF_UndraftVehicle','Turn off'),('CompVehicleLauncher.CompGetGizmosExtra()', 'Launch')):
        assert key in code and label in manual
    for title in ('Fly to', 'Hover', 'Land', 'Leave map', 'Mount fire', 'Fire rocket', 'Auto mounts', 'Crew panel'):
        assert '[b]'+title+'[/b]' not in listing and '**'+title+'**' not in manual, title
    for key in ('Command_TargeterCooldownAction', 'SubGizmo_AutoTarget', 'SubGizmo_ReloadFromInventory',
                'ITab_Vehicle_Passengers', 'VehicleTabHelper_Passenger', 'ITab_Vehicle_Cargo', 'Dialog_Slider'):
        assert key in code, key
    for label in ('Crew panel', 'Fire rocket', 'Mount fire', 'Auto mounts'):
        assert ('"'+label+'"') not in code and label not in listing and label not in ingame, label
    for phrase in ('10 chemfuel', 'steel', '30 in the gun', 'request', '60 more'):
        assert phrase in listing, phrase
    for title in ('Stay airborne', 'Orbit',
                  'Door fire', 'Choose ammo type', 'Auto doors', 'Close doors',
                  'Insert squad', 'Extract squad', 'Stop squad', 'Customize', 'Load cargo', 'Fit weapons', 'Ammo', 'Ammo targets', 'Save and load', 'Top up while parked at home', 'Use available ammunition', 'Hoist pawn', 'Lower pawn',
                  'Pack freight', 'Hook pod', 'Lower pod', 'Unload freight', 'Hold winch'):
        assert title in code and (title in manual or '[b]'+title+'[/b]' in listing), title
    print(version, '• Game descriptions, dependencies, BBCode, controls and public support links verified.')


def png(file, dims):
    buf = file.read_bytes()
    assert buf[:8] == b'\x89PNG\r\n\x1a\n' and struct.unpack('>II',buf[16:24]) == dims, file
    assert 0 < len(buf) < 1_000_000, file


def clip(file, row):
    buf = file.read_bytes()
    assert len(buf) < 1_000_000 and buf[:6] == b'GIF89a' and b'NETSCAPE2.0' in buf
    width, fps, _, _ = row['encoding']
    meta = json.loads(subprocess.check_output(['ffprobe','-v','error','-count_frames','-show_entries',
                      'stream=width,height,duration,nb_read_frames','-of','json',file]))['streams'][0]
    assert int(meta['width']) == width and int(meta['height']) * 16 == width * 9
    assert abs(float(meta['duration'])-row['length']) < .16, file
    assert abs(int(meta['nb_read_frames'])-fps*row['length']) <= 2, file
    assert row['poster'] == 0 and 0 <= row['phase'] < row['length']
    assert 0 <= row['cropY'] <= 100 and row['corner'] in {'top-left','top-right','bottom-left','bottom-right'}
    assert width >= 600 and width % 32 == 0 and fps >= 12
    assert row['model'] in fleet
    subprocess.run(['ffmpeg','-nostdin','-v','error','-xerror','-i',file,'-f','null','-'],check=True)


def check_images():
    png(about/'Preview.png',(1600,900))
    folder = workshop / 'Gallery'
    assert [f.name for f in sorted(folder.iterdir())] == [r['file'] for r in catalog]
    assert len(catalog) == 20 and len(set(r['title'] for r in catalog)) == len(catalog)
    assert {r.get('model') for r in catalog if r.get('source')} == set(fleet)
    assert sum(bool(r.get('source')) for r in catalog) == 8
    assert [r['source'] for r in catalog[:8]] == [
        'Raid-flight.mp4', 'Lantern-under-fire.mp4', 'Rescue-and-freight.mp4', 'Door-fire.mp4',
        'Trestle-in-motion.mp4', 'Rocket-launch.mp4', 'Squad-insertion.mp4', 'Sling-flight.mp4']
    assert {r['model'] for r in catalog[:5]} == set(fleet)
    for n, row in enumerate(catalog,1):
        file = folder / row['file']
        assert file.name.startswith(f'{n:02d}-') and row['description']
        if file.suffix == '.gif':
            clip(file,row)
        else:
            assert file.suffix == '.png'
            png(file,(3200,1800))
    # Prevent a fresh export from silently restoring the retired controls or old sling.
    retired = {'05e5aaff91cbc6bbe4ed64ffeceb9f54579a303d', '2f78ef19565ab2796c982e12cd47d4407b3533d1'}
    assert not any(hashlib.sha1(f.read_bytes()).hexdigest() in retired for f in folder.glob('*.gif'))
    manual = (workshop/'README.md').read_text()
    for path in re.findall(r'\]\(((?:Screens|Gallery)/[^)]+)\)', manual):
        assert (workshop/path).is_file(), path
    assert all('Gallery/'+r['file'] in manual for r in catalog)
    print('Cover, 12 illustrated guides and 8 gameplay loops verified. All 21 files are below 1 MB.')


def check_vectors():
    groups = {}
    count = 0
    for n, row in enumerate(catalog,1):
        if row.get('source'):
            doc = ET.parse(art/'Captions'/(Path(row['file']).stem+'.svg'))
            assert doc.getroot().get('viewBox') == '0 0 1600 900'
            aircraft, action = [el.text for el in doc.iter('{http://www.w3.org/2000/svg}text')]
            assert row['model'].upper() in aircraft and action == row['action']
            continue
        p = art / 'Guides' / Path(row['file']).stem
        entries = json.loads(p.with_suffix('.json').read_text())
        slug = p.name[3:]
        panel = groups[slug] = {}
        doc = ET.parse(p.with_suffix('.svg'))
        assert doc.getroot().get('viewBox') == '0 0 1600 900'
        assert [x.text for x in doc.iter('{http://www.w3.org/2000/svg}text')] == [x['label'] for x in entries]
        for x in entries:
            assert x['size'] >= 38 and 8 <= x['left'] < x['right'] <= 1592 and x['size'] <= x['baseline'] < 890, x
            count += 1
            panel.setdefault(x['group'], []).append(x['label'])
        assert panel['heading'][0] == row['title']
        if slug in ('Fleet','Rescue'):
            marks=[el for el in doc.iter() if '-rescue-stripe-' in el.get('id','')]
            assert marks and all(el.get('fill') == '#2187b0' for el in marks)
    assert data['pod']['capacity'] == 2000 and data['pod']['frameMass'] == 100
    pod_limit=f"{data['pod']['capacity']:,} kg"
    onboard=fleet['Trestle']['cargo']
    assert onboard == 150 and onboard + data["kits"]["Trestle"]["refits"][0]["amount"] == 250
    for term in (pod_limit, f"{onboard} kg onboard"):
        assert term in ' '.join(groups['Freight']['Trestle'])
    assert pod_limit in ' '.join(groups['Fleet']['Trestle'])
    assert set(groups['Fleet']) == set(groups['Refits']) == {'heading',*fleet}
    assert set(groups['Hardpoints']) == {'heading','Hardpoints','Upgrade','ColonyGun'}
    assert set(groups['Tactics']) == {'heading','Insert','Extract'}
    assert fleet['Shrike']['winch'] == fleet['Lantern']['winch'] == 6 and fleet['Gannet']['winch'] == 9
    assert {f['name'] for f in fleet.values() if f['winch']} == {'Shrike','Lantern','Gannet'}
    assert 'Make it at' not in groups['Weapons']['heading']
    assert set(groups['Combat']) == {'heading','Shrike','Kestrel'}
    assert set(groups['Rescue']) == {'heading','Gannet','Lantern'}
    assert 'different targets' in ' '.join(groups['Combat']['Kestrel'])
    assert 'Q or E' in ' '.join(groups['Raid']['orbit'])
    assert all(s in ' '.join(groups['Raid']['depart']) for s in ('Stop', 'Launch'))
    for name, motor in fleet.items():
        model = motor['code']+' '+name
        assert model+'  ·  '+format(motor['cargo'],',')+' kg' in groups['Fleet'][name]
        assert f"{2+motor['cabin']+motor['stretchers']} seats · " in ' '.join(groups['Fleet'][name])
        section = 'Rescue' if name in ('Gannet','Lantern') else 'Freight' if name == 'Trestle' else 'Combat'
        assert model in groups[section][name]
        parts = data['kits'][name]['refits']
        assert len(parts) == 3
        labels = groups['Refits'][name]
        assert parts[0]['name'] in labels
        assert '+'+str(parts[0]['amount'])+' kg' in labels and '+'+str(parts[1]['amount'])+' fuel' in labels
        extra = parts[2]['amount']
        if name in ('Lantern','Gannet','Trestle'):
            reach = 7 if name == 'Trestle' else motor['winch']
            assert str(reach+extra)+'-cell' in ' '.join(labels)
            assert str(reach)+' cells' in ' '.join(groups['Rescue'][name] if section == 'Rescue' else groups['Freight']['Hook'])
        else:
            assert str(extra) in ' '.join(labels[3:])
    text = ' '.join(s for v in groups['Research'].values() for s in v)
    assert all(proj['name'] in text for proj in data['research'].values())
    guns = ET.parse(defs/'Weapons.xml')
    rounds = {'AmmoSet_762x51mmNATO':'7.62 × 51 mm NATO', 'AmmoSet_50BMG':'.50 BMG',
              'AmmoSet_20x102mmNATO':'20 × 102 mm NATO', 'AmmoSet_57mmRocket_direct':'57 mm direct-fire rockets'}
    for key, weapon in data['guns'].items():
        node = guns.find(f'ThingDef[defName="LS_{key}"]')
        labels = groups['Weapons'][key]
        assert ' '.join(labels[:2]).lower() == node.findtext('label').lower() == weapon['name'].lower()
        assert weapon['name'] in listing and weapon['install'] == 'Customize'
        assert data['research'][weapon['project']]['name'].startswith(labels[-1])
        assert ' '.join(groups['Ammunition']['Ammo'+key]) == labels[0]+' '+rounds[node.findtext('.//ammoSet')]
    assert {'NoCE','Disabled','Enabled'} <= set(groups['Ammunition'])
    without_ce = ' '.join(groups['Ammunition']['NoCE'])
    rocket_cost = guns.find('ThingDef[defName="LS_Salvo"]').findtext('.//itemsPerShot')
    assert all(s in without_ce for s in ('steel', f'{rocket_cost} chemfuel', 'one high-explosive shell'))
    assert 'reusable ranged weapon' in ' '.join(groups['Hardpoints']['ColonyGun'])
    assert all(s in ' '.join(groups['Ammunition']['Enabled']) for s in ('Pick a round','Ammo targets'))
    example = groups['Ammo-targets']
    assert set(example) == {'heading','Example','Restock'}
    cargo, target, loaded = 40, 100, 30
    request = target - cargo
    assert example['Example'] == [
        str(cargo), 'Already in cargo', str(request), 'Haulers bring',
        str(target), 'Cargo after loading', '+', '=',
        f'You now have {target} spare rounds and {loaded} in the gun.'
    ]
    restock = ' '.join(example['Restock'])
    assert all(s in restock for s in ('Save and load', f'{request} rounds', 'Top up while parked at home'))
    print(count, 'labels checked against layout bounds, flight equipment, research, 15 airframe upgrades, 17 hardpoint choices and CE ammunition.')


if __name__ == '__main__':
    verify()
    check_text()
    check_images()
    if '--vectors' in sys.argv:
        check_vectors()
