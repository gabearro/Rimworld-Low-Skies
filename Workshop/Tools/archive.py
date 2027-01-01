"""Bundle the editable Workshop art and owner review materials separately from the mod."""
import argparse
import json
from pathlib import Path
import xml.etree.ElementTree as ET
import zipfile
from launch import active_text, workshop
from check import check_text, check_images, check_vectors, verify

root = workshop.parent
art = root / 'Art/Print'
about = root / 'Mod/About'


def package(dest):
    verify()
    check_text()
    check_images()
    check_vectors()
    current = ET.parse(about / 'About.xml').findtext('modVersion')
    _, game = active_text()
    catalog = json.loads((workshop / 'Gallery.json').read_text(encoding='utf-8'))
    files = {}

    def add(path, name=None):
        target = name or path.relative_to(root).as_posix()
        if path.is_symlink() or not path.is_file() or target in files:
            raise ValueError(f'Check release input {path}')
        files[target] = path.read_bytes()

    for item in catalog:
        f = Path(item['file'])
        add(workshop / 'Gallery' / f)
        add(art / ('Captions' if item.get('source') else 'Guides') / (f.stem + '.svg'))
    for subfolder, masks in [('Tools', ('*.cjs', '*.py', '*.sh', '*.html', '*.c')),
                             ('Launch', ('*.md', '*.bbcode', '*.txt')),
                             ('Screens', ('*.png', '*.jpg'))]:
        for mask in masks:
            for file in (workshop / subfolder).glob(mask):
                add(file)
    for name in ('Gallery.json', 'Description.bbcode', 'README.md', 'Hangar.html', f'Changes-{current}.txt'):
        add(workshop / name)
    for name in ('ModIcon.png', 'Preview.png'):
        add(about / name)
    for name in ('Preview.svg', 'Cover.png'):
        add(art / name)
    for name in ('Background-prompt.md', 'Valley.png','Door-crew.png'):
        add(root / 'Art/Briefing' / name)
    files['Workshop/In-game.txt'] = (game + '\n').encode()
    files['Workshop-START.md'] = f"""# Low Skies {current} Workshop kit

This is the editable presentation kit. Use **Low-Skies.zip** to play. Keep this archive outside the game's Mods folder.

* Start with **Workshop/README.md** and **Workshop/Gallery.json**. View the current Steam and in-game wording in **Workshop/Description.bbcode** and **Workshop/In-game.txt**.
* **Workshop/Launch** contains optional future variants with GitHub links. Keep them out of the live descriptions while the repository is private.
* **Mod/About/Preview.png** is the Steam cover. **Art/Print** contains the larger cover, editable SVGs for the cover and guides, and SVG title strips for the recordings. The recorded GIFs are in **Workshop/Gallery**.
* For a fresh build, extract **Low-Skies-Source.zip** and this archive to the same parent directory. Both use the same LowSkies-Source root. Matching files in the two kits have identical content. Use the instructions in **Workshop/README.md**. The publishing ID and private recording masters are excluded.
""".encode()
    dest.parent.mkdir(parents=True, exist_ok=True)
    with zipfile.ZipFile(dest, 'w') as archive:
        for name, body in sorted(files.items()):
            info = zipfile.ZipInfo('LowSkies-Source/' + name, (2026, 12, 31, 0, 0, 0))
            info.create_system = 3
            info.external_attr = 0o100644 << 16
            archive.writestr(info, body, compress_type=zipfile.ZIP_DEFLATED, compresslevel=9)
    with zipfile.ZipFile(dest) as archive:
        assert archive.testzip() is None
        assert len({name.casefold() for name in files}) == len(files)
        assert not any(name.startswith('/') or '..' in Path(name).parts for name in files)
    print(dest.name, len(files), 'files,', dest.stat().st_size, 'bytes')


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--out', type=Path, default=root / 'dist/Low-Skies-Workshop.zip')
    parser.add_argument('--kit', action='store_true', help='Verify an exported copy without a publishing ID')
    package(parser.parse_args().out)
