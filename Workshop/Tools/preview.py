"""Create a standalone offline review page. Needs Python 3 and FFmpeg."""
from pathlib import Path
import base64
import html
import hashlib
import json
import mimetypes
import re
import subprocess
import sys
import xml.etree.ElementTree as ET
from launch import active_text, repo, workshop

root = workshop.parent
about = root / 'Mod/About'
icon = about / 'ModIcon.png'
cover = about / 'Preview.png'
dest = Path(sys.argv[1]) if len(sys.argv)>1 else root / 'Art/Print/Workshop.html'
dest.parent.mkdir(exist_ok=True, parents=True)
metadata = ET.parse(about / 'About.xml')
version = metadata.findtext('modVersion')
media = [{'file': cover.name, 'title':'Low Skies', 'description':'Shrike door gunners firing over a valley at dusk.'}]
media.extend(json.loads((workshop/'Gallery.json').read_text(encoding='utf-8')))
paths = [cover]+[workshop / 'Gallery' / m['file'] for m in media[1:]]
listing, ingame = active_text()


def display(text):
    s = html.escape(text, quote=False).replace('[b]', '<strong>').replace('[/b]', '</strong>')
    s = re.sub(r'\[url=(https://(?:steamcommunity\.com/sharedfiles/filedetails/\?id=\d+|github\.com/gabearro/Rimworld-Low-Skies(?:/issues)?))\](.+?)\[/url\]',
               r'<a target="_blank" rel="noopener noreferrer" href="\1">\2</a>', s)
    assert '[' not in s and ']' not in s, s
    return s.replace('\n','<br>')


def data(buf,mime):
    return 'data:' + mime + ';base64,' + base64.b64encode(buf).decode('ascii')


def file_data(p):
    return data(p.read_bytes(),mimetypes.guess_type(str(p))[0])


def still(path, when, width):
    opts = ['-ss',str(when)] if when is not None else []
    output = subprocess.check_output(['ffmpeg','-nostdin','-v','error','-i',path,*opts,
              '-vf',f'scale={width}:-2:flags=lanczos','-frames:v','1','-q:v','2',
              '-c:v','mjpeg','-f','image2pipe','-'])
    assert len(output)>1000
    return data(output,'image/jpeg')


def e(text):
    return html.escape(text,quote=True)


assets = []
tiles = []
thumbs = []
play = '<svg aria-hidden="true"><use href="#video"/></svg>'
grow = '<svg aria-hidden="true"><use href="#grow"/></svg>'
for i,(row,path) in enumerate(zip(media,paths)):
    animated = path.suffix=='.gif'
    if i: assert path.name.startswith(f'{i:02d}-')
    alt = row['description']
    title = row['title']
    asset = dict(title=title,alt=alt,data=file_data(path),gif=animated,
                 filename=path.name,seconds=row.get('length',0))
    if animated:
        asset['poster']=still(path,row['poster'],row['encoding'][0])
    assets.append(asset)
    thumb = still(path,row.get('poster'),282)
    thumbs.append(thumb)
    mark = '<span class="reel">'+play+'</span>' if animated else ''
    tiles.append(f'<button class="thumb" type="button" aria-label="{e(title)}" title="{e(title)}" data-slide="{i}">'
                 f'<img width="128" height="72" src="{thumb}" alt="">{mark}</button>')


def link(i, caption=None):
    text = caption or media[i]['title']
    if assets[i]['gif']:
        return (f'<button class="watch clip" data-show="{i}" type="button" aria-label="Watch {e(text)}">'
                f'<span><img src="{thumbs[i]}" alt="" loading="lazy">{play}</span>'
                f'<span>{e(text)}<small>Watch in game &nbsp;·&nbsp; {round(assets[i]["seconds"])} s</small></span></button>')
    return f'<button type="button" class="guide" data-show="{i}">{grow}<span>{e(text)}</span></button>'


def inline_media(source):
    digest = source.split('/')[-2].lower()
    matches = [i for i,path in enumerate(paths[1:], 1) if hashlib.sha1(path.read_bytes()).hexdigest() == digest]
    if len(matches) != 1:
        raise ValueError('The description references a missing or ambiguous gallery item.')
    i = matches[0]
    row=media[i]
    return (f'<button type="button" class="inset" data-show="{i}" aria-label="Enlarge {e(row["title"])}">'
            f'<img width="640" height="360" alt="{e(row["description"])}">'
            f'<span>{grow}</span></button>')


def article_text(raw):
    parts = re.split(r'\[h1\](.*?)\[/h1\]\n',raw)
    lead, deck, compat = parts[0].strip().split('\n\n')
    article = []
    sections = list(zip(parts[1::2],parts[2::2]))
    topics = [
        ['Raid', 'Research'], ['Combat'],
        ['Shrike-insertion', 'Gannet-litter', 'Lantern-rescue', 'Tactics', 'Rescue'],
        [], ['Freight'], ['Hardpoints', 'Weapons', 'Refits'], ['Ammunition', 'Ammo-targets'], []
    ]
    assert len(sections)==len(topics)
    for (heading,body),names in zip(sections,topics):
        tracks = [position[name] for name in names]
        article.append('<section><h2>'+display(heading)+'</h2>')
        for n,chunk in enumerate(re.split(r'\[/?list\]',body)):
            if not chunk.strip():continue
            if n%2:
                article.append('<ul class="roster">')
                for bullet in chunk.strip().splitlines():
                    assert bullet.startswith('[*]')
                    article.append('<li>'+display(bullet[3:])+'</li>')
                article.append('</ul>')
            else:
                for p in chunk.strip().split('\n\n'):
                    match = re.fullmatch(r'\[img\](.*?)\[/img\]',p)
                    if match: article.append(inline_media(match.group(1)))
                    else: article.append('<p>'+display(p)+'</p>')
        clips = [link(i) for i in tracks if assets[i]['gif']]
        guides = [link(i) for i in tracks if not assets[i]['gif']]
        if clips:article.append('<div class="clips">'+''.join(clips)+'</div>')
        if guides:article.append('<div class="guides">'+''.join(guides)+'</div>')
        article.append('</section>')
    return '\n'.join(article), lead, deck, compat


# Reordering the Steam gallery should never change which guide a button opens.
position = {path.stem[3:]: i for i, path in enumerate(paths[1:], 1)}
assert len(position) == len(media)-1
body, lead, deck, compat = article_text(listing)
assert f'href="{repo}"' in body and f'href="{repo}/issues"' in body
door, fleet = position['Shrike-door-fire'], position['Fleet']
assert sorted(map(int,re.findall(r'data-show="(\d+)"',body))) == [i for i in range(1,len(media)) if i not in (door,fleet)]
slots = dict(ICON=file_data(icon), LEAD=display(lead), DECK=display(deck),
             COMPAT=display(compat), DOOR=str(door), FLEET=link(fleet), ARTICLE=body,
             TILES='\n'.join(tiles), MEDIA=json.dumps(assets,ensure_ascii=False,separators=(',',':')).replace('</','<\\/'),
             VERSION=e(version), SIZE='%.2f MiB'%(sum(f.stat().st_size for f in (root/'Mod').rglob('*')
                   if f.is_file() and not f.name.startswith('.'))/1048576),
             BBCODE=e(listing), INGAME=e(ingame))
template = Path(__file__).with_name('template.html').read_text(encoding='utf-8')
assert set(re.findall(r'@@([A-Z]+)@@',template))==set(slots)
page = re.sub(r'@@([A-Z]+)@@',lambda m:slots[m.group(1)],template)
dest.write_text(page,encoding='utf-8')
print(dest.name, dest.stat().st_size,'bytes', len(assets),'images',sum(s['gif'] for s in assets),'animated')
