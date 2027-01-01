"""Prepare the two alternative descriptions offline. No upload or visibility changes."""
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
    intro, sep, _ = page.partition('[h1]Something gone wrong?[/h1]')
    if not sep or 'github.com' in (page + game).lower():
        raise ValueError('Check the support section and active source links before generating launch copies.')
    support = f'''[h1]Source code and bug reports[/h1]
You can [url={repo}]browse the source on GitHub[/url] or [url={repo}/issues]report a bug[/url]. Workshop comments are welcome too.

Tell me which helicopter you were flying, what order you gave it and what happened. Please mention your game version, whether you’re using CE, whether ammo is on and which vehicle mods you have.'''
    footer = f'''Source code
{repo}

Bug reports
{repo}/issues'''
    return {'Description-with-source.bbcode': intro + support + '\n',
            'In-game-with-source.txt': game + '\n\n' + footer + '\n'}


if __name__ == '__main__':
    dest = workshop / 'Launch'
    dest.mkdir(exist_ok=True)
    for name, content in launch_text().items():
        (dest / name).write_text(content, encoding='utf-8')
        print(name, len(content.encode('utf-8')), 'bytes')
