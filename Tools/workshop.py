"""Export the workshop reference and verify both sets of recipes before packaging."""
import json
from collections import Counter
from pathlib import Path
from defs import mod, root, ET
from progression import budget, parts, projects, refits, pod_capacity
from weapons import specs, hardpoints

fleet=json.loads((root/'Fleet.json').read_text())
defs=mod/'1.7/Defs'
def bill(item):
    cost,work=budget(item)
    garage,assembly=budget(item,True)
    return dict(raw=cost,work=work,garage=garage,assembly=assembly)

def costs(xml):
    return {i.tag:int(i.text) for i in xml}

def reference():
    data={'research':{},'kits':{},'parts':{},'guns':{}}
    # Reference figures only. No VVE art or game files are bundled. The
    # payloadcompare scenario checks the final VF values on spawned aircraft.
    data['transports']=[dict(name='Mosquito',seats=4,cargo=100),
                        dict(name='Louie',seats=6,cargo=780),
                        dict(name='Cherokee',seats=2,cargo=4600)]
    for key,label,rp,x,y,req,_ in projects:
        data['research'][key]=dict(name=label,rp=rp,parents=req)
    for name,(work,inputs) in parts.items():
        data['parts']['VVE_'+name]=dict(work=work,raw=inputs)
    for f in fleet:
        rows=[dict(**bill(d),icon=d['icon'],name=d['label'],desc=d['description'],effect=d['effect'],amount=d['amount'])
              for d in refits(f)]
        data['kits'][f['name']]=dict(**bill(f),refits=rows)
    for item in specs:
        key,name=item[:2]
        steel,standard,advanced,plasteel,work,skill,tech=item[-7:]
        data['guns'][key]=dict(**bill(dict(cost=[steel,standard,advanced,plasteel],work=work,parts={})),
                               name=name,project=tech,mass=item[6],install='Customize')
    pod=ET.parse(defs/'Pod.xml').find("ThingDef[@Name='LS_FreightPodBase']")
    inputs=costs(pod.find('costList'))
    data['pod']=dict(capacity=pod_capacity,frameMass=int(pod.findtext('statBases/Mass')),
                     raw=inputs,garage=inputs,work=int(pod.findtext('statBases/WorkToBuild')),
                     assembly=int(pod.findtext('statBases/WorkToBuild')),construction=int(pod.findtext('constructionSkillPrerequisite')))
    return data

def verify(vve=None):
    if vve:
        # Optional regression check against a local installation. No third-party
        # files are needed to build, use or distribute Low Skies.
        doc=ET.parse(Path(vve)/'Defs/ThingDefs_Items/Items_Resource_CarParts.xml')
        for part,(effort,raw) in parts.items():
            entry=doc.find(f'ThingDef[defName="VVE_{part}"]')
            assert entry is not None and costs(entry.find('costList'))==raw,part
            assert int(entry.findtext('statBases/WorkToMake'))==effort,part
            assert int(entry.findtext('recipeMaker/productCount','1'))==1,part
    data=reference()
    tech=ET.parse(defs/'Research.xml')
    for key,p in data['research'].items():
        project=tech.find(f'ResearchProjectDef[defName="{key}"]')
        assert project is not None and int(project.findtext('baseCost'))==p['rp'],key
        assert [x.text for x in project.findall('prerequisites/li')]==p['parents'],key
    docs=ET.Element('Defs')
    for file in sorted(defs.rglob('*.xml')):docs.extend(ET.parse(file).getroot())
    patch=ET.parse(mod/'Compatibility/VVE/Patches/Workshop.xml')
    def assert_bill(entry,tag,clock,item,garage):
        actual=costs(entry.find(tag))
        job=int(entry.findtext(clock))
        assert actual==item['garage' if garage else 'raw'] and job==item['assembly' if garage else 'work'],str(actual)
        raw=Counter()
        for key,count in actual.items():
            assert 0<count
            if key.startswith('VVE_'):
                part=data['parts'][key];job+=part['work']*count
                raw.update({k:v*count for k,v in part['raw'].items()})
            else:raw[key]+=count
        assert dict(raw)==item['raw'] and job==item['work'],str(raw)
    for garage in [False,True]:
        if garage:
            for op in patch.findall('Operation'):
                path=op.findtext('xpath').removeprefix('Defs/')
                found=docs.findall(path)
                assert len(found)==1,path
                entry=found[0]
                value=op.find('value')[0]
                assert value.tag==entry.tag
                entry.clear();entry.text=value.text;entry.extend(value)
        for f in fleet:
            name=f['name'];key='LS_'+name
            build=docs.find(f'Vehicles.VehicleBuildDef[defName="{key}_Build"]')
            assert build.findtext('researchPrerequisites/li')==f['project']
            assert int(build.findtext('constructionSkillPrerequisite'))==f['construction']
            assert_bill(build,'costList','statBases/WorkToBuild',data['kits'][name],garage)
            tree=docs.find(f'Vehicles.UpgradeTreeDef[defName="{key}_Upgrades"]')
            nodes=tree.findall('nodes/li')
            weapons=list(hardpoints(f))
            assert len(nodes)==len(set(n.findtext('key') for n in nodes))==3+len(weapons)
            assert len(weapons)=={'Lantern':1,'Gannet':2,'Trestle':2,'Shrike':4,'Kestrel':8}[name]
            assert len(set(n.findtext('gridCoordinate') for n in nodes))==len(nodes)
            for i,node in enumerate(nodes[:3]):
                item=data['kits'][name]['refits'][i]
                assert (mod/'Textures'/(node.findtext('icon')+'.png')).is_file()
                assert_bill(node,'ingredients','work',item,garage)
                assert [t.text for t in node.findall('researchPrerequisites/li')]==[f['project']]+(['LS_FieldRefits'] if i else [])
                assert node.findtext('prerequisiteNodes/li')==(nodes[0].findtext('key') if i else None)
                effect=node.find('upgrades/li')
                stat=effect.find('.//def')
                if stat is not None:
                    assert stat.text==item['effect'] and float(effect.findtext('.//value'))==item['amount']
                else:assert int(effect.findtext(item['effect']))==item['amount']
            for node,gun in zip(nodes[3:],weapons):
                assert node.findtext('key')==gun['key']
                assert (mod/'Textures'/(node.findtext('icon')+'.png')).is_file()
                assert [u.text for u in node.findall('researchPrerequisites/li')]==gun['research']
                assert not node.findall('prerequisiteNodes/li')
                assert [u.text for u in node.findall('replaces/li')]==[m['key'] for m in weapons if m['slot']==gun['slot'] and m!=gun]
                assert_bill(node,'ingredients','work',data['guns'][gun['profile']],garage)
                hard=node.find('upgrades/li[@Class="LowSkies.HardpointUpgrade"]')
                assert int(hard.findtext('slot'))==gun['slot'] and hard.findtext('weapon')==gun['weapon']
                assert node.findtext('.//vehicleStats/li/def')=='CargoCapacity'
                assert -float(node.findtext('.//vehicleStats/li/value'))==gun['mass']<=f['massLimit']
        for name,gun in data['guns'].items():
            weapon=docs.find(f'ThingDef[defName="LS_{name}"]')
            assert_bill(weapon,'costList','statBases/WorkToMake',gun,garage)
            assert weapon.find('recipeMaker') is None
            assert float(weapon.findtext('statBases/Mass'))==gun['mass']
            old=docs.find(f'RecipeDef[defName="Make_LS_{name}"]')
            assert old is not None and old.find('recipeUsers') is None and old.findtext('products/LS_'+name)=='1'
    return True

if __name__=='__main__':
    import sys
    if '--check' in sys.argv:
        verify(sys.argv[2] if len(sys.argv)>2 else None)
        print('Verified 5 frames, 15 airframe refits and 17 hardpoint choices for 4 weapons. VVE and direct material and labor totals match.')
    else:print(json.dumps(reference(),separators=(',',':')))
