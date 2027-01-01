"""Prepare plain copies of the live Steam and game descriptions for offline review."""
from pathlib import Path
import xml.etree.ElementTree as ET

workshop = Path(__file__).resolve().parents[1]
repo = 'https://github.com/gabearro/Rimworld-Low-Skies'


def active_text():
    page = (workshop / 'Description.bbcode').read_text(encoding='utf-8').strip()
    game = ET.parse(workshop.parent / 'Mod/About/About.xml').findtext('description').replace(r'\n', '\n').strip()
    return page, game


def launch_text():
    page, game = active_text()
    for text in (page, game):
        if text.count(repo) != 2 or text.count(repo + '/issues') != 1:
            raise ValueError('Check the source and issue links before exporting the descriptions.')
    return {'Description-with-source.bbcode': page + '\n',
            'In-game-with-source.txt': game + '\n'}


if __name__ == '__main__':
    dest = workshop / 'Launch'
    dest.mkdir(exist_ok=True)
    for name, content in launch_text().items():
        (dest / name).write_text(content, encoding='utf-8')
        print(name, len(content.encode('utf-8')), 'bytes')
