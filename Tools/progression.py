"""Build the same economy from raw materials or optional VVE workbench parts.

The cost and work fields in Fleet.json are final assembly only. Every part
is either paid for at its own bench OR rolled into assembly, never both.
"""
from collections import Counter
from weapons import hardpoints
from defs import ET, add, fields, listing, write, point, mod

# 1.7 manufacturing inputs at standard recipe yield, excluding the bench.
parts={
    'EngineBlock': (5000,dict(Steel=40,Silver=4,ComponentIndustrial=6)),
    'CarAlternator': (3000,dict(Steel=10,ComponentIndustrial=2)),
    'CarExhaust': (1000,dict(Steel=40)),
    'CarSuspension': (2000,dict(Steel=20,Silver=1,ComponentIndustrial=1)),
    'CarBattery': (5000,dict(Steel=35,ComponentIndustrial=1)),
    'CarFuelTank': (2000,dict(Steel=10,Chemfuel=30)),
    'CarTransmission': (4000,dict(Plasteel=10,ComponentIndustrial=2)),
    'CarWiring': (1000,dict(Steel=10,Gold=1)),
}
materials=['Steel','ComponentIndustrial','ComponentSpacer','Plasteel']
def budget(d,garage=False):
    cost=Counter({k:v for k,v in zip(materials,d['cost']) if v})
    work=d['work']
    for name,count in d['parts'].items():
        effort,inputs=parts[name]
        if garage:cost['VVE_'+name]=count
        else:
            work+=count*effort
            cost.update({k:v*count for k,v in inputs.items()})
    return dict(cost),work

pod_capacity=int(ET.parse(mod/'1.7/Defs/Pod.xml').findtext("ThingDef[@Name='LS_FreightPodBase']/comps/li/massCapacity"))
projects=[
 # Preserve both original defNames for existing research and construction.
 ('LS_RotaryFlight','Lantern rescue helicopter',1800,0,1.5,
  ['Machining','MicroelectronicsBasics','BiofuelRefining'],
  'Build the L-3 Lantern, deploy colonists by hoist and recover downed patients. Install the Rill light belt gun through Customize.'),
 ('LS_Amphibious','Gannet amphibious helicopter',1400,1,0,
  ['LS_RotaryFlight'],
  'Build the G-8 Gannet and unlock the Rasp heavy gun in Customize. Land on shallow water or insert and extract colonists with a nine-cell hoist.'),
 ('LS_Turboshaft','Trestle heavy lift',2800,1,1,
  ['LS_RotaryFlight','Fabrication'],
  f'Build the T-12 Trestle and detachable freight pods. A pod holds up to {pod_capacity:,} kg and travels under the load frame.'),
 ('LS_FieldRefits','Helicopter refits',1600,1,2,
  ['LS_RotaryFlight','Fabrication'],
  'Use Customize on a parked helicopter. Fit cargo supports first, then add a reserve tank or specialist equipment. Rescue crews and lifters gain longer cables, the Shrike gains a stabilized sight and the Kestrel gains a faster gearbox. Each aircraft needs its own materials and labor.'),
 ('LS_Assault','Shrike assault helicopter',3000,1,3,
  ['LS_RotaryFlight','Fabrication','GasOperation'],
  'Build the S-14 Shrike and unlock the Borer 20 mm cannon in Customize. Carry four door shooters and winch a squad in or out without landing.'),
 ('LS_Ordnance','Aircraft rockets',1600,2,2.5,
  ['LS_Assault','Mortars'],
  'Install Thistle rocket pods through Customize on the Shrike and Kestrel. Order each shot manually.'),
 ('LS_Coaxial','Kestrel attack helicopter',2800,2,3.5,
  ['LS_Assault','PrecisionRifling','AdvancedFabrication'],
  'Build the K-22 Kestrel. Twin coaxial rotors and a compact attack cabin leave room for two independent weapon mounts.'),
]

# Cost order is steel, components, advanced components, plasteel.
# The shared cargo kit takes the structural load of both follow-up options.
def refits(f):
    n=f['name']
    kg,fuel,base,work,racks={
        'Lantern':(45,30,[85,4,0,10],6000,2),
        'Gannet':(120,45,[115,6,0,15],7500,3),
        'Trestle':(100,60,[170,8,1,20],10500,4),
        'Shrike':(90,50,[125,6,1,25],9000,3),
        'Kestrel':(40,40,[95,6,1,30],9500,2)
    }[n]
    def kit(key,label,desc,icon,cost,time,subparts,effect,amount):
        return dict(key='LS_'+n+'_'+key,label=label,description=desc,icon=icon,
                    cost=cost,work=time,parts=subparts,effect=effect,amount=amount)
    yield kit('Rails',{'Kestrel':'Ammunition lockers','Trestle':'Braced load frame','Lantern':'Litter racks',
                       'Shrike':'Armored racks','Gannet':'Hull braces'}[n],
              (f'Increase onboard cargo space from {f["cargo"]:,} to {f["cargo"]+kg:,} kg. The detachable pod still holds {pod_capacity:,} kg separately.'
               if n=='Trestle' else f'Raise total cargo capacity from {f["cargo"]:,} to {f["cargo"]+kg:,} kg.')+
              ' The new supports also carry the optional refits.',
              'Rack',base,work,dict(CarSuspension=racks),'CargoCapacity',kg)
    count=1 if n=='Lantern' else 2
    yield kit('Reserve','Reserve tank',f'Carry {fuel} more chemfuel. Fill the new tank before takeoff. Fuel consumption is unchanged.',
              'Tank',[45+fuel,2+count,int(n in ('Shrike','Kestrel','Trestle')),5*count],work-1000,
              dict(CarFuelTank=count,CarAlternator=1),'FuelCapacity',fuel)
    if n=='Shrike':
        yield kit('Sight','Stabilized sight','Cut aiming time by 20% for the fitted gun or rocket pod. Door shooters, reload time and rocket alignment are unchanged.',
                  'Sight',[100,5,3,35],12500,dict(CarWiring=3,CarAlternator=2),'aimReduction',20)
    elif n=='Kestrel':
        yield kit('Drive','Coaxial gearbox','Increase flight speed by 1.4 on the world map. At full power, local flight speed rises by about 10%.',
                  'Drive',[115,6,3,20],11500,dict(CarTransmission=2,CarWiring=2),'FlightSpeed',1.4)
    else:
        crane=n=='Trestle'
        reach=7 if crane else f['winch']
        yield kit('Line','Long sling' if crane else 'Long hoist',
                  f'Increase pickup and delivery range from {reach} to {reach+2} cells. The cable path must still be clear.',
                  'Crane' if crane else 'Drum',[90 if not crane else 145,4 if not crane else 7,1 if not crane else 2,15 if not crane else 30],
                  work+1800,dict(CarWiring=1,CarAlternator=count),'reach',2)

def frame(b,f):
    cost,work=budget(f)
    fields(add(b,'statBases'),MaxHitPoints=2*f['health'],WorkToBuild=work,Flammability=.1)
    add(b,'constructionSkillPrerequisite',f['construction'])
    listing(b,'researchPrerequisites',[f['project']])
    fields(add(b,'costList'),**cost)

def replacement(patch,path):
    op=add(patch,'Operation',Class='PatchOperationReplace')
    add(op,'xpath',path)
    return add(op,'value')

def garage_bill(patch,path,d,costTag,workTag):
    cost,work=budget(d,garage=True)
    fields(add(replacement(patch,path+'/'+costTag),costTag),**cost)
    add(replacement(patch,path+'/'+workTag),workTag.split('/')[-1],work)

def write_progression(fleet):
    research=ET.Element('Defs')
    fields(add(research,'ResearchTabDef'),defName='LS_Rotorcraft',label='Low Skies',generalTitle='Low Skies',
           generalDescription='Develop rescue helicopters, heavy lifters and gunships. Refit individual aircraft on the ground.')
    for key,label,points,x,y,req,desc in projects:
        node=add(research,'ResearchProjectDef')
        fields(node,defName=key,label=label,description=desc,tab='LS_Rotorcraft',baseCost=points,techLevel='Industrial',
               requiredResearchBuilding='HiTechResearchBench',researchViewX=x,researchViewY=y)
        listing(node,'prerequisites',req)
        if 'Fabrication' in req or key in ('LS_Coaxial','LS_Ordnance'):
            listing(node,'requiredResearchFacilities',['MultiAnalyzer'])
    write(mod/'1.7/Defs/Research.xml',research)
    upgrades=ET.Element('Defs')
    patch=ET.Element('Patch')
    listing(replacement(patch,'Defs/ResearchProjectDef[defName="LS_RotaryFlight"]/prerequisites'),
            'prerequisites',['Machining','VVE_AerialVehicles','Batteries'])
    for f in fleet:
        name='LS_'+f['name']
        garage_bill(patch,f'Defs/Vehicles.VehicleBuildDef[defName="{name}_Build"]',f,'costList','statBases/WorkToBuild')
        tree=add(upgrades,'Vehicles.UpgradeTreeDef')
        add(tree,'defName',name+'_Upgrades')
        nodes=add(tree,'nodes')
        for idx,d in enumerate(refits(f)):
            node=add(nodes,'li')
            cost,work=budget(d)
            extra=' Requires Helicopter refits research.' if idx else ''
            fields(node,key=d['key'],label=d['label'],description=d['description']+extra,icon='LowSkies/Refits/'+d['icon'],
                   work=work,gridCoordinate=point(*[(4,11),(12,6),(12,16)][idx]),drawSize='(80, 80)')
            listing(node,'researchPrerequisites',[f['project']]+(['LS_FieldRefits'] if idx else []))
            if idx:listing(node,'prerequisiteNodes',[name+'_Rails'])
            fields(add(node,'ingredients'),**cost)
            effects=add(node,'upgrades')
            if d['effect'] in ('reach','aimReduction'):
                add(add(effects,'li',Class='LowSkies.MissionUpgrade'),d['effect'],d['amount'])
            else:
                change=add(effects,'li',Class='Vehicles.StatUpgrade')
                change=add(change,'statCategories' if d['effect']=='FuelCapacity' else 'vehicleStats')
                stat=add(change,'li')
                add(stat,'def',d['effect'])
                add(stat,'value',d['amount'])
            garage_bill(patch,f'Defs/Vehicles.UpgradeTreeDef[defName="{name}_Upgrades"]/nodes/li[key="{d["key"]}"]',d,'ingredients','work')
        for mount in hardpoints(f):
            node=add(nodes,'li')
            cost,work=budget(mount)
            info={
                'Belt':'Light belt gun. Fires six rounds per burst.',
                'Hammer':'Heavy gun. Fires three rounds per burst.',
                'Lance':'20 mm cannon. Fires two rounds per burst.',
                'Salvo':'Unguided rocket pod. Select the pod and pick a target. Without CE, bring chemfuel or high-explosive shells. With CE ammunition enabled, load compatible rockets.'
            }[mount['profile']]
            tech=next(title for key,title,*_ in projects if key==mount['research'][-1])
            info+=' Requires '+tech+'.'
            info+=' A mechanic installs it here. Any loose gun stays in cargo.'
            if mount['replaces']:info+=' Replaces this mount’s current upgrade on completion.'
            fields(node,key=mount['key'],label=mount['label'],description=info,
                   icon='LowSkies/Icons/'+mount['profile'],work=work,gridCoordinate=point(*mount['pos']),drawSize='(80, 80)')
            listing(node,'researchPrerequisites',mount['research'])
            if mount['replaces']:listing(node,'replaces',mount['replaces'])
            fields(add(node,'ingredients'),**cost)
            grants=add(node,'upgrades')
            fields(add(grants,'li',Class='LowSkies.HardpointUpgrade'),slot=mount['slot'],weapon=mount['weapon'])
            stats=add(add(grants,'li',Class='Vehicles.StatUpgrade'),'vehicleStats')
            fields(add(stats,'li'),**{'def':'CargoCapacity','value':-mount['mass']})
    write(mod/'1.7/Defs/Upgrades.xml',upgrades)
    write(mod/'Compatibility/VVE/Patches/Workshop.xml',patch)
