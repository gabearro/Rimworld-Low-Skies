"""Create a reproducible drop-in archive or a self-contained source kit."""
import argparse
import json
from pathlib import Path
import xml.etree.ElementTree as ET
import zipfile
from workshop import verify

base=Path(__file__).resolve().parents[1]
mod=base/'Mod'
mods={'.dll','.png','.xml','.wav'}
source={'.cs','.csproj','.props','.py','.cjs','.mjs','.json','.html','.css','.js','.svg','.md','.png','.xml','.wav'}
skip={'obj','bin','__pycache__','node_modules','.git','dist'}
def check_cabins():
    """Catch missing regenerated definitions and case-sensitive art paths."""
    fleet=json.loads((base/'Fleet.json').read_text())
    geometry=json.loads((base/'Art/Geometry.json').read_text())
    for craft in fleet:
        name=craft['name']
        tree=ET.parse(mod/'1.7/Defs/VehicleDefs'/(name+'.xml'))
        seats={'pilot':1,'gunner':1,'passenger':craft['cabin'],'rescue':craft['stretchers']}
        slots={r.findtext('key'):int(r.findtext('slots')) for r in tree.findall('.//properties/roles/li')}
        assert slots=={k:n for k,n in seats.items() if n}, name+' cabin layout'
        assert str(sum(slots.values()))+' seats including crew' in tree.findtext('Vehicles.VehicleDef/description'), name+' seat count'
        ext=tree.find(".//modExtensions/li[@Class='LowSkies.Airframe']")
        assert ext is not None and float(ext.findtext('doorSpan','0'))>0, name+' has no door span'
        assert tree.findtext('.//hasCustomRectForSelector')=='true', name+' airborne selection'
        assert ext.findtext('shadow')==name, name+' wrong projection'
        wreck=tree.find("ThingDef[defName='LS_"+name+"_Wreck']")
        assert wreck is not None and wreck.findtext('passability')=='PassThroughOnly'
        for face in ['north','east','south','west']:
            assert (mod/'Textures'/(wreck.findtext('graphicData/texPath')+'_'+face+'.png')).is_file(), (name,face)
        masks=['Low','High','Blades']
        if name=='Trestle':masks+=['LoadedLow','LoadedHigh']
        for mask in masks:
            assert (mod/'Textures/LowSkies/Shadows'/(name+mask+'.png')).is_file(), (name,mask)
        anchors=['doorRight','doorLeft','mount']
        if craft['winch'] or name=='Trestle':anchors.append('hook')
        if name=='Trestle':
            anchors.append('podCenter')
            assert abs(float(ext.findtext('craneUnit','0'))-geometry[name]['craneUnit'])<.00001
            freight=geometry[name]['freight']
            unit=geometry[name]['craneUnit']
            eyes=[float(v) for v in ext.findtext('eyeSpacing').strip('()').split(',')]
            assert abs(eyes[0]-unit*freight['eyeY'])<.00001 and abs(eyes[1]-unit*freight['eyeX'])<.00001
            span=[float(v) for v in ext.findtext('podSpan').strip('()').split(',')]
            assert all(abs(a-unit*b)<.00001 for a,b in zip(span,freight['span'])), 'Physical sling clearance'
            pods=ET.parse(mod/'1.7/Defs/Pod.xml')
            size=[float(v) for v in pods.findtext('.//graphicData/drawSize').strip('()').split(',')]
            assert size==freight['canvas'], 'Pod texture canvas no longer matches the world sprite'
            assert pods.findtext("./ThingDef[defName='LS_TrestleContainer']/size")=='(3,4)'
            assert pods.findtext("./ThingDef[defName='LS_FreightPod']/size")=='(2,3)'
            assert pods.findtext("./ThingDef[defName='LS_FreightPod']/canGenerateDefaultDesignator")=='false'
        if craft['mounts']==2:anchors.append('mount2')
        if name=='Shrike':anchors.append('podRail')
        for side in anchors:
            coords=ext.findall(side+'/li')
            assert len(coords)==4, name+' needs four '+side+' anchors'
            for facing,coord in zip(('north','east','south','west'),coords):
                vals=list(map(float,coord.text.strip('()').split(',')))
                pos=geometry[name]['views'][facing][side]
                assert len(vals)==2 and max(abs(x-y) for x,y in zip(vals,pos))<0.0002, (name,facing,side)
        assert int(ext.findtext('doorPositions'))==craft['doors'] and 0<craft['doors']<=slots['passenger']
        assert tree.find(".//li[key='passenger']/handlingTypes") is None, name+' shared passenger seats'
        assert tree.find(".//li[key='doors']") is None, name+' duplicate door role'
    textures=mod/'Textures/LowSkies'
    for name in ['Winch','Lines','SlingSeat','Harness','Spreader','Litter','LitterBelts','Roller','Block','Shadow']:
        assert (textures/'Rig'/(name+'.png')).is_file(), name
    for view in ['north','east','south','west']:
        for state in ['Pod','Sling','DamagedPod','DamagedSling']:
            assert (textures/'Cargo'/(state+'_'+view+'.png')).is_file(), (state,view)
    for family in ['Single','Double']:
        for layer in ['Bay','Slide','Sill']:
            assert (textures/'Cabin'/(family+layer+'.png')).is_file(), (family,layer)
    for path in ['Effects/Gouge.png','Effects/Scrape.png','Cabin/RescueBay.png','UI/Open.png','UI/Seal.png','UI/Hoist.png','UI/Lower.png','UI/Insert.png','UI/Extract.png','UI/Winch.png',
                 'Equipment/Flash.png','Equipment/Socket.png','Equipment/Salvo.png','Equipment/Exhaust.png']:
        assert (textures/path).is_file(), path

def build(target,editable):
    check_cabins()
    verify()
    folder='LowSkies-Source' if editable else 'LowSkies'
    root=base if editable else mod
    include=source if editable else mods
    archive=target/('Low-Skies-Source.zip' if editable else 'Low-Skies.zip')
    entries=[]
    for f in root.rglob('*'):
        if f.is_symlink() or not f.is_file() or f.name=='Local.props' or f.suffix not in include:
            continue
        rel=f.relative_to(root)
        if any(s in skip or s.startswith('.') for s in rel.parts):continue
        if editable:
            # The source README links to four in-game panels. Retain them
            # even if the separate Workshop presentation kit is absent.
            if len(rel.parts)>1 and rel.parts[0] not in {'Art','Tools','Mod','Source','Tests'}:
                if rel.as_posix() not in {'Workshop/Screens/Ammo.png','Workshop/Screens/Selected-ammo.png',
                        'Workshop/Screens/Ammo-targets.png','Workshop/Screens/In-flight-targets.png'}:continue
            if len(rel.parts)==1 and f.name not in {'Directory.Build.props','LowSkies.csproj','LowSkies.CE.csproj','Fleet.json','README.md','TESTS.md','Research-and-costs.md'}:continue
            if rel.parts[0]=='Art' and 'Print' in rel.parts:continue
        elif rel.parts[0] not in {'LoadFolders.xml','About','1.7','Compatibility','Sounds','Textures'}:continue
        if f.suffix=='.xml':ET.parse(f)
        entries.append((folder+'/'+rel.as_posix(),f))
    names={n.casefold() for n,_ in entries}
    assert len(entries)==len(names),'Case-insensitive path collision'
    if editable:
        for panel in ('ammo','selected-ammo'):
            assert 'lowskies-source/workshop/screens/'+panel+'.png' in names
    if not editable:
        dlls=set(str(f.relative_to(mod)) for _,f in entries if f.suffix=='.dll')
        assert {p.replace('\\','/') for p in dlls}=={'1.7/Assemblies/LowSkies.dll','Compatibility/CE/Assemblies/LowSkies.CE.dll'}
        assert 'lowskies/about/about.xml' in names and 'lowskies/loadfolders.xml' in names
    with zipfile.ZipFile(archive,'w') as z:
        for name,f in sorted(entries):
            zi=zipfile.ZipInfo(name,(2026,12,31,0,0,0))
            zi.create_system=3
            zi.external_attr=0o100644<<16
            z.writestr(zi,f.read_bytes(),compress_type=zipfile.ZIP_DEFLATED,compresslevel=9)
    with zipfile.ZipFile(archive) as z:
        assert z.testzip() is None
        assert all(not n.startswith('/') and '..' not in n.split('/') for n in z.namelist())
    print(archive.name,len(entries),'files,',archive.stat().st_size,'bytes')

if __name__=='__main__':
    args=argparse.ArgumentParser()
    args.add_argument('--out',type=Path,default=base/'dist')
    args.add_argument('--kind',choices=['mod','source','both'],default='both')
    opt=args.parse_args()
    opt.out.mkdir(exist_ok=True,parents=True)
    if opt.kind!='source':build(opt.out,False)
    if opt.kind!='mod':build(opt.out,True)
