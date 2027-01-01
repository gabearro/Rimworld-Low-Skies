"""Check the exact gallery, links, game data and labels before a private upload."""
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
            assert name in ['url', 'h1', 'list', 'b'], name
            if name == 'url':
                assert tag.startswith('url=https://')
            tags.append(name)
    assert not tags and text.count('[*]') == 4 and len(text.encode()) < 7999


def check_text():
    metadata = ET.parse(about / 'About.xml')
    assert metadata.findtext('packageId') == 'gabriel.lowskies'
    assert [t.text for t in metadata.findall('supportedVersions/li')] == ['1.7']
    version = metadata.findtext('modVersion')
    assert version in (workshop / ('Changes-' + version + '.txt')).read_text().splitlines()[0]
    owner_id = about / 'PublishedFileId.txt'
    if owner_id.exists() or '--kit' not in sys.argv:
        assert owner_id.read_text().strip() == '3867508148'
    assert 'id=3867508148' in ingame
    deps = [r.text.rsplit('/',1)[1] for r in metadata.findall('modDependencies/li/steamWorkshopUrl')]
    assert deps == ['2009463077', '3014915404']
    assert re.findall(r'\[url=https://steamcommunity.com/sharedfiles/filedetails/\?id=(\d+)\]',listing) == deps
    assert 'github.com' not in (listing + ingame).lower()
    bbcode(listing)
    assert listing.count('[h1]') == 9
    for craft in fleet.values():
        header = f"[b]{craft['code']} {craft['name']}[/b]"
        section = listing.split(header,1)[1].split('[h1]',1)[0].split('\n[b]',1)[0]
        assert f"{craft['cargo']:,} kg" in section, header
    for text in [listing, ingame]:
        assert 'Compatible with Combat Extended (CE).' in text.splitlines()[0]
        assert 'any reusable ranged weapon' in text.lower() and 'total payload' in text.lower()
        assert 'limit per mount' not in text and 'Most repeating guns' not in text
        assert 'unused rounds' in text and 'Ammo targets' in text and 'Top up after landing at home' in text
        assert 'I wanted to fly over a raid and have my pawns shoot out of the helicopter instead of landing straight away.' in text
        for craft in fleet.values():
            assert craft['code']+' '+craft['name'] in text
        assert '—' not in text and f"{data['pod']['capacity']:,} kg" in text
    for name, content in launch_text().items():
        assert content == (workshop / 'Launch' / name).read_text()
        assert repo in content and repo + '/issues' in content
        if name.endswith('.bbcode'):
            bbcode(content)
    code = '\n'.join(f.read_text() for f in (root / 'Source').rglob('*.cs'))
    code += (root / 'Mod/1.7/Languages/English/Keyed/FlightOrders.xml').read_text()
    for title in ('Stay airborne', 'Fly to', 'Orbit', 'Hover', 'Leave map', 'Lift off',
                  'Door fire', 'Mount fire', 'Auto doors', 'Auto mounts', 'Close doors',
                  'Insert squad', 'Extract squad', 'Stop squad', 'Customize', 'Load cargo', 'Fit weapons', 'Ammo', 'Ammo targets', 'Save and load', 'Top up after landing at home', 'Use available ammunition', 'Fire rocket', 'Hoist pawn', 'Lower pawn',
                  'Pack freight', 'Hook pod', 'Lower pod', 'Unload freight', 'Hold winch', 'Crew panel'):
        assert '[b]'+title+'[/b]' in listing and title in code, title
    print(version, '• Game descriptions, dependencies, BBCode, controls and launch drafts verified.')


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
    assert int(meta['width']) == width and abs(int(meta['height']) - width * .72) <= 1
    assert abs(float(meta['duration'])-row['length']) < .16, file
    assert abs(int(meta['nb_read_frames'])-fps*row['length']) <= 2, file
    assert 0 < row['poster'] < row['length']
    assert row['model'] in fleet
    subprocess.run(['ffmpeg','-nostdin','-v','error','-xerror','-i',file,'-f','null','-'],check=True)


def check_images():
    png(about/'Preview.png',(1600,900))
    folder = workshop / 'Gallery'
    assert [f.name for f in sorted(folder.iterdir())] == [r['file'] for r in catalog]
    assert len(catalog) == 18 and len(set(r['title'] for r in catalog)) == 18
    assert {r.get('model') for r in catalog if r.get('source')} == set(fleet)
    assert sum(bool(r.get('source')) for r in catalog) == 7
    for n, row in enumerate(catalog,1):
        file = folder / row['file']
        assert file.name.startswith(f'{n:02d}-') and row['description']
        if file.suffix == '.gif':
            clip(file,row)
        else:
            assert file.suffix == '.png'
            png(file,(3200,1800))
    print('Cover, 11 illustrated guides and 7 gameplay loops verified. All 19 files are below 1 MB.')


def check_vectors():
    groups = {}
    count = 0
    for n, row in enumerate(catalog,1):
        if row.get('source'):
            continue
        p = art / 'Guides' / Path(row['file']).stem
        entries = json.loads(p.with_suffix('.json').read_text())
        panel = groups[n] = {}
        doc = ET.parse(p.with_suffix('.svg'))
        assert doc.getroot().get('viewBox') == '0 0 1600 900'
        assert [x.text for x in doc.iter('{http://www.w3.org/2000/svg}text')] == [x['label'] for x in entries]
        for x in entries:
            assert x['size'] >= 38 and 8 <= x['left'] < x['right'] <= 1592 and x['size'] <= x['baseline'] < 890, x
            count += 1
            panel.setdefault(x['group'], []).append(x['label'])
        assert panel['heading'][0] == row['title']
        if n in (1,11):
            marks=[el for el in doc.iter() if '-rescue-stripe-' in el.get('id','')]
            assert marks and all(el.get('fill') == '#2187b0' for el in marks)
    assert data['pod']['capacity'] == 2000 and data['pod']['frameMass'] == 100
    assert f"{data['pod']['capacity']:,} kg" in ' '.join(groups[14]['Freight'])
    assert set(groups[1]) == set(groups[17]) == {'heading',*fleet}
    assert set(groups[8]) == {'heading','Hardpoints','Upgrade','ColonyGun'}
    assert set(groups[9]) == {'heading','Insert','Extract'}
    assert fleet['Shrike']['winch'] == fleet['Lantern']['winch'] == 6 and fleet['Gannet']['winch'] == 9
    assert {f['name'] for f in fleet.values() if f['winch']} == {'Shrike','Lantern','Gannet'}
    assert 'Make it at' not in groups[7]['heading']
    assert set(groups[4]) == {'heading','Shrike','Kestrel'}
    assert set(groups[11]) == {'heading','Gannet','Lantern'}
    for name, motor in fleet.items():
        model = motor['code']+' '+name
        assert model in groups[1][name]
        section = 11 if name in ('Gannet','Lantern') else 14 if name == 'Trestle' else 4
        assert model in groups[section][name]
        parts = data['kits'][name]['refits']
        assert len(parts) == 3
        labels = groups[17][name]
        assert '+'+str(parts[0]['amount'])+' kg' in labels and '+'+str(parts[1]['amount'])+' fuel' in labels
        extra = parts[2]['amount']
        if name in ('Lantern','Gannet','Trestle'):
            reach = 7 if name == 'Trestle' else motor['winch']
            assert str(reach+extra)+'-cell' in ' '.join(labels)
            assert str(reach)+' cells' in ' '.join(groups[11][name] if section == 11 else groups[14]['Hook'])
        else:
            assert str(extra) in ' '.join(labels[3:])
    text = ' '.join(s for v in groups[16].values() for s in v)
    assert all(proj['name'] in text for proj in data['research'].values())
    guns = ET.parse(defs/'Weapons.xml')
    rounds = {'AmmoSet_762x51mmNATO':'7.62 × 51 mm NATO', 'AmmoSet_50BMG':'.50 BMG',
              'AmmoSet_20x102mmNATO':'20 × 102 mm NATO', 'AmmoSet_57mmRocket_direct':'57 mm direct-fire rockets'}
    for key, weapon in data['guns'].items():
        node = guns.find(f'ThingDef[defName="LS_{key}"]')
        labels = groups[7][key]
        assert ' '.join(labels[:2]).lower() == node.findtext('label').lower() == weapon['name'].lower()
        assert weapon['name'] in listing and weapon['install'] == 'Customize'
        assert data['research'][weapon['project']]['name'].startswith(labels[-1])
        assert ' '.join(groups[18]['Ammo'+key]) == labels[0]+' '+rounds[node.findtext('.//ammoSet')]
    assert {'NoCE','Disabled','Enabled'} <= set(groups[18])
    assert 'reusable ranged weapon' in ' '.join(groups[8]['ColonyGun'])
    assert all(s in ' '.join(groups[18]['Enabled']) for s in ('Choose Ammo','Ammo targets'))
    print(count, 'labels checked against layout bounds, flight equipment, research, 15 airframe upgrades, 17 hardpoint choices and CE ammunition.')


if __name__ == '__main__':
    verify()
    check_text()
    check_images()
    if '--vectors' in sys.argv:
        check_vectors()
